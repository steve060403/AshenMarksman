using UnityEngine;
using UnityEngine.UI;

namespace Ashen
{
    /// 시판의 화면 전체 흰 번쩍임. flash(알파 x0.9)와 hurtFlash(알파 x0.6) 두 채널, 각각 초당 1씩 감소.
    /// scaled 시간으로 줄어들어 히트스톱 중에는 유지된다 (시판 updFx(0)과 같음).
    /// target(전체 화면 UGUI 이미지)을 지정하면 그것을 쓰고, 비어 있으면 실행 시 화면 덮개 캔버스를 만든다.
    /// 보스전 씬은 HUD 캔버스 맨 아래(HUD 글자보다 뒤)에 이미지를 둔다 (시판도 HUD보다 먼저 그림).
    public class ScreenFlash : MonoBehaviour
    {
        public static ScreenFlash Instance { get; private set; }

        [SerializeField] Graphic target;

        float flash, hurt;

        public Graphic Target { get => target; set => target = value; }

        void Awake()
        {
            Instance = this;
            if (!target) target = CreateOverlay();
            Apply();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            Apply();
        }

        void Apply()
        {
            if (!target) return;
            float a = Mathf.Clamp01(flash * 0.9f + hurt * 0.6f);
            target.color = new Color(1f, 1f, 1f, a);
            target.enabled = a > 0f;
        }

        Graphic CreateOverlay()
        {
            var go = new GameObject("ScreenFlashOverlay", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var img = new GameObject("Flash", typeof(RectTransform)).AddComponent<Image>();
            img.transform.SetParent(go.transform, false);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.raycastTarget = false;
            return img;
        }
    }
}
