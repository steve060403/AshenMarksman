using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 시판 canvas 2D를 흉내 내는 즉시 모드 벡터 그리기 레이어.
    /// 좌표는 시판 픽셀 공간(1280x720, y 아래로). 매 프레임 Begin → 그리기 → End 로 메시 하나를 다시 만든다.
    /// 정렬은 MeshRenderer의 sortingOrder, 레이어 안에서는 그린 순서대로 덮어 그려진다.
    /// 재질은 정점 색을 쓰는 스프라이트 셰이더(Sprite-Unlit-Default)를 쓴다.
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class PolyCanvas : MonoBehaviour
    {
        [SerializeField] int sortingOrder;

        Mesh mesh;
        public const string ShaderName = "Ashen/PolyCanvas";
        static Material sharedMat;

        MeshRenderer mr;
        MeshFilter mf;
        readonly List<Vector3> verts = new List<Vector3>(1024);
        readonly List<Color> cols = new List<Color>(1024);
        // 선형 색 공간이면 시판(sRGB) 색을 선형으로 바꿔 넣는다. 정점 색은 자동 변환되지 않음
        bool linear;
        readonly List<int> tris = new List<int>(2048);

        struct Mat { public float a, b, c, d, e, f; }
        static readonly Mat Identity = new Mat { a = 1f, d = 1f };
        Mat m = Identity;
        readonly Stack<Mat> stack = new Stack<Mat>();
        readonly Stack<float> alphaStack = new Stack<float>();

        /// 시판 globalAlpha
        public float Alpha = 1f;

        public int SortingOrder
        {
            get => sortingOrder;
            set
            {
                sortingOrder = value;
                if (mr) mr.sortingOrder = value;
            }
        }

        void OnEnable() => Ensure();

        void OnValidate()
        {
            if (mr) mr.sortingOrder = sortingOrder;
        }

        void Ensure()
        {
            if (!mr)
            {
                mr = GetComponent<MeshRenderer>();
                mr.sortingOrder = sortingOrder;
            }
            // 스프라이트 셰이더는 쓰지 않는다 (Ashen/PolyCanvas 주석 참고). 다른 재질이면 공용 재질로 바꿈
            var cur = mr.sharedMaterial;
            if (!cur || !cur.shader || cur.shader.name != ShaderName)
            {
                if (!sharedMat)
                {
                    var sh = Shader.Find(ShaderName);
                    if (sh) sharedMat = new Material(sh) { name = "PolyCanvas (runtime)", hideFlags = HideFlags.DontSave };
                }
                if (sharedMat) mr.sharedMaterial = sharedMat;
            }
            if (!mesh)
            {
                mesh = new Mesh { name = "PolyCanvas", hideFlags = HideFlags.DontSave };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.MarkDynamic();
            }
            if (!mf) mf = GetComponent<MeshFilter>();
            if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
        }

        void OnDestroy()
        {
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        public void Begin()
        {
            Ensure();
            verts.Clear();
            cols.Clear();
            tris.Clear();
            m = Identity;
            stack.Clear();
            alphaStack.Clear();
            Alpha = 1f;
            linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        }

        public void End()
        {
            if (!mesh) return;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, false);
            // 레이어가 카메라 밖에서 잘리지 않도록 넉넉하게
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(200f, 200f, 1f));
        }

        /// 에디터 스프라이트 굽기용: Begin 이후 쌓인 정점(월드 유닛)·색(선형 공간이면 선형)·삼각형을 복사
        public void CopyGeometry(List<Vector3> v, List<Color> c, List<int> t)
        {
            v.AddRange(verts);
            c.AddRange(cols);
            t.AddRange(tris);
        }

        // ---------- 변환 ----------

        public void Save()
        {
            stack.Push(m);
            alphaStack.Push(Alpha);
        }

        public void Restore()
        {
            if (stack.Count == 0) return;
            m = stack.Pop();
            Alpha = alphaStack.Pop();
        }

        public void Translate(float x, float y)
        {
            m.e += m.a * x + m.c * y;
            m.f += m.b * x + m.d * y;
        }

        public void Rotate(float r)
        {
            float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            float a = m.a * cs + m.c * sn, b = m.b * cs + m.d * sn;
            float c = -m.a * sn + m.c * cs, d = -m.b * sn + m.d * cs;
            m.a = a; m.b = b; m.c = c; m.d = d;
        }

        public void Scale(float sx, float sy)
        {
            m.a *= sx; m.b *= sx;
            m.c *= sy; m.d *= sy;
        }

        int V(float x, float y, Color col)
        {
            float px = m.a * x + m.c * y + m.e;
            float py = m.b * x + m.d * y + m.f;
            verts.Add(new Vector3((px - 640f) * 0.01f, (360f - py) * 0.01f, 0f));
            col.a *= Alpha;
            if (linear) { float a = col.a; col = col.linear; col.a = a; }
            cols.Add(col);
            return verts.Count - 1;
        }

        void Tri(int i, int j, int k)
        {
            tris.Add(i); tris.Add(j); tris.Add(k);
        }

        // ---------- 채우기 ----------

        static readonly List<Vector2> tmpPts = new List<Vector2>(64);
        static readonly List<int> tmpIdx = new List<int>(192);

        /// 다각형 채우기. xy = x0,y0,x1,y1,...  (오목해도 됨)
        public void Poly(Color col, params float[] xy) => Poly(col, 1f, 0f, xy);

        /// 시판 colossus poly(pts, n, mx, dy): x에 mx를 곱하고 y에 dy를 더한다.
        public void Poly(Color col, float mx, float dy, float[] xy)
        {
            tmpPts.Clear();
            for (int i = 0; i + 1 < xy.Length; i += 2) tmpPts.Add(new Vector2(xy[i] * mx, xy[i + 1] + dy));
            Poly(tmpPts, col);
        }

        public void Poly(List<Vector2> pts, Color col)
        {
            int n = pts.Count;
            if (n < 3 || col.a * Alpha <= 0f) return;
            int b = verts.Count;
            for (int i = 0; i < n; i++) V(pts[i].x, pts[i].y, col);
            if (n == 3) { Tri(b, b + 1, b + 2); return; }
            Triangulate(pts, tmpIdx);
            for (int i = 0; i < tmpIdx.Count; i++) tris.Add(b + tmpIdx[i]);
        }

        /// 꼭짓점마다 f(x, y) 색으로 칠한 다각형 (선형 그라데이션 등). 좌표는 변환 전 로컬
        public void PolyShaded(float[] xy, Func<float, float, Color> f)
        {
            tmpPts.Clear();
            for (int i = 0; i + 1 < xy.Length; i += 2) tmpPts.Add(new Vector2(xy[i], xy[i + 1]));
            int n = tmpPts.Count;
            if (n < 3) return;
            int b = verts.Count;
            for (int i = 0; i < n; i++) V(tmpPts[i].x, tmpPts[i].y, f(tmpPts[i].x, tmpPts[i].y));
            Triangulate(tmpPts, tmpIdx);
            for (int i = 0; i < tmpIdx.Count; i++) tris.Add(b + tmpIdx[i]);
        }

        public void Rect(float x, float y, float w, float h, Color col)
        {
            if (col.a * Alpha <= 0f) return;
            int b = V(x, y, col); V(x + w, y, col); V(x + w, y + h, col); V(x, y + h, col);
            Tri(b, b + 1, b + 2); Tri(b, b + 2, b + 3);
        }

        /// 네 꼭짓점 색이 다른 사각형 (세로 그라데이션 등)
        public void Quad(float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3,
                         Color c0, Color c1, Color c2, Color c3)
        {
            int b = V(x0, y0, c0); V(x1, y1, c1); V(x2, y2, c2); V(x3, y3, c3);
            Tri(b, b + 1, b + 2); Tri(b, b + 2, b + 3);
        }

        static int Segs(float r) => Mathf.Clamp(Mathf.CeilToInt(r * 0.6f), 10, 64);

        public void Circle(float x, float y, float r, Color col) => Ellipse(x, y, r, r, 0f, col);

        public void Ellipse(float x, float y, float rx, float ry, float rot, Color col)
        {
            if (rx <= 0f || ry <= 0f || col.a * Alpha <= 0f) return;
            int n = Segs(Mathf.Max(rx, ry));
            float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            int c = V(x, y, col);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float ex = Mathf.Cos(a) * rx, ey = Mathf.Sin(a) * ry;
                V(x + ex * cr - ey * sr, y + ex * sr + ey * cr, col);
            }
            for (int i = 0; i < n; i++) Tri(c, c + 1 + i, c + 1 + (i + 1) % n);
        }

        /// 가운데 색에서 가장자리 투명으로 (그림자 블러 대용 은은한 빛)
        public void Glow(float x, float y, float r, Color center)
            => RadialEllipse(x, y, r, r, center, new Color(center.r, center.g, center.b, 0f));

        public void RadialEllipse(float x, float y, float rx, float ry, Color inner, Color outer)
        {
            if (rx <= 0f || ry <= 0f) return;
            int n = Segs(Mathf.Max(rx, ry));
            int c = V(x, y, inner);
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                V(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry, outer);
            }
            for (int i = 0; i < n; i++) Tri(c, c + 1 + i, c + 1 + (i + 1) % n);
        }

        /// 사각형을 격자로 나눠 각 정점 색을 f(x, y)로 칠한다 (방사/선형 그라데이션)
        public void GradientRect(float x, float y, float w, float h, int nx, int ny, Func<float, float, Color> f)
        {
            nx = Mathf.Max(1, nx); ny = Mathf.Max(1, ny);
            int b = verts.Count;
            for (int j = 0; j <= ny; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float px = x + w * i / nx, py = y + h * j / ny;
                    V(px, py, f(px, py));
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = b + j * (nx + 1) + i;
                    Tri(k, k + 1, k + nx + 2);
                    Tri(k, k + nx + 2, k + nx + 1);
                }
        }

        /// 그라데이션 정지점 보간 (stops: t0, t1, ... 오름차순)
        public static Color Stops(float t, float[] at, Color[] c)
        {
            if (t <= at[0]) return c[0];
            for (int i = 1; i < at.Length; i++)
                if (t <= at[i]) return Color.Lerp(c[i - 1], c[i], (t - at[i - 1]) / Mathf.Max(1e-5f, at[i] - at[i - 1]));
            return c[c.Length - 1];
        }

        // ---------- 선 ----------

        public void Line(float x1, float y1, float x2, float y2, float w, Color col)
        {
            float dx = x2 - x1, dy = y2 - y1, l = Mathf.Sqrt(dx * dx + dy * dy);
            if (l < 1e-4f || col.a * Alpha <= 0f) return;
            float nx = -dy / l * w * 0.5f, ny = dx / l * w * 0.5f;
            int b = V(x1 + nx, y1 + ny, col); V(x2 + nx, y2 + ny, col); V(x2 - nx, y2 - ny, col); V(x1 - nx, y1 - ny, col);
            Tri(b, b + 1, b + 2); Tri(b, b + 2, b + 3);
        }

        /// 꺾은선. round=true면 이음새와 끝을 둥글게 (시판 lineJoin/lineCap round)
        public void Polyline(float[] xy, float w, Color col, bool closed = false, bool round = false)
        {
            int n = xy.Length / 2;
            for (int i = 0; i + 1 < n; i++) Line(xy[i * 2], xy[i * 2 + 1], xy[i * 2 + 2], xy[i * 2 + 3], w, col);
            if (closed && n > 2) Line(xy[(n - 1) * 2], xy[(n - 1) * 2 + 1], xy[0], xy[1], w, col);
            if (round && w > 1.2f)
                for (int i = 0; i < n; i++) Circle(xy[i * 2], xy[i * 2 + 1], w * 0.5f, col);
        }

        public void Polyline(List<Vector2> pts, float w, Color col, bool closed = false, bool round = false)
        {
            int n = pts.Count;
            for (int i = 0; i + 1 < n; i++) Line(pts[i].x, pts[i].y, pts[i + 1].x, pts[i + 1].y, w, col);
            if (closed && n > 2) Line(pts[n - 1].x, pts[n - 1].y, pts[0].x, pts[0].y, w, col);
            if (round && w > 1.2f)
                for (int i = 0; i < n; i++) Circle(pts[i].x, pts[i].y, w * 0.5f, col);
        }

        public void DashedLine(float x1, float y1, float x2, float y2, float w, Color col, float dash, float gap)
        {
            float dx = x2 - x1, dy = y2 - y1, l = Mathf.Sqrt(dx * dx + dy * dy);
            if (l < 1e-4f) return;
            float ux = dx / l, uy = dy / l;
            for (float s = 0f; s < l; s += dash + gap)
            {
                float e = Mathf.Min(l, s + dash);
                Line(x1 + ux * s, y1 + uy * s, x1 + ux * e, y1 + uy * e, w, col);
            }
        }

        /// 원호 테두리 (시판 arc + stroke). a0 → a1 라디안, y 아래 기준
        public void Arc(float x, float y, float r, float a0, float a1, float w, Color col)
        {
            if (r <= 0f || col.a * Alpha <= 0f) return;
            float span = a1 - a0;
            int n = Mathf.Max(2, Mathf.CeilToInt(Segs(r) * Mathf.Abs(span) / (Mathf.PI * 2f)));
            float r0 = r - w * 0.5f, r1 = r + w * 0.5f;
            int b = verts.Count;
            for (int i = 0; i <= n; i++)
            {
                float a = a0 + span * i / n, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
                V(x + cs * r0, y + sn * r0, col);
                V(x + cs * r1, y + sn * r1, col);
            }
            for (int i = 0; i < n; i++)
            {
                int k = b + i * 2;
                Tri(k, k + 1, k + 3); Tri(k, k + 3, k + 2);
            }
        }

        public void Ring(float x, float y, float r, float w, Color col) => Arc(x, y, r, 0f, Mathf.PI * 2f, w, col);

        public void EllipseStroke(float x, float y, float rx, float ry, float w, Color col, float dash = 0f, float gap = 0f)
        {
            int n = Segs(Mathf.Max(rx, ry)) * 2;
            float per = 0f, acc = 0f;
            bool on = true;
            float px = x + rx, py = y;
            for (int i = 1; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float qx = x + Mathf.Cos(a) * rx, qy = y + Mathf.Sin(a) * ry;
                if (dash <= 0f) Line(px, py, qx, qy, w, col);
                else
                {
                    float seg = Mathf.Sqrt((qx - px) * (qx - px) + (qy - py) * (qy - py));
                    acc += seg;
                    per = on ? dash : gap;
                    if (on) Line(px, py, qx, qy, w, col);
                    if (acc >= per) { acc = 0f; on = !on; }
                }
                px = qx; py = qy;
            }
        }

        /// 2차 베지어를 꺾은선 점으로 (시판 quadraticCurveTo)
        public static void QuadCurve(List<Vector2> into, float x0, float y0, float cx, float cy, float x1, float y1, int n = 8)
        {
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, u = 1f - t;
                into.Add(new Vector2(u * u * x0 + 2f * u * t * cx + t * t * x1, u * u * y0 + 2f * u * t * cy + t * t * y1));
            }
        }

        // ---------- 삼각분할 (귀 자르기) ----------

        static readonly List<int> work = new List<int>(64);

        static void Triangulate(List<Vector2> p, List<int> result)
        {
            result.Clear();
            int n = p.Count;
            work.Clear();
            float area = 0f;
            for (int i = n - 1, j = 0; j < n; i = j++) area += p[i].x * p[j].y - p[j].x * p[i].y;
            if (area > 0f) for (int v = 0; v < n; v++) work.Add(v);
            else for (int v = 0; v < n; v++) work.Add(n - 1 - v);

            int nv = n, count = 2 * nv;
            for (int v = nv - 1; nv > 2;)
            {
                if (count-- <= 0)
                {
                    // 꼬인 다각형: 남은 점은 부채꼴로
                    for (int k = 1; k + 1 < nv; k++) { result.Add(work[0]); result.Add(work[k]); result.Add(work[k + 1]); }
                    return;
                }
                int u = v; if (nv <= u) u = 0;
                v = u + 1; if (nv <= v) v = 0;
                int w = v + 1; if (nv <= w) w = 0;
                if (Snip(p, u, v, w, nv))
                {
                    result.Add(work[u]); result.Add(work[v]); result.Add(work[w]);
                    work.RemoveAt(v);
                    nv--;
                    count = 2 * nv;
                }
            }
        }

        static bool Snip(List<Vector2> p, int u, int v, int w, int n)
        {
            Vector2 A = p[work[u]], B = p[work[v]], C = p[work[w]];
            if (1e-6f > ((B.x - A.x) * (C.y - A.y)) - ((B.y - A.y) * (C.x - A.x))) return false;
            for (int k = 0; k < n; k++)
            {
                if (k == u || k == v || k == w) continue;
                if (Inside(A, B, C, p[work[k]])) return false;
            }
            return true;
        }

        static bool Inside(Vector2 A, Vector2 B, Vector2 C, Vector2 P)
        {
            float ax = C.x - B.x, ay = C.y - B.y, bx = A.x - C.x, by = A.y - C.y, cx = B.x - A.x, cy = B.y - A.y;
            float apx = P.x - A.x, apy = P.y - A.y, bpx = P.x - B.x, bpy = P.y - B.y, cpx = P.x - C.x, cpy = P.y - C.y;
            return ax * bpy - ay * bpx >= 0f && cx * apy - cy * apx >= 0f && bx * cpy - by * cpx >= 0f;
        }
    }
}
