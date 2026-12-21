using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Ashen.EditorTools.ProtoSceneBuilder;

namespace Ashen.EditorTools
{
    /// 메뉴 Ashen > Build Boss_Colossus Scene
    /// 시판(index.html) 보스전 씬을 통째로 다시 만든다. 플레이어/거상은 Prefabs 폴더에 프리팹으로도 저장.
    /// 정렬 순서 (시판 그리기 순서):
    ///   배경 -100, 거상 -50, 굴뚝 연기 -45, 바닥 -40, 바닥 경고·패턴 -30, 플레이어 5,
    ///   앞쪽 주먹 12, 미사일 13, 탄막 35, 파편 40, 탄도선 50, 잿가루 60, 조준점 100+
    public static class BossSceneBuilder
    {
        const string ScenePath = Root + "/Scenes/Boss_Colossus.unity";
        const string PlayerPrefab = Root + "/Prefabs/Player_Marksman.prefab";
        const string BossPrefab = Root + "/Prefabs/Boss_Colossus.prefab";
        const float FloorY = -2.42f; // 시판 GY 602
        static readonly Color Red = new Color32(0xFF, 0x2A, 0x2A, 0xFF);

        [MenuItem("Ashen/Build Boss_Colossus Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            // HUD 글자(TextMeshPro)에 필요한 기본 리소스가 없으면 먼저 가져온 뒤 이어서 만든다
            HudFonts.EnsureEssentials(BuildScene);
        }

        static void BuildScene()
        {
            EnsureFolders();
            EnsureLayers();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            square = EnsureSprite("Square", 4, false);
            circle = EnsureSprite("Circle", 64, true);
            mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitMatPath);
            polyMat = EnsurePolyMaterial();
            var fonts = HudFonts.Build();
            if (!mat) Debug.LogWarning("Sprite-Unlit-Default.mat not found; using default sprite material.");

            var playerStats = EnsureAsset<PlayerStatsSO>("PlayerStats");
            var gunStats = EnsureAsset<GunStatsSO>("GunStats");
            var hitFeel = EnsureAsset<HitFeelSO>("HitFeel");
            var defense = EnsureAsset<EnemyDefenseSO>("Defense_Colossus"); // 기준 방어력 100
            var noFriction = EnsurePhysicsMaterial();

            // ---------- Camera (16:9 레터박스) ----------
            var clearGo = new GameObject("LetterboxClear");
            var clearCam = clearGo.AddComponent<Camera>();
            clearCam.depth = -100;
            clearCam.cullingMask = 0;
            clearCam.clearFlags = CameraClearFlags.SolidColor;
            clearCam.backgroundColor = Color.black;
            clearCam.orthographic = true;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 3.6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(0x10, 0x10, 0x10, 0xFF);
            cam.depth = 0;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CameraShake>();
            camGo.AddComponent<Letterbox>();

            // ---------- Arena ----------
            var arena = new GameObject("Arena").transform;
            var ground = new GameObject("Ground") { layer = LayerGround };
            ground.transform.SetParent(arena, false);
            ground.transform.localPosition = new Vector3(0f, FloorY - 0.5f, 0f);
            ground.AddComponent<BoxCollider2D>().size = new Vector2(20f, 1f);
            // 시판: 플레이어 x를 20 ~ 1260 px로 제한 → 중심 ±6.2, 몸 반폭 0.1
            foreach (float x in new[] { -6.55f, 6.55f })
            {
                var wall = new GameObject(x < 0 ? "WallL" : "WallR") { layer = LayerGround };
                wall.transform.SetParent(arena, false);
                wall.transform.localPosition = new Vector3(x, 0f, 0f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.5f, 14f);
            }
            var backdrop = new GameObject("Backdrop").AddComponent<ArenaBackdrop>();
            backdrop.transform.SetParent(arena, false);
            backdrop.Background = Layer("Background", backdrop.transform, -100);
            backdrop.Floor = Layer("Floor", backdrop.transform, -40);
            backdrop.AshLayer = Layer("Ash", backdrop.transform, 60);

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
            var numbers = sys.AddComponent<DamageNumbers>();
            numbers.Font = fonts.SerifBold;
            numbers.HugeFont = fonts.SerifBlack;
            var flash = sys.AddComponent<ScreenFlash>();

            // ---------- Cursor ----------
            var cursor = new GameObject("AimCursorVisual").transform;
            Circle("Dot", cursor, Vector2.zero, 0.036f, Red, 101);
            Box("L", cursor, new Vector2(-0.12f, 0f), new Vector2(0.10f, 0.02f), Red, 100);
            Box("R", cursor, new Vector2(0.12f, 0f), new Vector2(0.10f, 0.02f), Red, 100);
            Box("U", cursor, new Vector2(0f, 0.12f), new Vector2(0.02f, 0.10f), Red, 100);
            Box("D", cursor, new Vector2(0f, -0.12f), new Vector2(0.02f, 0.10f), Red, 100);
            var marker = new GameObject("Marker").transform;
            marker.SetParent(cursor, false);
            foreach (var (sx, sy) in new[] { (-1, 1), (1, 1), (-1, -1), (1, -1) })
            {
                var tick = Box("Tick", marker, new Vector2(sx, sy) * 0.105f, new Vector2(0.099f, 0.03f), Red, 102);
                tick.transform.localRotation = Quaternion.Euler(0f, 0f, sx * sy > 0 ? 45f : -45f);
            }

            // ---------- Player (발밑이 원점) ----------
            var player = new GameObject("Player") { layer = LayerPlayer };
            player.transform.position = new Vector3(-3.4f, FloorY + 0.01f, 0f); // 시판 x 300
            var rb = player.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var pcol = player.AddComponent<BoxCollider2D>();
            pcol.size = new Vector2(0.2f, 0.56f);   // 시판 피격 상자 20 x 56 px
            pcol.offset = new Vector2(0f, 0.28f);
            pcol.sharedMaterial = noFriction;

            var pivot = new GameObject("GunPivot").transform;
            pivot.SetParent(player.transform, false);
            pivot.localPosition = new Vector3(0f, 0.40f, 0f); // 시판 어깨 y-40
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(pivot, false);
            muzzle.localPosition = new Vector3(0.54f, 0f, 0f); // 시판 총구 54 px

            player.AddComponent<PlayerInputReader>();
            var aimC = player.AddComponent<AimCursor>();
            Set(aimC, "visual", cursor);
            var stam = player.AddComponent<PlayerStamina>();
            Set(stam, "stats", playerStats);
            var motor = player.AddComponent<PlayerMotor>();
            Set(motor, "stats", playerStats);
            SetInt(motor, "groundMask", 1 << LayerGround);
            var awaken = player.AddComponent<PlayerAwaken>();
            Set(awaken, "stats", playerStats);
            var gun = player.AddComponent<PlayerGun>();
            Set(gun, "stats", gunStats);
            Set(gun, "pivot", pivot);
            Set(gun, "muzzle", muzzle);
            var health = player.AddComponent<PlayerHealth>();
            Set(health, "stats", playerStats);
            var figure = player.AddComponent<PlayerFigure>();
            figure.Layer = Layer("Figure", player.transform, 5);
            Set(figure, "stats", playerStats);

            // ---------- Colossus ----------
            var bossGo = new GameObject("Colossus");
            var boss = bossGo.AddComponent<ColossusBoss>();
            Set(boss, "playerMotor", motor);
            Set(boss, "playerHealth", health);
            Set(boss, "aimCursor", aimC);
            Set(boss, "bodyLayer", Layer("Body", bossGo.transform, -50));
            Set(boss, "warnLayer", Layer("Warn", bossGo.transform, -30));
            Set(boss, "fistLayer", Layer("Fists", bossGo.transform, 12));
            Set(boss, "missileLayer", Layer("Missiles", bossGo.transform, 13));
            Set(boss, "bulletLayer", Layer("Bullets", bossGo.transform, 35));
            SetInt(boss, "hurtboxLayer", LayerHurtbox);
            Set(boss, "defense", defense);

            // ---------- Flow / HUD / Sound ----------
            var game = sys.AddComponent<BossFightGame>();
            Set(game, "boss", boss);
            Set(game, "player", motor);
            BossHudBuilder.Build(cam, game, playerStats, flash, fonts);

            var cues = SoundSetup.BuildCues();
            SoundSetup.Wire(sys, player, cues, overwrite: true);
            SoundSetup.WireBoss(sys, boss, game, cues, overwrite: true);

            // 부위 스프라이트를 구워 두었으면 스프라이트 리그도 붙인다 (없으면 벡터 그림 그대로)
            ColossusRigBuilder.Build(bossGo, quiet: true);
            // 주인공 애니메이션 애셋을 만들어 두었으면 스프라이트 그림도 붙인다
            PlayerAnimBuilder.BuildView(player, quiet: true);

            // ---------- Prefabs ----------
            // 실행 중에 만드는 메시(DontSave)는 에셋에 넣지 않는다. 다음 프레임에 PolyCanvas가 다시 붙임
            foreach (var mf in player.GetComponentsInChildren<MeshFilter>().Concat(bossGo.GetComponentsInChildren<MeshFilter>()))
                mf.sharedMesh = null;
            PrefabUtility.SaveAsPrefabAssetAndConnect(player, PlayerPrefab, InteractionMode.AutomatedAction);
            PrefabUtility.SaveAsPrefabAssetAndConnect(bossGo, BossPrefab, InteractionMode.AutomatedAction);

            // ---------- Save ----------
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"[Ashen] Built {ScenePath}. Game 뷰를 16:9로 두고 Play.");
        }

        static Material polyMat;

        /// PolyCanvas용 재질 에셋 (빌드에 셰이더가 들어가도록 에셋으로 둔다)
        static Material EnsurePolyMaterial()
        {
            const string path = Root + "/Art/Gen/PolyCanvas.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            var sh = Shader.Find(PolyCanvas.ShaderName);
            if (!sh) { Debug.LogError("[Ashen] Ashen/PolyCanvas 셰이더를 찾지 못했습니다."); return null; }
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static PolyCanvas Layer(string name, Transform parent, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            if (polyMat) mr.sharedMaterial = polyMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var pc = go.AddComponent<PolyCanvas>();
            pc.SortingOrder = order;
            return pc;
        }

        /// 빌드 목록에 없으면 뒤에 추가 (다시 시작 = 씬 다시 불러오기에 필요)
        static void AddToBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
