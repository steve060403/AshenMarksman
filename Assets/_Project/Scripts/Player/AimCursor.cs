using UnityEngine;

namespace Ashen
{
    /// 마우스 → 월드 좌표. 시스템 커서를 숨기고 붉은 조준점을 그린다.
    /// 시판 drawCursor() 기준: 십자 간격 = 0.07 + bloom * 0.10 (사격 시 bloom = 1, exp(-9dt)로 감소),
    /// 명중 시 대각선 마커 (약점: 붉은색 0.18초, 몸체: 흰색·작게 0.12초).
    [DefaultExecutionOrder(-50)] // 총/이동보다 먼저 커서 위치 갱신
    public class AimCursor : MonoBehaviour
    {
        [SerializeField] Transform visual;
        [Tooltip("visual 아래 L/R/U/D 팔. 비어 있으면 이름으로 찾는다")]
        [SerializeField] Transform[] arms;
        [SerializeField] Transform marker;
        [SerializeField] float baseGap = 0.07f;
        [SerializeField] float bloomGap = 0.10f;
        [SerializeField] float armLength = 0.10f;
        [SerializeField] float bloomDecay = 9f;

        static readonly Color Red = new Color32(0xFF, 0x2A, 0x2A, 0xFF);

        PlayerInputReader input;
        Camera cam;
        float bloom, markerTimer;
        SpriteRenderer[] markerRenderers;

        public Vector2 WorldPoint { get; private set; }

        void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            cam = Camera.main;
            if (visual && (arms == null || arms.Length == 0))
                arms = new[] { visual.Find("L"), visual.Find("R"), visual.Find("U"), visual.Find("D") };
            if (visual && !marker) marker = visual.Find("Marker");
            if (marker)
            {
                markerRenderers = marker.GetComponentsInChildren<SpriteRenderer>(true);
                marker.gameObject.SetActive(false);
            }
        }

        void OnEnable() => Cursor.visible = false;
        void OnDisable() => Cursor.visible = true;

        /// 사격 시 십자가 벌어짐
        public void Bloom() => bloom = 1f;

        /// 명중 마커. 약점이면 붉고 크게.
        public void Marker(bool weak)
        {
            if (!marker) return;
            markerTimer = weak ? 0.18f : 0.12f;
            marker.localScale = Vector3.one * (weak ? 1f : 10f / 14f);
            if (markerRenderers != null)
                foreach (var r in markerRenderers) r.color = weak ? Red : Color.white;
            marker.gameObject.SetActive(true);
        }

        void Update()
        {
            if (!cam) cam = Camera.main;
            if (!cam) return;
            Vector3 w = cam.ScreenToWorldPoint(input.AimScreen);
            WorldPoint = new Vector2(w.x, w.y);
            if (!visual) return;

            visual.position = new Vector3(WorldPoint.x, WorldPoint.y, 0f);

            // 시판은 bloom을 게임 시간으로 줄인다 (히트스톱 중 유지)
            bloom *= Mathf.Exp(-bloomDecay * Time.deltaTime);
            float c = baseGap + bloom * bloomGap + armLength * 0.5f;
            if (arms != null && arms.Length == 4)
            {
                if (arms[0]) arms[0].localPosition = new Vector3(-c, 0f, 0f);
                if (arms[1]) arms[1].localPosition = new Vector3(c, 0f, 0f);
                if (arms[2]) arms[2].localPosition = new Vector3(0f, c, 0f);
                if (arms[3]) arms[3].localPosition = new Vector3(0f, -c, 0f);
            }

            if (marker && markerTimer > 0f)
            {
                markerTimer -= Time.unscaledDeltaTime;
                if (markerTimer <= 0f) marker.gameObject.SetActive(false);
            }
        }
    }
}
