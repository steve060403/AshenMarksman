using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    /// 에임랩 판정: 커서 지점에 겹친 Hurtbox 중 Priority가 가장 높은 하나에 즉시 명중.
    public class HitResolver : MonoBehaviour
    {
        public static HitResolver Instance { get; private set; }

        [SerializeField] LayerMask hurtboxMask;

        readonly List<Collider2D> results = new List<Collider2D>(8);
        ContactFilter2D filter;

        void Awake()
        {
            Instance = this;
            filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(hurtboxMask);
        }

        /// 판정만 한다 (데미지/효과 없음).
        public bool TryResolve(Vector2 point, out Hurtbox best)
        {
            results.Clear();
            Physics2D.OverlapPoint(point, filter, results);
            best = null;
            foreach (var c in results)
            {
                if (!c.TryGetComponent(out Hurtbox h) || !h.isActiveAndEnabled || h.Owner == null) continue;
                if (best == null || h.Priority > best.Priority) best = h;
            }
            return best != null;
        }

        /// 판정 + 데미지 + 타격감. 명중하면 true.
        /// 데미지 = 총 데미지(부위 배수·각성 포함) × 적 방어 배율(방어력·그로기)
        public bool Shoot(Vector2 from, Vector2 point, GunStatsSO gun, float awakenMult, out HitInfo info)
        {
            info = default;
            if (!TryResolve(point, out var hb)) return false;

            info.hurtbox = hb;
            info.kind = hb.kind;
            info.point = point;
            Vector2 d = point - from;
            info.direction = d.sqrMagnitude > 0.0001f ? d.normalized : Vector2.right;
            float raw = gun ? gun.RawDamage(hb.kind, awakenMult) : 0f;
            info.damage = raw * EnemyDefenseSO.MultiplierOrDefault(hb.Owner.Defense, hb.kind, hb.Owner.IsGroggy);
            info.feedbackScale = HitFeedback.Instance ? HitFeedback.Instance.NextScale(hb) : 1f;

            info.damage = hb.Owner.TakeHit(info);
            if (HitFeedback.Instance) HitFeedback.Instance.Play(info, awakenMult > 1f);
            if (DamageNumbers.Instance && info.damage > 0f) DamageNumbers.Instance.Show(info);
            return true;
        }
    }
}
