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
        void TakeHit(in HitInfo hit);
        /// 하얗게 번쩍임. strength 0~1
        void Flash(float strength);
    }
}
