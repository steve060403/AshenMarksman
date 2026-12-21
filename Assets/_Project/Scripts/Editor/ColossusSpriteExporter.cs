using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Ashen.EditorTools.ProtoSceneBuilder;
using Object = UnityEngine.Object;

namespace Ashen.EditorTools
{
    /// 거상 부위를 PNG 스프라이트로 굽는다. 게임 화면과 같은 부위 함수(ColossusBoss.Parts.cs)로 그린 메시를
    /// CPU로 래스터화한다 (4×4 슈퍼샘플링 안티에일리어싱, 렌더 파이프라인과 무관하게 같은 결과).
    /// 해상도 200 px/유닛 = 화면(1280×720)의 2배. 피벗은 부위 기준점(머리·주먹·발사구) 또는 그림 가운데이고,
    /// 부위 좌표계에서 피벗의 위치는 텍스처 임포터 userData("x,y")에 적어 둔다 (리그를 만들 때 읽음).
    public static class ColossusSpriteExporter
    {
        public const string Dir = Root + "/Art/Colossus/Parts";
        public const int PixelsPerUnit = 200;
        const int SS = 4;   // 축마다 슈퍼샘플 수
        const int Pad = 3;  // 가장자리 여백 (텍셀)

        sealed class PartDef
        {
            public string name;
            public Action<PolyCanvas> draw;
            public Vector2? pivot; // 부위 좌표(px). 없으면 그림 가운데
            public PartDef(string n, Action<PolyCanvas> d, Vector2? p = null) { name = n; draw = d; pivot = p; }
        }

        static readonly PartDef[] Parts =
        {
            // 몸 기준
            new("Halo", c => ColossusBoss.PartHalo(c, 0f)),
            new("Pipes", c => ColossusBoss.PartPipes(c, 0f)),
            new("ForearmL", c => ColossusBoss.PartForearm(c, 0f, -1, 0f)),
            new("ForearmR", c => ColossusBoss.PartForearm(c, 0f, 1, 0f)),
            new("UpperArmL", c => ColossusBoss.PartUpperArm(c, 0f, -1)),
            new("UpperArmR", c => ColossusBoss.PartUpperArm(c, 0f, 1)),
            new("Torso", c => ColossusBoss.PartTorso(c, 0f)),
            new("Cracks", c => ColossusBoss.PartCracks(c, 1f)),
            new("ShoulderL", c => ColossusBoss.PartShoulder(c, 0f, -1)),
            new("ShoulderR", c => ColossusBoss.PartShoulder(c, 0f, 1)),
            // 발사구 기준
            new("HatchFrame", c => ColossusBoss.PartHatchFrame(c, 0f), Vector2.zero),
            new("HatchGlow", c => ColossusBoss.PartHatchGlow(c, 1f), Vector2.zero),
            new("HatchDoorL", c => ColossusBoss.PartHatchDoor(c, 0f, -1), Vector2.zero),
            new("HatchDoorR", c => ColossusBoss.PartHatchDoor(c, 0f, 1), Vector2.zero),
            // 주먹 기준
            new("Fist", c => ColossusBoss.PartKnuckles(c, 0f), Vector2.zero),
            new("FistFront", c => ColossusBoss.PartKnuckles(c, ColossusBoss.FrontFistLift), Vector2.zero),
            // 머리 기준
            new("HeadP1", c => ColossusBoss.PartHead(c, 0f, 1), Vector2.zero),
            new("HeadP2", c => ColossusBoss.PartHead(c, 0f, 2), Vector2.zero),
        };

        public static IEnumerable<string> PartNames
        {
            get { foreach (var p in Parts) yield return p.name; }
        }

        public static string PathOf(string part) => $"{Dir}/{part}.png";

        public static bool Export()
        {
            Directory.CreateDirectory(Dir);
            var go = new GameObject("~ColossusPartBake") { hideFlags = HideFlags.HideAndDontSave };
            var pivots = new Dictionary<string, Vector2>();
            try
            {
                var pc = go.AddComponent<PolyCanvas>();
                var v = new List<Vector3>();
                var col = new List<Color>();
                var tri = new List<int>();
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                for (int i = 0; i < Parts.Length; i++)
                {
                    var part = Parts[i];
                    EditorUtility.DisplayProgressBar("거상 부위 스프라이트", part.name, (float)i / Parts.Length);
                    pc.Begin();
                    pc.Translate(640f, 360f); // 부위 좌표 (0,0) = 월드 원점
                    part.draw(pc);
                    pc.End();
                    v.Clear(); col.Clear(); tri.Clear();
                    pc.CopyGeometry(v, col, tri);
                    var png = Rasterize(v, col, tri, linear, part.pivot, out var pivotNorm, out var pivotPx);
                    if (png == null) { Debug.LogWarning($"[Ashen] {part.name}: 그릴 것이 없어 건너뜀"); continue; }
                    File.WriteAllBytes(PathOf(part.name), png);
                    pivots[part.name] = pivotPx;
                    pivotsNorm[part.name] = pivotNorm;
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                Object.DestroyImmediate(go);
            }

            AssetDatabase.Refresh();
            foreach (var kv in pivots) ConfigureImporter(PathOf(kv.Key), pivotsNorm[kv.Key], kv.Value);
            pivotsNorm.Clear();
            Debug.Log($"[Ashen] 거상 부위 스프라이트 {pivots.Count}개를 {Dir}에 저장했습니다.");
            return pivots.Count == Parts.Length;
        }

        static readonly Dictionary<string, Vector2> pivotsNorm = new Dictionary<string, Vector2>();

        static void ConfigureImporter(string path, Vector2 pivotNorm, Vector2 pivotPx)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) { Debug.LogError($"[Ashen] 임포터를 찾지 못함: {path}"); return; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = PixelsPerUnit;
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
            imp.userData = string.Format(CultureInfo.InvariantCulture, "{0},{1}", pivotPx.x, pivotPx.y);
            imp.SaveAndReimport();
        }

        /// 스프라이트와, 부위 좌표계에서 피벗의 위치(px)
        public static bool TryLoad(string part, out Sprite sprite, out Vector2 pivotPx)
        {
            var path = PathOf(part);
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            pivotPx = default;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!sprite || !imp || string.IsNullOrEmpty(imp.userData)) return false;
            var xy = imp.userData.Split(',');
            if (xy.Length != 2 ||
                !float.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !float.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) return false;
            pivotPx = new Vector2(x, y);
            return true;
        }

        // ---------- CPU 래스터화 ----------

        /// v: 월드 유닛(부위 좌표 px × 0.01, y 위로). 반환: PNG 바이트 (그릴 것이 없으면 null)
        static byte[] Rasterize(List<Vector3> v, List<Color> col, List<int> tri, bool linear, Vector2? pivot,
                                out Vector2 pivotNorm, out Vector2 pivotPx)
        {
            pivotNorm = default; pivotPx = default;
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
            const float k = PixelsPerUnit / 100f; // 부위 px → 텍셀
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

            pivotPx = pivot ?? new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
            float tx = (pivotPx.x - minX) * k + Pad, ty = (pivotPx.y - minY) * k + Pad;
            pivotNorm = new Vector2(tx / W, 1f - ty / H);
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

    /// 굽힌 부위 스프라이트로 거상 프리팹에 SpriteRig 자식을 만든다.
    /// 실제 아트로 바꿀 때: Parts 폴더의 PNG를 같은 이름·같은 피벗으로 덮어쓰고 "Build Rig From Existing Sprites"를 다시 누른다.
    /// 정렬 순서: 후광 -64, 굴뚝 -63, 아래팔 -62, 위팔 -61, 몸통 -60, 균열 -59, 발사구 틀 -58·빛 -57·덮개 -56,
    ///           어깨 -55, 뒤 주먹 -54, 머리 -53 (모두 몸 벡터층 -50 = 안개·눈 아래). 앞 주먹 12.
    public static class ColossusRigBuilder
    {
        const string BossPrefab = Root + "/Prefabs/Boss_Colossus.prefab";
        const string MatPath = Root + "/Art/Gen/ColossusRig.mat";
        const string RigShader = "Ashen/RigSprite";

        [MenuItem("Ashen/Colossus/Export Part Sprites + Build Rig")]
        static void ExportAndBuild()
        {
            if (!ColossusSpriteExporter.Export()) { Debug.LogError("[Ashen] 일부 부위를 굽지 못해 리그를 만들지 않았습니다."); return; }
            ApplyToPrefab();
        }

        [MenuItem("Ashen/Colossus/Build Rig From Existing Sprites")]
        static void ApplyToPrefab()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab))
            {
                Debug.LogError($"[Ashen] {BossPrefab}이 없습니다. 먼저 Ashen/Build Boss_Colossus Scene을 실행하세요.");
                return;
            }
            var root = PrefabUtility.LoadPrefabContents(BossPrefab);
            try
            {
                if (Build(root, quiet: false))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, BossPrefab);
                    Debug.Log("[Ashen] Boss_Colossus 프리팹에 SpriteRig를 만들었습니다. SpriteRig 오브젝트를 끄면 원래 벡터 그림으로 돌아갑니다.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// bossGo(ColossusBoss) 아래에 SpriteRig를 새로 만든다. 스프라이트가 없으면 false
        public static bool Build(GameObject bossGo, bool quiet)
        {
            var boss = bossGo.GetComponent<ColossusBoss>();
            if (!boss) { if (!quiet) Debug.LogError("[Ashen] ColossusBoss가 없습니다."); return false; }

            var sprites = new Dictionary<string, (Sprite s, Vector2 pivot)>();
            foreach (var name in ColossusSpriteExporter.PartNames)
            {
                if (!ColossusSpriteExporter.TryLoad(name, out var s, out var pv))
                {
                    if (!quiet) Debug.LogError($"[Ashen] 부위 스프라이트가 없거나 피벗 정보가 없습니다: {ColossusSpriteExporter.PathOf(name)}");
                    return false;
                }
                sprites[name] = (s, pv);
            }

            var old = bossGo.transform.Find("SpriteRig");
            if (old) Object.DestroyImmediate(old.gameObject);

            var mat = EnsureMaterial();
            var rigGo = new GameObject("SpriteRig");
            rigGo.transform.SetParent(bossGo.transform, false);
            var lit = new List<SpriteRenderer>();

            SpriteRenderer Part(string name, Transform parent, Vector2 originPx, int order, bool isLit = true)
            {
                var (s, pv) = sprites[name];
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = Units(pv - originPx);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = s;
                if (mat) r.sharedMaterial = mat;
                r.sortingOrder = order;
                if (isLit) lit.Add(r);
                return r;
            }

            // 몸
            var body = Node("Body", rigGo.transform);
            Part("Halo", body, Vector2.zero, -64);
            Part("Pipes", body, Vector2.zero, -63);
            var arms = new Transform[2];
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                Vector2 sh = ColossusBoss.ArmShoulder(s), v0 = ColossusBoss.ArmTip(s, 0f) - sh;
                var axis = Node("Arm" + side, body);
                axis.localPosition = Units(sh);
                // 축은 팔 방향으로 돌고 x로 늘어난다. Rest가 그 회전을 되돌려 쉰 자세에서 그림이 원래 자리에 온다
                var rest = Node("Rest", axis);
                rest.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(-v0.y, v0.x) * Mathf.Rad2Deg);
                Part("Forearm" + side, rest, sh, -62);
                Part("UpperArm" + side, body, Vector2.zero, -61);
                arms[s < 0 ? 0 : 1] = axis;
            }
            Part("Torso", body, Vector2.zero, -60);

            var phase2 = Node("Phase2", body);
            var cracks = Part("Cracks", phase2, Vector2.zero, -59);
            var glows = new SpriteRenderer[2];
            var doors = new Transform[2];
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                var hatch = Node("Hatch" + side, phase2);
                hatch.localPosition = Units(ColossusBoss.HatchCenter(s));
                Part("HatchFrame", hatch, Vector2.zero, -58);
                glows[s < 0 ? 0 : 1] = Part("HatchGlow", hatch, Vector2.zero, -57);
                var door = Node("Door" + side, hatch);
                Part("HatchDoor" + side, door, Vector2.zero, -56);
                doors[s < 0 ? 0 : 1] = door;
            }

            Part("ShoulderL", body, Vector2.zero, -55);
            Part("ShoulderR", body, Vector2.zero, -55);

            var fists = new Transform[2];
            var fistRends = new SpriteRenderer[2];
            for (int s = -1; s <= 1; s += 2)
            {
                var f = Node("Fist" + (s < 0 ? "L" : "R"), body);
                f.localScale = new Vector3(s, 1f, 1f);
                fistRends[s < 0 ? 0 : 1] = Part("Fist", f, Vector2.zero, -54);
                fists[s < 0 ? 0 : 1] = f;
            }

            // 머리
            var head = Node("Head", rigGo.transform);
            var h1 = Part("HeadP1", head, Vector2.zero, -53);
            var h2 = Part("HeadP2", head, Vector2.zero, -53);

            // 앞 주먹 (손뼉 때 최대 2개). 피격 밝기 없음
            var front = Node("FrontFists", rigGo.transform);
            var fronts = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                fronts[i] = Part("FistFront", front, Vector2.zero, 12, isLit: false);
                fronts[i].name = "FistFront" + i;
                fronts[i].enabled = false;
            }

            var rig = rigGo.AddComponent<ColossusSpriteRig>();
            Set(rig, "boss", boss);
            Set(rig, "body", body);
            Set(rig, "armL", arms[0]); Set(rig, "armR", arms[1]);
            Set(rig, "fistL", fists[0]); Set(rig, "fistR", fists[1]);
            Set(rig, "fistRendL", fistRends[0]); Set(rig, "fistRendR", fistRends[1]);
            Set(rig, "phase2", phase2.gameObject);
            Set(rig, "cracks", cracks);
            Set(rig, "glowL", glows[0]); Set(rig, "glowR", glows[1]);
            Set(rig, "doorL", doors[0]); Set(rig, "doorR", doors[1]);
            Set(rig, "head", head);
            Set(rig, "headP1", h1.gameObject); Set(rig, "headP2", h2.gameObject);
            SetArray(rig, "frontFists", fronts);
            SetArray(rig, "bodyRenderers", lit.ToArray());

            boss.Pose(0f); // 에디터에서 보스가 매 프레임 계산하는 쉰 자세
            rig.Apply(); // 쉰 자세로 맞춰 저장 (에디터에서 프리팹 덮어쓰기 차이가 생기지 않게)
            return true;
        }

        static Transform Node(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Vector3 Units(Vector2 px) => new Vector3(px.x * 0.01f, -px.y * 0.01f, 0f);

        static Material EnsureMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m) return m;
            var sh = Shader.Find(RigShader);
            if (!sh) { Debug.LogError($"[Ashen] {RigShader} 셰이더를 찾지 못했습니다. 기본 스프라이트 재질을 씁니다 (피격 밝기 없음)."); return null; }
            Directory.CreateDirectory(Path.GetDirectoryName(MatPath));
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, MatPath);
            return m;
        }
    }
}
