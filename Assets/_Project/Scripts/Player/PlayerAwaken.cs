using UnityEngine;

namespace Ashen
{
    /// 각성 (F): 스태미나 40 이상일 때 5초, 초당 18 소모. 끝나면 쿨다운 3초.
    /// 발동 즉시 재장전, 데미지 x1.5, 붉은 오오라. 연출 수치는 시판 awaken()/endAwaken() 기준.
    /// 마지막 1초는 오오라가 깜빡인다.
    public class PlayerAwaken : MonoBehaviour
    {
        [SerializeField] PlayerStatsSO stats;
        [SerializeField] SpriteRenderer aura;

        PlayerInputReader input;
        PlayerStamina stamina;
        PlayerGun gun;
        PlayerHealth health;
        float emberTimer;

        static readonly Color Red = new Color32(0xFF, 0x2A, 0x2A, 0xFF);

        float timer, cooldown;
        Color auraBase;

        public bool Active { get; private set; }
        public float TimeLeft => timer;
        public float Cooldown => cooldown;
        public float DamageMult => Active ? stats.awakenDamageMult : 1f;
        public bool CanActivate => !Active && cooldown <= 0f && stamina.Current >= stats.awakenMinStamina
                                   && (!health || health.Current > 0f);

        /// 효과음 연결용 훅
        public event System.Action Activated, Ended;

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            stamina = GetComponent<PlayerStamina>();
            gun = GetComponent<PlayerGun>();
            health = GetComponent<PlayerHealth>();
            if (aura) { auraBase = aura.color; aura.gameObject.SetActive(false); }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (cooldown > 0f) cooldown -= dt;

            if (input.AwakenPressed && CanActivate) Activate();

            if (!Active) return;

            stamina.Drain(stats.awakenDrainPerSec * dt);
            timer -= dt;
            if (timer <= 0f || stamina.Current <= 0f) { End(); return; }

            // 시판: 2프레임마다 몸에서 붉은 불씨가 피어오름
            emberTimer -= dt;
            if (emberTimer <= 0f && FxManager.Instance)
            {
                emberTimer = 0.033f;
                var p = (Vector2)transform.position + new Vector2(Random.Range(-0.14f, 0.14f), Random.Range(-0.3f, 0.28f));
                FxManager.Instance.Burst(p, Vector2.up, 1, Red, 0.7f, 1.7f, 0.025f, 0.55f, -1.2f, true, 0.25f);
            }

            if (aura)
            {
                var c = auraBase;
                c.a *= 0.75f + 0.25f * Mathf.Sin(Time.time * 14f);
                if (timer < 1f) c.a *= 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
                aura.color = c;
            }
        }

        void Activate()
        {
            Active = true;
            timer = stats.awakenDuration;
            gun.InstantReload();
            if (aura) aura.gameObject.SetActive(true);
            // 시판 awaken(): 히트스톱 0.08, 흔들림 16px, 화면 번쩍임 0.12, 붉은 입자 30 (위로 뜸) + 흰 파편 16
            if (HitStop.Instance) HitStop.Instance.Do(0.08f);
            if (CameraShake.Instance) CameraShake.Instance.Add(0.16f);
            if (ScreenFlash.Instance) ScreenFlash.Instance.Flash(0.12f);
            var fx = FxManager.Instance;
            if (fx)
            {
                Vector2 c = (Vector2)transform.position + Vector2.up * 0.06f;
                fx.Burst(c, Vector2.zero, 30, Red, 1.5f, 5.2f, 0.03f, 0.8f, -2f, true);
                fx.Burst(c, Vector2.zero, 16, Color.white, 2f, 6f, 0.04f, 0.55f, 9f, false);
            }
            Activated?.Invoke();
        }

        void End()
        {
            Active = false;
            timer = 0f;
            cooldown = stats.awakenCooldown;
            if (aura) aura.gameObject.SetActive(false);
            // 시판 endAwaken(): 회색 입자 12개가 흩어짐
            if (FxManager.Instance)
                FxManager.Instance.Burst((Vector2)transform.position + Vector2.up * 0.06f, Vector2.zero, 12,
                                         new Color(0.53f, 0.53f, 0.53f), 0.6f, 2f, 0.03f, 0.55f, -1f, true);
            Ended?.Invoke();
        }
    }
}
