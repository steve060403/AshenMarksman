using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ashen.EditorTools
{
    /// PolyCanvas로 그린 도형을 PNG 스프라이트로 굽는 공용 도구 (거상 부위, 주인공 임시 프레임).
    /// CPU로 래스터화한다: 4×4 슈퍼샘플링 안티에일리어싱, 렌더 파이프라인과 무관하게 같은 결과.
    /// 좌표는 시판 px (y 아래), 그림 좌표 (0,0)이 기준점.
    public static class PolyBaker
    {
        const int SS = 4;   // 축마다 슈퍼샘플 수
        const int Pad = 3;  // 가장자리 여백 (텍셀)

        public struct Result
        {
            public int Width, Height;
            /// 스프라이트 피벗 (0..1, 왼쪽 아래 기준)
            public Vector2 PivotNorm;
            /// 그림 좌표에서 피벗 위치 (px)
            public Vector2 PivotPx;
            /// 그림 좌표 (px) → 그림 파일 픽셀 (왼쪽 위 기준, y 아래)
            public Vector2 ToImagePx(Vector2 px, int ppu)
            {
                float k = ppu / 100f;
                return new Vector2(PivotNorm.x * Width + (px.x - PivotPx.x) * k,
                                   (1f - PivotNorm.y) * Height + (px.y - PivotPx.y) * k);
            }
        }

        /// 임시 PolyCanvas를 만들어 bake(canvas)를 부르고 지운다
        public static void WithCanvas(Action<PolyCanvas> bake)
        {
            var go = new GameObject("~PolyBake") { hideFlags = HideFlags.HideAndDontSave };
            try { bake(go.AddComponent<PolyCanvas>()); }
            finally { Object.DestroyImmediate(go); }
        }

        /// draw로 그린 것을 path에 PNG로 저장. pivot이 없으면 그림 가운데. 그릴 것이 없으면 false
        public static bool Bake(PolyCanvas pc, Action<PolyCanvas> draw, string path, int ppu, Vector2? pivot, out Result result)
        {
            pc.Begin();
            pc.Translate(640f, 360f); // 그림 좌표 (0,0) = 월드 원점
            draw(pc);
            pc.End();
            var v = new List<Vector3>();
            var col = new List<Color>();
            var tri = new List<int>();
            pc.CopyGeometry(v, col, tri);
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var png = Rasterize(v, col, tri, linear, ppu, pivot, out result);
            if (png == null) return false;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(path, png);
            return true;
        }

        /// 굽은 PNG를 스프라이트로 설정 (AssetDatabase.Refresh 뒤에 부를 것)
        public static void ConfigureSprite(string path, int ppu, Vector2 pivotNorm, string userData = null)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) { Debug.LogError($"[Ashen] 임포터를 찾지 못함: {path}"); return; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.sRGBTexture = true;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = pivotNorm;
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            if (userData != null) imp.userData = userData;
            imp.SaveAndReimport();
        }

        public static string FormatXY(Vector2 p) => string.Format(CultureInfo.InvariantCulture, "{0},{1}", p.x, p.y);

        public static bool TryParseXY(string s, out Vector2 p)
        {
            p = default;
            var xy = (s ?? "").Split(',');
            if (xy.Length != 2 ||
                !float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return false;
            p = new Vector2(x, y);
            return true;
        }

        /// v: 월드 유닛(부위 좌표 px × 0.01, y 위로). 반환: PNG 바이트 (그릴 것이 없으면 null)
        static byte[] Rasterize(List<Vector3> v, List<Color> col, List<int> tri, bool linear, int ppu, Vector2? pivot,
                                out Result result)
        {
            result = default;
            if (tri.Count < 3) return null;

            // 부위 좌표(px, y 아래)
            int n = v.Count;
            var px = new Vector2[n];
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                var p = new Vector2(v[i].x * 100f, -v[i].y * 100f);
                px[i] = p;
                minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y); maxY = Mathf.Max(maxY, p.y);
            }
            float k = ppu / 100f; // 부위 px → 텍셀
            int W = Mathf.CeilToInt((maxX - minX) * k) + Pad * 2;
            int H = Mathf.CeilToInt((maxY - minY) * k) + Pad * 2;
            int Wh = W * SS;

            // 고해상도 좌표 (y 아래, 텍셀 × SS)
            var hx = new float[n];
            var hy = new float[n];
            for (int i = 0; i < n; i++)
            {
                hx[i] = ((px[i].x - minX) * k + Pad) * SS;
                hy[i] = ((px[i].y - minY) * k + Pad) * SS;
            }

            const int StripRows = 16;
            var buf = new float[Wh * StripRows * SS * 4];
            var pixels = new Color[W * H];

            for (int sy = 0; sy < H; sy += StripRows)
            {
                int rows = Mathf.Min(StripRows, H - sy);
                int r0s = sy * SS, r1s = (sy + rows) * SS; // 이 띠의 고해상도 행 [r0s, r1s)
                Array.Clear(buf, 0, buf.Length);

                for (int t = 0; t + 2 < tri.Count; t += 3)
                {
                    int ia = tri[t], ib = tri[t + 1], ic = tri[t + 2];
                    var c = col[ia]; // 부위는 다각형마다 단색
                    if (c.a <= 0f) continue;
                    float ax = hx[ia], ay = hy[ia], bx = hx[ib], by = hy[ib], cx = hx[ic], cy = hy[ic];
                    float tMin = Mathf.Min(ay, Mathf.Min(by, cy)), tMax = Mathf.Max(ay, Mathf.Max(by, cy));
                    int ra = Mathf.Max(r0s, Mathf.CeilToInt(tMin - 0.5f));
                    int rb = Mathf.Min(r1s - 1, Mathf.FloorToInt(tMax - 0.5f));
                    for (int r = ra; r <= rb; r++)
                    {
                        float yc = r + 0.5f, xl = float.MaxValue, xr = float.MinValue;
                        Cross(ax, ay, bx, by, yc, ref xl, ref xr);
                        Cross(bx, by, cx, cy, yc, ref xl, ref xr);
                        Cross(cx, cy, ax, ay, yc, ref xl, ref xr);
                        if (xl > xr) continue;
                        int c0 = Mathf.Max(0, Mathf.CeilToInt(xl - 0.5f));
                        int c1 = Mathf.Min(Wh - 1, Mathf.FloorToInt(xr - 0.5f));
                        int row = (r - r0s) * Wh;
                        float a = c.a, ia1 = 1f - a;
                        for (int x = c0; x <= c1; x++)
                        {
                            int o = (row + x) * 4;
                            // 미리 곱한 알파로 겹쳐 그리기 (선형 공간이면 선형에서 섞음 = GPU sRGB 버퍼와 같은 결과)
                            buf[o] = c.r * a + buf[o] * ia1;
                            buf[o + 1] = c.g * a + buf[o + 1] * ia1;
                            buf[o + 2] = c.b * a + buf[o + 2] * ia1;
                            buf[o + 3] = a + buf[o + 3] * ia1;
                        }
                    }
                }

                // 다운샘플 → 직선 알파, 감마
                const float inv = 1f / (SS * SS);
                for (int oy = 0; oy < rows; oy++)
                    for (int ox = 0; ox < W; ox++)
                    {
                        float r = 0f, g = 0f, b = 0f, a = 0f;
                        for (int j = 0; j < SS; j++)
                        {
                            int row = (oy * SS + j) * Wh;
                            for (int i = 0; i < SS; i++)
                            {
                                int o = (row + ox * SS + i) * 4;
                                r += buf[o]; g += buf[o + 1]; b += buf[o + 2]; a += buf[o + 3];
                            }
                        }
                        a *= inv;
                        var outC = new Color(0f, 0f, 0f, 0f);
                        if (a > 1e-4f)
                        {
                            float d = inv / a;
                            outC = new Color(r * d, g * d, b * d, a);
                            if (linear)
                            {
                                outC.r = Mathf.LinearToGammaSpace(outC.r);
                                outC.g = Mathf.LinearToGammaSpace(outC.g);
                                outC.b = Mathf.LinearToGammaSpace(outC.b);
                            }
                        }
                        pixels[(H - 1 - (sy + oy)) * W + ox] = outC; // 텍스처는 아래 행부터
                    }
            }

            Dilate(pixels, W, H, 2);

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            var bytes = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);

            var pivotPx = pivot ?? new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            float tx = (pivotPx.x - minX) * k + Pad, ty = (pivotPx.y - minY) * k + Pad;
            result = new Result { Width = W, Height = H, PivotPx = pivotPx, PivotNorm = new Vector2(tx / W, 1f - ty / H) };
            return bytes;
        }

        /// 변 (x0,y0)-(x1,y1)이 수평선 y와 만나는 x로 구간을 넓힌다
        static void Cross(float x0, float y0, float x1, float y1, float y, ref float xl, ref float xr)
        {
            if ((y < y0 && y < y1) || (y > y0 && y > y1)) return;
            if (Mathf.Approximately(y0, y1))
            {
                xl = Mathf.Min(xl, Mathf.Min(x0, x1)); xr = Mathf.Max(xr, Mathf.Max(x0, x1));
                return;
            }
            float x = x0 + (y - y0) * (x1 - x0) / (y1 - y0);
            xl = Mathf.Min(xl, x); xr = Mathf.Max(xr, x);
        }

        /// 투명 픽셀에 이웃 색을 번지게 해 쌍선형 필터의 검은 테두리를 막는다 (알파는 그대로 0)
        static void Dilate(Color[] p, int W, int H, int passes)
        {
            var src = new Color[p.Length];
            for (int pass = 0; pass < passes; pass++)
            {
                Array.Copy(p, src, p.Length);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        int i = y * W + x;
                        if (src[i].a > 0f || (src[i].r + src[i].g + src[i].b) > 0f) continue;
                        float r = 0f, g = 0f, b = 0f; int cnt = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx, ny = y + dy;
                                if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                                var q = src[ny * W + nx];
                                if (q.a <= 0f && q.r + q.g + q.b <= 0f) continue;
                                r += q.r; g += q.g; b += q.b; cnt++;
                            }
                        if (cnt > 0) p[i] = new Color(r / cnt, g / cnt, b / cnt, 0f);
                    }
            }
        }
    }
}
