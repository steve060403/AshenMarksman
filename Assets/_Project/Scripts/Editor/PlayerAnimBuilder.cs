using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.U2D.Animation;
using static Ashen.EditorTools.ProtoSceneBuilder;
using Object = UnityEngine.Object;

namespace Ashen.EditorTools
{
    /// 메뉴 Ashen/Player/Build Anim Clips From Sprites
    ///
    /// 프레임 넣는 법 (손그림 아트):
    ///   Art/Player/Frames/ 에 "상태_번호.png" 로 넣는다. 예: Run_00.png, Run_01.png … (이름순 재생)
    ///   상태: Idle Run JumpUp Fall Land Dash Hurt Death Crouch
    ///   총 든 팔: Frames/ArmGun.png (피벗 = 어깨, 총구가 오른쪽), 탄창: Frames/Mag.png (같은 피벗)
    ///   규칙: 몸 프레임에는 총 든 팔을 빼고 그린다. 모든 몸 프레임의 피벗은 발밑, 오른쪽을 보게.
    ///   처음 들어온 그림은 스프라이트(피벗 발밑 가운데, 200 px/유닛)로 설정한다. 이후 설정은 건드리지 않는다.
    ///   키 크기 기준: 지금 주인공은 약 70px(시판) = 0.7유닛 = 200 px/유닛에서 그림 140px.
    ///
    /// 외형 교체:
    ///   몸 스킨: Art/Player/Skins/스킨이름/상태_번호.png (기본 그림과 같은 캔버스 크기·피벗, 바뀌는 프레임만 넣어도 됨)
    ///            → Anim/Skins/스킨이름.asset (스프라이트 라이브러리). PlayerAnimDriver.SetBodySkin으로 교체
    ///   무기: Art/Player/Weapons/*.asset (WeaponVisualSO: 팔·총·탄창 그림, 총구 위치). PlayerAnimDriver.SetWeapon으로 교체
    ///
    /// 메뉴가 하는 일:
    ///   1. 그림이 없는 상태는 지금 벡터 주인공으로 임시 프레임을 Placeholder/ 에 굽는다 (이미 있으면 그대로)
    ///   2. 상태별 애니메이션 클립(Anim/상태.anim)을 만들거나 갱신한다 (그림이 있으면 그림, 없으면 임시 프레임)
    ///   3. PlayerAnimSet(fps·반복·프레임별 어깨 위치)을 갱신한다. fps·반복·어깨 값은 애셋에서 고친 값을 유지
    ///      기본 스킨과 Skins 폴더의 스킨 라이브러리, 기본 무기(DefaultGun)를 만들거나 갱신한다
    ///   4. Animator Controller가 없으면 상태·전환까지 만든다. 있으면 상태에 클립만 다시 꽂는다 (전환 수정 유지)
    ///   5. Player_Marksman 프리팹에 SpriteView(몸) + GunPivot/ArmGun(팔·총)이 없으면 만든다
    /// SpriteView 오브젝트를 끄면 원래 벡터 그림으로 돌아간다.
    public static class PlayerAnimBuilder
    {
        const string Base = Root + "/Art/Player";
        const string FramesDir = Base + "/Frames";
        const string PlaceholderDir = Base + "/Placeholder";
        const string AnimDir = Base + "/Anim";
        const string ControllerPath = AnimDir + "/Player.controller";
        const string AnimSetPath = AnimDir + "/PlayerAnimSet.asset";
        const string PlayerPrefab = Root + "/Prefabs/Player_Marksman.prefab";
        const string SkinsDir = Base + "/Skins";            // 아트: Skins/스킨이름/상태_번호.png
        const string SkinLibDir = AnimDir + "/Skins";       // 만들어지는 스프라이트 라이브러리
        const string DefaultSkin = "Default";
        const string WeaponsDir = Base + "/Weapons";
        const string DefaultWeaponPath = WeaponsDir + "/DefaultGun.asset";
        const int PlaceholderPpu = 200;
        const float ShoulderPx = 40f; // 시판 어깨 높이

        // 정렬: 벡터 층(그림자·각성 오라) 5 < 몸 6 < 팔·총 7 < 탄창 8
        const int BodyOrder = 6, ArmOrder = 7, MagOrder = 8;

        sealed class Spec
        {
            public string name;
            public float fps;
            public bool loop;
            public int frames;
            public Action<PolyCanvas, int> draw; // 임시 프레임 i 그리기 (원점 발밑)
            public float shoulderScale = 1f;
        }

        static void Body(PolyCanvas c, float runPh, bool grounded, bool dashing, float fwd, float wave)
            => PlayerFigure.DrawBody(c, new PlayerFigure.BodyPose
            { RunPhase = runPh, Grounded = grounded, Dashing = dashing, Forward = fwd, Wave = wave });

        static float Cyc(int i, int n) => Mathf.Sin(i * Mathf.PI * 2f / n);

        static readonly Spec[] Specs =
        {
            new Spec { name = "Idle", fps = 8f, loop = true, frames = 6, draw = (c, i) => Body(c, 0f, true, false, 0f, Cyc(i, 6)) },
            new Spec { name = "Run", fps = 12f, loop = true, frames = 8, draw = (c, i) => Body(c, i * Mathf.PI * 2f / 8f, true, false, 1f, Cyc(i, 4)) },
            new Spec { name = "JumpUp", fps = 10f, loop = true, frames = 2, draw = (c, i) => Body(c, 0f, false, false, 0.3f, i == 0 ? -0.5f : 0.5f) },
            new Spec { name = "Fall", fps = 10f, loop = true, frames = 2, draw = (c, i) => Body(c, 0f, false, false, 0.3f, i == 0 ? 0.8f : -0.2f) },
            new Spec { name = "Land", fps = 12f, loop = false, frames = 2, draw = (c, i) => Body(c, 0f, true, false, 0f, i == 0 ? 1f : 0.5f) },
            new Spec { name = "Dash", fps = 16f, loop = true, frames = 2, draw = (c, i) => Body(c, 0f, true, true, 1f, i == 0 ? -1f : 1f) },
            new Spec { name = "Hurt", fps = 10f, loop = false, frames = 3, draw = (c, i) => Body(c, 0f, true, false, -0.5f, Cyc(i, 3)) },
            new Spec
            {
                name = "Death", fps = 8f, loop = false, frames = 4,
                // 뒤로 넘어져 눕는다 (발밑 기준 회전, 마지막엔 바닥에 닿게 살짝 올림)
                draw = (c, i) => { float k = i / 3f; c.Translate(0f, -10f * k); c.Rotate(-k * Mathf.PI * 0.5f); Body(c, 0f, true, false, 0f, 0f); }
            },
            new Spec
            {
                name = "Crouch", fps = 6f, loop = true, frames = 2, shoulderScale = 0.72f,
                draw = (c, i) => { c.Scale(1f, 0.72f); Body(c, 0f, true, false, 0f, i == 0 ? -0.4f : 0.4f); }
            },
        };

        [MenuItem("Ashen/Player/Build Anim Clips From Sprites")]
        static void BuildMenu()
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab))
            {
                Debug.LogError($"[Ashen] {PlayerPrefab}이 없습니다. 먼저 Ashen/Build Boss_Colossus Scene을 실행하세요.");
                return;
            }
            BuildAssets();
            var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
            try
            {
                if (BuildView(root, quiet: false)) PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Ashen] 주인공 애니메이션을 만들었습니다. 프리팹의 SpriteView를 끄면 벡터 그림으로 돌아갑니다.");
        }

        // ================= 애셋 (프레임·클립·애님셋·컨트롤러) =================

        public static void BuildAssets()
        {
            Directory.CreateDirectory(FramesDir);
            Directory.CreateDirectory(PlaceholderDir);
            Directory.CreateDirectory(AnimDir);
            BakeMissingPlaceholders();
            AssetDatabase.Refresh();

            var set = AssetDatabase.LoadAssetAtPath<PlayerAnimSet>(AnimSetPath);
            if (!set)
            {
                set = ScriptableObject.CreateInstance<PlayerAnimSet>();
                AssetDatabase.CreateAsset(set, AnimSetPath);
            }

            var clips = new Dictionary<string, AnimationClip>();
            foreach (var spec in Specs)
            {
                var frames = LoadFrames(spec, out bool isArt, out var placeholderShoulders);
                var st = set.Find(spec.name);
                if (st == null)
                {
                    st = new PlayerAnimSet.State { name = spec.name, fps = spec.fps, loop = spec.loop };
                    set.states.Add(st);
                }
                // 어깨: 같은 그림이면 애셋에서 고친 값 유지, 새 그림이면 (임시 프레임은 계산값, 아트는 기본값)
                var old = new Dictionary<Sprite, Vector2>();
                for (int i = 0; i < st.frames.Length && i < st.shoulderPx.Length; i++)
                    if (st.frames[i] && !old.ContainsKey(st.frames[i])) old[st.frames[i]] = st.shoulderPx[i];
                var sh = new Vector2[frames.Length];
                for (int i = 0; i < frames.Length; i++)
                    sh[i] = old.TryGetValue(frames[i], out var o) && o != Vector2.zero ? o
                          : !isArt && i < placeholderShoulders.Length ? placeholderShoulders[i] : Vector2.zero;
                st.frames = frames;
                st.shoulderPx = sh;
                clips[spec.name] = BuildClip(spec.name, frames, st.fps, st.loop);
            }
            EditorUtility.SetDirty(set);

            BuildSkins(set);
            BuildWeapon();
            BuildController(clips);
            AssetDatabase.SaveAssets();
        }

        // ---------- 몸 스킨 (스프라이트 라이브러리) ----------

        /// 2D Animation의 스프라이트 라이브러리 해시: "카테고리_라벨"의 30비트 해시
        static int SpriteKey(string state, int frame)
            => Animator.StringToHash($"{state}_{PlayerAnimSet.FrameLabel(frame)}") & 0x3FFFFFFF;

        static string SkinPath(string skin) => $"{SkinLibDir}/{skin}.asset";

        /// 기본 스킨(Default) = 애님셋 프레임. Skins/이름/ 폴더마다 스킨을 하나씩 만들고, 없는 프레임은 기본 그림으로 채운다
        static void BuildSkins(PlayerAnimSet set)
        {
            Directory.CreateDirectory(SkinLibDir);
            Directory.CreateDirectory(SkinsDir);
            WriteLibrary(DefaultSkin, set, (state, i) => null);
            foreach (var dir in Directory.GetDirectories(SkinsDir))
            {
                var skin = Path.GetFileName(dir);
                var folder = $"{SkinsDir}/{skin}";
                WriteLibrary(skin, set, (state, i) =>
                {
                    var p = $"{folder}/{state}_{PlayerAnimSet.FrameLabel(i)}.png";
                    if (!File.Exists(p)) return null;
                    PrepareArt(p, SpriteAlignment.BottomCenter);
                    return AssetDatabase.LoadAssetAtPath<Sprite>(p);
                });
            }
        }

        static void WriteLibrary(string skin, PlayerAnimSet set, Func<string, int, Sprite> overrideFrame)
        {
            var lib = ScriptableObject.CreateInstance<SpriteLibraryAsset>();
            lib.name = skin; // 복사할 때 이름도 덮어쓰므로 파일 이름과 맞춘다
            foreach (var st in set.states)
                for (int i = 0; i < st.frames.Length; i++)
                {
                    var s = overrideFrame(st.name, i) ?? st.frames[i];
                    if (s) lib.AddCategoryLabel(s, st.name, PlayerAnimSet.FrameLabel(i));
                }
            var path = SkinPath(skin);
            var existing = AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(lib, existing); // GUID 유지 (프리팹·장비 데이터의 참조가 끊기지 않게)
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(lib);
            }
            else AssetDatabase.CreateAsset(lib, path);
        }

        // ---------- 기본 무기 ----------

        /// 기본 무기 외형. 없으면 만들고, 있으면 비어 있거나 임시 그림인 칸만 아트로 바꾼다 (손으로 고친 값 유지)
        static void BuildWeapon()
        {
            Directory.CreateDirectory(WeaponsDir);
            var w = AssetDatabase.LoadAssetAtPath<WeaponVisualSO>(DefaultWeaponPath);
            if (!w)
            {
                w = ScriptableObject.CreateInstance<WeaponVisualSO>();
                AssetDatabase.CreateAsset(w, DefaultWeaponPath);
            }
            w.arm = PickArmSprite("ArmGun", w.arm);
            w.mag = PickArmSprite("Mag", w.mag);
            EditorUtility.SetDirty(w);
        }

        static bool IsPlaceholder(Object o) => o && AssetDatabase.GetAssetPath(o).StartsWith(PlaceholderDir + "/", StringComparison.Ordinal);

        static string PlaceholderPath(string state, int i) => $"{PlaceholderDir}/{state}_{i:00}.png";

        /// 임시 프레임이 없는 것만 굽는다 (있는 파일은 절대 덮어쓰지 않음)
        static void BakeMissingPlaceholders()
        {
            var baked = new List<(string path, PolyBaker.Result r, Vector2 shoulder, int ppu)>();
            PolyBaker.WithCanvas(pc =>
            {
                foreach (var spec in Specs)
                    for (int i = 0; i < spec.frames; i++)
                    {
                        var path = PlaceholderPath(spec.name, i);
                        if (File.Exists(path)) continue;
                        int fi = i;
                        if (PolyBaker.Bake(pc, c => spec.draw(c, fi), path, PlaceholderPpu, Vector2.zero, out var r))
                            baked.Add((path, r, r.ToImagePx(new Vector2(0f, -ShoulderPx * spec.shoulderScale), PlaceholderPpu), PlaceholderPpu));
                    }
                foreach (var (name, draw) in new (string, Action<PolyCanvas>)[]
                         {
                             ("ArmGun", c => PlayerFigure.DrawGun(c, 0f, false)),
                             ("Mag", c => PlayerFigure.DrawMag(c, 0f)),
                         })
                {
                    var path = $"{PlaceholderDir}/{name}.png";
                    if (File.Exists(path)) continue;
                    if (PolyBaker.Bake(pc, draw, path, PlaceholderPpu, Vector2.zero, out var r))
                        baked.Add((path, r, Vector2.zero, PlaceholderPpu));
                }
            });
            if (baked.Count == 0) return;
            AssetDatabase.Refresh();
            foreach (var b in baked)
                PolyBaker.ConfigureSprite(b.path, b.ppu, b.r.PivotNorm, PolyBaker.FormatXY(b.shoulder));
            Debug.Log($"[Ashen] 주인공 임시 프레임 {baked.Count}장을 {PlaceholderDir}에 구웠습니다.");
        }

        /// 상태의 프레임: Frames/상태_*.png가 있으면 그것, 없으면 임시 프레임
        static Sprite[] LoadFrames(Spec spec, out bool isArt, out Vector2[] placeholderShoulders)
        {
            var art = AssetDatabase.FindAssets("t:Texture2D", new[] { FramesDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == FramesDir &&
                            Path.GetFileNameWithoutExtension(p).StartsWith(spec.name + "_", StringComparison.Ordinal))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
            isArt = art.Count > 0;
            placeholderShoulders = Array.Empty<Vector2>();
            if (isArt)
            {
                foreach (var p in art) PrepareArt(p, SpriteAlignment.BottomCenter);
                return art.Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p)).Where(s => s).ToArray();
            }
            var list = new List<Sprite>();
            var sh = new List<Vector2>();
            for (int i = 0; i < spec.frames; i++)
            {
                var path = PlaceholderPath(spec.name, i);
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (!s) continue;
                list.Add(s);
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                sh.Add(imp && PolyBaker.TryParseXY(imp.userData, out var v) ? v : Vector2.zero);
            }
            placeholderShoulders = sh.ToArray();
            return list.ToArray();
        }

        /// 처음 들어온 아트만 스프라이트로 설정 (이미 스프라이트면 아티스트 설정 유지)
        static void PrepareArt(string path, SpriteAlignment pivot)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp || imp.textureType == TextureImporterType.Sprite) return;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = PlaceholderPpu;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            var s = new TextureImporterSettings();
            imp.ReadTextureSettings(s);
            s.spriteAlignment = (int)pivot;
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            imp.SaveAndReimport();
        }

        static AnimationClip BuildClip(string state, Sprite[] frames, float fps, bool loop)
        {
            var path = $"{AnimDir}/{state}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip { name = state };
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = Mathf.Max(1f, fps);
            // 예전 방식(그림을 직접 가리킴) 곡선이 남아 있으면 지운다
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), null);
            // 그림 대신 "상태/프레임번호" 이름을 가리킨다 (SpriteResolver.m_SpriteHash). Animator·리졸버는 Body 오브젝트에 있음.
            // 그래서 스프라이트 라이브러리(스킨)만 바꾸면 같은 클립으로 다른 외형이 재생된다
            var binding = EditorCurveBinding.DiscreteCurve("", typeof(SpriteResolver), "m_SpriteHash");
            var keys = new List<Keyframe>();
            float dt = 1f / Mathf.Max(1f, fps);
            void Key(float time, int frame)
            {
                float v = BitConverter.Int32BitsToSingle(SpriteKey(state, frame)); // 정수 속성은 곡선에 비트 그대로 담긴다
                keys.Add(new Keyframe(time, v) { inTangent = float.PositiveInfinity, outTangent = float.PositiveInfinity });
            }
            for (int i = 0; i < frames.Length; i++) Key(i * dt, i);
            if (frames.Length > 0) Key(frames.Length * dt, frames.Length - 1); // 마지막 프레임 길이
            AnimationUtility.SetEditorCurve(clip, binding, new AnimationCurve(keys.ToArray()));
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        static void BuildController(Dictionary<string, AnimationClip> clips)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl)
            {
                // 이미 있으면 클립만 다시 꽂는다 (상태·전환을 손으로 고친 것 유지)
                foreach (var cs in ctrl.layers[0].stateMachine.states)
                    if (clips.TryGetValue(cs.state.name, out var clip)) cs.state.motion = clip;
                EditorUtility.SetDirty(ctrl);
                return;
            }

            ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("VelY", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dashing", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Reload", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            AnimatorState S(string n, float x, float y)
            {
                var st = sm.AddState(n, new Vector3(x, y, 0f));
                if (clips.TryGetValue(n, out var c)) st.motion = c;
                st.writeDefaultValues = false;
                return st;
            }
            var idle = S("Idle", 300, 0);
            var run = S("Run", 560, 0);
            var crouch = S("Crouch", 300, -110);
            var jump = S("JumpUp", 300, 140);
            var fall = S("Fall", 560, 140);
            var land = S("Land", 430, 250);
            var dash = S("Dash", 40, 140);
            var hurt = S("Hurt", 40, 250);
            var death = S("Death", 40, 360);
            sm.defaultState = idle;

            const AnimatorConditionMode If = AnimatorConditionMode.If, IfNot = AnimatorConditionMode.IfNot;
            const AnimatorConditionMode Gt = AnimatorConditionMode.Greater, Lt = AnimatorConditionMode.Less;

            AnimatorStateTransition T(AnimatorState a, AnimatorState b, bool exit = false)
            {
                var t = a.AddTransition(b);
                t.hasExitTime = exit; t.exitTime = 1f; t.duration = 0f; t.hasFixedDuration = true;
                return t;
            }
            AnimatorStateTransition Any(AnimatorState b)
            {
                var t = sm.AddAnyStateTransition(b);
                t.hasExitTime = false; t.duration = 0f; t.hasFixedDuration = true; t.canTransitionToSelf = false;
                return t;
            }

            Any(death).AddCondition(If, 0, "Dead");
            var td = Any(dash); td.AddCondition(If, 0, "Dashing"); td.AddCondition(IfNot, 0, "Dead");
            var th = Any(hurt); th.AddCondition(If, 0, "Hurt"); th.AddCondition(IfNot, 0, "Dead");
            T(hurt, idle, exit: true);

            var d1 = T(dash, idle); d1.AddCondition(IfNot, 0, "Dashing"); d1.AddCondition(If, 0, "Grounded");
            var d2 = T(dash, fall); d2.AddCondition(IfNot, 0, "Dashing"); d2.AddCondition(IfNot, 0, "Grounded");

            foreach (var g in new[] { idle, run, land, crouch })
            {
                var up = T(g, jump); up.AddCondition(IfNot, 0, "Grounded"); up.AddCondition(Gt, 0.01f, "VelY");
                var dn = T(g, fall); dn.AddCondition(IfNot, 0, "Grounded"); dn.AddCondition(Lt, 0.01f, "VelY");
            }
            T(idle, run).AddCondition(Gt, 0.1f, "Speed");
            T(run, idle).AddCondition(Lt, 0.1f, "Speed");
            T(idle, crouch).AddCondition(If, 0, "Crouch");
            T(run, crouch).AddCondition(If, 0, "Crouch");
            T(crouch, idle).AddCondition(IfNot, 0, "Crouch");
            T(jump, fall).AddCondition(Lt, 0f, "VelY");
            T(jump, land).AddCondition(If, 0, "Grounded");
            T(fall, land).AddCondition(If, 0, "Grounded");
            T(land, run).AddCondition(Gt, 0.1f, "Speed");
            T(land, idle, exit: true);
            EditorUtility.SetDirty(ctrl);
        }

        // ================= 프리팹 계층 =================

        /// 플레이어 루트에 SpriteView(몸)와 GunPivot/ArmGun(팔·총)을 만들거나 갱신한다. 애셋이 없으면 false
        public static bool BuildView(GameObject player, bool quiet)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            var set = AssetDatabase.LoadAssetAtPath<PlayerAnimSet>(AnimSetPath);
            var gunPivot = player.transform.Find("GunPivot");
            var gun = player.GetComponent<PlayerGun>();
            var skin = AssetDatabase.LoadAssetAtPath<SpriteLibraryAsset>(SkinPath(DefaultSkin));
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponVisualSO>(DefaultWeaponPath);
            if (!ctrl || !set || !gunPivot || !gun || !skin || !weapon)
            {
                if (!quiet) Debug.LogError("[Ashen] 컨트롤러/애님셋/스킨/무기/GunPivot/PlayerGun 중 없는 것이 있어 SpriteView를 만들지 못했습니다.");
                return false;
            }

            // 몸
            var view = player.transform.Find("SpriteView");
            Transform visual, bodyT;
            if (!view)
            {
                view = new GameObject("SpriteView").transform;
                view.SetParent(player.transform, false);
            }
            visual = Child(view, "Visual");
            bodyT = Child(visual, "Body");
            var body = Need<SpriteRenderer>(bodyT.gameObject);
            body.sortingOrder = BodyOrder;
            // 스프라이트 라이브러리(스킨) + 리졸버: 클립은 "상태/프레임번호"를 가리키고, 리졸버가 스킨에서 그림을 찾는다
            var library = Need<SpriteLibrary>(bodyT.gameObject);
            library.spriteLibraryAsset = skin;
            var resolver = Need<SpriteResolver>(bodyT.gameObject);
            resolver.SetCategoryAndLabel("Idle", PlayerAnimSet.FrameLabel(0));
            resolver.ResolveSpriteToSpriteRenderer();
            var anim = Need<Animator>(bodyT.gameObject);
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // 팔·총 (PlayerGun이 GunPivot을 조준 방향으로 돌리고, ArmGun을 반동으로 민다)
            var armT = Child(gunPivot, "ArmGun");
            var arm = Need<SpriteRenderer>(armT.gameObject);
            arm.sortingOrder = ArmOrder;
            if (weapon.arm) arm.sprite = weapon.arm;
            var magT = Child(armT, "Mag");
            var mag = Need<SpriteRenderer>(magT.gameObject);
            mag.sortingOrder = MagOrder;
            mag.sprite = weapon.mag;
            var muzzle = gunPivot.Find("Muzzle");
            if (muzzle) muzzle.localPosition = new Vector3(weapon.muzzle.x, weapon.muzzle.y, muzzle.localPosition.z);
            Set(gun, "gunVisual", armT);

            var driver = Need<PlayerAnimDriver>(view.gameObject);
            Set(driver, "animSet", set);
            Set(driver, "visual", visual);
            Set(driver, "body", body);
            Set(driver, "animator", anim);
            Set(driver, "gunPivot", gunPivot);
            SetArray(driver, "armRenderers", new Object[] { arm });
            Set(driver, "mag", mag);
            Set(driver, "library", library);
            Set(driver, "resolver", resolver);
            Set(driver, "weapon", weapon);
            if (muzzle) Set(driver, "muzzle", muzzle);
            return true;
        }

        /// 팔 그림: Frames에 있으면 아트(처음이면 피벗 왼쪽 가운데로 설정), 손으로 넣은 그림이 있으면 그대로, 아니면 임시 그림
        static Sprite PickArmSprite(string name, Sprite current)
        {
            var artPath = $"{FramesDir}/{name}.png";
            if (File.Exists(artPath))
            {
                PrepareArt(artPath, SpriteAlignment.LeftCenter);
                var s = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
                if (s) return s;
            }
            if (current && !IsPlaceholder(current)) return current;
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{PlaceholderDir}/{name}.png");
        }

        static T Need<T>(GameObject go) where T : Component => go.TryGetComponent<T>(out var c) ? c : go.AddComponent<T>();

        /// 있으면 그 자식, 없으면 새로 만든다
        static Transform Child(Transform parent, string name)
        {
            var found = parent.Find(name);
            if (found) return found;
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }
    }
}
