using UnityEngine;

namespace Ashen
{
    /// 홀 배경 / 바닥 / 잿가루 (시판 drawBg, drawFloor, ash). 필름 노이즈·비네트 등 후처리는 생략.
    ///   background: 어두운 홀 + 방사형 빛 + 움직이는 빛줄기 (거상 뒤)
    ///   floor:      스포트라이트 받은 바닥 + 자갈 (거상 앞, 플레이어 뒤). 한 번만 만든다
    ///   ash:        떠다니는 잿가루 (맨 앞)
    [ExecuteAlways]
    public class ArenaBackdrop : MonoBehaviour
    {
        [SerializeField] PolyCanvas background;
        [SerializeField] PolyCanvas floor;
        [SerializeField] PolyCanvas ash;
        [SerializeField] int seed = 7;

        const float W = Px.W, H = Px.H, FT = Px.FT;

        struct Grit { public float x, y, r; public Color c; }
        struct Ash { public float x, y, s, vx, vy, p; public Color c; }
        Grit[] grit;
        Ash[] ashes;
        bool floorBuilt;

        public PolyCanvas Background { get => background; set => background = value; }
        public PolyCanvas Floor { get => floor; set => floor = value; }
        public PolyCanvas AshLayer { get => ash; set => ash = value; }

        static readonly float[] BgAt = { 0f, 0.55f, 1f };
        static readonly Color[] BgCol = { Px.Hex("#4a4a4a"), Px.Hex("#262626"), Px.Hex("#0c0c0c") };
        static readonly float[] FlAt = { 0f, 0.25f, 0.7f, 1f };
        static readonly Color[] FlCol = { Px.Hex("#8c8c8c"), Px.Hex("#b9b9b9"), Px.Hex("#a2a2a2"), Px.Hex("#565656") };
        static readonly float[] SpAt = { 0f, 0.6f, 1f };
        static readonly Color[] SpCol = { new Color(1f, 1f, 1f, 0.18f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0.55f) };
        static readonly float[] BtAt = { 0f, 0.35f, 1f };
        static readonly Color[] BtCol = { new Color(10 / 255f, 10 / 255f, 10 / 255f, 0f), Px.Hex("#0d0d0d"), Px.Hex("#080808") };

        void OnEnable()
        {
            Generate();
            floorBuilt = false;
        }

        void OnValidate() { floorBuilt = false; }

        void Generate()
        {
            var old = Random.state;
            Random.InitState(seed);
            grit = new Grit[520];
            for (int i = 0; i < grit.Length; i++)
            {
                float y = Random.Range(FT + 4f, 668f);
                int s = Random.Range(40, 110);
                grit[i] = new Grit { x = Random.Range(0f, W), y = y, r = Random.Range(0.6f, 2.2f) * (0.6f + (y - FT) / 120f), c = Px.Gray(s) };
            }
            ashes = new Ash[150];
            for (int i = 0; i < ashes.Length; i++)
            {
                int g = Random.Range(110, 230);
                ashes[i] = new Ash
                {
                    x = Random.Range(0f, W), y = Random.Range(0f, H), s = Random.Range(0.6f, 2.6f),
                    vx = Random.Range(-30f, -8f), vy = Random.Range(12f, 45f), p = Random.Range(0f, 6.28f), c = Px.Gray(g, 0.5f),
                };
            }
            Random.state = old;
        }

        void LateUpdate()
        {
            if (grit == null) Generate();
            float dt = Application.isPlaying ? Mathf.Min(Time.deltaTime, 0.033f) : 0f;
            var game = BossFightGame.Instance;
            float T = game ? game.T : 0f;

            if (background) DrawBackground(background, T);
            if (floor && !floorBuilt) { DrawFloor(floor); floorBuilt = true; }
            if (ash) DrawAsh(ash, dt);
        }

        void DrawBackground(PolyCanvas c, float T)
        {
            c.Begin();
            c.Rect(-200f, -200f, W + 400f, H + 400f, Px.Hex("#101010"));
            c.GradientRect(0f, 0f, W, FT, 48, 22, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 640f) * (x - 640f) + (y - 330f) * (y - 330f));
                return PolyCanvas.Stops(Mathf.Clamp01((d - 40f) / 680f), BgAt, BgCol);
            });
            for (int i = 0; i < 5; i++)
            {
                float x = 180f + i * 240f + Mathf.Sin(T * 0.2f + i) * 20f;
                float x0 = x;
                // 선형 그라데이션 (x,0) → (x+120,FT): 흰색 .05 → 0
                float gx = 120f, gy = FT, gl = gx * gx + gy * gy;
                c.PolyShaded(new[] { x, 0f, x + 60f, 0f, x + 170f, FT, x + 70f, FT }, (px, py) =>
                {
                    float k = Mathf.Clamp01(((px - x0) * gx + py * gy) / gl);
                    return new Color(1f, 1f, 1f, 0.05f * (1f - k));
                });
            }
            c.End();
        }

        void DrawFloor(PolyCanvas c)
        {
            c.Begin();
            c.GradientRect(0f, FT, W, 124f, 64, 8, (x, y) =>
            {
                var b = PolyCanvas.Stops((y - FT) / 124f, FlAt, FlCol);
                float d = Mathf.Sqrt((x - 640f) * (x - 640f) + (y - 610f) * (y - 610f));
                var o = PolyCanvas.Stops(Mathf.Clamp01((d - 60f) / 640f), SpAt, SpCol);
                return new Color(Mathf.Lerp(b.r, o.r, o.a), Mathf.Lerp(b.g, o.g, o.a), Mathf.Lerp(b.b, o.b, o.a), 1f);
            });
            foreach (var g in grit) c.Rect(g.x, g.y, g.r * 1.6f, g.r, g.c);
            c.GradientRect(0f, 655f, W, H - 655f + 200f, 1, 6, (x, y) => PolyCanvas.Stops(Mathf.Clamp01((y - 660f) / 60f), BtAt, BtCol));
            c.GradientRect(0f, FT - 14f, W, 24f, 1, 1, (x, y) =>
            {
                float k = (y - (FT - 14f)) / 24f;
                return Color.Lerp(new Color(30 / 255f, 30 / 255f, 30 / 255f, 0f), new Color(150 / 255f, 150 / 255f, 150 / 255f, 0.35f), k);
            });
            c.End();
        }

        void DrawAsh(PolyCanvas c, float dt)
        {
            c.Begin();
            for (int i = 0; i < ashes.Length; i++)
            {
                var a = ashes[i];
                if (dt > 0f)
                {
                    a.p += dt;
                    a.x += (a.vx + Mathf.Sin(a.p * 1.3f) * 14f) * dt;
                    a.y += a.vy * dt;
                    if (a.y > H + 5f) { a.y = -5f; a.x = Random.Range(0f, W + 200f); }
                    if (a.x < -5f) a.x = W + 5f;
                    ashes[i] = a;
                }
                c.Rect(a.x, a.y, a.s, a.s * 0.7f, a.c);
            }
            c.End();
        }
    }
}
