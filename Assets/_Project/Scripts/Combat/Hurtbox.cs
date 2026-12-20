using UnityEngine;

namespace Ashen
{
    public enum HurtboxKind { Body, Eye, FlickCore, FistCore, MissilePort, TrackingCore }

    /// 맞을 수 있는 부위. 같은 지점에 여러 개가 겹치면 Priority가 높은 하나만 판정된다.
    /// 콜라이더는 Trigger, 레이어는 Hurtbox.
    [RequireComponent(typeof(Collider2D))]
    public class Hurtbox : MonoBehaviour
    {
        public HurtboxKind kind = HurtboxKind.Body;

        public IDamageable Owner { get; private set; }

        /// 플릭 코어 > 주먹 코어 > 미사일 발사구 > 트래킹 코어 > 눈 > 몸체
        public int Priority => kind switch
        {
            HurtboxKind.FlickCore => 60,
            HurtboxKind.FistCore => 50,
            HurtboxKind.MissilePort => 40,
            HurtboxKind.TrackingCore => 30,
            HurtboxKind.Eye => 20,
            _ => 10
        };

        public bool IsWeakPoint => kind != HurtboxKind.Body;
        /// 연타 감쇠 무시, 항상 최대 효과
        public bool AlwaysMaxFeedback => kind == HurtboxKind.FistCore;

        void Awake()
        {
            Owner = GetComponentInParent<IDamageable>();
            if (Owner == null) Debug.LogWarning($"Hurtbox '{name}' has no IDamageable parent", this);
        }
    }
}
