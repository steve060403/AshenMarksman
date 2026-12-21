using System;
using UnityEngine;

namespace Ashen
{
    /// HP 100, 피격 후 무적 0.75초, 대시 무적 중엔 피해 없음.
    /// 프로토타입에서는 디버그 키(K)로만 피격을 시험한다.
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] PlayerStatsSO stats;
        [SerializeField] SpriteRenderer body;

        PlayerMotor motor;
        float invulnTimer;
        Color bodyBase;

        public float Current { get; private set; }
        public float Max => stats.maxHp;
        public bool GodMode { get; set; }
        public bool IsInvulnerable => GodMode || invulnTimer > 0f || (motor && motor.IsDashInvulnerable);
        /// 피격 후 무적 중 (깜빡임 표시용)
        public bool HurtInvulnerable => invulnTimer > 0f;
        public bool IsDead => Current <= 0f;

        public event Action<float> Damaged;
        /// HP가 0이 된 순간 한 번 (구독자가 없어도 무관)
        public event Action Died;

        void Awake()
        {
            motor = GetComponent<PlayerMotor>();
            Current = stats.maxHp;
            if (body) bodyBase = body.color;
        }

        public bool TakeDamage(float amount)
        {
            if (IsInvulnerable || Current <= 0f) return false;
            Current = Mathf.Max(0f, Current - amount);
            invulnTimer = stats.hurtInvuln;
            // 시판 hurtPlayer: 흔들림 14px, 화면 번쩍임 0.25, 밝은 회색 파편 14개
            if (CameraShake.Instance) CameraShake.Instance.Add(0.14f);
            if (ScreenFlash.Instance) ScreenFlash.Instance.Hurt(0.25f);
            if (FxManager.Instance) FxManager.Instance.Burst((Vector2)transform.position + Vector2.up * 0.06f, Vector2.zero, 14,
                                                             new Color(0.81f, 0.81f, 0.81f), 1f, 3.8f, 0.04f, 0.55f, 9f, false);
            Damaged?.Invoke(amount);
            if (Current <= 0f) Died?.Invoke();
            return true;
        }

        void Update()
        {
            if (invulnTimer > 0f) invulnTimer -= Time.deltaTime;
            if (body)
            {
                // 피격 무적 중 깜빡임
                // 시판: 대시 중엔 깜빡이지 않음, 알파 0.35
                bool blink = invulnTimer > 0f && !(motor && motor.IsDashing) && Mathf.Repeat(Time.time, 0.1f) < 0.05f;
                var c = bodyBase;
                c.a = blink ? 0.35f : 1f;
                body.color = c;
            }
        }
    }
}
