using UnityEngine;

namespace Ashen
{
    /// 적 방어 수치. 최종 데미지 = 총 데미지(GunStatsSO) × 이 배율.
    /// 방어 배율 = 100 / (100 + 방어력): 방어력 0 → 100%, 100 → 50%, 200 → 33%, 300 → 25%.
    /// (방어력이 올라갈수록 효과가 서서히 줄고, 아무리 높아도 0이 되지 않는다)
    [CreateAssetMenu(menuName = "Ashen/Enemy Defense", fileName = "Defense")]
    public class EnemyDefenseSO : ScriptableObject
    {
        public const float Scale = 100f;
        public const float DefaultDefense = 100f;
        public const float DefaultGroggyMult = 2f;

        [Tooltip("방어력. 100 = 받는 피해 50% (잿빛 거상 기준)")]
        [Min(0f)] public float defense = DefaultDefense;

        [Tooltip("그로기 중 받는 피해 배수")]
        [Min(0f)] public float groggyDamageMult = DefaultGroggyMult;

        [Tooltip("그로기 배수가 적용되는 부위 (코어류는 그로기와 무관)")]
        public HurtboxKind[] groggyParts = { HurtboxKind.Body, HurtboxKind.Eye };

        public static float DefenseMult(float def) => Scale / (Scale + Mathf.Max(0f, def));

        public float Multiplier(HurtboxKind kind, bool groggy)
        {
            float m = DefenseMult(defense);
            if (groggy && System.Array.IndexOf(groggyParts, kind) >= 0) m *= groggyDamageMult;
            return m;
        }

        /// 방어 데이터가 비어 있는 적은 기본값(방어력 100, 그로기 ×2: 몸·눈)으로 계산한다
        public static float MultiplierOrDefault(EnemyDefenseSO d, HurtboxKind kind, bool groggy)
        {
            if (d) return d.Multiplier(kind, groggy);
            float m = DefenseMult(DefaultDefense);
            if (groggy && (kind == HurtboxKind.Body || kind == HurtboxKind.Eye)) m *= DefaultGroggyMult;
            return m;
        }
    }
}
