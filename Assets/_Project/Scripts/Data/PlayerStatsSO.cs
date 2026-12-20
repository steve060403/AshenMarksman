using UnityEngine;

namespace Ashen
{
    /// 플레이어 수치. 시판 픽셀값 / 100 = 유닛.
    [CreateAssetMenu(menuName = "Ashen/Player Stats", fileName = "PlayerStats")]
    public class PlayerStatsSO : ScriptableObject
    {
        [Header("Base")]
        public float maxHp = 100f;
        public float maxStamina = 100f;
        [Tooltip("마지막 소모 후 회복 시작까지 (초)")]
        public float staminaRegenDelay = 0.45f;
        public float staminaRegenPerSec = 45f;

        [Header("Move (시판 360 / 2300 / -830)")]
        public float moveSpeed = 3.6f;
        [Tooltip("vx = Lerp(vx, target, dt * accel)")]
        public float accel = 14f;
        public float gravity = 23f;
        public float jumpSpeed = 8.3f;

        [Header("Dash (시판 1150)")]
        public float dashCost = 34f;
        public float dashDuration = 0.16f;
        public float dashSpeed = 11.5f;
        public float dashInvuln = 0.22f;
        [Tooltip("시판: 2프레임마다 잔상, 0.25초 유지")]
        public float afterimageInterval = 0.033f;
        public float afterimageLife = 0.25f;

        [Header("Hurt")]
        public float hurtInvuln = 0.75f;

        [Header("Awaken (F)")]
        public float awakenMinStamina = 40f;
        public float awakenDuration = 5f;
        public float awakenDrainPerSec = 18f;
        public float awakenCooldown = 3f;
        public float awakenDamageMult = 1.5f;
    }
}
