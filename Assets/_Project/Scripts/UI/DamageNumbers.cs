using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ashen
{
    /// 데미지 숫자 / 떠오르는 글자 (시판 dmgText, texts). 월드 공간 TextMeshPro를 재사용한다.
    /// 시판처럼 세계와 함께 흔들리고, 히트스톱 중엔 멈춘다.
    /// 글꼴이 비어 있으면 TMP 기본 글꼴을 쓴다 (TMP Essential Resources 필요).
    public class DamageNumbers : MonoBehaviour
    {
        public static DamageNumbers Instance { get; private set; }

        // 시판 dmgText: 0.8초, 초당 50px(0.5유닛) 상승, 마지막 0.5초 동안 사라짐, 불투명도 최대 0.85
        [SerializeField] float life = 0.8f;
        [SerializeField] float risePerSec = 0.5f;
        [Tooltip("시판 700 Cinzel (20 / 30px)")]
        [SerializeField] TMP_FontAsset font;
        [Tooltip("시판 900 Cinzel (72px, PHASE II)")]
        [SerializeField] TMP_FontAsset hugeFont;
        [SerializeField] int sortingOrder = 55;

        public TMP_FontAsset Font { get => font; set => font = value; }
        public TMP_FontAsset HugeFont { get => hugeFont; set => hugeFont = value; }

        sealed class Popup { public TextMeshPro text; public Vector2 pos; public Color color; public float t, life; }

        readonly List<Popup> active = new List<Popup>();
        readonly Stack<TextMeshPro> pool = new Stack<TextMeshPro>();

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Show(in HitInfo hit) => ShowAt(hit.point, hit.damage, hit.IsWeakPoint);

        /// 시판 dmgText(x, y, v, big). pos는 월드 좌표 (맞은 지점, 0.14 위에 뜬다)
        public void ShowAt(Vector2 pos, float damage, bool big)
        {
            Spawn(pos + new Vector2(Random.Range(-0.1f, 0.1f), 0.14f), Mathf.RoundToInt(damage).ToString(),
                  big ? Color.white : new Color(0.725f, 0.725f, 0.725f, 1f), life, big ? 30 : 20, false);
        }

        /// 임의 글자 (예: 2페이즈 진입 "PHASE II", 72px 1.6초)
        public void ShowText(Vector2 pos, string text, float duration, int size)
        {
            Spawn(pos, text, Color.white, duration, size, size >= 60);
        }

        void Spawn(Vector2 pos, string s, Color color, float duration, int sizePx, bool huge)
        {
            var tmp = pool.Count > 0 ? pool.Pop() : Create();
            if (!tmp) return;
            var f = huge && hugeFont ? hugeFont : font;
            if (f) tmp.font = f;
            // 월드 TextMeshPro: 글자 크기 10 = 1유닛(100px)
            tmp.fontSize = sizePx * 0.1f;
            tmp.text = s;
            tmp.gameObject.SetActive(true);
            var p = new Popup { text = tmp, pos = pos, color = color, life = duration };
            active.Add(p);
            Place(p);
        }

        TextMeshPro Create()
        {
            var go = new GameObject("DamageText");
            go.transform.SetParent(transform, false);
            var tmp = go.AddComponent<TextMeshPro>();
            if (font) tmp.font = font;
            tmp.alignment = TextAlignmentOptions.Baseline;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.rectTransform.sizeDelta = Vector2.zero;
            tmp.sortingOrder = sortingOrder;
            tmp.raycastTarget = false;
            return tmp;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var p = active[i];
                p.t += dt;
                if (p.t >= p.life || !p.text)
                {
                    if (p.text) { p.text.gameObject.SetActive(false); pool.Push(p.text); }
                    active.RemoveAt(i);
                    continue;
                }
                Place(p);
            }
        }

        void Place(Popup p)
        {
            p.text.transform.position = p.pos + Vector2.up * risePerSec * p.t;
            var c = p.color;
            c.a = Mathf.Min(1f, (p.life - p.t) * 2f) * 0.85f;
            p.text.color = c;
        }
    }
}
