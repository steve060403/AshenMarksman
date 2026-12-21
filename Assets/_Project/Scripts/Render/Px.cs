using UnityEngine;

namespace Ashen
{
    /// 시판(index.html) 좌표계 변환. 시판은 1280x720 픽셀, y가 아래로 증가.
    /// 유니티 월드 = 픽셀 / 100, 화면 중앙(640, 360)이 원점, y는 위로.
    public static class Px
    {
        public const float W = 1280f, H = 720f;
        /// 바닥면 (플레이어 발 높이)
        public const float GY = 602f;
        /// 바닥 그림이 시작되는 높이
        public const float FT = 548f;

        public static Vector2 ToWorld(float x, float y) => new Vector2((x - 640f) * 0.01f, (360f - y) * 0.01f);
        public static Vector2 ToWorld(Vector2 p) => ToWorld(p.x, p.y);
        public static Vector2 FromWorld(Vector2 w) => new Vector2(640f + w.x * 100f, 360f - w.y * 100f);

        /// 시판 각도(y 아래 기준 라디안) → 월드 방향 벡터
        public static Vector2 Dir(float ang) => new Vector2(Mathf.Cos(ang), -Mathf.Sin(ang));

        public static float Rand(float a, float b) => Random.Range(a, b);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;

        public static Color Gray(int v, float a = 1f)
        {
            float g = Mathf.Clamp(v, 0, 255) / 255f;
            return new Color(g, g, g, a);
        }

        public static Color Rgb(int r, int g, int b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

        /// "#rrggbb"
        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        public static readonly Color Red = Rgb(0xFF, 0x2A, 0x2A);
        public static readonly Color HudRed = Rgb(0xA3, 0x26, 0x2B);

        /// 시판 burst()를 FxManager 파편으로 옮긴다. 인자는 시판 단위(px, px/s, px/s²).
        /// dir이 null이면 전방향. FxManager가 없으면 아무 일도 없음.
        public static void Burst(float x, float y, int n, Color? col = null, float min = 120f, float max = 520f,
                                 float sz0 = 2f, float sz1 = 6f, bool shard = true, float grav = 900f, float life = 1f,
                                 float? dir = null, float spread = 0f)
        {
            var fx = FxManager.Instance;
            if (!fx || n <= 0) return;
            Vector2 d = dir.HasValue ? Dir(dir.Value) : Vector2.zero;
            fx.Burst(ToWorld(x, y), d, n, col ?? Color.white, min * 0.01f, max * 0.01f,
                     (sz0 + sz1) * 0.007f, 0.6f * life, grav * 0.01f, !shard, spread);
        }

        /// 시판 addShake(v) (v는 px)
        public static void Shake(float v)
        {
            if (CameraShake.Instance) CameraShake.Instance.Add(v * 0.01f);
        }

        public static void Flash(float v)
        {
            if (ScreenFlash.Instance) ScreenFlash.Instance.Flash(v);
        }

        public static void HitStop(float v)
        {
            if (Ashen.HitStop.Instance) Ashen.HitStop.Instance.Do(v);
        }
    }
}
