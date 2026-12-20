using UnityEngine;

namespace Ashen
{
    /// 시판의 화면 전체 흰 번쩍임. flash(알파 x0.9)와 hurtFlash(알파 x0.6) 두 채널, 각각 초당 1씩 감소.
    /// scaled 시간으로 줄어들어 히트스톱 중에는 유지된다 (시판 updFx(0)과 같음).
    /// 프로토타입용 OnGUI. 정식 HUD 단계에서 UI 오버레이로 교체.
    public class ScreenFlash : MonoBehaviour
    {
        public static ScreenFlash Instance { get; private set; }

        float flash, hurt;
        Texture2D tex;

        void Awake()
        {
            Instance = this;
            tex = Texture2D.whiteTexture;
        }

        /// 일반 번쩍임 (각성 0.12, 거상 그로기 0.22 등)
        public void Flash(float amount) => flash = Mathf.Max(flash, amount);

        /// 피격 번쩍임 (시판 0.25)
        public void Hurt(float amount) => hurt = Mathf.Max(hurt, amount);

        void Update()
        {
            float dt = Time.deltaTime;
            flash = Mathf.Max(0f, flash - dt);
            hurt = Mathf.Max(0f, hurt - dt);
        }

        void OnGUI()
        {
            float a = Mathf.Clamp01(flash * 0.9f + hurt * 0.6f);
            if (a <= 0f) return;
            GUI.depth = -100;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), tex);
            GUI.color = old;
        }
    }
}
