using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ashen
{
    /// 보스전 UGUI 화면 (시판 drawHUD / drawIntro / ovStart / ovEnd / .corner 버튼).
    /// 배치는 씬의 Canvas(1280x720 기준)에 있고, 이 컴포넌트는 매 프레임 값만 바꾼다.
    /// 칸이 비어 있으면 그 부분만 건너뛴다. 씬은 Ashen > Build Boss_Colossus Scene이 만든다.
    public class BossHudView : MonoBehaviour
    {
        /// 테스트 버튼 (시판 순서). 빌더가 이 순서로 버튼을 만든다
        public static readonly (string label, string cmd)[] DevCmds =
        {
            ("플릭", "flick"), ("트래킹", "track"), ("손", "hand"), ("미사일", "missile"),
            ("휩쓸기", "sweep"), ("2페이즈", "phase2"), ("재시작", "reset"),
        };

        [Header("연결")]
        public BossFightGame game;
        public PlayerStatsSO stats;
        public Camera cam;

        [Header("HUD")]
        public GameObject hudRoot;
        public RectTransform hpFill;
        public RectTransform staminaFill;
        public Graphic staminaFillGraphic;
        public TMP_Text awakenLabel;
        public GameObject awakenBar;
        public RectTransform awakenFill;
        public TMP_Text awakenInfo;
        public TMP_Text awakenStatus;
        public GameObject godBadge;
        public TMP_Text ammoText;
        public GameObject reloadBar;
        public RectTransform reloadFill;
        public TMP_Text timeText;
        public TMP_Text patternTitle;
        public TMP_Text patternSub;
        public GameObject patternBar;
        public RectTransform patternFill;
        public RectTransform bossLagFill;
        public RectTransform bossHpFill;
        public Graphic phaseMarker;
        public TMP_Text bossName;
        public TMP_Text[] flickLabels;

        [Header("등장 연출")]
        public GameObject introRoot;
        public RectTransform barTop;
        public RectTransform barBottom;
        public CanvasGroup titleCard;
        public RectTransform titleScale;
        public RectTransform lineLeft;
        public RectTransform lineRight;
        public GameObject skipHint;

        [Header("시작 / 종료 화면")]
        public GameObject startOverlay;
        public Button startButton;
        public GameObject endOverlay;
        public TMP_Text endTitle;
        public TMP_Text endSub;
        public TMP_Text endStat;
        public Button retryButton;

        [Header("테스트 버튼")]
        public Button[] devButtons;
        public HudButton godButton;

        PlayerHealth health;
        PlayerStamina stamina;
        PlayerAwaken awaken;
        PlayerGun gun;
        ColossusBoss boss;
        bool wasEnd;

        static readonly Color Txt = Px.Hex("#f2f2f2"), Dim = Px.Hex("#6a6a6a");

        void Awake()
        {
            if (!game) game = FindAnyObjectByType<BossFightGame>();
            if (!cam) cam = Camera.main;
            if (startButton) startButton.onClick.AddListener(StartFight);
            if (retryButton) retryButton.onClick.AddListener(StartFight);
            if (devButtons != null)
                for (int i = 0; i < devButtons.Length && i < DevCmds.Length; i++)
                {
                    if (!devButtons[i]) continue;
                    string cmd = DevCmds[i].cmd;
                    devButtons[i].onClick.AddListener(() => { if (game) game.Dev(cmd); });
                }
            if (godButton) godButton.Button.onClick.AddListener(() => { if (game) game.ToggleGod(); });
        }

        void Start()
        {
            if (game)
            {
                boss = game.Boss;
                var p = game.Player;
                if (p)
                {
                    health = p.GetComponent<PlayerHealth>();
                    stamina = p.GetComponent<PlayerStamina>();
                    awaken = p.GetComponent<PlayerAwaken>();
                    gun = p.GetComponent<PlayerGun>();
                }
                game.IsOverUi = OverUi;
            }
        }

        void OnDisable() => Cursor.visible = true;

        void OnDestroy()
        {
            if (game && game.IsOverUi == (System.Func<Vector2, bool>)OverUi) game.IsOverUi = null;
        }

        void StartFight() { if (game) game.StartFight(); }

        /// 마우스가 버튼/화면 위면 사격하지 않는다 (레이캐스트 대상은 버튼과 시작/종료 화면뿐)
        static bool OverUi(Vector2 _) => EventSystem.current && EventSystem.current.IsPointerOverGameObject();

        float AwMin => stats ? stats.awakenMinStamina : 40f;
        float AwDur => stats ? stats.awakenDuration : 5f;
        float DashCost => stats ? stats.dashCost : 34f;

        // ================= 매 프레임 =================

        void LateUpdate()
        {
            if (!game) return;
            var st = game.State;
            Cursor.visible = st == FightState.Menu || game.ShowEndScreen;

            SetActive(startOverlay, st == FightState.Menu);
            SetActive(endOverlay, game.ShowEndScreen);
            SetActive(introRoot, st == FightState.Intro);
            SetActive(hudRoot, st == FightState.Play || st == FightState.End);
            if (godButton) { godButton.Pressed = game.God; if (godButton.Label) godButton.Label.text = game.God ? "무적 ON" : "무적 OFF"; }

            if (st == FightState.Intro) UpdateIntro();
            if (st == FightState.Play || st == FightState.End) UpdateHud();
            if (game.ShowEndScreen && !wasEnd) FillEnd();
            wasEnd = game.ShowEndScreen;
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go && go.activeSelf != on) go.SetActive(on);
        }

        static void Fill(RectTransform fill, float k)
        {
            if (!fill) return;
            var max = fill.anchorMax;
            max.x = Mathf.Clamp01(k);
            fill.anchorMax = max;
        }

        static void Text(TMP_Text t, string s)
        {
            if (t && t.text != s) t.text = s;
        }

        // ---------- HUD (시판 drawHUD) ----------

        void UpdateHud()
        {
            bool aw = awaken && awaken.Active;
            float hp = health ? health.Current / Mathf.Max(1f, health.Max) : 1f;
            float stv = stamina ? stamina.Current : 100f;
            float stMax = stamina ? Mathf.Max(1f, stamina.Max) : 100f;

            Fill(hpFill, hp);
            Fill(staminaFill, stv / stMax);
            if (staminaFillGraphic) staminaFillGraphic.color = aw ? Px.Red : stv >= DashCost ? Px.Hex("#f0f0f0") : Dim;
            SetActive(godBadge, game.God);

            if (awakenLabel) awakenLabel.color = aw ? Px.Red : Txt;
            SetActive(awakenBar, aw);
            SetActive(awakenInfo ? awakenInfo.gameObject : null, aw);
            SetActive(awakenStatus ? awakenStatus.gameObject : null, !aw);
            if (aw)
            {
                Fill(awakenFill, awaken.TimeLeft / AwDur);
                Text(awakenInfo, $"×1.5  {awaken.TimeLeft:0.0}s");
            }
            else if (awakenStatus)
            {
                if (awaken && awaken.Cooldown > 0f) { Text(awakenStatus, $"재사용 {awaken.Cooldown:0.0}s"); awakenStatus.color = Dim; }
                else if (stv < AwMin) { Text(awakenStatus, $"스태미나 {AwMin:0} 필요"); awakenStatus.color = Dim; }
                else { Text(awakenStatus, "준비 [F]"); awakenStatus.color = Txt; }
            }

            bool reloading = gun && gun.Reloading;
            int ammo = gun ? gun.Ammo : 8, mag = gun ? gun.MagSize : 8;
            if (ammoText)
            {
                Text(ammoText, reloading ? "× 장전" : $"× {ammo}/{mag}");
                ammoText.color = ammo <= 2 && !reloading ? Color.white : Px.Hex("#d8d8d8");
            }
            SetActive(reloadBar, reloading);
            if (reloading) Fill(reloadFill, gun.ReloadProgress);
            Text(timeText, $"{game.T:0.0}s");

            if (boss)
            {
                boss.GetPatternInfo(out var title, out var sub, out var pb);
                Text(patternTitle, title);
                Text(patternSub, sub);
                SetActive(patternBar, pb >= 0f);
                if (pb >= 0f && patternFill)
                {
                    // 오른쪽 끝에서 왼쪽으로 줄어든다
                    var min = patternFill.anchorMin;
                    min.x = 1f - Mathf.Clamp01(pb);
                    patternFill.anchorMin = min;
                }
                Fill(bossLagFill, boss.LagHp / ColossusBoss.BMAX);
                Fill(bossHpFill, boss.Hp / ColossusBoss.BMAX);
                if (phaseMarker) phaseMarker.color = boss.Phase == 1 ? Px.Hex("#e8e8e8") : Px.Hex("#555555");
                Text(bossName, "THE ASHEN COLOSSUS · PHASE " + (boss.Phase == 2 ? "II" : "I"));
            }
            UpdateFlickLabels();
        }

        void UpdateFlickLabels()
        {
            if (flickLabels == null) return;
            Vector2 camOff = cam ? (Vector2)cam.transform.position : Vector2.zero;
            for (int i = 0; i < flickLabels.Length; i++)
            {
                var l = flickLabels[i];
                if (!l) continue;
                bool on = boss && boss.TryGetFlickLabel(i, out var world, out var label);
                SetActive(l.gameObject, on);
                if (!on) continue;
                boss.TryGetFlickLabel(i, out world, out label);
                var p = Px.FromWorld(world - camOff); // 화면 흔들림만큼 같이 움직인다
                l.rectTransform.anchoredPosition = new Vector2(p.x, -p.y);
                Text(l, label);
            }
        }

        // ---------- 등장 연출 (시판 drawIntro) ----------

        void UpdateIntro()
        {
            float t = game.IntroT, L = BossFightGame.IntroLength;
            float bars = Mathf.Min(1f, t / 0.5f) * Mathf.Clamp01((L - t) / 0.5f) * 74f;
            if (barTop) barTop.sizeDelta = new Vector2(barTop.sizeDelta.x, bars);
            if (barBottom) barBottom.sizeDelta = new Vector2(barBottom.sizeDelta.x, bars);

            float a = Mathf.Clamp01((t - 3.1f) / 0.6f) * Mathf.Clamp01((L - 0.3f - t) / 0.8f);
            if (titleCard)
            {
                titleCard.alpha = a;
                SetActive(titleCard.gameObject, a > 0f);
            }
            if (a > 0f)
            {
                float grow = 1f - Mathf.Clamp01((t - 3.1f) / 1.4f);
                if (titleScale) titleScale.localScale = Vector3.one * (1f + grow * 0.14f);
                float lw = Mathf.Clamp01((t - 3.4f) / 0.9f) * 260f;
                if (lineLeft) lineLeft.sizeDelta = new Vector2(lw, lineLeft.sizeDelta.y);
                if (lineRight) lineRight.sizeDelta = new Vector2(lw, lineRight.sizeDelta.y);
            }
            SetActive(skipHint, t > 0.3f);
        }

        // ---------- 종료 화면 (시판 showEnd) ----------

        void FillEnd()
        {
            bool win = game.Won;
            Text(endTitle, win ? "격파 <color=#FF2A2A>완료</color>" : "<color=#FF2A2A>사망</color>");
            Text(endSub, win ? "잿빛 거상이 재가 되어 무너졌다." : "잿더미 아래로 쓰러졌다. 패턴을 파훼해 그로기를 노려라.");
            Text(endStat, win
                ? $"클리어 시간 {game.T:0.0}초 · 남은 HP {Mathf.Ceil(health ? health.Current : 0f)}"
                : $"보스 잔여 HP {Mathf.Ceil(boss ? boss.Hp : 0f)} / {ColossusBoss.BMAX}");
        }
    }
}
