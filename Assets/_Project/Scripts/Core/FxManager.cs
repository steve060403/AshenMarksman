using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 회색 상자 단계용 이펙트 생성기 + 오브젝트 풀.
    /// 아트 교체 단계에서 각 메서드 내부만 파티클/프리팹으로 바꾸면 된다.
    public class FxManager : MonoBehaviour
    {
        public static FxManager Instance { get; private set; }

        [SerializeField] Sprite square;
        [SerializeField] Sprite circle;
        [SerializeField] Material material;
        [SerializeField] float floorY = -2.6f;
        [SerializeField] int prewarm = 96;

        readonly Stack<FxSprite> pool = new Stack<FxSprite>();

        public float FloorY => floorY;

        /// 탄피가 처음 바닥에 닿음 (효과음 연결용, 구독자가 없어도 무관)
        public event System.Action<Vector2> CasingLanded;
        System.Action<Vector2> casingLandedRelay;

        void Awake()
        {
            Instance = this;
            casingLandedRelay = p => CasingLanded?.Invoke(p);
            for (int i = 0; i < prewarm; i++) Release(Create());
        }

        FxSprite Create()
        {
            var go = new GameObject("Fx");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            if (material) sr.sharedMaterial = material;
            var fx = go.AddComponent<FxSprite>();
            fx.sr = sr;
            fx.owner = this;
            return fx;
        }

        FxSprite Get() => pool.Count > 0 ? pool.Pop() : Create();

        internal void Release(FxSprite fx)
        {
            fx.gameObject.SetActive(false);
            pool.Push(fx);
        }

        // ---------- 이펙트 ----------

        public void Tracer(Vector2 from, Vector2 to, float width, Color color, float life)
        {
            Vector2 d = to - from;
            float len = d.magnitude;
            if (len < 0.001f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Get().Setup(square, (from + to) * 0.5f, ang, new Vector3(len, width, 1f), color, life, 50)
                 .ScaleTo(new Vector3(len, width * 0.2f, 1f));
            // 시판: 끝점에 흰 점 (반지름 3+6k px)
            Get().Setup(circle, to, 0f, Vector3.one * 0.18f, Color.white, life, 51)
                 .ScaleTo(Vector3.one * 0.06f);
        }

        /// 시판: vx = -face*(90~170)px, vy = 260~360px 위로, 중력 1500px, 회전 ±20rad/s
        public void Casing(Vector2 pos, float facing, Vector2 speedX, Vector2 speedY)
        {
            var v = new Vector2(-facing * Random.Range(speedX.x, speedX.y), Random.Range(speedY.x, speedY.y));
            Get().Setup(square, pos, Random.Range(0f, 360f), new Vector3(0.08f, 0.03f, 1f),
                        new Color(0.23f, 0.23f, 0.23f, 1f), 1.2f, 15)
                 .Move(v, 15f, Random.Range(-1150f, 1150f))
                 .NoFade()
                 .Bounce(floorY)
                 .OnFirstBounce(casingLandedRelay);
        }

        public void MuzzleFlash(Vector2 pos, float angleDeg, float size, Color color)
        {
            Get().Setup(square, pos, angleDeg + 45f, new Vector3(size, size, 1f), color, 0.05f, 52)
                 .ScaleTo(new Vector3(size * 0.3f, size * 0.3f, 1f));
        }

        /// dir 쪽으로 ±spread 라디안 부채꼴로 흩뿌림. dir이 0이면 전방향.
        public void Burst(Vector2 pos, Vector2 dir, int count, Color color, float speedMin, float speedMax,
                          float size, float life, float gravity, bool round, float spread = 1.2f)
        {
            bool omni = dir.sqrMagnitude < 1e-6f;
            float baseAng = omni ? 0f : Mathf.Atan2(dir.y, dir.x);
            for (int i = 0; i < count; i++)
            {
                float a = omni ? Random.Range(0f, Mathf.PI * 2f) : baseAng + Random.Range(-spread, spread);
                float sp = Random.Range(speedMin, speedMax);
                float s = size * Random.Range(0.6f, 1.4f);
                var last = Get();
                last.Setup(round ? circle : square, pos, Random.Range(0f, 360f), new Vector3(s, s, 1f), color,
                            life * Random.Range(0.7f, 1.2f), 40)
                     .Move(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, gravity, Random.Range(-720f, 720f))
                     .Drag(2.2f)
                     .ScaleTo(new Vector3(s * 0.3f, s * 0.3f, 1f));
                if (gravity > 0f) last.Bounce(floorY, 0.35f, 0.6f);
            }
        }

        public void Ring(Vector2 pos, Color color, float size, float life)
        {
            var c = color; c.a *= 0.6f;
            Get().Setup(circle, pos, 0f, Vector3.one * size * 0.3f, c, life, 39)
                 .ScaleTo(Vector3.one * size);
        }

        /// 연기 한 덩이: 천천히 떠가며 커지고 옅어진다 (시판 smoke: 반지름 +14px/s, 알파 -0.05/s).
        /// radius·vel·grow는 월드 유닛. order는 거상 뒤/바닥 앞 등 그릴 층.
        public void Puff(Vector2 pos, float radius, Color color, Vector2 vel, float growPerSec, float life, int order)
        {
            float d = radius * 2f, d1 = (radius + growPerSec * life) * 2f;
            Get().Setup(circle, pos, 0f, new Vector3(d, d, 1f), color, life, order)
                 .Move(vel, 0f, 0f)
                 .ScaleTo(new Vector3(d1, d1, 1f));
        }

        public void Ghost(SpriteRenderer src, Color color, float life)
        {
            var t = src.transform;
            Get().Setup(src.sprite, t.position, t.eulerAngles.z, t.lossyScale, color, life, src.sortingOrder - 1);
        }
    }
}
