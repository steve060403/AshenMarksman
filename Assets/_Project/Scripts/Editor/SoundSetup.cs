using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashen.EditorTools
{
    /// 메뉴 Ashen > Sound
    ///  - Build Cues: Sound 폴더(하위 폴더 포함)의 wav를 이름별로 묶어 SfxCue 에셋을 만든다.
    ///    분류: Player/Gun, Player/Action, Hit, Boss, Game. 새 큐는 소리와 같은 하위 폴더에 만든다.
    ///    sfx_shot_01~04 → sfx_shot 하나에 클립 4개. 볼륨은 sfx_list.txt의 "volume" 값 (하위 항목은 위 항목 값을 물려받음).
    ///    이미 있는 큐는 클립 목록만 갱신하고 볼륨 등 튜닝 값은 건드리지 않는다. 새 wav를 넣고 다시 누르면 된다.
    ///  - Build Cues + Wire Open Scene: 위 작업 후 열린 씬에 SoundManager/PlayerSfx를 붙이고 비어 있는 칸만 채운다.
    public static class SoundSetup
    {
        const string SoundDir = "Assets/_Project/Sound";
        const string CueDir = "Assets/_Project/Data/Sfx";
        const string ListFile = SoundDir + "/sfx_list.txt";

        /// PlayerSfx 칸 → 큐 이름. 탄피가 들어 있는 사격음(sfx_shot)을 쓰므로 shellDrop은 비워 둔다.
        /// 물리 탄피에 맞춰 따로 내고 싶으면 shot=sfx_shot_dry, shotAwaken=sfx_shot_awaken_dry, shellDrop=sfx_shell_drop.
        static readonly (string field, string cue)[] PlayerMap =
        {
            ("shot", "sfx_shot"),
            ("shotAwaken", "sfx_shot_awaken"),
            ("emptyClick", "sfx_dry_fire"),
            ("quickReload", "sfx_reload_quick"),
            ("hitDefault", "sfx_hit_weak"),
            ("jump", "sfx_jump"),
            ("dash", "sfx_dash"),
            ("awaken", "sfx_awaken"),
            ("awakenEnd", "sfx_awaken_end"),
            ("hurt", "sfx_player_hurt"),
        };

        /// PlayerGun.ReloadStage 0~3 (시판: 0초 탄창 빼기, 0.42 끼우기, 0.8~0.9 노리쇠)
        static readonly string[] ReloadStageCues = { "sfx_reload_mag_out", "sfx_reload_mag_in", "sfx_reload_bolt", null };

        /// 시판: 몸체 body(), 주먹/플릭 코어 core(), 나머지 약점 weak() (= hitDefault)
        static readonly (HurtboxKind kind, string cue)[] HitMap =
        {
            (HurtboxKind.Body, "sfx_hit_body"),
            (HurtboxKind.FlickCore, "sfx_hit_core"),
            (HurtboxKind.FistCore, "sfx_hit_core"),
        };

        [MenuItem("Ashen/Sound/Build Cues")]
        static void BuildCuesMenu()
        {
            var cues = BuildCues();
            Debug.Log($"[Ashen] SfxCue {cues.Count}개 준비됨 ({CueDir})");
        }

        [MenuItem("Ashen/Sound/Build Cues + Wire Open Scene")]
        static void WireOpenSceneMenu()
        {
            var cues = BuildCues();
            var manager = Object.FindAnyObjectByType<SoundManager>(FindObjectsInactive.Include);
            var systems = manager ? manager.gameObject : GameObject.Find("Systems");
            if (!systems) systems = new GameObject("Systems");
            var gun = Object.FindAnyObjectByType<PlayerGun>(FindObjectsInactive.Include);
            if (!gun) Debug.LogWarning("[Ashen] 씬에 PlayerGun이 없어 PlayerSfx는 붙이지 않았습니다.");

            Wire(systems, gun ? gun.gameObject : null, cues, overwrite: false);
            EditorSceneManager.MarkSceneDirty(systems.scene);
            Debug.Log("[Ashen] 사운드 연결 완료. 씬을 저장하세요.");
        }

        /// 이름(예: "sfx_shot") → 큐. 없는 큐는 만들고, 있는 큐는 클립만 갱신.
        public static Dictionary<string, SfxCue> BuildCues()
        {
            var result = new Dictionary<string, SfxCue>();
            if (!AssetDatabase.IsValidFolder(SoundDir))
            {
                Debug.LogWarning($"[Ashen] {SoundDir} 폴더가 없어 효과음 큐를 만들지 않았습니다.");
                return result;
            }
            EnsureFolder(CueDir);

            var volumes = ReadVolumes();
            var groups = AssetDatabase.FindAssets("t:AudioClip", new[] { SoundDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(p => p, System.StringComparer.Ordinal)
                .GroupBy(p => BaseName(Path.GetFileNameWithoutExtension(p)));

            // 이미 있는 큐는 Data/Sfx 아래 어느 하위 폴더에 있든 이름으로 찾는다 (옮겨도 중복으로 만들지 않음)
            var existing = AssetDatabase.FindAssets("t:SfxCue", new[] { CueDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .GroupBy(p => Path.GetFileNameWithoutExtension(p))
                .ToDictionary(x => x.Key, x => x.First());

            foreach (var g in groups)
            {
                var clips = g.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(c => c).ToArray();
                // 새 큐는 소리 파일과 같은 하위 폴더 구조로 (Sound/Boss/x.wav → Data/Sfx/Boss/x.asset)
                string sub = Path.GetDirectoryName(g.First()).Replace('\\', '/').Substring(SoundDir.Length).TrimStart('/');
                string path = existing.TryGetValue(g.Key, out var found) ? found
                            : string.IsNullOrEmpty(sub) ? $"{CueDir}/{g.Key}.asset" : $"{CueDir}/{sub}/{g.Key}.asset";
                var cue = AssetDatabase.LoadAssetAtPath<SfxCue>(path);
                if (!cue)
                {
                    EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
                    cue = ScriptableObject.CreateInstance<SfxCue>();
                    cue.clips = clips;
                    if (volumes.TryGetValue(g.Key, out float v)) cue.volume = v;
                    else Debug.LogWarning($"[Ashen] sfx_list.txt에 '{g.Key}' 볼륨이 없어 1로 둡니다.");
                    AssetDatabase.CreateAsset(cue, path);
                }
                else if (cue.clips == null || !cue.clips.SequenceEqual(clips))
                {
                    cue.clips = clips;
                    EditorUtility.SetDirty(cue);
                }
                result[g.Key] = cue;
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        /// systems에 SoundManager, player에 PlayerSfx를 붙이고 큐를 채운다.
        /// overwrite=false면 이미 채워진 칸(손으로 바꾼 값)은 그대로 둔다.
        public static void Wire(GameObject systems, GameObject player, Dictionary<string, SfxCue> cues, bool overwrite)
        {
            if (systems && !systems.GetComponent<SoundManager>()) Undo.AddComponent<SoundManager>(systems);
            if (!player) return;

            var sfx = player.GetComponent<PlayerSfx>();
            if (!sfx) sfx = Undo.AddComponent<PlayerSfx>(player);

            var so = new SerializedObject(sfx);
            var missing = new List<string>();
            SfxCue Get(string name)
            {
                if (name == null) return null;
                if (cues.TryGetValue(name, out var c)) return c;
                missing.Add(name);
                return null;
            }

            foreach (var (field, cueName) in PlayerMap)
            {
                var p = so.FindProperty(field);
                if (p == null) { Debug.LogError($"[Ashen] PlayerSfx에 '{field}' 칸이 없습니다."); continue; }
                if (overwrite || !p.objectReferenceValue) p.objectReferenceValue = Get(cueName);
            }

            var stages = so.FindProperty("reloadStages");
            if (overwrite || stages.arraySize == 0)
            {
                stages.arraySize = ReloadStageCues.Length;
                for (int i = 0; i < ReloadStageCues.Length; i++)
                    stages.GetArrayElementAtIndex(i).objectReferenceValue = Get(ReloadStageCues[i]);
            }

            var hits = so.FindProperty("hitByKind");
            if (overwrite || hits.arraySize == 0)
            {
                hits.arraySize = HitMap.Length;
                for (int i = 0; i < HitMap.Length; i++)
                {
                    var el = hits.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("kind").enumValueIndex = (int)HitMap[i].kind;
                    el.FindPropertyRelative("cue").objectReferenceValue = Get(HitMap[i].cue);
                }
            }

            so.ApplyModifiedProperties();
            if (missing.Count > 0)
                Debug.LogWarning("[Ashen] 효과음 파일이 없어 비워 둔 칸 (소리 없이 동작): " + string.Join(", ", missing.Distinct()));
        }

        /// 거상 효과음 (시판 sfx.*). LaserCharge 음원은 1.4초라 실제 충전 시간에 맞춰 피치를 바꾼다.
        static readonly (BossSfxId id, string cue, float nominal)[] BossMap =
        {
            (BossSfxId.Volley, "sfx_boss_shot", 0f),
            (BossSfxId.CoreSpawn, "sfx_core_spawn", 0f),
            (BossSfxId.LaserCharge, "sfx_laser_charge", 1.4f),
            (BossSfxId.LaserFire, "sfx_laser_fire", 0f),
            (BossSfxId.Groggy, "sfx_boss_groggy", 0f),
            (BossSfxId.Rumble, "sfx_rumble", 0f),
            (BossSfxId.Roar, "sfx_boss_roar", 0f),
            (BossSfxId.Slam, "sfx_slam", 0f),
            (BossSfxId.Clap, "sfx_clap", 0f),
            (BossSfxId.Whoosh, "sfx_whoosh", 0f),
            (BossSfxId.HatchOpen, "sfx_hatch_open", 0f),
            (BossSfxId.MissileLaunch, "sfx_missile_launch", 0f),
            (BossSfxId.MissileBoom, "sfx_missile_boom", 0f),
            (BossSfxId.Win, "sfx_win", 0f),
            (BossSfxId.Lose, "sfx_lose", 0f),
        };

        /// host에 BossSfx를 붙이고 거상/게임과 큐를 연결한다.
        public static void WireBoss(GameObject host, ColossusBoss boss, BossFightGame game, Dictionary<string, SfxCue> cues, bool overwrite)
        {
            if (!host) return;
            var sfx = host.GetComponent<BossSfx>();
            if (!sfx) sfx = Undo.AddComponent<BossSfx>(host);
            var so = new SerializedObject(sfx);
            so.FindProperty("boss").objectReferenceValue = boss;
            so.FindProperty("game").objectReferenceValue = game;
            var arr = so.FindProperty("cues");
            var missing = new List<string>();
            if (overwrite || arr.arraySize == 0)
            {
                arr.arraySize = BossMap.Length;
                for (int i = 0; i < BossMap.Length; i++)
                {
                    var el = arr.GetArrayElementAtIndex(i);
                    el.FindPropertyRelative("id").enumValueIndex = (int)BossMap[i].id;
                    cues.TryGetValue(BossMap[i].cue, out var c);
                    if (!c) missing.Add(BossMap[i].cue);
                    el.FindPropertyRelative("cue").objectReferenceValue = c;
                    el.FindPropertyRelative("nominalDuration").floatValue = BossMap[i].nominal;
                }
            }
            so.ApplyModifiedProperties();
            if (missing.Count > 0)
                Debug.LogWarning("[Ashen] 보스 효과음 파일이 없어 비워 둔 칸 (소리 없이 동작): " + string.Join(", ", missing));
        }

        // ---------- helpers ----------

        static readonly Regex VariantSuffix = new Regex(@"_\d+$");
        static string BaseName(string fileName) => VariantSuffix.Replace(fileName, "");

        static readonly Regex ListName = new Regex(@"(sfx_[A-Za-z0-9_]+?)(?:_\d+~\d+)?\.wav");
        static readonly Regex ListVolume = new Regex(@"volume\s+([0-9]*\.?[0-9]+)");

        /// sfx_list.txt: 들여쓴 하위 줄(└)은 볼륨이 없으면 바로 위 항목의 볼륨을 물려받는다.
        static Dictionary<string, float> ReadVolumes()
        {
            var map = new Dictionary<string, float>();
            if (!File.Exists(ListFile)) return map;
            float? parent = null;
            foreach (var line in File.ReadAllLines(ListFile))
            {
                var n = ListName.Match(line);
                if (!n.Success) continue;
                var v = ListVolume.Match(line);
                bool indented = line.Length > 0 && char.IsWhiteSpace(line[0]);
                float? vol = v.Success ? float.Parse(v.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
                           : indented ? parent : null;
                if (!indented) parent = vol;
                if (vol.HasValue) map[n.Groups[1].Value] = vol.Value;
            }
            return map;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
