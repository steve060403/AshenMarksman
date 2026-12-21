using System;
using UnityEngine;

namespace Ashen
{
    /// 플레이어 쪽 게임 이벤트 → 효과음 연결. 게임 로직은 소리를 모르고 이벤트만 낸다.
    /// 비어 있는 칸은 소리 없이 넘어간다. 보스 등 다른 대상은 같은 방식으로 별도 *Sfx 컴포넌트를 만든다.
    [DisallowMultipleComponent]
    public class PlayerSfx : MonoBehaviour
    {
        [Serializable]
        public struct KindCue
        {
            public HurtboxKind kind;
            public SfxCue cue;
        }

        [Header("총")]
        [SerializeField] SfxCue shot;
        [SerializeField] SfxCue shotAwaken;
        [Tooltip("탄피가 처음 바닥에 닿을 때. 사격음에 탄피 소리가 이미 들어 있으면 비워 둘 것")]
        [SerializeField] SfxCue shellDrop;
        [SerializeField] SfxCue emptyClick;
        [Tooltip("PlayerGun.ReloadStage 순서: 0 탄창 빼기, 1 끼우기, 2 노리쇠 당김, 3 노리쇠 복귀. 빈 칸은 무음")]
        [SerializeField] SfxCue[] reloadStages;
        [SerializeField] SfxCue quickReload;

        [Header("명중 (부위별, 목록에 없으면 hitDefault)")]
        [SerializeField] KindCue[] hitByKind;
        [SerializeField] SfxCue hitDefault;

        [Header("이동")]
        [SerializeField] SfxCue jump;
        [SerializeField] SfxCue dash;

        [Header("각성 / 피격")]
        [SerializeField] SfxCue awaken;
        [SerializeField] SfxCue awakenEnd;
        [SerializeField] SfxCue hurt;

        PlayerGun gun;
        PlayerAwaken aw;
        PlayerHealth health;
        PlayerMotor motor;
        FxManager fx;
        bool started, subscribed;

        void Awake()
        {
            gun = GetComponent<PlayerGun>();
            aw = GetComponent<PlayerAwaken>();
            health = GetComponent<PlayerHealth>();
            motor = GetComponent<PlayerMotor>();
        }

        // FxManager 같은 다른 오브젝트의 싱글턴은 모든 Awake가 끝난 뒤(Start)에 잡는다.
        void Start()
        {
            started = true;
            Subscribe();
        }

        void OnEnable()
        {
            if (started) Subscribe();
        }

        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            if (gun)
            {
                gun.Fired += OnFired;
                gun.Hit += OnHit;
                gun.EmptyClick += OnEmptyClick;
                gun.ReloadStage += OnReloadStage;
                gun.QuickReload += OnQuickReload;
            }
            if (aw)
            {
                aw.Activated += OnAwaken;
                aw.Ended += OnAwakenEnd;
            }
            if (health) health.Damaged += OnDamaged;
            if (motor)
            {
                motor.Jumped += OnJumped;
                motor.Dashed += OnDashed;
            }
            fx = FxManager.Instance;
            if (fx) fx.CasingLanded += OnCasingLanded;
        }

        void Unsubscribe()
        {
            if (!subscribed) return;
            subscribed = false;
            if (gun)
            {
                gun.Fired -= OnFired;
                gun.Hit -= OnHit;
                gun.EmptyClick -= OnEmptyClick;
                gun.ReloadStage -= OnReloadStage;
                gun.QuickReload -= OnQuickReload;
            }
            if (aw)
            {
                aw.Activated -= OnAwaken;
                aw.Ended -= OnAwakenEnd;
            }
            if (health) health.Damaged -= OnDamaged;
            if (motor)
            {
                motor.Jumped -= OnJumped;
                motor.Dashed -= OnDashed;
            }
            if (fx) fx.CasingLanded -= OnCasingLanded;
            fx = null;
        }

        void OnFired(bool awakened) => Sfx.Play(awakened && shotAwaken ? shotAwaken : shot);
        void OnEmptyClick() => Sfx.Play(emptyClick);
        void OnQuickReload() => Sfx.Play(quickReload);
        void OnAwaken() => Sfx.Play(awaken);
        void OnAwakenEnd() => Sfx.Play(awakenEnd);
        void OnDamaged(float amount) => Sfx.Play(hurt);
        void OnJumped() => Sfx.Play(jump);
        void OnDashed() => Sfx.Play(dash);
        void OnCasingLanded(Vector2 pos) => Sfx.PlayAt(shellDrop, pos);

        void OnReloadStage(int stage)
        {
            if (reloadStages != null && stage >= 0 && stage < reloadStages.Length)
                Sfx.Play(reloadStages[stage]);
        }

        void OnHit(HitInfo hit)
        {
            SfxCue cue = hitDefault;
            if (hitByKind != null)
                foreach (var kc in hitByKind)
                    if (kc.kind == hit.kind) { cue = kc.cue; break; }
            Sfx.PlayAt(cue, hit.point);
        }
    }
}
