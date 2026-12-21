using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ashen.EditorTools
{
    /// 메뉴 Ashen > Build Proto_Dummy Scene
    /// 회색 상자 프로토타입 씬을 통째로 다시 만든다. (Data 에셋은 있으면 재사용하므로 수치 조정은 유지됨)
    public static class ProtoSceneBuilder
    {
        internal const string Root = "Assets/_Project";
        const string ScenePath = Root + "/Scenes/Proto_Dummy.unity";
        internal const string UnlitMatPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        internal const int LayerGround = 8, LayerPlayer = 9, LayerHurtbox = 10;
        const float FloorY = -2.6f;

        static readonly Color Red = new Color32(0xFF, 0x2A, 0x2A, 0xFF);

        internal static Material mat;
        internal static Sprite square, circle;

        [MenuItem("Ashen/Build Proto_Dummy Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolders();
            EnsureLayers();

            // 새 씬을 먼저 연다. NewScene(Single)이 참조 없는 에셋을 언로드하므로,
            // 에셋을 그 전에 로드해 두면 C# 참조가 죽어서 씬에 null로 저장된다.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            square = EnsureSprite("Square", 4, false);
            circle = EnsureSprite("Circle", 64, true);
            mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitMatPath);
            if (!mat) Debug.LogWarning("Sprite-Unlit-Default.mat not found; using default sprite material.");

            var playerStats = EnsureAsset<PlayerStatsSO>("PlayerStats");
            var gunStats = EnsureAsset<GunStatsSO>("GunStats");
            var hitFeel = EnsureAsset<HitFeelSO>("HitFeel");
            var defense = EnsureAsset<EnemyDefenseSO>("Defense_Dummy"); // 기본 방어력 100 = 잿빛 거상과 같은 데미지
            var noFriction = EnsurePhysicsMaterial();

            // ---------- Camera ----------
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 3.6f; // 720px / 100 / 2
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.08f, 0.08f, 1f);
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraShake>();

            // ---------- Arena ----------
            var arena = new GameObject("Arena").transform;
            var ground = Box("Ground", arena, new Vector2(0f, FloorY - 0.5f), new Vector2(16f, 1f), new Color(0.18f, 0.18f, 0.18f), 0);
            ground.gameObject.layer = LayerGround;
            ground.gameObject.AddComponent<BoxCollider2D>();
            Box("GroundLine", arena, new Vector2(0f, FloorY - 0.01f), new Vector2(16f, 0.02f), new Color(0.45f, 0.45f, 0.45f), 1);
            foreach (float x in new[] { -6.65f, 6.65f })
            {
                var wall = new GameObject(x < 0 ? "WallL" : "WallR") { layer = LayerGround };
                wall.transform.SetParent(arena, false);
                wall.transform.localPosition = new Vector3(x, 0f, 0f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.5f, 12f);
            }
            // 배경 기둥 (깊이감용, 판정 없음)
            for (int i = 0; i < 5; i++)
            {
                float x = -5.2f + i * 2.6f;
                Box("BgPillar", arena, new Vector2(x, 0.4f), new Vector2(0.5f, 6f), new Color(0.12f, 0.12f, 0.12f), -10);
            }

            // ---------- Systems ----------
            var sys = new GameObject("Systems");
            sys.AddComponent<HitStop>();
            var fx = sys.AddComponent<FxManager>();
            Set(fx, "square", square);
            Set(fx, "circle", circle);
            Set(fx, "material", mat);
            SetFloat(fx, "floorY", FloorY);
            var resolver = sys.AddComponent<HitResolver>();
            SetInt(resolver, "hurtboxMask", 1 << LayerHurtbox);
            var feedback = sys.AddComponent<HitFeedback>();
            Set(feedback, "feel", hitFeel);
            sys.AddComponent<DamageNumbers>();
            sys.AddComponent<ScreenFlash>();
            sys.AddComponent<DebugHud>();

            // ---------- Cursor ----------
            var cursor = new GameObject("AimCursorVisual").transform;
            // 시판 drawCursor: 팔 길이 10px, 두께 2px, 중심점 반지름 1.8px (간격은 AimCursor가 매 프레임 조정)
            Circle("Dot", cursor, Vector2.zero, 0.036f, Red, 101);
            Box("L", cursor, new Vector2(-0.12f, 0f), new Vector2(0.10f, 0.02f), Red, 100);
            Box("R", cursor, new Vector2(0.12f, 0f), new Vector2(0.10f, 0.02f), Red, 100);
            Box("U", cursor, new Vector2(0f, 0.12f), new Vector2(0.02f, 0.10f), Red, 100);
            Box("D", cursor, new Vector2(0f, -0.12f), new Vector2(0.02f, 0.10f), Red, 100);
            // 명중 마커: 대각선 4개, 중심에서 m/2 ~ m (m = 14px)
            var marker = new GameObject("Marker").transform;
            marker.SetParent(cursor, false);
            foreach (var (sx, sy) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                var tick = Box("Tick", marker, new Vector2(sx, sy) * 0.105f, new Vector2(0.099f, 0.03f), Red, 102);
                tick.transform.localRotation = Quaternion.Euler(0f, 0f, sx * sy > 0 ? 45f : -45f);
            }

            // ---------- Player ----------
            var player = new GameObject("Player") { layer = LayerPlayer };
            player.transform.position = new Vector3(-3f, FloorY + 0.36f, 0f);
            var rb = player.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var pcol = player.AddComponent<BoxCollider2D>();
            pcol.size = new Vector2(0.36f, 0.72f);
            pcol.sharedMaterial = noFriction;

            var body = Box("Body", player.transform, Vector2.zero, new Vector2(0.36f, 0.72f), new Color(0.85f, 0.85f, 0.85f), 10);
            var aura = Circle("Aura", player.transform, Vector2.zero, 1.3f, new Color(1f, 0.16f, 0.16f, 0.22f), 9);
            var pivot = new GameObject("GunPivot").transform;
            pivot.SetParent(player.transform, false);
            pivot.localPosition = new Vector3(0f, 0.1f, 0f);
            var gunVis = Box("Gun", pivot, new Vector2(0.2f, 0f), new Vector2(0.34f, 0.07f), new Color(0.95f, 0.95f, 0.95f), 11);
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(pivot, false);
            muzzle.localPosition = new Vector3(0.38f, 0f, 0f);

            player.AddComponent<PlayerInputReader>();
            var aimC = player.AddComponent<AimCursor>();
            Set(aimC, "visual", cursor);
            var stam = player.AddComponent<PlayerStamina>();
            Set(stam, "stats", playerStats);
            var motor = player.AddComponent<PlayerMotor>();
            Set(motor, "stats", playerStats);
            Set(motor, "body", body);
            SetInt(motor, "groundMask", 1 << LayerGround);
            var awaken = player.AddComponent<PlayerAwaken>();
            Set(awaken, "stats", playerStats);
            Set(awaken, "aura", aura);
            var gun = player.AddComponent<PlayerGun>();
            Set(gun, "stats", gunStats);
            Set(gun, "pivot", pivot);
            Set(gun, "gunVisual", gunVis.transform);
            Set(gun, "muzzle", muzzle);
            var health = player.AddComponent<PlayerHealth>();
            Set(health, "stats", playerStats);
            Set(health, "body", body);

            // ---------- Dummy ----------
            var dummy = new GameObject("TrainingDummy");
            dummy.transform.position = new Vector3(3f, FloorY, 0f); // 발밑이 회전 축
            var gray = new Color(0.54f, 0.54f, 0.54f);
            var post = Box("Post", dummy.transform, new Vector2(0f, 0.3f), new Vector2(0.1f, 0.6f), new Color(0.3f, 0.3f, 0.3f), 5);
            var dBody = Box("Body", dummy.transform, new Vector2(0f, 1.05f), new Vector2(0.62f, 1.0f), gray, 6);
            AddHurtbox(dBody.gameObject, HurtboxKind.Body, false);
            var arm = Box("Arms", dummy.transform, new Vector2(0f, 1.3f), new Vector2(1.2f, 0.12f), gray, 6);
            AddHurtbox(arm.gameObject, HurtboxKind.Body, false);
            var head = Circle("Head", dummy.transform, new Vector2(0f, 1.85f), 0.56f, new Color(0.6f, 0.6f, 0.6f), 7);
            AddHurtbox(head.gameObject, HurtboxKind.Body, true);
            var eye = Circle("Eye_Weak", dummy.transform, new Vector2(0f, 1.88f), 0.18f, Red, 8);
            AddHurtbox(eye.gameObject, HurtboxKind.Eye, true);
            // 우선순위/최대효과 확인용 시험 코어 (몸체 위에 겹쳐 있음)
            var core = Circle("FistCore_Test", dummy.transform, new Vector2(0f, 0.85f), 0.2f, Red, 8);
            AddHurtbox(core.gameObject, HurtboxKind.FistCore, true);

            var td = dummy.AddComponent<TrainingDummy>();
            Set(td, "defense", defense);
            SetArray(td, "flashTargets", new Object[] { post, dBody, arm, head });

            // ---------- Sound ----------
            SoundSetup.Wire(sys, player, SoundSetup.BuildCues(), overwrite: true);

            // ---------- Save ----------
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettingsFirst(ScenePath);
            Debug.Log($"[Ashen] Built {ScenePath}. Press Play.");
        }

        // ================= helpers =================

        internal static void EnsureFolders()
        {
            foreach (var p in new[] { Root, Root + "/Scenes", Root + "/Data", Root + "/Art", Root + "/Art/Gen", Root + "/Prefabs" })
            {
                if (AssetDatabase.IsValidFolder(p)) continue;
                var parent = Path.GetDirectoryName(p).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
            }
        }

        internal static void EnsureLayers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tm.FindProperty("layers");
            void SetLayer(int i, string name)
            {
                var el = layers.GetArrayElementAtIndex(i);
                if (string.IsNullOrEmpty(el.stringValue)) el.stringValue = name;
                else if (el.stringValue != name)
                    Debug.LogWarning($"[Ashen] Layer {i} is '{el.stringValue}', expected '{name}'. Physics masks may be wrong.");
            }
            SetLayer(LayerGround, "Ground");
            SetLayer(LayerPlayer, "Player");
            SetLayer(LayerHurtbox, "Hurtbox");
            tm.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static Sprite EnsureSprite(string name, int size, bool round)
        {
            string path = $"{Root}/Art/Gen/{name}.png";
            if (!File.Exists(path))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var px = new Color32[size * size];
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float a = 1f;
                    if (round)
                    {
                        float dx = x + 0.5f - r, dy = y + 0.5f - r;
                        a = Mathf.Clamp01(r - Mathf.Sqrt(dx * dx + dy * dy));
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
                tex.SetPixels32(px);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.textureType != TextureImporterType.Sprite || !Mathf.Approximately(imp.spritePixelsPerUnit, size))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = size; // 1 sprite = 1 unit
                imp.filterMode = round ? FilterMode.Bilinear : FilterMode.Point;
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                imp.wrapMode = TextureWrapMode.Clamp;
                var s = new TextureImporterSettings();
                imp.ReadTextureSettings(s);
                s.spriteMeshType = SpriteMeshType.FullRect;
                imp.SetTextureSettings(s);
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static T EnsureAsset<T>(string name) where T : ScriptableObject
        {
            string path = $"{Root}/Data/{name}.asset";
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            AssetDatabase.SaveAssets();
            return a;
        }

        internal static PhysicsMaterial2D EnsurePhysicsMaterial()
        {
            string path = $"{Root}/Data/NoFriction.physicsMaterial2D";
            var m = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
            if (m) return m;
            m = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        internal static SpriteRenderer Box(string name, Transform parent, Vector2 pos, Vector2 size, Color c, int order)
            => MakeSprite(name, parent, pos, new Vector3(size.x, size.y, 1f), c, order, square);

        internal static SpriteRenderer Circle(string name, Transform parent, Vector2 pos, float diameter, Color c, int order)
            => MakeSprite(name, parent, pos, new Vector3(diameter, diameter, 1f), c, order, circle);

        internal static SpriteRenderer MakeSprite(string name, Transform parent, Vector2 pos, Vector3 scale, Color c, int order, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = c;
            sr.sortingOrder = order;
            if (mat) sr.sharedMaterial = mat;
            return sr;
        }

        internal static void AddHurtbox(GameObject go, HurtboxKind kind, bool round)
        {
            go.layer = LayerHurtbox;
            Collider2D col = round ? go.AddComponent<CircleCollider2D>() : go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            go.AddComponent<Hurtbox>().kind = kind;
        }

        internal static SerializedProperty Prop(SerializedObject so, string field)
        {
            var p = so.FindProperty(field);
            if (p == null) Debug.LogError($"[Ashen] Field '{field}' not found on {so.targetObject.GetType().Name}");
            return p;
        }

        internal static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field); if (p == null) return;
            if (!value) Debug.LogError($"[Ashen] '{field}' on {target.GetType().Name} is being set to null");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetInt(Object target, string field, int value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field); if (p == null) return;
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field); if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = Prop(so, field); if (p == null) return;
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void AddToBuildSettingsFirst(string path)
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != path).ToList();
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
