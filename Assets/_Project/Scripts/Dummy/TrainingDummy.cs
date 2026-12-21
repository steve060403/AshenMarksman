using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 허수아비. 죽지 않고 데미지를 집계한다. 맞으면 하얗게 번쩍이고 살짝 흔들린다.
    public class TrainingDummy : MonoBehaviour, IDamageable
    {
        [SerializeField] SpriteRenderer[] flashTargets;
        [SerializeField] float flashTime = 0.06f; // 시판 B.hit = 0.06
        [SerializeField] float wobbleDegPerHit = 5f;
        [SerializeField] float wobbleSpring = 160f;
        [SerializeField] float wobbleDamping = 10f;
        [SerializeField] float dpsWindow = 3f;
        [Tooltip("방어력. 비우면 기본값(방어력 100) = 잿빛 거상과 같은 데미지")]
        [SerializeField] EnemyDefenseSO defense;
        public EnemyDefenseSO Defense => defense;

        Color[] baseColors;
        float flashTimer, flashStrength;
        float wobble, wobbleVel;
        readonly Queue<(float time, float dmg)> recent = new Queue<(float, float)>();

        public bool Groggy { get; set; }
        public bool IsGroggy => Groggy;
        public float TotalDamage { get; private set; }
        public int HitCount { get; private set; }
        public int WeakHitCount { get; private set; }
        public HitInfo LastHit { get; private set; }

        public float Dps
        {
            get
            {
                float now = Time.time, sum = 0f;
                foreach (var r in recent) if (now - r.time <= dpsWindow) sum += r.dmg;
                return sum / dpsWindow;
            }
        }

        void Awake()
        {
            baseColors = new Color[flashTargets.Length];
            for (int i = 0; i < flashTargets.Length; i++) baseColors[i] = flashTargets[i].color;
        }

        public float TakeHit(in HitInfo hit)
        {
            TotalDamage += hit.damage;
            HitCount++;
            if (hit.IsWeakPoint) WeakHitCount++;
            LastHit = hit;
            recent.Enqueue((Time.time, hit.damage));

            // 맞은 방향으로 기울어짐
            float dir = hit.direction.x >= 0f ? -1f : 1f;
            wobbleVel += dir * wobbleDegPerHit * (hit.IsWeakPoint ? 2f * hit.feedbackScale : 1f) * 10f;
            return hit.damage;
        }

        public void Flash(float strength)
        {
            if (strength <= 0f) return;
            flashStrength = Mathf.Max(flashTimer > 0f ? flashStrength : 0f, Mathf.Clamp01(strength));
            flashTimer = flashTime;
        }

        public void ResetStats()
        {
            TotalDamage = 0f; HitCount = 0; WeakHitCount = 0;
            recent.Clear();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            while (recent.Count > 0 && Time.time - recent.Peek().time > dpsWindow) recent.Dequeue();

            // 번쩍임 (히트스톱 중에도 하얗게 보이도록 unscaled)
            if (flashTimer > 0f) flashTimer -= Time.unscaledDeltaTime;
            float k = flashTimer > 0f ? flashStrength * (flashTimer / flashTime) : 0f;
            for (int i = 0; i < flashTargets.Length; i++)
            {
                var c = Color.Lerp(baseColors[i], Color.white, k);
                if (Groggy) c = Color.Lerp(c, new Color(0.45f, 0.45f, 0.45f, 1f), 0.5f);
                flashTargets[i].color = c;
            }

            // 기울기 스프링
            wobbleVel += (-wobble * wobbleSpring - wobbleVel * wobbleDamping) * dt;
            wobble += wobbleVel * dt;
            wobble = Mathf.Clamp(wobble, -20f, 20f);
            transform.localRotation = Quaternion.Euler(0f, 0f, wobble);
        }
    }
}
