using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ashen
{
    /// UGUI용 단순 도형 (Image로 못 그리는 것): 볼록 다각형, 타원, 방사형/가로 그라데이션.
    /// 점 좌표는 이 RectTransform의 왼쪽 위 기준 px, y는 아래로 (시판 캔버스 좌표와 같은 방향).
    [RequireComponent(typeof(CanvasRenderer))]
    public class UIShape : MaskableGraphic
    {
        public enum Kind { Polygon, Ellipse, RadialGradient, HorizontalGradient }

        [SerializeField] Kind kind = Kind.Polygon;
        [Tooltip("Polygon: 볼록 다각형 꼭짓점 (왼쪽 위 기준, y 아래로)")]
        [SerializeField] List<Vector2> points = new List<Vector2>();
        [Tooltip("그라데이션 색 (위치 0~1 → 색). RadialGradient는 중심→가장자리, HorizontalGradient는 왼쪽→오른쪽")]
        [SerializeField] Gradient gradient = new Gradient();
        [Tooltip("RadialGradient: 이 반지름 비율(0~1)에서 그라데이션 끝 색에 도달")]
        [SerializeField] float radialEnd = 1f;
        [SerializeField] int segments = 32;

        public Kind ShapeKind { get => kind; set { kind = value; SetVerticesDirty(); } }
        public float RadialEnd { get => radialEnd; set { radialEnd = value; SetVerticesDirty(); } }

        public void SetPoints(IList<Vector2> pts)
        {
            points.Clear();
            points.AddRange(pts);
            SetVerticesDirty();
        }

        public void SetGradient(Gradient g)
        {
            gradient = g;
            SetVerticesDirty();
        }

        Vector2 Local(Rect r, float x, float y) => new Vector2(r.xMin + x, r.yMax - y);

        Color32 Tint(Color c) => c * color;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            switch (kind)
            {
                case Kind.Polygon:
                {
                    if (points.Count < 3) return;
                    var c = (Color32)color;
                    foreach (var p in points) vh.AddVert(Local(r, p.x, p.y), c, Vector2.zero);
                    for (int i = 1; i + 1 < points.Count; i++) vh.AddTriangle(0, i, i + 1);
                    break;
                }
                case Kind.Ellipse:
                {
                    var c = (Color32)color;
                    vh.AddVert(r.center, c, Vector2.zero);
                    for (int i = 0; i < segments; i++)
                    {
                        float a = i * Mathf.PI * 2f / segments;
                        vh.AddVert(r.center + new Vector2(Mathf.Cos(a) * r.width * 0.5f, Mathf.Sin(a) * r.height * 0.5f), c, Vector2.zero);
                    }
                    for (int i = 0; i < segments; i++) vh.AddTriangle(0, 1 + i, 1 + (i + 1) % segments);
                    break;
                }
                case Kind.RadialGradient:
                {
                    // 격자로 나눠 정점마다 중심 거리(타원 정규화)로 색을 매긴다
                    const int nx = 24, ny = 14;
                    for (int j = 0; j <= ny; j++)
                        for (int i = 0; i <= nx; i++)
                        {
                            float u = (float)i / nx, v = (float)j / ny;
                            float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                            float k = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / Mathf.Max(0.001f, radialEnd));
                            vh.AddVert(new Vector2(r.xMin + r.width * u, r.yMin + r.height * v), Tint(gradient.Evaluate(k)), Vector2.zero);
                        }
                    Grid(vh, nx, ny);
                    break;
                }
                case Kind.HorizontalGradient:
                {
                    const int nx = 16;
                    for (int j = 0; j <= 1; j++)
                        for (int i = 0; i <= nx; i++)
                        {
                            float u = (float)i / nx;
                            vh.AddVert(new Vector2(r.xMin + r.width * u, r.yMin + r.height * j), Tint(gradient.Evaluate(u)), Vector2.zero);
                        }
                    Grid(vh, nx, 1);
                    break;
                }
            }
        }

        static void Grid(VertexHelper vh, int nx, int ny)
        {
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * (nx + 1) + i;
                    vh.AddTriangle(k, k + 1, k + nx + 2);
                    vh.AddTriangle(k, k + nx + 2, k + nx + 1);
                }
        }
    }
}
