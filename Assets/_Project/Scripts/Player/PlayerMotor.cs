using UnityEngine;

namespace Ashen
{
    /// 이동, 점프, 대시. Rigidbody2D(Dynamic, gravityScale 0)에 속도를 직접 넣고 중력도 직접 계산한다.
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class PlayerMotor : MonoBehaviour
    {
        [SerializeField] PlayerStatsSO stats;
        [SerializeField] SpriteRenderer body;
        [SerializeField] LayerMask groundMask;

        Rigidbody2D rb;
        BoxCollider2D col;
        PlayerInputReader input;
        PlayerStamina stamina;
        AimCursor aim;

        bool jumpQueued, dashQueued;
        float dashTimer, dashInvulnTimer, ghostTimer;
        int dashDir = 1;
        float lastVy;

        public bool Grounded { get; private set; }
        public bool IsDashing => dashTimer > 0f;
        public bool IsDashInvulnerable => dashInvulnTimer > 0f;
        public int Facing { get; private set; } = 1;
        public Vector2 Velocity => rb.linearVelocity;

        /// 효과음 등 연결용 훅 (구독자가 없어도 동작에 영향 없음)
        public event System.Action Jumped, Dashed;

        void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            col = GetComponent<BoxCollider2D>();
            input = GetComponent<PlayerInputReader>();
            stamina = GetComponent<PlayerStamina>();
            aim = GetComponent<AimCursor>();
            rb.gravityScale = 0f;
        }

        void Update()
        {
            if (input.JumpPressed) jumpQueued = true;
            if (input.DashPressed) dashQueued = true;

            Facing = aim.WorldPoint.x >= transform.position.x ? 1 : -1;

            if (dashInvulnTimer > 0f) dashInvulnTimer -= Time.deltaTime;

            if (IsDashing && body)
            {
                ghostTimer -= Time.deltaTime;
                if (ghostTimer <= 0f)
                {
                    ghostTimer = stats.afterimageInterval;
                    if (FxManager.Instance) FxManager.Instance.Ghost(body, new Color(1f, 1f, 1f, 0.4f), stats.afterimageLife);
                }
            }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            bool wasGrounded = Grounded;
            Grounded = CheckGround();
            Vector2 v = rb.linearVelocity;
            // 시판: 빠르게(4u/s 초과) 착지하면 바닥 먼지 5개
            if (Grounded && !wasGrounded && lastVy < -4f && FxManager.Instance)
                FxManager.Instance.Burst(new Vector2(transform.position.x, col.bounds.min.y), Vector2.up, 5,
                                         new Color(0.4f, 0.4f, 0.4f), 0.4f, 1.4f, 0.035f, 0.55f, 4f, true, 1.4f);
            float moveX = input.Move;

            if (dashQueued)
            {
                dashQueued = false;
                if (!IsDashing && stamina.TrySpend(stats.dashCost))
                {
                    dashTimer = stats.dashDuration;
                    dashInvulnTimer = stats.dashInvuln;
                    dashDir = Mathf.Abs(moveX) > 0.01f ? (int)Mathf.Sign(moveX) : Facing;
                    ghostTimer = 0f;
                    Dashed?.Invoke();
                    if (FxManager.Instance) // 시판: 뒤쪽으로 회색 먼지 8개
                        FxManager.Instance.Burst(new Vector2(transform.position.x, col.bounds.min.y + 0.04f), new Vector2(-dashDir, 0f),
                                                 8, new Color(0.47f, 0.47f, 0.47f), 0.6f, 2.2f, 0.035f, 0.55f, 2f, true, 0.5f);
                }
            }

            if (IsDashing)
            {
                dashTimer -= dt;
                v.x = dashDir * stats.dashSpeed;
                // 시판: 상승 속도는 매 프레임 절반, 하강 속도는 0. 중력 없음 (대시 끝나면 vx는 Lerp로 미끄러지며 감속)
                v.y = Mathf.Max(v.y, 0f) * 0.5f;
                if (jumpQueued && Grounded) DoJump(ref v);
                jumpQueued = false;
            }
            else
            {
                float target = moveX * stats.moveSpeed;
                v.x = Mathf.Lerp(v.x, target, Mathf.Min(1f, dt * stats.accel));
                v.y -= stats.gravity * dt;

                if (jumpQueued && Grounded) DoJump(ref v);
                jumpQueued = false;
            }

            rb.linearVelocity = v;
            lastVy = v.y;
        }

        /// 보스 공격 등에 맞아 튕겨 나감 (월드 유닛/초). null인 축은 그대로 둔다.
        public void Knockback(float? vx, float? vy)
        {
            if (!rb) return;
            var v = rb.linearVelocity;
            if (vx.HasValue) v.x = vx.Value;
            if (vy.HasValue) v.y = vy.Value;
            rb.linearVelocity = v;
            if (vy.HasValue && vy.Value > 0f) Grounded = false;
        }

        /// 가로 위치를 강제로 옮김 (박힌 주먹에서 밀어내기 등)
        public void SetX(float x)
        {
            if (!rb) return;
            var p = rb.position;
            p.x = x;
            rb.position = p;
            transform.position = new Vector3(x, transform.position.y, transform.position.z);
        }

        void DoJump(ref Vector2 v)
        {
            v.y = stats.jumpSpeed;
            Jumped?.Invoke();
        }

        bool CheckGround()
        {
            var b = col.bounds;
            var center = new Vector2(b.center.x, b.min.y - 0.02f);
            var size = new Vector2(b.size.x * 0.9f, 0.04f);
            return Physics2D.OverlapBox(center, size, 0f, groundMask);
        }
    }
}
