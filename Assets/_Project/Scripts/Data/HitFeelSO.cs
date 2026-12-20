using UnityEngine;

namespace Ashen
{
    /// 타격감 수치. 기본값은 시판(index.html) fire()/hurtBoss() 기준. 흔들림·속도는 유닛(= 시판 px / 100).
    [CreateAssetMenu(menuName = "Ashen/Hit Feel", fileName = "HitFeel")]
    public class HitFeelSO : ScriptableObject
    {
        [Header("Weak point (배율 s에 비례)")]
        [Tooltip("히트스톱 = hitstop * s (s가 cutoff 이하면 0)")]
        public float hitstop = 0.04f;
        public float weakShake = 0.08f;
        [Tooltip("피격 대상 밝아짐 세기 (0~1, 흰색으로 lerp)")]
        public float weakFlash = 0.3f;
        [Tooltip("흰 파편 = round(shardCount * s) + 3")]
        public int shardCount = 22;
        [Tooltip("붉은 불꽃 = round(sparkCount * s) + 1")]
        public int sparkCount = 6;
        [Tooltip("코어류(플릭 코어 등) 추가 파편 = round(coreExtraShards * s) + 2")]
        public int coreExtraShards = 14;

        [Header("Fist core (주먹 코어: 항상 최대)")]
        public float fistHitstop = 0.07f;
        public float fistShake = 0.14f;
        public int fistExtraShards = 24;

        [Header("Body")]
        public float bodyShake = 0f;
        public float bodyFlash = 0.3f;
        public int bodyDebrisCount = 7;

        [Header("Combo decay (약점 연타)")]
        public float comboWindow = 0.5f;
        public float comboFalloff = 0.62f;
        public float comboMin = 0.18f;
        [Tooltip("배율이 이 값 이하면 히트스톱 생략")]
        public float hitstopCutoff = 0.5f;
    }
}
