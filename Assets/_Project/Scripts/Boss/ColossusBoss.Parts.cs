using UnityEngine;

namespace Ashen
{
    /// 거상 몸을 부위별로 나눈 그리기 함수 + 공개 자세(BossPose).
    /// 같은 함수를 화면 그리기(DrawBody)와 에디터 스프라이트 굽기(ColossusSpriteExporter)가 함께 쓴다.
    /// 좌표계:
    ///   몸 기준 = 원점 (640 + sx, oy)        : 후광, 굴뚝, 팔, 몸통, 균열, 어깨
    ///   발사구 기준 = 몸 기준 (s × 110, 292)  : 발사구 틀, 붉은 빛, 덮개(열리면 위로 46px)
    ///   주먹 기준 = 주먹 중심                 : 뒤 주먹, 앞 주먹
    ///   머리 기준 = (640 + sx + turn × 34, hy) : 두건 + 가면
    public partial class ColossusBoss
    {
        // ---------- 공개 자세 ----------

        /// true면 몸(후광~머리)을 벡터로 그리지 않는다. 스프라이트 리그 등 바깥 그림이 켜질 때 설정.
        /// 안개, 눈, 미사일 코어, 경고 같은 효과는 계속 벡터로 그린다.
        public bool ExternalBodyArt { get; set; }

        public BossPose GetPose() => new BossPose
        {
            Visible = !(dead && dying <= 0f),
            Dead = dead,
            Alpha = dead ? Clamp(dying / 1.6f, 0f, 1f) : 1f,
            Phase = phase,
            State = state,
            BodyPx = new Vector2(640f + sx, oy),
            HeadPx = new Vector2(640f + sx + turn * 34f, hy),
            HeadAngle = droop * 0.12f + turn * 0.16f,
            HeadScaleX = 1f - 0.1f * Mathf.Abs(turn),
            Turn = turn,
            Droop = droop,
            ArmLiftL = hl[0],
            ArmLiftR = hl[1],
            Hatch = hatch,
            CrackGlow = CrackAlpha,
            HitFlash = hitT > 0f ? hitK : 0f,
            EyeOpen = EyeOpen,
            EyePx = new Vector2(ex, ey),
            EyeRadius = EyeR,
        };

        public int FrontFistCount => ff.Count;

        public FistPose GetFrontFist(int i)
        {
            var f = ff[i];
            return new FistPose { PosPx = new Vector2(f.x, f.y), Side = f.s, Scale = f.sc, Core = f.core };
        }

        float CrackAlpha => 0.55f + 0.35f * Mathf.Sin(t * 6f);

        // ---------- 리그용 상수 ----------

        /// 팔(아래팔)이 매달린 어깨 점, 몸 기준. s = -1 왼쪽, 1 오른쪽
        public static Vector2 ArmShoulder(int s) => new Vector2(s * 415f, 305f);
        /// 아래팔 끝 (바깥 두 점의 가운데). lf = min(팔 들어 올림, 200)
        public static Vector2 ArmTip(int s, float lf) => new Vector2(s * 480f, 450f - 0.8f * lf);
        /// 뒤 주먹 중심, 몸 기준
        public static Vector2 BackFistPos(int s, float armLift) => new Vector2(s * 470f, 480f - armLift);
        /// 뒤 주먹 투명도 (팔을 높이 들면 사라짐)
        public static float BackFistAlpha(float armLift) => 1f - Clamp((armLift - 230f) / 120f, 0f, 1f);
        /// 발사구 중심, 몸 기준
        public static Vector2 HatchCenter(int s) => new Vector2(s * 110f, 292f);
        public const float HatchDoorTravel = 46f;
        /// 앞 주먹은 뒤 주먹보다 어둡게 (시판 lift -30)
        public const float FrontFistLift = -30f;

        // ---------- 부위 ----------

        static Color G(float n, float lift) => Px.Gray(Mathf.RoundToInt(Clamp(n + lift, 0f, 255f)));

        /// 부서진 후광 판 (몸 기준)
        public static void PartHalo(PolyCanvas c, float lift)
        {
            for (int i = 0; i < 12; i++)
            {
                if (i == 3 || i == 8) continue;
                float a0 = PI + i / 12f * PI + 0.03f, a1 = a0 + PI / 12f - 0.06f, r1 = 232f, r2 = 300f, cy = 205f;
                c.Poly(G(52, lift), Mathf.Cos(a0) * r1, cy + Mathf.Sin(a0) * r1, Mathf.Cos(a0) * r2, cy + Mathf.Sin(a0) * r2,
                       Mathf.Cos(a1) * r2, cy + Mathf.Sin(a1) * r2, Mathf.Cos(a1) * r1, cy + Mathf.Sin(a1) * r1);
                float am = (a0 + a1) / 2f;
                c.Circle(Mathf.Cos(am) * 266f, cy + Mathf.Sin(am) * 266f, 6f, G(26, lift));
            }
        }

        /// 굴뚝 4개 (몸 기준)
        public static void PartPipes(PolyCanvas c, float lift)
        {
            foreach (var p in Pipes)
            {
                float x0 = p[0], y0 = p[1], x1 = p[2], y1 = p[3], w = p[4];
                float a = Mathf.Atan2(y1 - y0, x1 - x0), nx = -Mathf.Sin(a) * w / 2f, ny = Mathf.Cos(a) * w / 2f;
                c.Poly(G(60, lift), x0 + nx, y0 + ny, x1 + nx, y1 + ny, x1 - nx, y1 - ny, x0 - nx, y0 - ny);
                c.Poly(G(84, lift), x0 + nx * 0.2f, y0 + ny * 0.2f, x1 + nx * 0.2f, y1 + ny * 0.2f, x1 - nx, y1 - ny, x0 - nx, y0 - ny);
                c.Save(); c.Translate(x1, y1); c.Rotate(a + PI / 2f);
                c.Ellipse(0f, 0f, w / 2f, w / 5f, 0f, G(110, lift));
                c.Ellipse(0f, 1f, w / 2f - 6f, w / 5f - 3f, 0f, G(22, lift));
                c.Restore();
            }
        }

        /// 아래팔 (몸 기준). lf가 클수록 바깥쪽이 들린다
        public static void PartForearm(PolyCanvas c, float lift, int s, float lf)
            => c.Poly(G(s < 0 ? 58 : 50, lift), s, 0f, new[] { 360f, 320f, 470f, 290f, 540f, 430f - lf, 420f, 470f - lf * 0.6f });

        /// 위팔 (몸 기준, 고정)
        public static void PartUpperArm(PolyCanvas c, float lift, int s) => c.Poly(G(s < 0 ? 74 : 66, lift), s, 0f, Arm1);

        /// 몸통 + 이음선 + 리벳 (몸 기준)
        public static void PartTorso(PolyCanvas c, float lift)
        {
            c.Poly(G(62, lift), Torso0);
            c.Poly(G(92, lift), Torso1);
            c.Poly(G(118, lift), Torso2);
            c.Poly(G(80, lift), Torso3);
            c.Poly(G(100, lift), Torso4);
            c.Poly(G(70, lift), Torso5);
            c.Line(0f, 400f, 0f, 540f, 3f, G(40, lift));
            c.Line(-120f, 450f, 120f, 450f, 3f, G(40, lift));
            c.Line(0f, 228f, -6f, 380f, 2f, G(122, lift));
            for (int i = 0; i < 7; i++) c.Circle(-170f + i * 57f, 226f + Mathf.Abs(i - 3) * 4f, 7f, G(34, lift));
        }

        /// 2페이즈 몸 균열 (몸 기준). a = 밝기
        public static void PartCracks(PolyCanvas c, float a)
        {
            var lc = new Color(245f / 255f, 245f / 255f, 245f / 255f, a);
            foreach (var l in BodyCracks)
            {
                c.Polyline(l, 9f, new Color(1f, 1f, 1f, a * 0.12f), round: true); // 은은한 빛
                c.Polyline(l, 3f, lc, round: true);
            }
        }

        /// 발사구 틀 + 검은 구멍 (발사구 기준)
        public static void PartHatchFrame(PolyCanvas c, float lift)
        {
            c.Poly(G(38, lift), -38f, -30f, 38f, -30f, 44f, 28f, -44f, 28f);
            c.Rect(-30f, -22f, 60f, 42f, Px.Hex("#050505"));
        }

        /// 열린 발사구의 붉은 빛 (발사구 기준). 시판 a = 0.25 × 열림
        public static void PartHatchGlow(PolyCanvas c, float a) => c.Rect(-30f, -22f, 60f, 42f, new Color(1f, 42f / 255f, 42f / 255f, a));

        /// 발사구 덮개, 닫힌 위치 (발사구 기준). 열리면 위로 HatchDoorTravel × 열림 만큼 올라간다
        public static void PartHatchDoor(PolyCanvas c, float lift, int s)
        {
            const float py = -22f;
            c.Poly(G(s < 0 ? 132 : 112, lift), -34f, py, 34f, py, 34f, py + 44f, -34f, py + 44f);
            c.Line(-26f, py + 15f, 26f, py + 15f, 2f, G(48, lift));
            c.Line(-26f, py + 29f, 26f, py + 29f, 2f, G(48, lift));
        }

        /// 어깨 바위 (몸 기준)
        public static void PartShoulder(PolyCanvas c, float lift, int s)
        {
            int d = s < 0 ? 12 : 0;
            c.Poly(G(70 + d, lift), s, 0f, Sh0);
            c.Poly(G(120 + d, lift), s, 0f, Sh1);
            c.Poly(G(92 + d, lift), s, 0f, Sh2);
            c.Poly(G(62 + d, lift), s, 0f, Sh3);
            c.Poly(G(104 + d, lift), s, 0f, Sh4);
            c.Poly(G(80 + d, lift), s, 0f, Sh5);
            c.Poly(G(96 + d, lift), s, 0f, Sh6);
        }

        /// 바위 주먹, 오른손 모양·배율 1 (주먹 기준)
        public static void PartKnuckles(PolyCanvas c, float lift)
        {
            c.Poly(G(74, lift), Kn0);
            c.Poly(G(104, lift), Kn1);
            for (int k = 0; k < 4; k++)
            {
                float yy = -70f + k * 42f, xx = -60f + k * 9f;
                c.Poly(G(k % 2 == 1 ? 96 : 108, lift), xx, yy, xx + 92f, yy - 8f, xx + 104f, yy + 30f, xx + 6f, yy + 38f);
                c.Poly(G(138, lift), xx, yy, xx + 92f, yy - 8f, xx + 88f, yy + 2f, xx + 4f, yy + 9f);
            }
            c.Poly(G(64, lift), Kn2);
            c.Poly(G(86, lift), Kn3);
        }

        /// 두건 + 가면 (머리 기준). 2페이즈는 금이 가고 눈구멍이 커진다
        public static void PartHead(PolyCanvas c, float lift, int phase)
        {
            c.Poly(G(80, lift), Head0);
            c.Poly(G(120, lift), Head1);
            c.Poly(G(100, lift), Head2);
            c.Ellipse(0f, 32f, 74f, 86f, 0f, G(14, lift));
            c.Poly(G(168, lift), Mask0);
            c.Poly(G(192, lift), Mask1);
            c.Poly(G(214, lift), Mask2);
            c.Polyline(MaskCrack, 2f, G(60, lift));
            if (phase == 2)
            {
                c.Polyline(P2Crack0, 2.5f, G(40, lift));
                c.Line(48f, -12f, 36f, 10f, 2.5f, G(40, lift));
                c.Polyline(P2Crack1, 2.5f, G(40, lift));
                c.Poly(G(24, lift), P2Chip);
            }
            c.Ellipse(18f, 28f, phase == 2 ? 28f : 24f, phase == 2 ? 24f : 20f, 0f, G(20, lift));
            c.Rect(-38f, 26f, 28f, 5f, G(30, lift));
            for (int i = 0; i < 6; i++) c.Rect(-30f + i * 11f, 74f, 6f, 22f + (i % 2) * 4f, G(26, lift));
        }

        // ---------- 몸 전체 (벡터) ----------

        void DrawBody(PolyCanvas c)
        {
            c.Save();
            if (dead)
            {
                c.Alpha = Clamp(dying / 1.6f, 0f, 1f);
                c.Translate(Rand(-5f, 5f), Rand(-5f, 5f));
            }
            c.Translate(640f + sx, oy);

            PartHalo(c, lift);
            PartPipes(c, lift);
            for (int s = -1; s <= 1; s += 2)
            {
                PartForearm(c, lift, s, Mathf.Min(hl[s < 0 ? 0 : 1], 200f));
                PartUpperArm(c, lift, s);
            }
            PartTorso(c, lift);
            if (phase == 2)
            {
                PartCracks(c, CrackAlpha);
                // 가슴 미사일 발사구: 닫힌 장갑판 → 열리면 검은 구멍
                for (int s = -1; s <= 1; s += 2)
                {
                    var h = HatchCenter(s);
                    c.Save(); c.Translate(h.x, h.y);
                    PartHatchFrame(c, lift);
                    if (hatch > 0.05f) PartHatchGlow(c, 0.25f * hatch);
                    c.Translate(0f, -hatch * HatchDoorTravel);
                    PartHatchDoor(c, lift, s);
                    c.Restore();
                }
            }
            for (int s = -1; s <= 1; s += 2) PartShoulder(c, lift, s);
            // 주먹 (뒤)
            for (int s = -1; s <= 1; s += 2)
            {
                float a = BackFistAlpha(hl[s < 0 ? 0 : 1]);
                if (a <= 0f) continue;
                var p = BackFistPos(s, hl[s < 0 ? 0 : 1]);
                c.Save(); c.Alpha *= a;
                Knuckles(c, s, p.x, p.y, 1f);
                c.Restore();
            }
            // 머리 (몸 기준에서 oy를 빼 hy 절대 높이로)
            c.Save();
            c.Translate(turn * 34f, hy - oy); c.Rotate(droop * 0.12f + turn * 0.16f); c.Scale(1f - 0.1f * Mathf.Abs(turn), 1f);
            PartHead(c, lift, phase);
            c.Restore();
            c.Restore();
        }
    }
}
