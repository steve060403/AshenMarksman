using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Ashen
{
    /// 프로토타입 디버그 HUD (OnGUI). 기본 폰트에 한글이 없을 수 있어 영문 표기.
    /// 키: G 그로기 토글 / K 자해 10 (피격 무적 확인) / I 무적 / C 집계 초기화 / Backspace 재시작
    public class DebugHud : MonoBehaviour
    {
        PlayerHealth hp;
        PlayerStamina st;
        PlayerAwaken aw;
        PlayerGun gun;
        PlayerMotor motor;
        TrainingDummy dummy;
        GUIStyle style;
        float startTime;

        void Start()
        {
            hp = FindAnyObjectByType<PlayerHealth>();
            st = FindAnyObjectByType<PlayerStamina>();
            aw = FindAnyObjectByType<PlayerAwaken>();
            gun = FindAnyObjectByType<PlayerGun>();
            motor = FindAnyObjectByType<PlayerMotor>();
            dummy = FindAnyObjectByType<TrainingDummy>();
            startTime = Time.time;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.gKey.wasPressedThisFrame && dummy) dummy.Groggy = !dummy.Groggy;
            if (kb.kKey.wasPressedThisFrame && hp) hp.TakeDamage(10f);
            if (kb.iKey.wasPressedThisFrame && hp) hp.GodMode = !hp.GodMode;
            if (kb.cKey.wasPressedThisFrame && dummy) dummy.ResetStats();
            if (kb.backspaceKey.wasPressedThisFrame)
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }

        // OnGUI는 프레임마다 여러 번 불린다. 여기서 예외가 나면 매번 스택 트레이스가 로그에 쌓여
        // 에디터가 극도로 느려지므로(실제로 Editor.log가 74MB까지 커짐), 한 번만 알리고 HUD를 끈다.
        void OnGUI()
        {
            try { DrawHud(); }
            catch (System.Exception e)
            {
                Debug.LogError("[Ashen] DebugHud 그리기 실패, HUD를 끕니다. 씬의 참조(stats 등)가 비어 있는지 확인하세요.\n" + e);
                enabled = false;
            }
        }

        void DrawHud()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 15, richText = true };

            // 좌상단: 플레이어
            if (hp && st && aw && gun)
            {
                string awText = aw.Active ? $"<color=#ff2a2a>ACTIVE {aw.TimeLeft:0.0}s</color>"
                              : aw.Cooldown > 0f ? $"cooldown {aw.Cooldown:0.0}s"
                              : aw.CanActivate ? "READY (F)" : "need 40 stamina";
                string ammo = gun.Reloading ? $"reloading {gun.ReloadProgress * 100f:0}%" : $"× {gun.Ammo}/{gun.MagSize}";
                float t = Time.time - startTime;
                GUI.Label(new Rect(16, 12, 520, 200),
                    $"HP       {Bar(hp.Current, hp.Max)} {hp.Current:0}{(hp.GodMode ? "  <color=#ffd700>[GOD]</color>" : "")}\n" +
                    $"STAMINA  {Bar(st.Current, st.Max)} {st.Current:0}\n" +
                    $"AWAKEN   {awText}\n" +
                    $"AMMO     {ammo}\n" +
                    $"TIME     {(int)(t / 60):00}:{t % 60:00.0}\n" +
                    (motor ? $"<size=12><color=#888>grounded {motor.Grounded}  dash {motor.IsDashing}  iframe {hp.IsInvulnerable}</color></size>" : ""),
                    style);
            }

            // 우상단: 허수아비 집계
            if (dummy)
            {
                var hf = HitFeedback.Instance;
                var last = dummy.LastHit;
                GUI.Label(new Rect(Screen.width - 330, 12, 320, 200),
                    $"DUMMY{(dummy.Groggy ? "  <color=#ff2a2a>[GROGGY x2]</color>" : "")}\n" +
                    $"total   {dummy.TotalDamage:0}\n" +
                    $"dps(3s) {dummy.Dps:0.0}\n" +
                    $"hits    {dummy.HitCount}  (weak {dummy.WeakHitCount})\n" +
                    $"last    {(dummy.HitCount > 0 ? $"{last.kind} {last.damage:0} fx×{last.feedbackScale:0.00}" : "-")}\n" +
                    (hf ? $"combo   fx×{hf.CurrentComboScale:0.00}" : ""),
                    style);
            }

            GUI.Label(new Rect(16, Screen.height - 30, 1000, 24),
                "<size=12><color=#888>A/D move · W/Space jump · Shift dash · LMB fire · R reload · F awaken  |  " +
                "G groggy · K self-dmg · I god · C clear · Backspace restart</color></size>", style);
        }

        static string Bar(float v, float max, int len = 20)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(v / max * len), 0, len);
            return "<color=#a3262b>" + new string('|', n) + "</color><color=#444>" + new string('|', len - n) + "</color>";
        }
    }
}
