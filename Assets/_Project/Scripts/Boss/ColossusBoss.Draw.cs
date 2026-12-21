using UnityEngine;

namespace Ashen
{
    /// 그리기 (시판 drawColossus / drawHandWarn / drawMissileWarn / drawWaves / drawPatterns / drawFF / drawMissiles / 탄막).
    /// 그림자 블러(글로우)는 후처리 없이 옅은 방사형 원으로만 흉내 낸다.
    public partial class ColossusBoss
    {
        [Header("그리기 층 (PolyCanvas)")]
        [SerializeField] PolyCanvas bodyLayer;    // 거상 몸, 안개, 눈
        [SerializeField] PolyCanvas warnLayer;    // 바닥 경고, 충격파, 패턴(코어·레이저)
        [SerializeField] PolyCanvas fistLayer;    // 앞쪽 거대 주먹 (플레이어 위)
        [SerializeField] PolyCanvas missileLayer; // 미사일
        [SerializeField] PolyCanvas bulletLayer;  // 탄막, 낙석

        float lift;
        Color Sh(float n) => Px.Gray(Mathf.RoundToInt(Clamp(n + lift, 0f, 255f)));
        static Color Wa(float a) => new Color(1f, 1f, 1f, a);
        static Color Ba(float a) => new Color(0f, 0f, 0f, a);
        /// 시판 frameN%4<2 (60fps 기준 깜빡임)
        static bool Blink => Mathf.Repeat(Time.unscaledTime * 15f, 1f) < 0.5f;

        void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                FindPlayer();
                Pose(0f);
            }
            if (bodyLayer) { bodyLayer.Begin(); DrawColossus(bodyLayer); bodyLayer.End(); }
            if (warnLayer)
            {
                warnLayer.Begin();
                DrawHandWarn(warnLayer); DrawMissileWarn(warnLayer); DrawWaves(warnLayer); DrawPatterns(warnLayer);
                warnLayer.End();
            }
            if (fistLayer) { fistLayer.Begin(); DrawFF(fistLayer); fistLayer.End(); }
            if (missileLayer) { missileLayer.Begin(); DrawMissiles(missileLayer); missileLayer.End(); }
            if (bulletLayer) { bulletLayer.Begin(); DrawBullets(bulletLayer); bulletLayer.End(); }
        }

        // ---------- 모양 데이터 (시판 좌표 그대로) ----------

        static readonly float[] Torso0 = { -200, 210, 200, 210, 270, 330, 235, 470, 125, 566, -125, 566, -235, 470, -270, 330 };
        static readonly float[] Torso1 = { -198, 214, -8, 226, -18, 362, -150, 384, -258, 332 };
        static readonly float[] Torso2 = { -198, 214, -8, 226, -30, 262, -190, 250 };
        static readonly float[] Torso3 = { 198, 214, 8, 226, 18, 362, 150, 384, 258, 332 };
        static readonly float[] Torso4 = { 198, 214, 8, 226, 30, 262, 190, 250 };
        static readonly float[] Torso5 = { -140, 396, 140, 396, 112, 500, 0, 546, -112, 500 };
        static readonly float[] Arm1 = { 360, 320, 470, 290, 450, 360, 380, 380 };
        static readonly float[] Sh0 = { 200, 190, 300, 150, 420, 200, 452, 300, 392, 372, 250, 352 };
        static readonly float[] Sh1 = { 200, 190, 300, 150, 420, 200, 330, 242 };
        static readonly float[] Sh2 = { 330, 242, 420, 200, 452, 300, 362, 322 };
        static readonly float[] Sh3 = { 250, 352, 330, 242, 362, 322, 392, 372 };
        static readonly float[] Sh4 = { 255, 172, 292, 92, 332, 166 };
        static readonly float[] Sh5 = { 292, 92, 332, 166, 310, 170 };
        static readonly float[] Sh6 = { 332, 182, 384, 118, 398, 204 };
        static readonly float[] Kn0 = { -95, -75, 60, -98, 112, -10, 92, 88, -55, 104, -118, 22 };
        static readonly float[] Kn1 = { -95, -75, 60, -98, 30, -40, -80, -20 };
        static readonly float[] Kn2 = { -118, 22, -80, -20, -50, 40, -70, 96 };
        static readonly float[] Kn3 = { 60, -98, 112, -10, 130, -50, 96, -104 };
        static readonly float[] Head0 = { -122, 70, -106, -40, -42, -96, 0, -112, 42, -96, 106, -40, 122, 70, 72, 132, -72, 132 };
        static readonly float[] Head1 = { -106, -40, -42, -96, 0, -112, 0, -42, -72, 0 };
        static readonly float[] Head2 = { 106, -40, 42, -96, 0, -112, 0, -42, 72, 0 };
        static readonly float[] Mask0 = { -56, -18, 56, -18, 62, 40, 36, 100, 0, 116, -36, 100, -62, 40 };
        static readonly float[] Mask1 = { -56, -18, 0, -18, 0, 116, -36, 100, -62, 40 };
        static readonly float[] Mask2 = { -56, -18, 56, -18, 52, -6, -52, -6 };
        static readonly float[] MaskCrack = { -4, -18, -12, 10, -2, 30, -10, 58 };
        static readonly float[] P2Crack0 = { -50, -14, -30, 20, -44, 50, -26, 90 };
        static readonly float[] P2Crack1 = { 50, 46, 30, 70, 34, 96 };
        static readonly float[] P2Chip = { -56, -18, -30, -18, -44, 10 };
        static readonly float[][] BodyCracks =
        {
            new float[] { -150, 250, -110, 300, -140, 340, -90, 400, -110, 450 },
            new float[] { 120, 240, 80, 290, 130, 330, 95, 390 },
            new float[] { -30, 410, 10, 450, -15, 500, 20, 540 },
            new float[] { 200, 300, 160, 350, 190, 410 },
        };
        static readonly float[] Buf = new float[16];

        static float[] Off(float[] src, float dy)
        {
            var r = new float[src.Length];
            for (int i = 0; i < src.Length; i += 2) { r[i] = src[i]; r[i + 1] = src[i + 1] + dy; }
            return r;
        }

        // ---------- 거상 ----------

        void DrawColossus(PolyCanvas c)
        {
            if (dead && dying <= 0f) return;
            float bx = 640f + sx;
            lift = hitT > 0f ? 45f * hitK : 0f;
            c.Save();
            if (dead)
            {
                c.Alpha = Clamp(dying / 1.6f, 0f, 1f);
                c.Translate(Rand(-5f, 5f), Rand(-5f, 5f));
            }
            c.Translate(bx, 0f);

            // 부서진 후광 판
            for (int i = 0; i < 12; i++)
            {
                if (i == 3 || i == 8) continue;
                float a0 = PI + i / 12f * PI + 0.03f, a1 = a0 + PI / 12f - 0.06f, r1 = 232f, r2 = 300f, cy = 205f + oy;
                c.Poly(Sh(52), Mathf.Cos(a0) * r1, cy + Mathf.Sin(a0) * r1, Mathf.Cos(a0) * r2, cy + Mathf.Sin(a0) * r2,
                       Mathf.Cos(a1) * r2, cy + Mathf.Sin(a1) * r2, Mathf.Cos(a1) * r1, cy + Mathf.Sin(a1) * r1);
                float am = (a0 + a1) / 2f;
                c.Circle(Mathf.Cos(am) * 266f, cy + Mathf.Sin(am) * 266f, 6f, Sh(26));
            }
            // 굴뚝
            foreach (var p in Pipes)
            {
                float x0 = p[0], y0 = p[1], x1 = p[2], y1 = p[3], w = p[4];
                float a = Mathf.Atan2(y1 - y0, x1 - x0), nx = -Mathf.Sin(a) * w / 2f, ny = Mathf.Cos(a) * w / 2f;
                c.Poly(Sh(60), x0 + nx, y0 + ny + oy, x1 + nx, y1 + ny + oy, x1 - nx, y1 - ny + oy, x0 - nx, y0 - ny + oy);
                c.Poly(Sh(84), x0 + nx * 0.2f, y0 + ny * 0.2f + oy, x1 + nx * 0.2f, y1 + ny * 0.2f + oy, x1 - nx, y1 - ny + oy, x0 - nx, y0 - ny + oy);
                c.Save(); c.Translate(x1, y1 + oy); c.Rotate(a + PI / 2f);
                c.Ellipse(0f, 0f, w / 2f, w / 5f, 0f, Sh(110));
                c.Ellipse(0f, 1f, w / 2f - 6f, w / 5f - 3f, 0f, Sh(22));
                c.Restore();
            }
            // 팔 (뒤)
            for (int s = -1; s <= 1; s += 2)
            {
                float lf = Mathf.Min(hl[s < 0 ? 0 : 1], 200f);
                c.Poly(Sh(s < 0 ? 58 : 50), s, oy, new[] { 360f, 320f, 470f, 290f, 540f, 430f - lf, 420f, 470f - lf * 0.6f });
                c.Poly(Sh(s < 0 ? 74 : 66), s, oy, Arm1);
            }
            // 몸통
            c.Poly(Sh(62), 1f, oy, Torso0);
            c.Poly(Sh(92), 1f, oy, Torso1);
            c.Poly(Sh(118), 1f, oy, Torso2);
            c.Poly(Sh(80), 1f, oy, Torso3);
            c.Poly(Sh(100), 1f, oy, Torso4);
            c.Poly(Sh(70), 1f, oy, Torso5);
            c.Line(0f, 400f + oy, 0f, 540f + oy, 3f, Sh(40));
            c.Line(-120f, 450f + oy, 120f, 450f + oy, 3f, Sh(40));
            c.Line(0f, 228f + oy, -6f, 380f + oy, 2f, Sh(122));
            for (int i = 0; i < 7; i++) c.Circle(-170f + i * 57f, 226f + oy + Mathf.Abs(i - 3) * 4f, 7f, Sh(34));
            if (phase == 2)
            {
                var lc = new Color(245f / 255f, 245f / 255f, 245f / 255f, 0.55f + 0.35f * Mathf.Sin(t * 6f));
                foreach (var l in BodyCracks)
                {
                    var pts = Off(l, oy);
                    c.Polyline(pts, 9f, new Color(1f, 1f, 1f, lc.a * 0.12f), round: true); // 은은한 빛
                    c.Polyline(pts, 3f, lc, round: true);
                }
            }
            // 가슴 미사일 발사구 (2페이즈): 닫힌 장갑판 → 열리면 검은 구멍
            if (phase == 2)
                for (int s = -1; s <= 1; s += 2)
                {
                    float hx = s * 110f, hyy = 292f + oy, o = hatch;
                    c.Poly(Sh(38), hx - 38f, hyy - 30f, hx + 38f, hyy - 30f, hx + 44f, hyy + 28f, hx - 44f, hyy + 28f);
                    c.Rect(hx - 30f, hyy - 22f, 60f, 42f, Px.Hex("#050505"));
                    if (o > 0.05f) c.Rect(hx - 30f, hyy - 22f, 60f, 42f, new Color(1f, 42f / 255f, 42f / 255f, 0.25f * o));
                    float py = hyy - 22f - o * 46f;
                    c.Poly(Sh(s < 0 ? 132 : 112), hx - 34f, py, hx + 34f, py, hx + 34f, py + 44f, hx - 34f, py + 44f);
                    c.Line(hx - 26f, py + 15f, hx + 26f, py + 15f, 2f, Sh(48));
                    c.Line(hx - 26f, py + 29f, hx + 26f, py + 29f, 2f, Sh(48));
                }
            // 어깨 바위
            for (int s = -1; s <= 1; s += 2)
            {
                int d = s < 0 ? 12 : 0;
                c.Poly(Sh(70 + d), s, oy, Sh0);
                c.Poly(Sh(120 + d), s, oy, Sh1);
                c.Poly(Sh(92 + d), s, oy, Sh2);
                c.Poly(Sh(62 + d), s, oy, Sh3);
                c.Poly(Sh(104 + d), s, oy, Sh4);
                c.Poly(Sh(80 + d), s, oy, Sh5);
                c.Poly(Sh(96 + d), s, oy, Sh6);
            }
            // 주먹 (뒤)
            for (int s = -1; s <= 1; s += 2)
            {
                int i = s < 0 ? 0 : 1;
                float a = 1f - Clamp((hl[i] - 230f) / 120f, 0f, 1f);
                if (a <= 0f) continue;
                c.Save(); c.Alpha *= a;
                Knuckles(c, s, s * 470f, 480f + oy - hl[i], 1f);
                c.Restore();
            }
            // 머리: 두건 + 가면
            float tilt = droop * 0.12f, tu = turn;
            c.Save();
            c.Translate(tu * 34f, hy); c.Rotate(tilt + tu * 0.16f); c.Scale(1f - 0.1f * Mathf.Abs(tu), 1f);
            c.Poly(Sh(80), Head0);
            c.Poly(Sh(120), Head1);
            c.Poly(Sh(100), Head2);
            c.Ellipse(0f, 32f, 74f, 86f, 0f, Sh(14));
            c.Poly(Sh(168), Mask0);
            c.Poly(Sh(192), Mask1);
            c.Poly(Sh(214), Mask2);
            c.Polyline(MaskCrack, 2f, Sh(60));
            if (phase == 2)
            {
                c.Polyline(P2Crack0, 2.5f, Sh(40));
                c.Line(48f, -12f, 36f, 10f, 2.5f, Sh(40));
                c.Polyline(P2Crack1, 2.5f, Sh(40));
                c.Poly(Sh(24), P2Chip);
            }
            c.Ellipse(18f, 28f, phase == 2 ? 28f : 24f, phase == 2 ? 24f : 20f, 0f, Sh(20));
            c.Rect(-38f, 26f, 28f, 5f, Sh(30));
            for (int i = 0; i < 6; i++) c.Rect(-30f + i * 11f, 74f, 6f, 22f + (i % 2) * 4f, Sh(26));
            c.Restore();
            c.Restore();

            // 하단 안개로 거상이 뒤로 물러나 보이게
            c.GradientRect(0f, 250f, W, Px.FT - 250f, 1, 6,
                (x, y) => new Color(16f / 255f, 16f / 255f, 16f / 255f, 0.55f * Clamp((y - 250f) / (Px.FT - 250f), 0f, 1f)));
            lift = 0f;

            if (state == BossState.Missile && hatch > 0.6f && !dead)
                for (int s = -1; s <= 1; s += 2)
                {
                    var h = HatchPos(s);
                    DrawCore(c, h.x, h.y, 15f, clock * 4f + s);
                }

            // 약점: 붉은 눈
            if (EyeOpen)
            {
                float r = EyeR;
                c.Glow(ex, ey, r * 2.6f, new Color(1f, 42f / 255f, 42f / 255f, 0.45f));
                c.Circle(ex, ey, r, Px.Red);
                float a = Mathf.Atan2(PY - 40f - ey, PX - ex);
                c.Ellipse(ex + Mathf.Cos(a) * r * 0.35f, ey + Mathf.Sin(a) * r * 0.35f, r * 0.22f, r * 0.7f, 0f, Color.black);
                c.Ring(ex, ey, r + 7f + Mathf.Sin(clock * 8f) * 2f, 1.5f, new Color(1f, 42f / 255f, 42f / 255f, 0.5f));
            }
            else if (!dead) c.Circle(ex, ey, 5f, Px.Hex("#d8d8d8"));
        }

        /// 시판 knuckles(s, x, y, scale): 바위 주먹
        void Knuckles(PolyCanvas c, float s, float x, float y, float scale)
        {
            c.Save();
            c.Translate(x, y); c.Scale(s * scale, scale);
            c.Poly(Sh(74), Kn0);
            c.Poly(Sh(104), Kn1);
            for (int k = 0; k < 4; k++)
            {
                float yy = -70f + k * 42f, xx = -60f + k * 9f;
                c.Poly(Sh(k % 2 == 1 ? 96 : 108), xx, yy, xx + 92f, yy - 8f, xx + 104f, yy + 30f, xx + 6f, yy + 38f);
                c.Poly(Sh(138), xx, yy, xx + 92f, yy - 8f, xx + 88f, yy + 2f, xx + 4f, yy + 9f);
            }
            c.Poly(Sh(64), Kn2);
            c.Poly(Sh(86), Kn3);
            c.Restore();
        }

        /// 시판 drawCore: 회전하는 붉은 마름모 + 흰 점 + 테두리
        static void DrawCore(PolyCanvas c, float x, float y, float r, float k)
        {
            if (r <= 0f) return;
            var red = Px.Red;
            c.Glow(x, y, r * 2.4f, new Color(red.r, red.g, red.b, 0.4f));
            for (int i = 0; i < 4; i++)
            {
                float a = k + i * 1.5708f;
                Buf[i * 2] = x + Mathf.Cos(a) * r * 1.25f;
                Buf[i * 2 + 1] = y + Mathf.Sin(a) * r * 1.25f;
            }
            c.Poly(red, Buf[0], Buf[1], Buf[2], Buf[3], Buf[4], Buf[5], Buf[6], Buf[7]);
            c.Circle(x, y, r * 0.32f, Color.white);
            c.Ring(x, y, r + 9f, 1.5f, red);
        }

        // ---------- 경고 / 충격파 ----------

        void DrawHandWarn(PolyCanvas c)
        {
            var h = hand;
            if (h != null && !h.clap && (h.ph == "track" || h.ph == "lock" || h.ph == "fall"))
            {
                float k = h.ph == "track" ? Mathf.Min(1f, h.t / 0.9f) : 1f;
                bool locked = h.ph != "track", blink = locked && Blink;
                c.Ellipse(h.x, GY + 2f, 60f + 65f * k, 8f + 6f * k, 0f, Ba(0.2f + 0.35f * k));
                var col = blink ? Color.white : Wa(0.45f);
                float lw = locked ? 3f : 1.5f;
                if (locked) c.EllipseStroke(h.x, GY + 2f, 125f, 16f, lw, col);
                else c.EllipseStroke(h.x, GY + 2f, 125f, 16f, lw, col, 10f, 8f);
                var vcol = new Color(col.r, col.g, col.b, col.a * 0.25f);
                if (locked) c.Line(h.x, GY - 14f, h.x, 0f, lw, vcol);
                else c.DashedLine(h.x, GY - 14f, h.x, 0f, lw, vcol, 10f, 8f);
            }
            if (h != null && h.clap && h.ph == "warn")
            {
                c.Rect(0f, GY - 128f, W, 128f, Wa(0.06f + 0.12f * Mathf.Abs(Mathf.Sin(clock * 18f))));
                c.DashedLine(h.mx, GY - 150f, h.mx, GY, 2f, Color.white, 12f, 10f);
                for (int d = -1; d <= 1; d += 2)
                {
                    float x = h.mx + d * (260f - Mathf.Min(1f, h.t / 0.9f) * 110f);
                    c.Poly(Color.white, x, GY - 70f, x + d * 22f, GY - 84f, x + d * 22f, GY - 56f);
                }
            }
        }

        void DrawMissileWarn(PolyCanvas c)
        {
            foreach (var ms in missiles)
            {
                if (!ms.tx.HasValue || ms.ph == 0) continue;
                float tx = ms.tx.Value;
                float k = ms.ph == 1 ? Clamp(1f - ms.d / 1.9f, 0f, 1f) : 1f, r = 82f * (1.6f - 0.6f * k);
                bool blink = ms.ph == 2 || (ms.d < 0.35f && Blink);
                c.Ellipse(tx, GY + 2f, 82f, 11f, 0f, Ba(0.15f + 0.3f * k));
                var col = blink ? Color.white : Wa(0.5f);
                c.EllipseStroke(tx, GY + 2f, r, r * 0.14f, 2f, col);
                c.Line(tx - 18f, GY + 2f, tx + 18f, GY + 2f, 2f, col);
                c.Line(tx, GY - 12f, tx, GY + 12f, 2f, col);
                c.DashedLine(tx, GY - 16f, tx, 0f, 2f, new Color(col.r, col.g, col.b, col.a * 0.18f * k), 6f, 10f);
            }
        }

        void DrawWaves(PolyCanvas c)
        {
            foreach (var w in waves)
            {
                c.Save(); c.Translate(w.x, GY); c.Scale(w.d, 1f);
                c.PolyShaded(new[] { -70f, 2f, -20f, -10f, 2f, -32f, 10f, -18f, 16f, 2f },
                             (x, y) => Wa(0.9f * Clamp((x + 60f) / 74f, 0f, 1f)));
                c.Poly(Px.Hex("#1a1a1a"), -6f, 2f, 2f, -20f, 10f, 2f);
                c.Restore();
            }
        }

        // ---------- 패턴 ----------

        void DrawPatterns(PolyCanvas c)
        {
            if (flick != null)
            {
                var f = flick;
                float left = Mathf.Max(0f, f.limit + 0.25f - f.t);
                foreach (var cr in f.cores)
                {
                    if (!cr.alive || f.t < cr.born) continue;
                    float age = f.t - cr.born, sc = Mathf.Min(1f, age * 6f);
                    if (age < 0.3f) c.Ring(cr.x, cr.y, cr.r + 60f * (1f - age / 0.3f), 2f, new Color(1f, 42f / 255f, 42f / 255f, 1f - age / 0.3f));
                    DrawCore(c, cr.x + Mathf.Sin(cr.ph) * 4f, cr.y + Mathf.Cos(cr.ph * 1.3f) * 4f, cr.r * sc, cr.ph);
                    if (left < 1.2f) c.Arc(cr.x, cr.y, cr.r + 16f, -1.57f, -1.57f + 6.283f * (left / 1.2f), 2f, Color.white);
                }
            }
            if (track != null)
            {
                var tr = track;
                float ox = 640f + sx, oyy = 390f + oy;
                var path = new float[162];
                for (int i = 0; i <= 80; i++)
                {
                    float p = i / 80f * 6.283f;
                    path[i * 2] = ox + Mathf.Sin(p) * 170f;
                    path[i * 2 + 1] = oyy + Mathf.Sin(p * 2f) * 70f;
                }
                c.Polyline(path, 1f, Wa(0.22f));
                DrawCore(c, tr.x, tr.y, tr.r, clock * 6f);
                c.Arc(tr.x, tr.y, tr.r + 14f, -1.57f, -1.57f + 6.283f * tr.gauge / 100f, 4f, Color.white);
                if (tr.hover) c.Ring(tr.x, tr.y, tr.r + 22f, 1f, Wa(0.6f));
            }
            if (laser != null && laser.sweep && laser.t < laser.charge + laser.lockT)
            {
                var L = laser;
                float k = Mathf.Min(1f, L.t / L.charge);
                // 휩쓸 범위 예고: 쓸고 지나갈 바닥 구간 + 진행 방향 화살표
                float FloorX(float a) { float cs = Mathf.Cos(a), sn = Mathf.Sin(a); return Clamp(ex + cs * (GY - ey) / sn, 0f, W); }
                float x0 = FloorX(L.a0), x1 = FloorX(L.a1), dir = Mathf.Sign(x1 - x0), span = Mathf.Abs(x1 - x0);
                c.Rect(Mathf.Min(x0, x1), GY - 6f, span, 12f, Wa(0.05f + 0.1f * k * Mathf.Abs(Mathf.Sin(clock * 14f))));
                if (span > 1f)
                    for (int i = 0; i < 5; i++)
                    {
                        float x = x0 + dir * Mathf.Repeat(clock * 260f + i * 240f, span);
                        c.Poly(Wa(0.4f + 0.5f * k), x + dir * 14f, GY + 16f, x, GY + 8f, x, GY + 24f);
                    }
            }
            if (laser != null)
            {
                var L = laser;
                const float len = 2000f;
                c.Save(); c.Translate(ex, ey); c.Rotate(L.ang);
                if (L.t < L.charge + L.lockT)
                {
                    bool locked = L.t >= L.charge;
                    var col = locked ? (Blink ? Color.white : Px.Hex("#777777")) : Wa(0.25f + Random.value * 0.35f);
                    if (locked) c.Line(20f, 0f, len, 0f, 3f, col);
                    else c.DashedLine(20f, 0f, len, 0f, 1f, col, 14f, 10f);
                    float k = Mathf.Min(1f, L.t / L.charge);
                    c.Circle(0f, 0f, 8f + k * 22f, Wa(0.3f + k * 0.5f));
                }
                else
                {
                    float w = 40f + Random.value * 10f;
                    c.Rect(10f, -w / 2f - 14f, len, w + 28f, Wa(0.12f)); // 빛 번짐 대용
                    c.Rect(10f, -w / 2f, len, w, Px.Hex("#f4f4f4"));
                    c.Rect(10f, -4f, len, 8f, Px.Hex("#0a0a0a"));
                    for (int i = 0; i < 14; i++)
                    {
                        float x = Rand(40f, 1400f);
                        c.Rect(x, -w / 2f - Rand(2f, 10f), Rand(10f, 40f), 2f, Color.white);
                        c.Rect(x, w / 2f + Rand(0f, 8f), Rand(10f, 40f), 2f, Color.white);
                    }
                }
                c.Restore();
            }
            if (charge != null && charge.ph == 0)
            {
                float k = charge.t / 0.9f;
                c.Rect(0f, GY - 100f, W, 100f, Wa(0.06f + 0.14f * Mathf.Abs(Mathf.Sin(clock * 20f))));
                c.DashedLine(W, GY - 100f, W - W * k, GY - 100f, 2f, Color.white, 20f, 14f);
            }
        }

        // ---------- 앞쪽 거대 주먹 ----------

        void DrawFF(PolyCanvas c)
        {
            foreach (var f in ff)
            {
                if (f.y > GY - 260f) c.Ellipse(f.x, GY + 4f, 140f, 13f, 0f, Ba(0.45f));
                lift = -30f;
                Knuckles(c, f.s, f.x, f.y, f.sc);
                lift = 0f;
                if (f.core) DrawCore(c, f.x, f.y - 96f, 17f, clock * 5f);
                if (f.fast)
                {
                    float d = f.s > 0f ? -1f : 1f;
                    for (int i = 0; i < 6; i++)
                    {
                        float y = GY - Rand(10f, 130f);
                        c.Line(f.x + d * 120f, y, f.x + d * (120f + Rand(100f, 380f)), y, 2f, Wa(0.55f));
                    }
                }
                if (hand != null && !hand.clap && hand.ph == "fall")
                    for (int i = 0; i < 6; i++)
                    {
                        float x = f.x + Rand(-110f, 110f);
                        c.Line(x, f.y - 130f, x, f.y - 130f - Rand(80f, 220f), 2f, Wa(0.5f));
                    }
            }
        }

        // ---------- 미사일 / 탄막 ----------

        void DrawMissiles(PolyCanvas c)
        {
            foreach (var ms in missiles)
            {
                if (ms.ph == 1) continue;
                float a = ms.ph == 0 ? Mathf.Atan2(ms.vy, ms.vx) + PI / 2f : PI;
                c.Save(); c.Translate(ms.x, ms.y); c.Rotate(a);
                float fl = 10f + Random.value * 14f;
                c.Glow(0f, 16f + fl * 0.5f, 14f, Wa(0.35f));
                c.Poly(Color.white, -5f, 16f, 0f, 16f + fl, 5f, 16f);
                c.Poly(Px.Hex("#d8d8d8"), 0f, -24f, 7f, -12f, 7f, 16f, -7f, 16f, -7f, -12f);
                c.Rect(0f, -12f, 7f, 28f, Px.Hex("#6a6a6a"));
                var fin = Px.Hex("#2a2a2a");
                c.Poly(fin, -7f, 6f, -13f, 18f, -7f, 16f);
                c.Poly(fin, 7f, 6f, 13f, 18f, 7f, 16f);
                c.Rect(-7f, -6f, 14f, 3f, fin);
                c.Restore();
            }
        }

        void DrawBullets(PolyCanvas c)
        {
            foreach (var b in bullets)
            {
                if (b.rock != null) { DrawRock(c, b); continue; }
                c.Circle(b.x, b.y, b.r + 6f, Ba(0.3f));
                c.Circle(b.x, b.y, b.r, Px.Hex("#050505"));
                bool fl = b.flash > 0f;
                c.Ring(b.x, b.y, b.r, fl ? 4f : 2f, fl ? Color.white : Px.Hex("#d0d0d0"));
                if (b.wait > 0f) c.Ring(b.x, b.y, b.r + 4f + b.wait * 10f, 1f, Wa(0.35f));
            }
        }

        /// 낙석 탄막: 회전하는 각진 돌덩이 + 위쪽 먼지 꼬리
        static void DrawRock(PolyCanvas c, Bullet b)
        {
            var k = b.rock;
            var p = k.pts;
            float R = 0f;
            foreach (var q in p) R = Mathf.Max(R, q.y);
            c.Save(); c.Translate(b.x, b.y);
            float tl = Mathf.Min(60f, b.vy * 0.12f);
            c.PolyShaded(new[] { -R * 0.7f, 0f, 0f, -tl - R, R * 0.7f, 0f },
                         (x, y) => new Color(150f / 255f, 150f / 255f, 150f / 255f, 0.35f * Clamp(1f - (-y) / Mathf.Max(1f, tl + R), 0f, 1f)));
            c.Rotate(k.rot);
            int n = p.Length;
            var outer = new float[n * 2];
            var shadow = new float[n * 2];
            for (int i = 0; i < n; i++)
            {
                float x = Mathf.Cos(p[i].x) * p[i].y, y = Mathf.Sin(p[i].x) * p[i].y;
                outer[i * 2] = x; outer[i * 2 + 1] = y;
                shadow[i * 2] = x * 1.18f; shadow[i * 2 + 1] = y * 1.18f;
            }
            c.Poly(Px.Hex("#0a0a0a"), shadow);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float lit = Mathf.Cos((p[i].x + p[j].x) / 2f - k.rot + 2.2f);
                int v = Mathf.RoundToInt(40f + 45f * k.sh + lit * 40f);
                c.Poly(Px.Gray(v), 0f, 0f, outer[i * 2], outer[i * 2 + 1], outer[j * 2], outer[j * 2 + 1]);
            }
            c.Polyline(outer, 2f, Px.Hex("#f2f2f2"), closed: true);
            c.Restore();
        }

        // ---------- HUD용 정보 ----------

        /// 플릭 코어 번호 표시 (순차일 때만). i번째 코어가 보이면 true
        public bool TryGetFlickLabel(int i, out Vector2 world, out string label)
        {
            world = default; label = null;
            if (flick == null || flick.sim || i < 0 || i >= flick.cores.Length) return false;
            var cr = flick.cores[i];
            if (!cr.alive || flick.t < cr.born) return false;
            world = Px.ToWorld(cr.x, cr.y - cr.r - 14f);
            label = (i + 1).ToString();
            return true;
        }

        /// 우상단 패턴 안내 (시판 patternInfo). bar는 없으면 음수.
        public void GetPatternInfo(out string title, out string sub, out float bar)
        {
            bar = -1f;
            if (dead) { title = "격파"; sub = "잿빛 거상이 무너진다"; return; }
            switch (state)
            {
                case BossState.Flick:
                {
                    int n = 0;
                    foreach (var cr in flick.cores) if (!cr.alive) n++;
                    title = "플릭 샷 · " + (flick.sim ? "동시" : "순차");
                    sub = $"3.5초 안에 붉은 코어 4개 파괴  {n}/4";
                    bar = Mathf.Max(0f, 1f - (flick.t - 0.25f) / flick.limit);
                    return;
                }
                case BossState.Track:
                    title = "트래킹";
                    sub = $"8자 코어 명중 {track.hits}/{track.need} · 남은 {Mathf.Max(0f, track.dur - track.t):0.0}s";
                    bar = 1f - track.t / track.dur;
                    return;
                case BossState.Laser:
                    if (laser != null && laser.sweep) { title = "휩쓸기 레이저"; sub = "고개를 돌려 바닥을 쓸어낸다. 빛줄기가 닿기 직전 Shift 대시로 통과"; }
                    else { title = "레이저"; sub = "조준선이 고정되면 피하거나 Shift 대시"; }
                    return;
                case BossState.Charge: title = "주먹 휩쓸기"; sub = "흰 띠를 휩쓴다. 점프하거나 Shift 대시"; return;
                case BossState.Groggy: title = "그로기"; sub = "붉은 눈 집중 사격, 피해 2배"; bar = st / 3.2f; return;
                case BossState.Missile: title = "미사일 폭격"; sub = "가슴 발사구의 붉은 약점을 쏴라 · 바닥 표식 밖으로 피하라"; return;
                case BossState.Roar: title = "2 페이즈"; sub = "거상이 분노한다. 공격이 거세진다"; return;
                case BossState.Hand:
                    if (hand != null && hand.clap) { title = "손뼉 압살"; sub = "양손이 조여 온다. 점프로 넘거나 Shift 대시로 통과"; }
                    else
                    {
                        int n = hand != null ? hand.seq.Length : 1;
                        title = n > 1 ? $"연속 내려찍기 {Mathf.Min(hand.i + 1, n)}/{n}" : "내려찍기";
                        sub = "그림자를 피하고 충격파는 점프 · 박힌 주먹의 붉은 코어를 쏴라";
                    }
                    return;
                default:
                    title = "탄막";
                    sub = $"붉은 눈을 노려라 · 다음 {(nextIsFlick ? "플릭" : "트래킹")} {Mathf.Max(0f, patT):0.0}s";
                    return;
            }
        }
    }
}
