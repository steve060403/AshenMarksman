using UnityEngine;

namespace Ashen
{
    /// 총 수치. 기본값은 시판(index.html) fire()/startReload()/sfx.reload 기준. 길이·속도는 유닛(= 시판 px / 100).
    [CreateAssetMenu(menuName = "Ashen/Gun Stats", fileName = "GunStats")]
    public class GunStatsSO : ScriptableObject
    {
        [Header("Fire")]
        public int magSize = 8;
        public float fireInterval = 0.12f;
        public float reloadTime = 1.05f;
        [Tooltip("빈 탄창으로 쏘면 철컥 소리 후 이 시간 동안 다시 못 쏘고 장전 시작")]
        public float emptyClickDelay = 0.25f;
        [Tooltip("장전음 타이밍 (빼기, 끼우기, 노리쇠 당김, 노리쇠 복귀). 장전 시작 기준 초")]
        public float[] reloadStageTimes = { 0f, 0.42f, 0.8f, 0.9f };

        [Header("Recoil")]
        [Tooltip("총이 뒤로 밀리는 거리 (시판 11px / 각성 15px)")]
        public float recoilKick = 0.11f;
        public float awakenRecoilKick = 0.15f;
        [Tooltip("총구가 들리는 각도 (라디안, 시판 0.16 / 각성 0.22)")]
        public float muzzleRise = 0.16f;
        public float awakenMuzzleRise = 0.22f;
        [Tooltip("밀림 복귀: exp(-dt * 값)")]
        public float recoilReturn = 18f;
        public float riseReturn = 16f;

        [Header("Shake (유닛, 시판 4px / 각성 7px)")]
        public float shotShake = 0.04f;
        public float awakenShotShake = 0.07f;

        [Header("Tracer (시판 최대 4.5px, 각성 x1.8, 0.09초)")]
        public float tracerWidth = 0.045f;
        public float awakenTracerWidth = 0.081f;
        public float tracerLife = 0.09f;
        public float muzzleFlashSize = 0.22f;

        [Header("Casing (시판 vx 90~170px, vy 260~360px)")]
        public Vector2 casingSpeedX = new Vector2(0.9f, 1.7f);
        public Vector2 casingSpeedY = new Vector2(2.6f, 3.6f);
    }
}
