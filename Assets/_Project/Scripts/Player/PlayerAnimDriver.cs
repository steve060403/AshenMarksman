using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 주인공 스프라이트 그림. 기존 로직(PlayerMotor/Gun/Health)의 상태를 읽어 Animator 파라미터로 넘기고,
    /// 총 든 팔(GunPivot)을 몸 프레임의 어깨에 붙인다. 로직 코드는 건드리지 않는다.
    /// 이 오브젝트(SpriteView)를 끄면 원래 벡터 그림(PlayerFigure)으로 돌아간다.
    /// Animator·컨트롤러·애님셋이 비어 있어도 오류 없이 지나간다.
    ///
    /// Animator 파라미터 (있는 것만 설정):
    ///   Speed(float, 가로 속도 크기 유닛/초) VelY(float) Grounded(bool) Dashing(bool) Crouch(bool) Dead(bool)
    ///   Hurt(trigger, 피격) Reload(trigger, 장전 시작)
    [ExecuteAlways]
    [DefaultExecutionOrder(110)]
    public class PlayerAnimDriver : MonoBehaviour
    {
        [SerializeField] PlayerAnimSet animSet;
        [Tooltip("좌우 반전되는 몸 루트")]
        [SerializeField] Transform visual;
        [SerializeField] SpriteRenderer body;
        [SerializeField] Animator animator;
        [Tooltip("PlayerGun이 조준 방향으로 돌리는 축. 어깨 위치로 옮겨진다")]
        [SerializeField] Transform gunPivot;
        [Tooltip("총 든 팔 + 총 그림 (GunPivot 아래)")]
        [SerializeField] SpriteRenderer[] armRenderers;
        [Tooltip("장전 중 빠지는 탄창 그림")]
        [SerializeField] SpriteRenderer mag;

        /// 앉기 로직이 생기면 여기에 넣는다 (지금은 항상 false)
        public bool Crouching { get; set; }

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int VelYId = Animator.StringToHash("VelY");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int DashingId = Animator.StringToHash("Dashing");
        static readonly int CrouchId = Animator.StringToHash("Crouch");
        static readonly int DeadId = Animator.StringToHash("Dead");
        static readonly int HurtId = Animator.StringToHash("Hurt");
        static readonly int ReloadId = Animator.StringToHash("Reload");

        PlayerMotor motor;
        PlayerGun gun;
        PlayerHealth health;
        PlayerFigure figure;
        readonly HashSet<int> paramIds = new HashSet<int>();
        RuntimeAnimatorController paramsFor;
        Vector3 pivotBase;
        bool pivotSaved;

        void OnEnable()
        {
            motor = GetComponentInParent<PlayerMotor>();
            gun = GetComponentInParent<PlayerGun>();
            health = GetComponentInParent<PlayerHealth>();
            figure = GetComponentInParent<PlayerFigure>();
            if (figure) figure.ExternalBodyArt = true;
            SetArmVisible(true, true);
            if (gunPivot && !pivotSaved) { pivotBase = gunPivot.localPosition; pivotSaved = true; }
            if (!Application.isPlaying) return;
            if (health) health.Damaged += OnDamaged;
            if (gun) gun.ReloadStage += OnReloadStage;
        }

        void OnDisable()
        {
            if (figure) figure.ExternalBodyArt = false;
            SetArmVisible(false, false);
            if (gunPivot && pivotSaved && Application.isPlaying) gunPivot.localPosition = pivotBase;
            if (health) health.Damaged -= OnDamaged;
            if (gun) gun.ReloadStage -= OnReloadStage;
        }

        void SetArmVisible(bool on, bool magOn)
        {
            if (armRenderers != null)
                foreach (var r in armRenderers) SetEnabled(r, on);
            SetEnabled(mag, magOn);
        }

        static void SetEnabled(Renderer r, bool on)
        {
            if (r && r.enabled != on) r.enabled = on;
        }

        void OnDamaged(float amount) => Trigger(HurtId);

        void OnReloadStage(int stage)
        {
            if (stage == 0) Trigger(ReloadId);
        }

        void LateUpdate()
        {
            if (figure) figure.ExternalBodyArt = true;
            if (!Application.isPlaying) return; // 에디터에서는 첫 프레임 그대로 (프리팹 값이 바뀌지 않게)

            int face = motor ? motor.Facing : 1;
            if (visual)
            {
                var s = visual.localScale;
                s.x = Mathf.Abs(s.x) * face;
                visual.localScale = s;
            }

            bool dead = health && health.IsDead;
            Vector2 v = motor ? motor.Velocity : Vector2.zero;
            SetFloat(SpeedId, Mathf.Abs(v.x));
            SetFloat(VelYId, v.y);
            SetBool(GroundedId, !motor || motor.Grounded);
            SetBool(DashingId, motor && motor.IsDashing);
            SetBool(CrouchId, Crouching);
            SetBool(DeadId, dead);

            // 팔을 이번 프레임 어깨 위치로
            if (gunPivot && body)
            {
                Vector2 local = animSet ? animSet.ShoulderLocal(body.sprite) : new Vector2(0f, pivotBase.y);
                var w = body.transform.TransformPoint(local);
                gunPivot.position = new Vector3(w.x, w.y, gunPivot.position.z);
            }

            float re = gun ? gun.ReloadElapsed : 0f;
            bool magOut = gun && gun.Reloading && re > 0.15f && re < 0.7f; // PlayerFigure와 같은 구간
            SetArmVisible(!dead, !dead && !magOut);

            // 피격·대시 무적 깜빡임 (대시 중에는 깜빡이지 않음, PlayerFigure와 같음)
            bool blink = health && motor && !motor.IsDashing &&
                         (health.HurtInvulnerable || motor.IsDashInvulnerable) && Mathf.Repeat(Time.time, 0.1f) < 0.05f;
            float a = blink ? 0.35f : 1f;
            SetAlpha(body, a);
            if (armRenderers != null) foreach (var r in armRenderers) SetAlpha(r, a);
            SetAlpha(mag, a);
        }

        static void SetAlpha(SpriteRenderer r, float a)
        {
            if (!r) return;
            var c = r.color;
            if (!Mathf.Approximately(c.a, a)) { c.a = a; r.color = c; }
        }

        // ---------- Animator (없거나 파라미터가 없어도 안전) ----------

        bool Has(int id)
        {
            if (!animator || !animator.isActiveAndEnabled) return false;
            var ctrl = animator.runtimeAnimatorController;
            if (!ctrl) return false;
            if (ctrl != paramsFor)
            {
                paramsFor = ctrl;
                paramIds.Clear();
                foreach (var p in animator.parameters) paramIds.Add(p.nameHash);
            }
            return paramIds.Contains(id);
        }

        void SetFloat(int id, float v) { if (Has(id)) animator.SetFloat(id, v); }
        void SetBool(int id, bool v) { if (Has(id)) animator.SetBool(id, v); }
        void Trigger(int id) { if (Has(id)) animator.SetTrigger(id); }
    }
}
