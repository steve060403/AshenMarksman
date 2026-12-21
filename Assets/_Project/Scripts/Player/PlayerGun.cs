using System;
using UnityEngine;

namespace Ashen
{
    /// 탄창 8발, 0.12초 연사, 1.05초 장전. 빈 탄창으로 쏘면 철컥 + 0.25초 후 장전 시작 (시판과 동일).
    /// 히트스캔은 HitResolver가 처리.
    public class PlayerGun : MonoBehaviour
    {
        [SerializeField] GunStatsSO stats;
        [SerializeField] Transform pivot;      // 조준 방향으로 회전
        [SerializeField] Transform gunVisual;  // 반동으로 밀리는 그래픽
        [SerializeField] Transform muzzle;

        static readonly Color Red = new Color32(0xFF, 0x2A, 0x2A, 0xFF);

        PlayerInputReader input;
        AimCursor aim;
        PlayerAwaken awaken;
        PlayerMotor motor;

        float nextFireTime, reloadTimer, recoil, rise;
        int reloadStage;
        Vector3 gunVisualBase;

        public int Ammo { get; private set; }
        public int MagSize => stats.magSize;
        public bool Reloading { get; private set; }
        public float ReloadProgress => Reloading ? reloadTimer / stats.reloadTime : 0f;
        /// 장전 시작 후 지난 시간 (초)
        public float ReloadElapsed => Reloading ? reloadTimer : 0f;
        /// 반동으로 총이 뒤로 밀린 거리 (유닛) / 총구가 들린 각도 (라디안). 그림용
        public float Recoil => recoil;
        public float Rise => rise;

        /// 효과음 연결용 훅 (6단계에서 사운드 붙일 때 사용)
        public event Action<bool> Fired;          // 각성 여부
        public event Action<int> ReloadStage;     // 0 빼기, 1 끼우기, 2 노리쇠 당김, 3 노리쇠 복귀
        public event Action EmptyClick;           // 빈 탄창 철컥
        public event Action QuickReload;          // 각성 즉시 장전
        public event Action<HitInfo> Hit;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            aim = GetComponent<AimCursor>();
            awaken = GetComponent<PlayerAwaken>();
            motor = GetComponent<PlayerMotor>();
            Ammo = stats.magSize;
            if (gunVisual) gunVisualBase = gunVisual.localPosition;
        }

        void Update()
        {
            UpdateAimVisual();

            if (input.ReloadPressed) StartReload();

            if (Reloading) TickReload();
            else if (input.FireHeld && Time.time >= nextFireTime)
            {
                if (Ammo > 0) Fire();
                else
                {
                    EmptyClick?.Invoke();
                    nextFireTime = Time.time + stats.emptyClickDelay;
                    StartReload();
                }
            }
        }

        void UpdateAimVisual()
        {
            recoil *= Mathf.Exp(-stats.recoilReturn * Time.deltaTime);
            rise *= Mathf.Exp(-stats.riseReturn * Time.deltaTime);
            if (!pivot) return;

            Vector2 d = aim.WorldPoint - (Vector2)pivot.position;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            int face = d.x < 0f ? -1 : 1;
            // 반동으로 총구가 들림 (오른쪽을 볼 때 반시계, 왼쪽을 볼 때 시계 방향)
            pivot.rotation = Quaternion.Euler(0f, 0f, ang + face * rise * Mathf.Rad2Deg);
            // 왼쪽을 볼 때 총이 뒤집히지 않도록
            var s = pivot.localScale;
            s.y = Mathf.Abs(s.y) * face;
            pivot.localScale = s;

            if (gunVisual) gunVisual.localPosition = gunVisualBase + Vector3.left * recoil;
        }

        void Fire()
        {
            // 프레임이 길어도 연사 속도가 떨어지지 않게 누적
            nextFireTime = (Time.time - nextFireTime < stats.fireInterval) ? nextFireTime + stats.fireInterval
                                                                          : Time.time + stats.fireInterval;
            Ammo--;

            bool aw = awaken && awaken.Active;
            float am = awaken ? awaken.DamageMult : 1f;
            Vector2 from = muzzle ? (Vector2)muzzle.position : (Vector2)transform.position;
            Vector2 to = aim.WorldPoint;

            HitInfo info = default;
            bool hit = HitResolver.Instance && HitResolver.Instance.Shoot(from, to, stats, am, out info);

            var fx = FxManager.Instance;
            if (!hit) to = ExtendMiss(from, to, fx);
            if (fx)
            {
                float ang = pivot ? pivot.eulerAngles.z : 0f;
                fx.Tracer(from, to, aw ? stats.awakenTracerWidth : stats.tracerWidth, Red, stats.tracerLife);
                fx.MuzzleFlash(from, ang, stats.muzzleFlashSize, Color.white);
                Vector2 dir = (to - from).normalized;
                fx.Casing(from - dir * 0.2f, motor ? motor.Facing : 1, stats.casingSpeedX, stats.casingSpeedY);
            }
            recoil = aw ? stats.awakenRecoilKick : stats.recoilKick;
            rise = aw ? stats.awakenMuzzleRise : stats.muzzleRise;
            aim.Bloom();
            if (CameraShake.Instance) CameraShake.Instance.Add(aw ? stats.awakenShotShake : stats.shotShake);

            Fired?.Invoke(aw);
            if (hit)
            {
                aim.Marker(info.IsWeakPoint);
                Hit?.Invoke(info);
            }
        }

        /// 시판: 빗나가면 탄도를 15유닛까지 늘리고, 아래로 향하면 바닥에서 멈추며 먼지가 튄다.
        static Vector2 ExtendMiss(Vector2 from, Vector2 to, FxManager fx)
        {
            Vector2 d = to - from;
            float l = d.magnitude;
            if (l < 1e-4f) return to;
            d /= l;
            float t = 15f;
            float floor = fx ? fx.FloorY : float.NegativeInfinity;
            if (d.y < 0f && fx) t = Mathf.Min(t, (from.y - floor) / -d.y);
            Vector2 end = from + d * t;
            if (fx && end.y <= floor + 0.01f)
                fx.Burst(new Vector2(end.x, floor), Vector2.up, 4, new Color(0.33f, 0.33f, 0.33f), 0.6f, 2f, 0.035f, 0.6f, 7f, false, 1f);
            return end;
        }

        void StartReload()
        {
            if (Reloading || Ammo >= stats.magSize) return;
            Reloading = true;
            reloadTimer = 0f;
            reloadStage = 0;
        }

        void TickReload()
        {
            reloadTimer += Time.deltaTime;
            var stages = stats.reloadStageTimes;
            // 주의: ReloadStage?.Invoke(reloadStage++) 로 쓰면 구독자가 없을 때 ++까지 건너뛰어 무한 루프가 된다.
            while (reloadStage < stages.Length && reloadTimer >= stages[reloadStage])
            {
                int stage = reloadStage++;
                ReloadStage?.Invoke(stage);
            }

            if (reloadTimer >= stats.reloadTime)
            {
                Reloading = false;
                Ammo = stats.magSize;
            }
        }

        /// 각성 발동 시 즉시 재장전
        public void InstantReload()
        {
            Reloading = false;
            Ammo = stats.magSize;
            QuickReload?.Invoke();
        }
    }
}
