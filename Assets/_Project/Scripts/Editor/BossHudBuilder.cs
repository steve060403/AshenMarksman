using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Ashen.EditorTools
{
    /// 보스전 UGUI 화면을 만든다 (BossSceneBuilder가 부름).
    /// 좌표는 시판 캔버스 그대로 1280x720, 왼쪽 위 기준 px. 글자는 (x, 기준선 y) 지점에 크기 0인 사각형을 두고
    /// TMP Baseline 정렬로 시판 fillText와 같은 위치에 맞춘다.
    /// 만든 뒤에는 Hierarchy에서 자유롭게 옮기거나 고쳐도 된다 (BossHudView는 연결된 칸만 갱신).
    public static class BossHudBuilder
    {
        static HudFonts.Set F;
        static Color C(string hex) => Px.Hex(hex);

        enum Align { Left, Center, Right }

        public static BossHudView Build(Camera cam, BossFightGame game, PlayerStatsSO stats, ScreenFlash flash, HudFonts.Set fonts)
        {
            F = fonts;

            // ---------- EventSystem (새 입력 시스템) ----------
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // ---------- Canvas: 카메라 화면 영역(16:9 레터박스 안)에 맞춤 ----------
            var cgo = new GameObject("HUD Canvas", typeof(RectTransform));
            var canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
            canvas.sortingOrder = 500;
            canvas.vertexColorAlwaysGammaSpace = true; // 시판 색(sRGB)을 그대로
            var scaler = cgo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            cgo.AddComponent<GraphicRaycaster>();
            var root = cgo.transform;

            var view = cgo.AddComponent<BossHudView>();
            view.game = game;
            view.stats = stats;
            view.cam = cam;

            // ---------- 화면 번쩍임 (HUD 아래) ----------
            var flashImg = Img(Stretch(root, "Flash"), new Color(1f, 1f, 1f, 0f));
            if (flash) flash.Target = flashImg;

            BuildHud(root, view);
            BuildIntro(root, view);
            BuildStart(root, view);
            BuildEnd(root, view);
            BuildDevButtons(root, view);
            return view;
        }

        // ================= HUD (시판 drawHUD) =================

        static void BuildHud(Transform root, BossHudView v)
        {
            var hud = Stretch(root, "HUD");
            v.hudRoot = hud.gameObject;
            Color txt = C("#f2f2f2");

            Txt(hud, "HP", "HP", F.SerifBlack, 32, txt, 22, 54, Align.Left);
            var god = Img(Node(hud, "GodBadge", 130, 104, 84, 16), txt);
            Txt(god.transform, "Label", "무적 테스트", F.MonoBold, 12, Color.black, 6, 12, Align.Left);
            v.godBadge = god.gameObject;
            v.hpFill = Bar(hud, "HpBar", 82, 30, 480, 13, Px.HudRed, out _);

            Txt(hud, "StaminaLabel", "STAMINA", F.SerifBold, 13, txt, 64, 66, Align.Left);
            v.staminaFill = Bar(hud, "StaminaBar", 146, 56, 360, 6, C("#f0f0f0"), out _);
            v.staminaFillGraphic = v.staminaFill.GetComponent<Graphic>();

            v.awakenLabel = Txt(hud, "AwakenLabel", "AWAKEN", F.SerifBold, 13, txt, 64, 90, Align.Left);
            v.awakenFill = Bar(hud, "AwakenBar", 146, 82, 200, 6, Px.Red, out var awBar);
            v.awakenBar = awBar;
            v.awakenInfo = Txt(hud, "AwakenInfo", "×1.5  5.0s", F.Mono, 13, Px.Red, 358, 90, Align.Left);
            v.awakenStatus = Txt(hud, "AwakenStatus", "준비 [F]", F.Mono, 13, txt, 146, 90, Align.Left);

            // 탄약: 기울어진 총알 아이콘 + 숫자 + 장전 바
            var bullet = new List<Vector2> { new(-2, -14), new(0, -19), new(2, -14), new(2, 8), new(-2, 8) };
            Shape(hud, "AmmoIcon", C("#e8e8e8"), Rotate(bullet, 590, 40, -0.75f));
            v.ammoText = Txt(hud, "Ammo", "× 8/8", F.Mono, 22, C("#d8d8d8"), 608, 48, Align.Left);
            v.reloadFill = Bar(hud, "ReloadBar", 610, 58, 90, 3, Color.white, out var reloadBar);
            v.reloadBar = reloadBar;

            Txt(hud, "TimeLabel", "TIME", F.SerifBold, 13, C("#bdbdbd"), 22, 116, Align.Left);
            v.timeText = Txt(hud, "Time", "0.0s", F.Mono, 14, C("#bdbdbd"), 70, 116, Align.Left);

            // 패턴 안내 (우상단)
            v.patternTitle = Txt(hud, "PatternTitle", "탄막", F.Display, 24, txt, 1256, 72, Align.Right);
            v.patternSub = Txt(hud, "PatternSub", "붉은 눈을 노려라", F.Body, 13, C("#b5b5b5"), 1256, 94, Align.Right);
            var pBar = Img(Node(hud, "PatternBar", 956, 104, 300, 3), C("#2a2a2a"));
            var pFill = Img(Stretch(pBar.transform, "Fill"), Color.white);
            v.patternBar = pBar.gameObject;
            v.patternFill = pFill.rectTransform;

            // 보스 바 (하단)
            const float bx = 330, bw = 680, by = 682;
            Shape(hud, "BossBarFrame", C("#050505"), new List<Vector2> { new(bx - 14, by + 7), new(bx, by - 6), new(bx + bw, by - 6), new(bx + bw + 16, by + 7), new(bx + bw, by + 20), new(bx, by + 20) });
            for (int i = 1; i < 5; i++)
            {
                float x = bx + bw * i / 5f;
                Shape(hud, "BossBarNotch" + i, C("#050505"), new List<Vector2> { new(x - 9, by - 6), new(x, by - 16), new(x + 9, by - 6), new(x + 9, by + 20), new(x, by + 30), new(x - 9, by + 20) });
            }
            var track = Node(hud, "BossBarTrack", bx, by, bw, 14);
            v.bossLagFill = FillStretch(Img(Stretch(track, "Lag"), C("#3a1416")).rectTransform);
            var hpImg = Img(Stretch(track, "Hp"), Px.HudRed);
            v.bossHpFill = FillStretch(hpImg.rectTransform);
            var shine = Img(Stretch(hpImg.transform, "Shine"), new Color(1f, 1f, 1f, 0.2f)).rectTransform;
            TopStrip(shine, 3f);
            v.phaseMarker = Img(Node(hud, "PhaseMarker", bx + bw * ColossusBoss.P2HP / ColossusBoss.BMAX - 1.5f, by - 4, 3, 22), C("#e8e8e8"));
            // 보스 아이콘
            float ix = bx - 34, iy = by + 6;
            Ellipse(hud, "BossIconBg", ix, iy, 24, 24, C("#050505"));
            Shape(hud, "BossIconHead", C("#9a9a9a"), new List<Vector2> { new(ix - 15, iy + 12), new(ix - 13, iy - 6), new(ix, iy - 18), new(ix + 13, iy - 6), new(ix + 15, iy + 12) });
            Ellipse(hud, "BossIconFace", ix, iy + 4, 9, 10, C("#111111"));
            Ellipse(hud, "BossIconEye", ix + 3, iy + 2, 3, 3, Px.HudRed);
            v.bossName = Txt(hud, "BossName", "THE ASHEN COLOSSUS · PHASE I", F.SerifBold, 12, C("#8a8a8a"), bx + bw / 2, by - 12, Align.Center);
            Txt(hud, "Controls", "A/D 이동 · W 점프 · Shift 대시 · R 장전 · F 각성", F.Mono, 11, C("#5a5a5a"), 22, 712, Align.Left);

            // 플릭 코어 번호 (위치는 매 프레임 BossHudView가 옮김)
            v.flickLabels = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                v.flickLabels[i] = Txt(hud, "FlickLabel" + (i + 1), (i + 1).ToString(), F.SerifBold, 13, Color.white, 0, 0, Align.Center);
                v.flickLabels[i].gameObject.SetActive(false);
            }
        }

        // ================= 등장 연출 (시판 drawIntro) =================

        static void BuildIntro(Transform root, BossHudView v)
        {
            var intro = Stretch(root, "Intro");
            v.introRoot = intro.gameObject;
            intro.gameObject.SetActive(false);

            v.barTop = Img(Node(intro, "BarTop", 0, 0, 1280, 0), Color.black).rectTransform;
            var bottom = Img(Node(intro, "BarBottom", 0, 720, 1280, 0), Color.black).rectTransform;
            bottom.pivot = new Vector2(0f, 0f); // 아래에서 위로 자람
            bottom.anchoredPosition = new Vector2(0f, -720f);
            v.barBottom = bottom;

            const float cx = 640, cy = 432; // 시판 translate(W/2, H*.6)
            var card = Stretch(intro, "TitleCard");
            var group = card.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            v.titleCard = group;

            var band = Node(card, "Band", cx - 560, cy - 100, 1120, 180).gameObject.AddComponent<UIShape>();
            band.ShapeKind = UIShape.Kind.HorizontalGradient;
            band.SetGradient(Grad((0f, 0f), (0.5f, 0.72f), (1f, 0f)));
            band.raycastTarget = false;

            Txt(card, "Epithet", "재의 성소를 지키는 이름 없는 거신", F.Body, 17, C("#a6a6a6"), cx, cy - 62, Align.Center);
            var scale = Node(card, "TitleScale", cx, cy, 0, 0);
            v.titleScale = scale;
            Txt(scale, "Title", "잿빛 거상", F.Display, 104, C("#f5f5f5"), 0, 26, Align.Center);

            var ll = Img(Node(card, "LineLeft", cx - 180, cy + 55, 0, 1.5f), C("#e8e8e8")).rectTransform;
            ll.pivot = new Vector2(1f, 1f); // 오른쪽 끝 고정, 왼쪽으로 자람
            v.lineLeft = ll;
            v.lineRight = Img(Node(card, "LineRight", cx + 180, cy + 55, 0, 1.5f), C("#e8e8e8")).rectTransform;
            Shape(card, "Diamond", Px.Red, new List<Vector2> { new(cx, cy + 40), new(cx + 5, cy + 45), new(cx, cy + 50), new(cx - 5, cy + 45) });
            var en = Txt(card, "Name", "THE ASHEN COLOSSUS", F.SerifBold, 20, C("#d8d8d8"), cx, cy + 72, Align.Center);
            en.characterSpacing = 30f; // 시판 letterSpacing 6px (20px 글자의 0.3em)

            v.skipHint = Txt(intro, "SkipHint", "클릭 또는 아무 키: 건너뛰기", F.Mono, 12, new Color(200 / 255f, 200 / 255f, 200 / 255f, 0.6f), 1256, 692, Align.Right).gameObject;
        }

        // ================= 시작 / 종료 화면 (시판 .ov) =================

        static RectTransform Overlay(Transform root, string name)
        {
            var rt = Stretch(root, name);
            var bg = rt.gameObject.AddComponent<UIShape>();
            bg.ShapeKind = UIShape.Kind.RadialGradient;
            // radial-gradient(ellipse at center, #000b 0%, #000e 75%): 모서리까지 거리의 75%에서 끝 색
            bg.RadialEnd = 0.75f * Mathf.Sqrt(2f);
            bg.SetGradient(Grad((0f, 0xbb / 255f), (1f, 0xee / 255f)));
            bg.raycastTarget = true; // 뒤의 세계로 클릭이 가지 않게
            return rt;
        }

        static void BuildStart(Transform root, BossHudView v)
        {
            var ov = Overlay(root, "StartOverlay");
            v.startOverlay = ov.gameObject;
            Txt(ov, "Title", "잿빛 <color=#FF2A2A>표적</color>", F.Display, 72, C("#ededed"), 640, 262, Align.Center);
            Txt(ov, "Lead", "홀 끝을 가득 메운 잿빛 거상. 붉게 빛나는 약점만 정확히 꿰뚫어라.", F.Body, 15, C("#8a8a8a"), 640, 303, Align.Center);
            string[,] keys =
            {
                { "A / D", "좌우 이동" }, { "W / Space", "점프" }, { "Shift", "대시 (스태미나 소모, 짧은 무적)" },
                { "마우스", "조준 · 좌클릭(홀드) 사격" }, { "R", "장전 (탄창 8발, 비면 자동 장전)" },
                { "F", "각성: 5초간 피해 1.5배 + 즉시 재장전 (스태미나 소모)" },
            };
            for (int i = 0; i < keys.GetLength(0); i++)
            {
                float y = 336 + i * 19.5f;
                Txt(ov, "Key" + i, keys[i, 0], F.MonoBold, 13, C("#ededed"), 444, y, Align.Left);
                Txt(ov, "KeyDesc" + i, keys[i, 1], F.Mono, 13, C("#bdbdbd"), 534, y, Align.Left);
            }
            v.startButton = BigButton(ov, "StartButton", "출격", 451, 112);
        }

        static void BuildEnd(Transform root, BossHudView v)
        {
            var ov = Overlay(root, "EndOverlay");
            v.endOverlay = ov.gameObject;
            ov.gameObject.SetActive(false);
            v.endTitle = Txt(ov, "Title", "격파 <color=#FF2A2A>완료</color>", F.Display, 72, C("#ededed"), 640, 292, Align.Center);
            v.endSub = Txt(ov, "Sub", "", F.Body, 15, C("#8a8a8a"), 640, 333, Align.Center);
            v.endStat = Txt(ov, "Stat", "", F.MonoBold, 13, C("#ededed"), 640, 364, Align.Center);
            v.retryButton = BigButton(ov, "RetryButton", "다시 시작", 384, 165);
        }

        /// 시판 .go 버튼: 밝은 바탕, 검은 Black Han Sans 22px, 마우스 올리면 흰색
        static Button BigButton(Transform parent, string name, string label, float top, float width)
        {
            var img = Img(Node(parent, name, 640 - width / 2, top, width, 50), Color.white);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = C("#ededed");
            cb.highlightedColor = Color.white;
            cb.selectedColor = C("#ededed");
            cb.pressedColor = C("#d0d0d0");
            cb.fadeDuration = 0.05f;
            b.colors = cb;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            Txt(img.transform, "Label", label, F.Display, 22, Color.black, width / 2, 33, Align.Center);
            return b;
        }

        // ================= 테스트 버튼 (시판 .corner) =================

        static void BuildDevButtons(Transform root, BossHudView v)
        {
            var row = Corner(root, "DevButtons", new Vector2(1f, 1f), new Vector2(-8f, -8f));
            v.devButtons = new Button[BossHudView.DevCmds.Length];
            for (int i = 0; i < BossHudView.DevCmds.Length; i++)
                v.devButtons[i] = SmallButton(row, BossHudView.DevCmds[i].label).Button;

            var br = Corner(root, "GodButton", new Vector2(1f, 0f), new Vector2(-8f, 8f));
            v.godButton = SmallButton(br, "무적 OFF");
        }

        static RectTransform Corner(Transform root, string name, Vector2 corner, Vector2 offset)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.anchoredPosition = offset;
            var row = go.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 4f;
            row.childAlignment = corner.y > 0.5f ? TextAnchor.UpperRight : TextAnchor.LowerRight;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            var fit = go.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        static HudButton SmallButton(Transform parent, string label)
        {
            var go = new GameObject(label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var border = go.AddComponent<Image>();
            border.raycastTarget = true;
            var b = go.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var pad = go.AddComponent<HorizontalLayoutGroup>();
            pad.padding = new RectOffset(8, 8, 6, 6);
            pad.childControlWidth = pad.childControlHeight = true;
            pad.childForceExpandWidth = pad.childForceExpandHeight = false;

            var fill = Img(Stretch(go.transform, "Fill"), Color.black);
            fill.rectTransform.offsetMin = new Vector2(1f, 1f);
            fill.rectTransform.offsetMax = new Vector2(-1f, -1f);
            fill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            var lgo = new GameObject("Label", typeof(RectTransform));
            lgo.transform.SetParent(go.transform, false);
            var t = lgo.AddComponent<TextMeshProUGUI>();
            if (F.MonoBold) t.font = F.MonoBold;
            t.fontSize = 10f;
            t.text = label;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;

            var hb = go.AddComponent<HudButton>();
            hb.Bind(border, fill, t);
            return hb;
        }

        // ================= 도우미 =================

        /// 부모의 왼쪽 위 기준 (x, y) px, 크기 (w, h)
        static RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static RectTransform Stretch(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static Image Img(RectTransform rt, Color c)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        /// 채움 막대: 왼쪽에서 anchorMax.x 만큼 (BossHudView가 바꿈)
        static RectTransform FillStretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        static void TopStrip(RectTransform rt, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(0f, -h);
            rt.offsetMax = Vector2.zero;
        }

        /// 시판 bar(x, y, w, h, k, col): 검은 테두리(2px) + 채움 + 위쪽 2px 밝은 줄. 채움 RectTransform을 돌려준다
        static RectTransform Bar(Transform parent, string name, float x, float y, float w, float h, Color col, out GameObject barRoot)
        {
            var bg = Img(Node(parent, name, x - 2, y - 2, w + 4, h + 4), C("#0d0d0d"));
            barRoot = bg.gameObject;
            var track = Node(bg.transform, "Track", 2, 2, w, h);
            var fill = Img(Stretch(track, "Fill"), col);
            var shine = Img(Stretch(fill.transform, "Shine"), new Color(1f, 1f, 1f, 0.22f)).rectTransform;
            TopStrip(shine, 2f);
            return FillStretch(fill.rectTransform);
        }

        static TMP_Text Txt(Transform parent, string name, string text, TMP_FontAsset font, float size, Color col, float x, float baseline, Align align)
        {
            var rt = Node(parent, name, x, baseline, 0, 0);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.fontSize = size;
            t.color = col;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = align == Align.Left ? TextAlignmentOptions.BaselineLeft
                        : align == Align.Right ? TextAlignmentOptions.BaselineRight
                        : TextAlignmentOptions.Baseline;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        static UIShape Shape(Transform parent, string name, Color col, List<Vector2> pts)
        {
            var s = Stretch(parent, name).gameObject.AddComponent<UIShape>();
            s.ShapeKind = UIShape.Kind.Polygon;
            s.color = col;
            s.raycastTarget = false;
            s.SetPoints(pts);
            return s;
        }

        static UIShape Ellipse(Transform parent, string name, float x, float y, float rx, float ry, Color col)
        {
            var s = Node(parent, name, x - rx, y - ry, rx * 2, ry * 2).gameObject.AddComponent<UIShape>();
            s.ShapeKind = UIShape.Kind.Ellipse;
            s.color = col;
            s.raycastTarget = false;
            return s;
        }

        static List<Vector2> Rotate(List<Vector2> pts, float tx, float ty, float rot)
        {
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            var r = new List<Vector2>(pts.Count);
            foreach (var p in pts) r.Add(new Vector2(tx + p.x * cs - p.y * sn, ty + p.x * sn + p.y * cs));
            return r;
        }

        /// 검은색 알파 그라데이션 (위치, 알파)
        static Gradient Grad(params (float t, float a)[] keys)
        {
            var g = new Gradient();
            var ak = new GradientAlphaKey[keys.Length];
            for (int i = 0; i < keys.Length; i++) ak[i] = new GradientAlphaKey(keys[i].a, keys[i].t);
            g.SetKeys(new[] { new GradientColorKey(Color.black, 0f), new GradientColorKey(Color.black, 1f) }, ak);
            return g;
        }
    }
}
