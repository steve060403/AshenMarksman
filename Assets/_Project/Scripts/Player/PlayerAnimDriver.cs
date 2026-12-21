using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D.Animation;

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
    ///
    /// 외형 교체 (장비):
    ///   몸: 클립은 그림이 아니라 "상태/프레임번호" 이름(SpriteResolver)을 가리킨다. SetBodySkin(스프라이트 라이브러리)으로
    ///       라이브러리만 바꾸면 모든 동작의 그림이 바뀐다.
    ///   무기: SetWeapon(WeaponVisualSO)으로 팔·총·탄창 그림과 총구 위치를 바꾼다.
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

        [Header("외형 교체")]
        [Tooltip("몸 그림 세트 (스킨). 상태 = 카테고리, 프레임 번호 00·01… = 라벨")]
        [SerializeField] SpriteLibrary library;
        [SerializeField] SpriteResolver resolver;
        [SerializeField] WeaponVisualSO weapon;
        [Tooltip("총알이 나가는 점 (GunPivot 아래). 무기의 총구 위치로 옮겨진다")]
        [SerializeField] Transform muzzle;

        public WeaponVisualSO Weapon => weapon;
        public SpriteLibraryAsset BodySkin => library ? library.spriteLibraryAsset : null;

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
        Vector3 pivotBase, muzzleBase;
        bool pivotSaved, muzzleSaved;
        Sprite shoulderFor;
        Vector2 shoulderLocal;

        void OnEnable()
        {
            motor = GetComponentInParent<PlayerMotor>();
            gun = GetComponentInParent<PlayerGun>();
            health = GetComponentInParent<PlayerHealth>();
            figure = GetComponentInParent<PlayerFigure>();
            if (figure) figure.ExternalBodyArt = true;
            SetArmVisible(true, true);
            if (gunPivot && !pivotSaved) { pivotBase = gunPivot.localPosition; pivotSaved = true; }
            if (muzzle && !muzzleSaved) { muzzleBase = muzzle.localPosition; muzzleSaved = true; }
            shoulderFor = null;
            if (!Application.isPlaying) return;
            ApplyWeapon();
            if (health) health.Damaged += OnDamaged;
            if (gun) gun.ReloadStage += OnReloadStage;
        }

        void OnDisable()
        {
            if (figure) figure.ExternalBodyArt = false;
            SetArmVisible(false, false);
            if (gunPivot && pivotSaved && Application.isPlaying) gunPivot.localPosition = pivotBase;
            // 벡터 그림으로 돌아가면 총구도 원래 위치로
            if (muzzle && muzzleSaved && Application.isPlaying) muzzle.localPosition = muzzleBase;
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
                if (body.sprite != shoulderFor) { shoulderFor = body.sprite; shoulderLocal = FindShoulder(); }
                var w = body.transform.TransformPoint(shoulderLocal);
                gunPivot.position = new Vector3(w.x, w.y, gunPivot.position.z);
            }

            float re = gun ? gun.ReloadElapsed : 0f;
            var win = weapon ? weapon.magOutWindow : new Vector2(0.15f, 0.7f); // 기본 = PlayerFigure와 같은 구간
            bool magOut = gun && gun.Reloading && re > win.x && re < win.y;
            bool hasMag = !weapon || weapon.mag;
            SetArmVisible(!dead, !dead && !magOut && hasMag);

            // 피격·대시 무적 깜빡임 (대시 중에는 깜빡이지 않음, PlayerFigure와 같음)
            bool blink = health && motor && !motor.IsDashing &&
                         (health.HurtInvulnerable || motor.IsDashInvulnerable) && Mathf.Repeat(Time.time, 0.1f) < 0.05f;
            float a = blink ? 0.35f : 1f;
            SetAlpha(body, a);
            if (armRenderers != null) foreach (var r in armRenderers) SetAlpha(r, a);
            SetAlpha(mag, a);
        }

        // ---------- 외형 교체 ----------

        /// 몸 그림 세트를 바꾼다 (같은 상태·프레임 이름을 가진 스프라이트 라이브러리). null이면 그대로
        public void SetBodySkin(SpriteLibraryAsset skin)
        {
            if (!skin || !library) return;
            library.spriteLibraryAsset = skin;
            if (resolver) resolver.ResolveSpriteToSpriteRenderer();
            shoulderFor = null;
        }

        /// 무기 외형을 바꾼다 (팔·총·탄창 그림, 총구 위치). null이면 그대로
        public void SetWeapon(WeaponVisualSO w)
        {
            if (!w) return;
            weapon = w;
            if (isActiveAndEnabled && Application.isPlaying) ApplyWeapon();
        }

        void ApplyWeapon()
        {
            if (!weapon) return;
            if (armRenderers != null && armRenderers.Length > 0 && armRenderers[0] && weapon.arm) armRenderers[0].sprite = weapon.arm;
            if (mag) mag.sprite = weapon.mag;
            if (muzzle) muzzle.localPosition = new Vector3(weapon.muzzle.x, weapon.muzzle.y, muzzle.localPosition.z);
        }

        /// 지금 몸 그림의 어깨 위치. 리졸버가 있으면 상태·프레임 번호로(스킨이 바뀌어도 같은 값), 없으면 그림으로 찾는다
        Vector2 FindShoulder()
        {
            if (!animSet) return new Vector2(0f, pivotBase.y);
            if (resolver)
            {
                string cat = resolver.GetCategory(), label = resolver.GetLabel();
                if (!string.IsNullOrEmpty(cat) && int.TryParse(label, out int i))
                    return animSet.ShoulderLocal(cat, i, body.sprite);
            }
            return animSet.ShoulderLocal(body.sprite);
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
