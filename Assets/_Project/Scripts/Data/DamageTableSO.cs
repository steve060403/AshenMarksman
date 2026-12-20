using UnityEngine;

namespace Ashen
{
    /// 부위별 기본 데미지.
    /// 몸체/눈: base x am x (그로기면 2). 코어/발사구: base x am.
    [CreateAssetMenu(menuName = "Ashen/Damage Table", fileName = "DamageTable")]
    public class DamageTableSO : ScriptableObject
    {
        public float body = 8f;
        public float eye = 32f;
        public float flickCore = 20f;
        public float fistCore = 90f;
        public float missilePort = 40f;
        public float trackingCore = 6f;
        public float groggyMult = 2f;

        public float Base(HurtboxKind kind) => kind switch
        {
            HurtboxKind.Body => body,
            HurtboxKind.Eye => eye,
            HurtboxKind.FlickCore => flickCore,
            HurtboxKind.FistCore => fistCore,
            HurtboxKind.MissilePort => missilePort,
            HurtboxKind.TrackingCore => trackingCore,
            _ => 0f
        };

        public static bool ScalesWithGroggy(HurtboxKind kind) =>
            kind == HurtboxKind.Body || kind == HurtboxKind.Eye;

        public float Compute(HurtboxKind kind, float awakenMult, bool groggy)
        {
            float mult = awakenMult;
            if (groggy && ScalesWithGroggy(kind)) mult *= groggyMult;
            return Base(kind) * mult;
        }
    }
}
