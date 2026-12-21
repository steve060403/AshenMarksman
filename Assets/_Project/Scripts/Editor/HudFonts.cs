using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Ashen.EditorTools
{
    /// HUD 글꼴 준비 (Art/Fonts). 한글은 명조(Noto Serif KR), 영문 라벨 Cinzel, 숫자 IBM Plex Mono.
    ///  - TMP Essential Resources가 없으면 가져온다 (TMP 셰이더·설정)
    ///  - 각 글꼴의 TMP 동적 글꼴 에셋(SDF)을 만들고, 한글이 없는 글꼴에는 Noto Serif KR(명조)을 대체 글꼴로 건다
    public static class HudFonts
    {
        const string FontDir = ProtoSceneBuilder.Root + "/Art/Fonts";
        const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        public sealed class Set
        {
            public TMP_FontAsset SerifBold, SerifBlack, Display, Body, BodyBold, Mono, MonoBold;
        }

        public static bool EssentialsReady => File.Exists(TmpSettingsPath) && Shader.Find("TextMeshPro/Distance Field");

        /// TMP Essential Resources를 가져오고, 끝나면 onDone을 부른다. 이미 있으면 바로 부른다.
        public static void EnsureEssentials(Action onDone)
        {
            if (EssentialsReady) { onDone?.Invoke(); return; }
            string pkg = "Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage";
            if (!File.Exists(Path.GetFullPath(pkg)))
            {
                Debug.LogError("[Ashen] TMP Essential Resources 패키지를 찾지 못했습니다. Window > TextMeshPro > Import TMP Essential Resources를 직접 실행하세요.");
                return;
            }
            void Completed(string name)
            {
                AssetDatabase.importPackageCompleted -= Completed;
                AssetDatabase.importPackageFailed -= Failed;
                Debug.Log("[Ashen] TMP Essential Resources 가져오기 완료.");
                // 가져온 셰이더가 등록된 다음 이어서 진행
                EditorApplication.delayCall += () => onDone?.Invoke();
            }
            void Failed(string name, string error)
            {
                AssetDatabase.importPackageCompleted -= Completed;
                AssetDatabase.importPackageFailed -= Failed;
                Debug.LogError("[Ashen] TMP Essential Resources 가져오기 실패: " + error);
            }
            AssetDatabase.importPackageCompleted += Completed;
            AssetDatabase.importPackageFailed += Failed;
            Debug.Log("[Ashen] TMP Essential Resources를 가져옵니다...");
            AssetDatabase.ImportPackage(pkg, false);
        }

        public static Set Build()
        {
            var s = new Set
            {
                Body = Ensure("NotoSerifKR-Regular.otf"),
                BodyBold = Ensure("NotoSerifKR-Bold.otf"),
            };
            s.SerifBold = Ensure("Cinzel-Bold.ttf", s.BodyBold);
            s.SerifBlack = Ensure("Cinzel-Black.ttf", s.BodyBold);
            s.Display = Ensure("NotoSerifKR-Black.otf"); // 제목 (명조 굵게)
            s.Mono = Ensure("IBMPlexMono-Medium.ttf", s.Body);
            s.MonoBold = Ensure("IBMPlexMono-SemiBold.ttf", s.BodyBold);
            AssetDatabase.SaveAssets();
            return s;
        }

        static TMP_FontAsset Ensure(string file, TMP_FontAsset fallback = null)
        {
            string src = $"{FontDir}/{file}";
            string dst = $"{FontDir}/{Path.GetFileNameWithoutExtension(file)} SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(dst);
            if (!fa)
            {
                var font = AssetDatabase.LoadAssetAtPath<Font>(src);
                if (!font) { Debug.LogError($"[Ashen] 글꼴 파일이 없습니다: {src}"); return null; }
                Create(font);
                fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(dst);
                if (!fa) { Debug.LogError($"[Ashen] 글꼴 에셋을 만들지 못했습니다: {dst}"); return null; }
            }
            // 한글은 글자 수가 많아 아틀라스 한 장(1024)이 금방 찬다 → 꽉 차면 새 장을 쓰게 (안 그러면 □로 나옴)
            if (!fa.isMultiAtlasTexturesEnabled)
            {
                fa.isMultiAtlasTexturesEnabled = true;
                EditorUtility.SetDirty(fa);
            }
            // 지워진 글꼴을 가리키는 대체 글꼴 칸 정리
            if (fa.fallbackFontAssetTable != null && fa.fallbackFontAssetTable.RemoveAll(f => !f) > 0)
                EditorUtility.SetDirty(fa);
            if (fallback && fallback != fa)
            {
                fa.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
                if (!fa.fallbackFontAssetTable.Contains(fallback))
                {
                    fa.fallbackFontAssetTable.Add(fallback);
                    EditorUtility.SetDirty(fa);
                }
            }
            return fa;
        }

        /// TMP의 "Create > TextMeshPro > Font Asset" 메뉴와 같은 함수 (동적 SDF, 1024 아틀라스)를 부른다.
        static void Create(Font font)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("TMPro.TMP_FontAsset_CreationMenu"))
                .FirstOrDefault(t => t != null);
            var method = type?.GetMethod("CreateFontAssetFromSelectedObject", BindingFlags.NonPublic | BindingFlags.Static);
            if (method != null)
            {
                method.Invoke(null, new object[] { font, GlyphRenderMode.SDFAA });
                return;
            }
            // 내부 함수가 바뀐 경우: 공개 API로 만들고 하위 에셋을 직접 붙인다
            string path = AssetDatabase.GetAssetPath(font);
            string dst = $"{Path.GetDirectoryName(path)?.Replace('\\', '/')}/{Path.GetFileNameWithoutExtension(path)} SDF.asset";
            var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
            if (!fa) return;
            fa.name = Path.GetFileNameWithoutExtension(dst);
            AssetDatabase.CreateAsset(fa, dst);
            foreach (var tex in fa.atlasTextures) if (tex) { tex.name = fa.name + " Atlas"; AssetDatabase.AddObjectToAsset(tex, fa); }
            fa.material.name = fa.name + " Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            AssetDatabase.SaveAssets();
        }
    }
}
