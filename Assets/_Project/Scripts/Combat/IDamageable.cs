using UnityEngine;

namespace Ashen
{
    public struct HitInfo
    {
        public Hurtbox hurtbox;
        public HurtboxKind kind;
        public float damage;
        public Vector2 point;
        /// 사격 방향 (총구 → 착탄점, 정규화)
        public Vector2 direction;
        /// 연타 감쇠가 적용된 효과 배율 (0.18 ~ 1)
        public float feedbackScale;

        public bool IsWeakPoint => hurtbox != null && hurtbox.IsWeakPoint;
    }

    public interface IDamageable
    {
        bool IsGroggy { get; }
        /// 방어 수치. 비어 있으면 기본값(방어력 100)
        EnemyDefenseSO Defense { get; }
        /// 실제로 들어간 피해를 돌려준다 (무적 상태 등으로 무효면 0 → 데미지 숫자도 뜨지 않음)
        float TakeHit(in HitInfo hit);
        /// 하얗게 번쩍임. strength 0~1
        void Flash(float strength);
    }
}
