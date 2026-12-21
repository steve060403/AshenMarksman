using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 플레이어 외형: 두건 망토 사수 (시판 drawFigure / drawAura / 대시 잔상 / 그림자).
    /// 오른쪽을 보는 기준으로 그리고 좌우 반전한다. 좌표는 시판 픽셀 단위, 발밑이 원점.
    /// 이 오브젝트의 위치는 플레이어 발밑이어야 한다 (콜라이더 오프셋으로 맞춤).
    [ExecuteAlways]
    [DefaultExecutionOrder(100)]
    public class PlayerFigure : MonoBehaviour
    {
        [SerializeField] PolyCanvas layer;
        public PolyCanvas Layer { get => layer; set => layer = value; }
        [Tooltip("어깨(총 회전축) 높이, 시판 px")]
        [SerializeField] float shoulderHeight = 40f;

        /// true면 몸·총·대시 잔상을 벡터로 그리지 않는다 (PlayerAnimDriver의 스프라이트 그림이 켜짐). 그림자·각성 오라는 계속 그림
        public bool ExternalBodyArt { get; set; }

        PlayerMotor motor;
        PlayerGun gun;
        PlayerHealth health;
        PlayerAwaken awaken;
        AimCursor aim;
        [SerializeField] PlayerStatsSO stats;

        float run, ghostAcc;
        struct Ghost { public float x, y, ang, t; public int f; }
        readonly List<Ghost> ghosts = new List<Ghost>();

        static readonly Color Out = Px.Hex("#0e0e0e");

        // 그리는 동안 쓰는 현재 값
        bool on, dashing;
        float vx, recoilPx, kick;
        bool magOut;

        void OnEnable() => Grab();

        void Grab()
        {
            motor = GetComponent<PlayerMotor>();
            gun = GetComponent<PlayerGun>();
            health = GetComponent<PlayerHealth>();
            awaken = GetComponent<PlayerAwaken>();
            aim = GetComponent<AimCursor>();
        }

        void LateUpdate()
        {
            if (!layer) return;
            if (!motor) Grab();
            // 레이어는 월드 좌표로 그리므로 플레이어 자식이어도 원점에 고정
            var lt = layer.transform;
            if (lt.position != Vector3.zero || lt.rotation != Quaternion.identity) lt.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (lt.lossyScale != Vector3.one && lt.parent == transform) lt.localScale = Vector3.one;
            float dt = Application.isPlaying ? Time.deltaTime : 0f;

            var feet = Px.FromWorld(transform.position);
            float x = feet.x, y = feet.y;
            on = !Application.isPlaying || (motor && motor.Grounded);
            dashing = motor && motor.IsDashing;
            vx = motor && Application.isPlaying ? motor.Velocity.x * 100f : 0f;
            recoilPx = gun ? gun.Recoil * 100f : 0f;
            kick = gun ? gun.Rise : 0f;
            float re = gun ? gun.ReloadElapsed : 0f;
            magOut = gun && gun.Reloading && re > 0.15f && re < 0.7f; // 시판 P.reload ∈ (.35, .9)
            run += Mathf.Abs(vx) * dt * 0.035f;

            Vector2 m = aim && Application.isPlaying ? Px.FromWorld(aim.WorldPoint) : new Vector2(x + 100f, y - 40f);
            float ang = Mathf.Atan2(m.y - (y - shoulderHeight), m.x - x);
            int face = Mathf.Cos(ang) >= 0f ? 1 : -1;

            // 잔상: 대시 중 2프레임(1/30초)마다
            if (dashing && dt > 0f)
            {
                ghostAcc += dt;
                if (ghostAcc >= 1f / 30f) { ghostAcc = 0f; ghosts.Add(new Ghost { x = x, y = y, f = face, ang = ang, t = 0.25f }); }
            }
            for (int i = ghosts.Count - 1; i >= 0; i--)
            {
                var g = ghosts[i];
                g.t -= dt;
                if (g.t <= 0f) ghosts.RemoveAt(i); else ghosts[i] = g;
            }

            var c = layer;
            c.Begin();
            if (!ExternalBodyArt)
            {
                foreach (var g in ghosts)
                {
                    c.Alpha = g.t * 1.6f;
                    DrawFigure(c, g.x, g.y, g.f, g.ang, 0f, false);
                }
            }
            c.Alpha = 1f;

            if (!(health && health.IsDead && Application.isPlaying))
            {
                c.Ellipse(x, Px.GY + 2f, 18f, 4f, 0f, new Color(0f, 0f, 0f, 0.4f));
                if (awaken && awaken.Active) DrawAura(c, x, y, awaken.TimeLeft);
                bool blink = Application.isPlaying && health && motor && !motor.IsDashing &&
                             (health.HurtInvulnerable || motor.IsDashInvulnerable) && Mathf.Repeat(Time.time, 0.1f) < 0.05f;
                c.Alpha = blink ? 0.35f : 1f;
                if (!ExternalBodyArt) DrawFigure(c, x, y, face, ang, run, true);
                c.Alpha = 1f;
            }
            c.End();
        }

        // ---------- 그리기 도우미 (시판 shp / limb / boot) ----------

        static void ShpW(PolyCanvas c, Color fill, float lw, params float[] xy)
        {
            c.Poly(fill, xy);
            if (lw != 0f) c.Polyline(xy, lw, Out, closed: true);
        }

        static void Shp(PolyCanvas c, Color fill, params float[] xy) => ShpW(c, fill, 1.4f, xy);

        static void Limb(PolyCanvas c, Color col, float w, params float[] xy)
        {
            c.Polyline(xy, w + 2.6f, Out, round: true);
            c.Polyline(xy, w, col, round: true);
        }

        static void Boot(PolyCanvas c, float ax, float ay, Color col)
            => Shp(c, col, ax - 3f, ay - 4f, ax + 4f, ay - 4f, ax + 7f, ay + 1f, ax - 4f, ay + 1f);

        static readonly List<Vector2> curve = new List<Vector2>(16);

        static void Curve(PolyCanvas c, float x0, float y0, float cx, float cy, float x1, float y1, float w, Color col)
        {
            curve.Clear();
            PolyCanvas.QuadCurve(curve, x0, y0, cx, cy, x1, y1);
            c.Polyline(curve, w, col, round: true);
        }

        static Color G(string hex) => Px.Hex(hex);

        /// 몸을 그릴 때 필요한 값 (화면 그리기와 에디터 임시 프레임 굽기가 함께 씀)
        public struct BodyPose
        {
            /// 달리기 위상 (라디안). 다리 흔들림 = sin(RunPhase)
            public float RunPhase;
            public bool Grounded, Dashing;
            /// 앞으로 달리는 정도 -1..1 (망토가 뒤로 날리는 양)
            public float Forward;
            /// 망토·목도리 일렁임 -1..1
            public float Wave;
        }

        void DrawFigure(PolyCanvas c, float x, float y, int f, float ang, float runPh, bool withGun)
        {
            var p = new BodyPose
            {
                RunPhase = runPh,
                Grounded = on,
                Dashing = dashing,
                Forward = withGun ? Px.Clamp(vx * f / 360f, -1f, 1f) : 0.3f,
                Wave = Mathf.Sin(Time.time * 9f + x * 0.02f),
            };
            c.Save();
            c.Translate(x, y); c.Scale(f, 1f);
            DrawBody(c, p);
            c.Restore();

            if (!withGun) return;
            // 총 + 팔 (월드 각도로 회전)
            c.Save();
            c.Translate(x, y - shoulderHeight);
            c.Rotate(ang + (-f * kick));
            if (f < 0) c.Scale(1f, -1f);
            DrawGun(c, recoilPx, !magOut);
            c.Restore();
        }

        /// 몸 (총 든 팔 제외). 원점 = 발밑, 오른쪽을 봄, 시판 px (y 아래)
        public static void DrawBody(PolyCanvas c, in BodyPose p)
        {
            float sw = Mathf.Sin(p.RunPhase) * (p.Grounded ? 1f : 0f);
            bool air = !p.Grounded;
            float trail = 6f + Mathf.Max(0f, p.Forward) * 12f + (air ? 6f : 0f) + (p.Dashing ? 10f : 0f);
            float wv = p.Wave;

            // 망토 (뒤)
            Shp(c, G("#555555"), -5, -48, -11, -45, -15 - trail, -24 + wv * 2, -12 - trail * 1.3f, -9 + wv * 3, -4, -13, 1, -40);
            ShpW(c, G("#6b6b6b"), 0f, -9, -44, -13 - trail * 0.8f, -26 + wv * 2, -10 - trail, -13 + wv * 3, -5, -15);
            // 배낭 + 침낭
            Shp(c, G("#2b2b2b"), -14, -46, -6, -47, -5, -30, -14, -31);
            c.Ellipse(-10f, -48.5f, 6.5f, 3f, 0f, G("#7d7d7d"));
            c.EllipseStroke(-10f, -48.5f, 6.5f, 3f, 1.2f, Out);
            c.Line(-13f, -40f, -6f, -40f, 1f, G("#4a4a4a"));
            // 다리 (뒤 → 앞)
            float bkx = -2 - sw * 7 + (air ? -5 : 0), bky = -11;
            float bax = -3 - sw * 10 + (air ? -9 : 0), bay = air ? -5 : -3;
            Limb(c, G("#8a8a8a"), 5.5f, -2, -23, bkx, bky, bax, bay);
            Boot(c, bax, bay, G("#222222"));
            float fkx = 2 + sw * 7 + (air ? 7 : 0), fky = air ? -14 : -11;
            float fax = 3 + sw * 10 + (air ? 3 : 0), fay = air ? -7 : -3;
            Limb(c, G("#cfcfcf"), 5.5f, 2, -23, fkx, fky, fax, fay);
            Boot(c, fax, fay, G("#2a2a2a"));
            c.Rect(fkx - 3f, fky - 2f, 6f, 3f, G("#3a3a3a"));
            // 코트
            Shp(c, G("#d9d9d9"), -8, -48, 8, -48, 10, -34, 9, -23, -9, -23, -10, -34);
            ShpW(c, G("#a9a9a9"), 0f, -8, -48, -1, -48, -2, -23, -9, -23, -10, -34);
            Shp(c, G("#c2c2c2"), -9, -25, 10, -25, 12 + wv * 0.8f, -12, 4, -10, -3, -12, -12 - trail * 0.35f, -11 + wv);
            c.Line(3f, -24f, 4f, -11f, 1f, G("#7a7a7a"));
            // 탄띠 · 벨트
            c.Line(7f, -47f, -8f, -27f, 2.8f, G("#2c2c2c"));
            for (int i = 0; i < 4; i++) c.Rect(4f - i * 3.6f, -44f + i * 4.6f, 1.6f, 2.6f, G("#9c9c9c"));
            c.Rect(-10f, -27f, 21f, 3.4f, G("#1e1e1e"));
            c.Rect(2f, -27.4f, 4f, 4.2f, G("#bdbdbd"));
            c.Rect(-9f, -24f, 5f, 6f, G("#2a2a2a"));
            // 목도리
            ShpW(c, G("#1b1b1b"), 1f, -8, -50, 7, -50, 8, -45.5f, -9, -45);
            Curve(c, -7f, -48f, -15f - trail * 0.6f, -47f + wv * 3f, -23f - trail * 1.2f, -42f + wv * 5f, 4f, G("#1b1b1b"));
            Curve(c, -7f, -47f, -13f - trail * 0.5f, -42f - wv * 2f, -19f - trail, -36f - wv * 3f, 2.4f, G("#1b1b1b"));
            // 어깨 보호대
            Shp(c, G("#efefef"), -1, -49, 9, -50, 12.5f, -43.5f, 9, -39, 0, -41);
            c.Line(1f, -45f, 11f, -46f, 1f, G("#9a9a9a"));
            // 두건 머리
            Shp(c, G("#e6e6e6"), -8, -50, -10, -58, -13 - trail * 0.35f, -61 + wv, -5, -66, 2, -69, 8, -65, 10.5f, -57, 8, -50);
            ShpW(c, G("#b9b9b9"), 0f, -8, -50, -10, -58, -13 - trail * 0.35f, -61 + wv, -5, -66, -1, -61, -2, -50);
            c.Ellipse(5f, -56.5f, 4.6f, 6.2f, 0f, G("#161616"));
            c.Rect(6f, -58f, 1.8f, 1.3f, G("#f4f4f4"));
            c.Polyline(new[] { -4f, -66f, 2f, -68.5f, 7f, -65f }, 1.2f, new Color(1f, 1f, 1f, 0.6f));
        }

        /// 총 든 팔 + 총. 원점 = 어깨, 오른쪽(총구 방향)을 봄. r = 반동(px), withMag = 탄창 표시
        public static void DrawGun(PolyCanvas c, float r, bool withMag)
        {
            Shp(c, G("#cfcfcf"), -2, -4, 13 - r * 0.5f, -4, 13 - r * 0.5f, 4, -2, 5);
            Shp(c, G("#1f1f1f"), 8 - r, -3, 14 - r, -4, 14 - r, 3, 5 - r, 6);
            Shp(c, G("#141414"), 14 - r, -5, 36 - r, -5, 38 - r, -2, 38 - r, 3, 14 - r, 4);
            ShpW(c, G("#1c1c1c"), 1.2f, 38 - r, -3, 51 - r, -3, 51 - r, 1, 38 - r, 1);
            ShpW(c, G("#2e2e2e"), 1.2f, 50 - r, -4.5f, 54 - r, -4.5f, 54 - r, 2, 50 - r, 2);
            c.Rect(16f - r, -7.5f, 17f, 2.2f, G("#3a3a3a"));
            c.Rect(30f - r, -10f, 3f, 3f, G("#3a3a3a"));
            ShpW(c, G("#1a1a1a"), 1.2f, 20 - r, 4, 25 - r, 4, 23.5f - r, 12.5f, 18 - r, 11.5f);
            if (withMag) DrawMag(c, r);
            ShpW(c, G("#262626"), 1.2f, 12 - r * 0.5f, -3.8f, 19 - r, -3.8f, 20 - r, 4, 12 - r * 0.5f, 4);
            c.Line(15f - r, -4.3f, 36f - r, -4.3f, 1f, new Color(1f, 1f, 1f, 0.38f));
            c.Line(39f - r, -2.4f, 50f - r, -2.4f, 1f, new Color(1f, 1f, 1f, 0.38f));
        }

        /// 탄창만 (장전 중 빠졌다 들어감). 원점 = 어깨
        public static void DrawMag(PolyCanvas c, float r)
            => ShpW(c, G("#2a2a2a"), 1.2f, 27 - r, 4, 32 - r, 4, 33.5f - r, 13, 28.5f - r, 13.5f);

        /// 각성 오라: 붉은 방사형 빛 + 일렁이는 불꽃 9가닥 + 발밑 고리. 마지막 1초는 깜빡임
        void DrawAura(PolyCanvas c, float px, float py, float aw)
        {
            float dur = stats ? stats.awakenDuration : 5f;
            float fade = Mathf.Min(1f, aw / 0.35f, (dur - aw) / 0.15f + 0.2f);
            float T = Time.time;
            float blink = aw < 1f ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(T * 18f)) : 1f;
            float x = px, y = py - 30f;
            c.Save();
            c.Alpha = fade * blink;
            float r = 62f + Mathf.Sin(T * 14f) * 5f;
            var red = Px.Red;
            c.RadialEllipse(x, y, r * 0.75f, r, new Color(red.r, red.g, red.b, 0.6f), new Color(red.r, red.g, red.b, 0f));
            c.RadialEllipse(x, y, r * 0.34f, r * 0.45f, new Color(red.r, red.g, red.b, 0.15f), new Color(red.r, red.g, red.b, 0f));
            for (int i = 0; i < 9; i++)
            {
                float bx = x - 22f + i * 5.5f, by = py - 4f - Mathf.Abs(i - 4) * 3f;
                float h = 34f + Mathf.Sin(T * 16f + i * 1.7f) * 12f + (4 - Mathf.Abs(i - 4)) * 6f;
                Curve(c, bx, by, bx + Mathf.Sin(T * 20f + i) * 9f, by - h * 0.5f, bx + Mathf.Sin(T * 11f + i * 2f) * 6f, by - h, 2f, red);
            }
            c.Alpha *= 0.5f;
            c.EllipseStroke(x, py + 2f, 30f, 6f, 2f, red);
            c.Restore();
        }

    }
}
