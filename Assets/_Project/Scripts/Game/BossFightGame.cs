using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ashen
{
    public enum FightState { Menu, Intro, Play, End }

    /// 보스전 흐름 (시판 state: menu → intro → play → end).
    /// 거상 시뮬레이션을 직접 돌리고, 상태에 따라 플레이어 조작을 잠근다.
    /// 다시 시작은 씬을 다시 불러서 처리한다 (모든 상태가 깨끗하게 초기화됨).
    [DefaultExecutionOrder(-40)] // AimCursor(-50) 다음, PlayerGun(0) 이전
    public class BossFightGame : MonoBehaviour
    {
        public const float IntroLength = 7.4f;

        [SerializeField] ColossusBoss boss;
        [SerializeField] PlayerMotor player;

        PlayerHealth health;
        PlayerInputReader input;

        public static BossFightGame Instance { get; private set; }

        public FightState State { get; private set; } = FightState.Menu;
        public float IntroT { get; private set; }
        /// 전투 경과 시간 (시판 T)
        public float T { get; private set; }
        public bool Won { get; private set; }
        public bool ShowEndScreen { get; private set; }
        public bool God => health && health.GodMode;
        public ColossusBoss Boss => boss;
        public PlayerMotor Player => player;

        /// 흐름 효과음 (Rumble, Slam, Roar, Win, Lose). 구독자가 없어도 아무 일 없음
        public event Action<BossSfxId, float> Sound;

        /// 이 화면 좌표 위에서는 사격하지 않는다 (HUD 버튼). BossHud가 채운다
        public Func<Vector2, bool> IsOverUi;

        float endT, waitRelease;
        int introStep;

        // 씬을 다시 불러도 이어지는 요청 (도메인 리로드 꺼짐 대비 초기화)
        static bool autoStart, autoSkip;
        static string pendingDev;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { autoStart = autoSkip = false; pendingDev = null; Instance = null; }

        void Awake()
        {
            Instance = this;
            if (!boss) boss = FindAnyObjectByType<ColossusBoss>();
            if (!player) player = FindAnyObjectByType<PlayerMotor>();
            if (player)
            {
                health = player.GetComponent<PlayerHealth>();
                input = player.GetComponent<PlayerInputReader>();
            }
        }

        void OnEnable() { if (health) health.Died += OnPlayerDied; if (boss) boss.Defeated += OnBossDefeated; }
        void OnDisable() { if (health) health.Died -= OnPlayerDied; if (boss) boss.Defeated -= OnBossDefeated; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            Time.timeScale = 1f;
            if (boss) boss.Pose(0f);
            if (autoStart)
            {
                bool skip = autoSkip;
                string dev = pendingDev;
                autoStart = autoSkip = false; pendingDev = null;
                BeginIntro();
                if (skip) SkipIntro();
                if (!string.IsNullOrEmpty(dev)) RunDev(dev);
            }
            ApplyLocks();
        }

        void Snd(BossSfxId id) => Sound?.Invoke(id, 0f);

        // ================= 흐름 =================

        /// 출격 / 다시 시작 (시판 start)
        public void StartFight()
        {
            if (State == FightState.Menu) { BeginIntro(); ApplyLocks(); return; }
            Reload(skipIntro: false, dev: null);
        }

        void Reload(bool skipIntro, string dev)
        {
            autoStart = true; autoSkip = skipIntro; pendingDev = dev;
            Time.timeScale = 1f;
            SceneManager.LoadScene(gameObject.scene.buildIndex >= 0 ? gameObject.scene.buildIndex : 0);
        }

        void BeginIntro()
        {
            State = FightState.Intro;
            IntroT = 0f; introStep = 0;
            Snd(BossSfxId.Rumble);
        }

        void SkipIntro()
        {
            if (State != FightState.Intro) return;
            State = FightState.Play;
            IntroT = IntroLength;
            waitRelease = 1f; // 건너뛰기 클릭이 그대로 사격으로 이어지지 않게
        }

        void OnPlayerDied()
        {
            if (State != FightState.Play) return;
            State = FightState.End; endT = 0.9f; Won = false;
            Snd(BossSfxId.Lose);
            var p = Px.FromWorld(player.transform.position);
            Px.Burst(p.x, p.y - 30f, 40, null, 150f, 700f);
        }

        void OnBossDefeated()
        {
            if (State != FightState.Play) return;
            State = FightState.End; endT = 0.6f; Won = true;
            Snd(BossSfxId.Win);
            Px.Flash(0.5f);
        }

        // ================= 매 프레임 =================

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.033f);
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.033f);

            switch (State)
            {
                case FightState.Menu:
                    if (boss) boss.Pose(dt);
                    break;

                case FightState.Intro:
                    IntroT += udt;
                    if (boss) { boss.IntroT = IntroT; boss.Pose(udt); }
                    if (IntroT < 2.4f) Px.Shake(4f);
                    IntroEvents();
                    if (IntroT >= IntroLength || SkipPressed()) SkipIntro();
                    break;

                case FightState.Play:
                    T += udt;
                    if (boss) boss.Simulate(dt);
                    break;

                case FightState.End:
                    if (boss) boss.SimulateEnd(dt);
                    if (endT > 0f) { endT -= udt; if (endT <= 0f) ShowEndScreen = true; }
                    break;
            }
            if (boss)
            {
                if (State != FightState.Intro) boss.IntroT = -1f;
                boss.Playable = State == FightState.Play;
                boss.TickAmbient(State == FightState.Intro ? udt : dt);
            }
            ApplyLocks();
        }

        void IntroEvents()
        {
            if (introStep == 0 && IntroT >= 1.2f) { introStep = 1; Snd(BossSfxId.Rumble); }
            if (introStep == 1 && IntroT >= 2.4f)
            {
                introStep = 2;
                Px.Flash(0.35f); Px.Shake(18f); Snd(BossSfxId.Slam);
                if (boss)
                {
                    var e = boss.EyePx;
                    Px.Burst(e.x, e.y, 40, null, 200f, 800f);
                    Px.Burst(e.x, e.y, 14, Px.Red, 100f, 420f, shard: false);
                }
            }
            if (introStep == 2 && IntroT >= 3.1f) { introStep = 3; Snd(BossSfxId.Roar); Px.Shake(8f); }
        }

        static bool SkipPressed()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            return (k != null && k.anyKey.wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame);
        }

        void ApplyLocks()
        {
            if (!input) return;
            input.Blocked = State != FightState.Play;
            var m = Mouse.current;
            bool held = m != null && m.leftButton.isPressed;
            if (waitRelease > 0f && !held) waitRelease = 0f;
            bool overUi = m != null && IsOverUi != null && IsOverUi(m.position.ReadValue());
            input.FireSuppressed = waitRelease > 0f || overUi;
        }

        // ================= 테스트 버튼 (시판 우상단) =================

        /// "flick" "track" "hand" "missile" "sweep" "phase2" "reset"
        public void Dev(string cmd)
        {
            if (cmd == "reset") { Reload(false, null); return; }
            // 시판 ensurePlay: 전투 중이 아니면 새로 시작하고 등장 연출을 건너뜀
            if (State == FightState.End) { Reload(true, cmd); return; }
            if (State == FightState.Menu) BeginIntro();
            SkipIntro();
            RunDev(cmd);
            ApplyLocks();
        }

        void RunDev(string cmd)
        {
            if (!boss || State != FightState.Play) return;
            switch (cmd)
            {
                case "flick": boss.StartPattern(true); break;
                case "track": boss.StartPattern(false); break;
                case "hand": boss.StartHand(null); break;
                case "missile":
                case "sweep":
                    if (boss.Dead) return;
                    boss.ForcePhase2(false);
                    if (boss.State != BossState.Roar) boss.StartHand(cmd);
                    break;
                case "phase2": boss.ForcePhase2(true); break;
            }
        }

        public void ToggleGod()
        {
            if (health) health.GodMode = !health.GodMode;
        }
    }
}
