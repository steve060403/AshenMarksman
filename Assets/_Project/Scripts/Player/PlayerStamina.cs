using UnityEngine;

namespace Ashen
{
    /// 마지막 소모 후 regenDelay초 뒤부터 초당 regen만큼 회복. Drain 중에는 회복 없음.
    public class PlayerStamina : MonoBehaviour
    {
        [SerializeField] PlayerStatsSO stats;

        public float Current { get; private set; }
        public float Max => stats.maxStamina;

        float lastSpendTime = -999f;

        void Awake() => Current = stats.maxStamina;

        public bool TrySpend(float amount)
        {
            if (Current < amount) return false;
            Current -= amount;
            lastSpendTime = Time.time;
            return true;
        }

        /// 남은 만큼 깎는다 (각성 유지 비용).
        public void Drain(float amount)
        {
            Current = Mathf.Max(0f, Current - amount);
            lastSpendTime = Time.time;
        }

        public void Refill() => Current = Max;

        void Update()
        {
            if (Current < Max && Time.time - lastSpendTime >= stats.staminaRegenDelay)
                Current = Mathf.Min(Max, Current + stats.staminaRegenPerSec * Time.deltaTime);
        }
    }
}
