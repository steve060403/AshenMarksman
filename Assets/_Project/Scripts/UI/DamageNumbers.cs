using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 데미지 숫자 (프로토타입용 OnGUI). HUD 단계에서 UI Toolkit/TMP로 교체.
    public class DamageNumbers : MonoBehaviour
    {
        public static DamageNumbers Instance { get; private set; }

        // 시판 dmgText: 0.8초, 초당 50px(0.5유닛) 상승, 마지막 0.5초 동안 사라짐, 불투명도 최대 0.85
        [SerializeField] float life = 0.8f;
        [SerializeField] float risePerSec = 0.5f;

        struct Popup { public Vector2 pos; public string text; public Color color; public float t; public int size; }

        readonly List<Popup> popups = new List<Popup>();
        GUIStyle style;
        Camera cam;

        void Awake() => Instance = this;

        public void Show(in HitInfo hit)
        {
            bool weak = hit.IsWeakPoint;
            popups.Add(new Popup
            {
                pos = hit.point + new Vector2(Random.Range(-0.1f, 0.1f), 0.14f),
                text = Mathf.RoundToInt(hit.damage).ToString(),
                color = weak ? Color.white : new Color(0.725f, 0.725f, 0.725f, 1f),
                t = 0f,
                size = weak ? 30 : 20 // 시판 캔버스(720px) 기준, 그릴 때 화면 높이에 맞춰 확대
            });
        }

        void Update()
        {
            float dt = Time.deltaTime; // 시판처럼 히트스톱 중엔 멈춤
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                p.t += dt;
                if (p.t >= life) popups.RemoveAt(i);
                else popups[i] = p;
            }
        }

        void OnGUI()
        {
            if (popups.Count == 0) return;
            if (!cam) cam = Camera.main;
            if (!cam) return;
            style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            foreach (var p in popups)
            {
                float left = life - p.t;
                Vector3 sp = cam.WorldToScreenPoint(p.pos + Vector2.up * risePerSec * p.t);
                sp.y = Screen.height - sp.y;
                float scale = Screen.height / 720f;
                style.fontSize = Mathf.RoundToInt(p.size * scale);
                var c = p.color; c.a = Mathf.Min(1f, left * 2f) * 0.85f;
                // 그림자
                style.normal.textColor = new Color(0f, 0f, 0f, c.a);
                GUI.Label(new Rect(sp.x - 99, sp.y - 29, 200, 60), p.text, style);
                style.normal.textColor = c;
                GUI.Label(new Rect(sp.x - 100, sp.y - 30, 200, 60), p.text, style);
            }
        }
    }
}
