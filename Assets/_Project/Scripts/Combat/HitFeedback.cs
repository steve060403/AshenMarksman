using UnityEngine;

namespace Ashen
{
    /// 타격감 연출 담당. 약점 연타 감쇠:
    /// 0.5초 안에 약점을 이어 맞히면 배율 x0.62 (최소 0.18), 0.5 이하이면 히트스톱 생략.
    /// 감쇠 대상은 흔들림/번쩍임/파편 수. 데미지는 그대로, 주먹 코어는 항상 최대.
    public class HitFeedback : MonoBehaviour
    {
        public static HitFeedback Instance { get; private set; }

        [SerializeField] HitFeelSO feel;

        static readonly Color Red = new Color32(0xFF, 0x2A, 0x2A, 0xFF);
        static readonly Color White = Color.white;
        static readonly Color Gray = new Color(0.6f, 0.6f, 0.6f, 1f);

        float lastWeakTime = -999f;
        float comboScale = 1f;

        public float CurrentComboScale => comboScale;

        void Awake() => Instance = this;

        /// 이번 타격의 효과 배율을 계산하고 연타 상태를 갱신한다.
        public float NextScale(Hurtbox hb)
        {
            if (!hb.IsWeakPoint) return 1f;

            // 시판처럼 주먹 코어도 연타 횟수에는 포함되지만 자기 자신은 항상 최대 효과
            float now = Time.unscaledTime;
            comboScale = (now - lastWeakTime <= feel.comboWindow)
                ? Mathf.Max(feel.comboMin, comboScale * feel.comboFalloff)
                : 1f;
            lastWeakTime = now;
            return hb.AlwaysMaxFeedback ? 1f : comboScale;
        }

        /// 시판 fire()의 연출을 그대로 옮김. 파편은 전방향(시판 burst 기본값).
        public void Play(in HitInfo hit, bool awakened)
        {
            float s = hit.feedbackScale;
            var fx = FxManager.Instance;
            var shake = CameraShake.Instance;
            var stop = HitStop.Instance;
            Vector2 omni = Vector2.zero;

            if (!hit.IsWeakPoint)
            {
                // 몸체: 히트스톱·흔들림 없음, 회색 파편 7개 + 대상 밝아짐
                if (shake && feel.bodyShake > 0f) shake.Add(feel.bodyShake);
                hit.hurtbox.Owner.Flash(feel.bodyFlash);
                if (fx) fx.Burst(hit.point, omni, feel.bodyDebrisCount, Gray, 0.8f, 3f, 0.03f, 0.55f, 9f, false);
                return;
            }

            if (stop && s > feel.hitstopCutoff) stop.Do(feel.hitstop * s);
            if (shake) shake.Add(feel.weakShake * s);
            hit.hurtbox.Owner.Flash(feel.weakFlash * s);
            if (fx)
            {
                fx.Burst(hit.point, omni, Mathf.RoundToInt(feel.shardCount * s) + 3, White, 1.8f, 6.2f, 0.04f, 0.55f, 9f, false);
                fx.Burst(hit.point, omni, Mathf.RoundToInt(feel.sparkCount * s) + 1, Red, 1f, 3.4f, 0.025f, 0.35f, 9f, true);
            }

            switch (hit.kind)
            {
                case HurtboxKind.FistCore:
                    if (stop) stop.Do(feel.fistHitstop);
                    if (shake) shake.Add(feel.fistShake);
                    if (fx) fx.Burst(hit.point, omni, feel.fistExtraShards, White, 3f, 9f, 0.07f, 0.55f, 9f, false);
                    break;
                case HurtboxKind.FlickCore:
                    if (fx) fx.Burst(hit.point, omni, Mathf.RoundToInt(feel.coreExtraShards * s) + 2, White, 3f, 8f, 0.065f, 0.55f, 9f, false);
                    break;
            }
        }
    }
}
