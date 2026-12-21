using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Ashen.EditorTools.ProtoSceneBuilder;
using Object = UnityEngine.Object;

namespace Ashen.EditorTools
{
    /// 거상 부위를 PNG 스프라이트로 굽는다. 게임 화면과 같은 부위 함수(ColossusBoss.Parts.cs)로 그린 메시를
    /// PolyBaker로 래스터화한다 (CPU, 4×4 슈퍼샘플링).
    /// 해상도 200 px/유닛 = 화면(1280×720)의 2배. 피벗은 부위 기준점(머리·주먹·발사구) 또는 그림 가운데이고,
    /// 부위 좌표계에서 피벗의 위치는 텍스처 임포터 userData("x,y")에 적어 둔다 (리그를 만들 때 읽음).
    public static class ColossusSpriteExporter
    {
        public const string Dir = Root + "/Art/Colossus/Parts";
        public const int PixelsPerUnit = 200;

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
            var done = new Dictionary<string, PolyBaker.Result>();
            try
            {
                PolyBaker.WithCanvas(pc =>
                {
                    for (int i = 0; i < Parts.Length; i++)
                    {
                        var part = Parts[i];
                        EditorUtility.DisplayProgressBar("거상 부위 스프라이트", part.name, (float)i / Parts.Length);
                        if (PolyBaker.Bake(pc, part.draw, PathOf(part.name), PixelsPerUnit, part.pivot, out var r)) done[part.name] = r;
                        else Debug.LogWarning($"[Ashen] {part.name}: 그릴 것이 없어 건너뜀");
                    }
                });
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.Refresh();
            foreach (var kv in done)
                PolyBaker.ConfigureSprite(PathOf(kv.Key), PixelsPerUnit, kv.Value.PivotNorm, PolyBaker.FormatXY(kv.Value.PivotPx));
            Debug.Log($"[Ashen] 거상 부위 스프라이트 {done.Count}개를 {Dir}에 저장했습니다.");
            return done.Count == Parts.Length;
        }

        /// 스프라이트와, 부위 좌표계에서 피벗의 위치(px)
        public static bool TryLoad(string part, out Sprite sprite, out Vector2 pivotPx)
        {
            var path = PathOf(part);
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            pivotPx = default;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            return sprite && imp && PolyBaker.TryParseXY(imp.userData, out pivotPx);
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
