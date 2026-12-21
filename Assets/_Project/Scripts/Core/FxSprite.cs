using UnityEngine;

namespace Ashen
{
    /// 풀링되는 단순 스프라이트 파티클 (파편, 불꽃, 트레이서, 탄피, 잔상, 링).
    /// scaled deltaTime을 쓰므로 히트스톱 중에는 같이 멈춘다.
    [RequireComponent(typeof(SpriteRenderer))]
    public class FxSprite : MonoBehaviour
    {
        public SpriteRenderer sr;

        internal FxManager owner;
        Vector2 vel;
        float gravity, angVel, life, maxLife;
        Vector3 baseScale, endScale;
        Color baseColor;
        bool fade, bounce;
        float floorY, bounceY = 0.38f, bounceX = 0.55f, drag;
        System.Action<Vector2> firstBounce;

        public FxSprite Setup(Sprite sprite, Vector2 pos, float angleDeg, Vector3 scale, Color color,
            float lifetime, int order)
        {
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, angleDeg));
            transform.localScale = scale;
            baseScale = endScale = scale;
            baseColor = color;
            life = maxLife = Mathf.Max(0.001f, lifetime);
            vel = Vector2.zero; gravity = 0f; angVel = 0f;
            fade = true; bounce = false; drag = 0f;
            firstBounce = null;
            gameObject.SetActive(true);
            return this;
        }

        public FxSprite Move(Vector2 velocity, float gravityAccel, float angularVel)
        {
            vel = velocity; gravity = gravityAccel; angVel = angularVel;
            return this;
        }

        public FxSprite ScaleTo(Vector3 target) { endScale = target; return this; }
        public FxSprite NoFade() { fade = false; return this; }
        public FxSprite Bounce(float floor, float keepY = 0.38f, float keepX = 0.55f) { bounce = true; floorY = floor; bounceY = keepY; bounceX = keepX; return this; }
        /// 수평 속도 감쇠 (시판 파편: vx *= exp(-2.2 dt))
        public FxSprite Drag(float k) { drag = k; return this; }
        /// 처음 바닥에 튕길 때 한 번 호출 (탄피 소리 등). null이면 아무 일도 없음
        public FxSprite OnFirstBounce(System.Action<Vector2> callback) { firstBounce = callback; return this; }

        void Update()
        {
            float dt = Time.deltaTime;
            life -= dt;
            if (life <= 0f) { owner.Release(this); return; }

            vel.y -= gravity * dt;
            if (drag > 0f) vel.x *= Mathf.Exp(-drag * dt);
            Vector3 p = transform.position + (Vector3)(vel * dt);
            if (bounce && p.y < floorY && vel.y < 0f)
            {
                p.y = floorY;
                vel.y *= -bounceY;
                vel.x *= bounceX;
                angVel *= 0.5f;
                if (firstBounce != null)
                {
                    var cb = firstBounce;
                    firstBounce = null;
                    cb(p);
                }
            }
            transform.position = p;
            if (angVel != 0f) transform.Rotate(0f, 0f, angVel * dt);

            float t = 1f - life / maxLife; // 0 → 1
            transform.localScale = Vector3.LerpUnclamped(baseScale, endScale, t);
            if (fade)
            {
                var c = baseColor;
                c.a *= 1f - t;
                sr.color = c;
            }
        }
    }
}
