using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashen
{
    public enum BossState { Barrage, Flick, Track, Laser, Charge, Hand, Missile, Roar, Groggy }

    /// 보스/전투 흐름 효과음 종류. BossSfx가 큐로 바꿔 튼다.
    public enum BossSfxId { Volley, CoreSpawn, LaserCharge, LaserFire, Groggy, Rumble, Roar, Slam, Clap, Whoosh, HatchOpen, MissileLaunch, MissileBoom, Win, Lose }

    /// 잿빛 거상 (시판 index.html 보스전을 그대로 옮김).
    /// 로직은 시판 픽셀 좌표(1280x720, y 아래로)에서 돌고, 그림·판정만 월드로 바꾼다.
    /// 흐름(메뉴/등장/전투/종료)은 BossFightGame이 Simulate/Pose를 불러 진행한다.
    ///   ColossusBoss.cs          상태·탄막·패턴 (시판 updBoss 등)
    ///   ColossusBoss.Hurtboxes.cs 피격 판정 (시판 inBoss/fire 판정)
    ///   ColossusBoss.Draw.cs      그리기 (시판 drawColossus 등)
    [ExecuteAlways]
    public partial class ColossusBoss : MonoBehaviour, IDamageable
    {
        public const float P1HP = 6200f, P2HP = 9300f, BMAX = P1HP + P2HP; // 2페이즈 체력 = 1페이즈의 1.5배
        const float W = Px.W, GY = Px.GY;
        const float PI = Mathf.PI;

        [Header("플레이어 (비우면 자동으로 찾음)")]
        [SerializeField] PlayerMotor playerMotor;
        [SerializeField] PlayerHealth playerHealth;
        [SerializeField] AimCursor aimCursor;

        [Header("방어")]
        [Tooltip("방어력·그로기 배수. 비우면 기본값(방어력 100)")]
        [SerializeField] EnemyDefenseSO defense;
        public EnemyDefenseSO Defense => defense;

        /// 효과음 (종류, 길이 힌트: 레이저 충전 시간 등. 없으면 0)
        public event Action<BossSfxId, float> Sound;
        /// HP 0 → 1.6초 붕괴 연출이 끝난 순간
        public event Action Defeated;

        // ---------- 시판 B ----------
        BossState state = BossState.Barrage;
        float hp = BMAX, t, st, shootT = 1.6f, patT = 6f, hitT, hitK = 1f, dying;
        float sx, oy, hy = 170f, ex = 640f, ey = 200f, droop, handT = 4.5f, hatch, hatchT, turn;
        bool nextIsFlick = true, dead, roared;
        int volley, handN, phase = 1;
        readonly float[] hl = new float[2], hlT = new float[2];
        readonly bool[] hh = new bool[2];
        float lagHp = BMAX;
        float clock; // 그림용 시계 (시판 T)

        public float Hp => hp;
        public float LagHp => lagHp;
        public int Phase => phase;
        public BossState State => state;
        public bool Dead => dead;
        public bool IsGroggy => state == BossState.Groggy;
        public float GroggyLeft => st;
        public bool NextIsFlick => nextIsFlick;
        public float PatternTimer => patT;

        /// 전투 중에만 true (시판 state === 'play'). 패턴 시작/플레이어 피격 조건.
        public bool Playable { get; set; }
        /// 등장 연출 시간. 연출 중이 아니면 음수.
        public float IntroT { get; set; } = -1f;

        // ---------- 패턴 상태 ----------
        sealed class Q { public float d; public Action fn; public bool done; }
        sealed class Bullet
        {
            public float x, y, vx, vy, r, g = 60f, wait, sp, flash;
            public Rock rock;
        }
        sealed class Rock { public Vector2[] pts; public float rot, vr, sh; } // pts = (각도, 반지름)
        sealed class Wave { public float x, d; public bool hit; }
        sealed class Missile { public float x, y, vx, vy, d; public float? tx; public int ph; } // 0 up, 1 wait, 2 down
        sealed class Fist { public float x, y, s, sc = 1.05f; public bool core, fast; }
        sealed class Core { public float x, y, r, born, ph; public bool alive, sp; }
        sealed class FlickP { public float t, limit; public Core[] cores; public bool sim; }
        sealed class TrackP { public float t, dur, gauge, ph, x, y, r; public int hits, need; public bool hover; }
        sealed class LaserP { public float t, charge, lockT, fire, a0, a1, ang; public bool sweep, hit, reg, fired; }
        sealed class ChargeP { public float t; public int ph; public bool hit; } // 0 wind, 1 sweep, 2 back
        sealed class HandP { public bool clap; public string ph; public float t, mx, x, lockX; public bool hit; public int[] seq; public int i; }
        sealed class MslP { public int ph; public float t; public int fired; } // 0 open, 1 launch, 2 sky, 3 close

        readonly List<Q> queue = new List<Q>();
        readonly List<Bullet> bullets = new List<Bullet>();
        readonly List<Wave> waves = new List<Wave>();
        readonly List<Missile> missiles = new List<Missile>();
        readonly List<Fist> ff = new List<Fist>();
        FlickP flick;
        TrackP track;
        LaserP laser;
        ChargeP charge;
        HandP hand;
        MslP msl;

        // 시판의 'n프레임마다' 효과를 60fps 기준 시간 간격으로
        float accEmber, accDeath, accSweepDust, accChargeDust, accWave, accSmoke, accMslSmoke;

        static readonly float[][] Pipes =
        {
            new[] { -150f, 200f, -232f, -12f, 44f }, new[] { -62f, 170f, -84f, -34f, 52f },
            new[] { 62f, 170f, 86f, -30f, 52f }, new[] { 150f, 200f, 236f, -8f, 44f },
        };

        // ================= 수명 =================

        void Awake()
        {
            FindPlayer();
            if (Application.isPlaying) BuildHurtboxes();
        }

        void FindPlayer()
        {
            if (!playerMotor) playerMotor = FindAnyObjectByType<PlayerMotor>();
            if (!playerHealth && playerMotor) playerHealth = playerMotor.GetComponent<PlayerHealth>();
            if (!aimCursor && playerMotor) aimCursor = playerMotor.GetComponent<AimCursor>();
        }

        // ---------- 플레이어 (시판 P) ----------
        Vector2 PP => playerMotor ? Px.FromWorld(playerMotor.transform.position) : new Vector2(300f, GY);
        float PX => PP.x;
        float PY => PP.y;
        float PVx => playerMotor ? playerMotor.Velocity.x * 100f : 0f;
        bool PInv => playerHealth && playerHealth.IsInvulnerable;
        Vector2 Mouse => aimCursor ? Px.FromWorld(aimCursor.WorldPoint) : new Vector2(W * 0.6f, Px.H * 0.45f);

        void HurtPlayer(float d)
        {
            if (Playable && playerHealth) playerHealth.TakeDamage(d);
        }

        /// 시판 P.vx/P.vy 대입 (px/s, y 아래 기준)
        void KnockPlayer(float? vx, float? vy)
        {
            if (playerMotor) playerMotor.Knockback(vx * 0.01f, vy.HasValue ? -vy.Value * 0.01f : (float?)null);
        }

        void Snd(BossSfxId id, float dur = 0f) => Sound?.Invoke(id, dur);

        static bool Every(ref float acc, float period, float dt)
        {
            acc += dt;
            if (acc < period) return false;
            acc = acc - period > period ? 0f : acc - period;
            return true;
        }

        static float Rand(float a, float b) => UnityEngine.Random.Range(a, b);
        static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        static float Hypot(float x, float y) => Mathf.Sqrt(x * x + y * y);

        // ================= 자세 (시판 poseBoss) =================

        public void Pose(float dt)
        {
            t += dt;
            clock += dt;
            bool g = state == BossState.Groggy;
            droop += ((g ? 1f : state == BossState.Roar ? -0.6f : 0f) - droop) * Mathf.Min(1f, dt * 3f);
            for (int i = 0; i < 2; i++)
            {
                hl[i] += (hlT[i] - hl[i]) * Mathf.Min(1f, dt * 7f);
                hh[i] = hl[i] > 340f;
            }
            hatch += (hatchT - hatch) * Mathf.Min(1f, dt * 6f);
            sx = Mathf.Sin(t * 0.5f) * 14f + (g ? Mathf.Sin(t * 9f) * 3f : 0f);
            float intro = IntroT >= 0f ? Mathf.Pow(1f - Clamp(IntroT / 2.4f, 0f, 1f), 3f) * 460f : 0f;
            oy = Mathf.Sin(t * 1.2f) * 4f + droop * 30f + (dead ? (1.6f - dying) * 90f : 0f) + intro;
            hy = 170f + Mathf.Sin(t * 1.2f + 0.5f) * 6f + droop * 55f + oy;
            float lx = Clamp((PX - 640f) / 600f, -1f, 1f);
            float tt = laser != null && laser.sweep ? Clamp(Mathf.Cos(laser.ang) * 1.7f, -1f, 1f) : 0f;
            turn += (tt - turn) * Mathf.Min(1f, dt * 9f);
            ex = 640f + sx + 18f + lx * 8f * (1f - Mathf.Abs(turn)) + turn * 30f + Mathf.Sin(t * 2.1f) * 5f;
            ey = hy + 28f + Mathf.Sin(t * 1.6f) * 3f;
        }

        public bool EyeOpen => !dead && !(IntroT >= 0f && IntroT < 2.4f) &&
                               (state == BossState.Barrage || state == BossState.Groggy || state == BossState.Roar);
        float EyeR => state == BossState.Groggy ? 25f : state == BossState.Roar ? 24f : phase == 2 ? 17f : 15f;
        public Vector2 EyePx => new Vector2(ex, ey);
        public float HeadY => hy;

        /// 모든 상태에서 매 프레임 (시판 updFx 중 거상 관련: 굴뚝 연기, 체력 잔상 바)
        public void TickAmbient(float dt)
        {
            if (dt > 0f && Every(ref accSmoke, 4f / 60f, dt) && !(dead && dying <= 0f))
            {
                var fx = FxManager.Instance;
                if (fx)
                    foreach (var p in Pipes)
                        if (UnityEngine.Random.value < 0.5f)
                            fx.Puff(Px.ToWorld(640f + sx + p[2], p[3] + oy), Rand(10f, 18f) * 0.01f, Px.Gray(140, 0.2f),
                                    new Vector2((Rand(-14f, 14f) + p[2] * 0.08f) * 0.01f, -Rand(-40f, -22f) * 0.01f), 0.14f, 4f, -45);
            }
            lagHp += (hp - lagHp) * Mathf.Min(1f, dt * 3f);
        }

        // ================= 전투 (시판 updBoss + 탄/파동/미사일) =================

        public void Simulate(float dt)
        {
            UpdBoss(dt);
            UpdBullets(dt);
            UpdWaves(dt);
            UpdMissiles(dt);
            SyncHurtboxes();
        }

        /// 패배 후 종료 화면: 쓰러지는 중이면 연출만 계속 (시판 state==='end')
        public void SimulateEnd(float dt)
        {
            if (dead && dying > 0f) UpdBoss(dt);
            SyncHurtboxes();
        }

        void UpdBoss(float dt)
        {
            Pose(dt);
            hitT -= dt;
            if (dead)
            {
                dying -= dt;
                if (Every(ref accDeath, 3f / 60f, dt))
                {
                    Px.Burst(640f + Rand(-420f, 420f), Rand(150f, 520f), 10, min: 200f, max: 700f);
                    Px.Shake(10f);
                }
                if (dying <= 0f && Playable)
                {
                    Playable = false;
                    Defeated?.Invoke();
                }
                return;
            }

            for (int i = 0; i < queue.Count; i++)
            {
                var q = queue[i];
                if (q.done) continue;
                q.d -= dt;
                if (q.d <= 0f) { q.done = true; q.fn(); }
            }
            queue.RemoveAll(q => q.done);

            switch (state)
            {
                case BossState.Barrage:
                    shootT -= dt; if (shootT <= 0f) BossVolley();
                    patT -= dt; handT -= dt;
                    if (patT <= 0f) StartPattern(nextIsFlick);
                    else if (handT <= 0f && patT > 3f) StartHand(null);
                    break;
                case BossState.Hand: UpdHand(dt); break;
                case BossState.Missile: UpdMissile(dt); break;
                case BossState.Roar:
                    st -= dt; Px.Shake(3f);
                    if (st < 1.5f && !roared)
                    {
                        roared = true; Snd(BossSfxId.Slam); Px.Shake(22f);
                        Px.Burst(640f + sx, GY - 10f, 40, Px.Hex("#8a8a8a"), 150f, 600f, dir: -PI / 2f, spread: 1.4f);
                    }
                    if (st <= 0f) { state = BossState.Barrage; patT = 5f; shootT = 0.8f; handN = 2; StartHand("missile"); }
                    break;
                case BossState.Flick: UpdFlick(dt); break;
                case BossState.Track: UpdTrack(dt); break;
                case BossState.Laser: UpdLaser(dt); break;
                case BossState.Charge: UpdCharge(dt); break;
                case BossState.Groggy:
                    st -= dt; if (st <= 0f) EndPattern();
                    break;
            }
        }

        // ---------- 피해 ----------

        /// 시판 hurtBoss. 실제로 깎인 양을 돌려준다.
        float HurtBoss(float d, float x, float y, bool big, bool showNumber)
        {
            if (dead || !(d > 0f) || state == BossState.Roar) return 0f;
            hp = Mathf.Max(0f, hp - d);
            hitT = 0.06f; hitK = 1f;
            if (showNumber && DamageNumbers.Instance) DamageNumbers.Instance.ShowAt(Px.ToWorld(x, y), d, big);
            if (phase == 1 && hp <= P2HP) { hp = P2HP; EnterPhase2(); return d; }
            if (hp <= 0f)
            {
                dead = true; dying = 1.6f;
                flick = null; track = null; laser = null; charge = null;
                bullets.Clear(); queue.Clear(); hlT[0] = hlT[1] = 0f; ff.Clear(); waves.Clear();
                hand = null; missiles.Clear(); msl = null; hatchT = 0f;
                Snd(BossSfxId.Groggy); Snd(BossSfxId.Rumble); Px.Shake(22f);
            }
            return d;
        }

        /// 2페이즈 진입: 무적 포효 → 강화 탄막
        void EnterPhase2()
        {
            phase = 2; roared = false;
            flick = null; track = null; laser = null; charge = null; hand = null; msl = null;
            ff.Clear(); hatchT = 0f; hlT[0] = hlT[1] = 0f; queue.Clear();
            foreach (var b in bullets) Px.Burst(b.x, b.y, 4, Px.Hex("#444444"), 40f, 160f, shard: false);
            bullets.Clear();
            state = BossState.Roar; st = 2.4f;
            Px.HitStop(0.15f); Px.Shake(28f); Px.Flash(0.45f); Snd(BossSfxId.Roar);
            Px.Burst(ex, ey, 90, min: 300f, max: 1100f, sz0: 3f, sz1: 12f);
            Px.Burst(ex, ey, 20, Px.Red, 200f, 600f, shard: false);
            if (DamageNumbers.Instance) DamageNumbers.Instance.ShowText(Px.ToWorld(640f, 330f), "PHASE II", 1.6f, 72);
        }

        void Groggy(float dmg)
        {
            state = BossState.Groggy; st = 3.2f;
            Px.HitStop(0.12f); Px.Shake(18f); Px.Flash(0.22f); Snd(BossSfxId.Groggy);
            Px.Burst(ex, ey, 70, min: 250f, max: 900f, sz0: 3f, sz1: 10f);
            HurtBoss(dmg, 640f, hy - 40f, true, true);
        }

        // ---------- 탄막 ----------

        void ShootFrom(float x, float y, float a, float sp)
            => bullets.Add(new Bullet { x = x, y = y, vx = Mathf.Cos(a) * sp, vy = Mathf.Sin(a) * sp, r = 9f });

        Vector2 MouthPx => new Vector2(640f + sx, hy + 90f);
        float AimFrom(Vector2 o) => Mathf.Atan2(PY - 30f - o.y, PX - o.x);

        void After(float d, Action fn) => queue.Add(new Q { d = d, fn = fn });

        /// 6종 탄막 순환: 부채꼴 → 나선 → 손 포물선 → 잿가루 비 → 정지 후 재조준 고리 → 연속 저격.
        /// 2페이즈: 탄 수 증가, 탄속 1.22배, 다음 탄막까지 간격 0.75배
        void BossVolley()
        {
            bool p2 = phase == 2;
            int k = volley++ % 6;
            float rage = 1f - hp / BMAX, sp = (260f + rage * 110f) * (p2 ? 1.22f : 1f);
            var m = MouthPx;
            float next = 1.15f - 0.45f * rage;

            if (k == 0)
            {
                float a = AimFrom(m), gap = p2 ? 0.11f : 0.15f;
                int n = p2 ? 4 : 2;
                for (int i = -n; i <= n; i++) ShootFrom(m.x, m.y, a + i * gap, sp);
                if (p2)
                    After(0.3f, () =>
                    {
                        var m2 = MouthPx; float a2 = AimFrom(m2);
                        for (int i = -3; i <= 3; i++) ShootFrom(m2.x, m2.y, a2 + (i + 0.5f) * 0.11f, sp * 0.9f);
                        Snd(BossSfxId.Volley);
                    });
            }
            else if (k == 1)
            {
                float o = Rand(0f, 6.28f), dir = UnityEngine.Random.value < 0.5f ? 1f : -1f, step = p2 ? 0.42f : 0.38f;
                int arms = 2, steps = p2 ? 18 : 16;
                for (int i = 0; i < steps; i++)
                {
                    int ii = i;
                    After(ii * 0.075f, () =>
                    {
                        var m2 = MouthPx;
                        for (int j = 0; j < arms; j++) ShootFrom(m2.x, m2.y, o + dir * ii * step + j * 6.283f / arms, sp * (p2 ? 0.66f : 0.78f));
                        if (ii % 3 == 0) Snd(BossSfxId.Volley);
                    });
                }
                next += 1.2f;
            }
            else if (k == 2)
            {
                int waves2 = p2 ? 2 : 1;
                for (int w = 0; w < waves2; w++)
                {
                    int ww = w;
                    After(ww * 0.45f, () =>
                    {
                        for (int s = -1; s <= 1; s += 2)
                        {
                            float ox = 640f + sx + s * 470f, oyy = 420f + oy;
                            int n = (p2 ? 11 : 7) + Mathf.RoundToInt(rage * 3f);
                            for (int i = 0; i < n; i++)
                                ShootFrom(ox, oyy, -PI / 2f + s * 0.2f + ((float)i / (n - 1) - 0.5f) * 2.6f + ww * 0.12f, sp * 0.72f);
                        }
                        Snd(BossSfxId.Volley);
                    });
                }
                if (p2) next += 0.4f;
            }
            else if (k == 3)
            {
                int n = p2 ? 30 : 18;
                for (int i = 0; i < n; i++)
                {
                    int ii = i;
                    After(ii * (p2 ? 0.055f : 0.08f), () =>
                    {
                        int pn = 6 + UnityEngine.Random.Range(0, 3);
                        float rr = Rand(12f, 17f);
                        var pts = new Vector2[pn];
                        for (int j = 0; j < pn; j++) pts[j] = new Vector2((float)j / pn * 6.283f + Rand(-0.25f, 0.25f), rr * Rand(0.72f, 1.25f));
                        bullets.Add(new Bullet
                        {
                            x = Rand(30f, W - 30f), y = -24f, vx = Rand(-20f, 20f), vy = Rand(110f, 180f) * (p2 ? 1.25f : 1f),
                            r = rr * 0.68f, g = p2 ? 320f : 250f,
                            rock = new Rock { pts = pts, rot = Rand(0f, 6.28f), vr = Rand(-5f, 5f), sh = Rand(0f, 1f) }
                        });
                        if (ii % 4 == 0) Snd(BossSfxId.Volley);
                    });
                }
                next += 1.3f;
            }
            else if (k == 4)
            {
                int n = (p2 ? 20 : 12) + Mathf.RoundToInt(rage * 4f);
                float o = Rand(0f, 6.28f);
                for (int i = 0; i < n; i++)
                {
                    float a = o + (float)i / n * 6.283f;
                    bullets.Add(new Bullet
                    {
                        x = ex, y = ey, vx = Mathf.Cos(a) * 320f, vy = Mathf.Sin(a) * 320f, r = 9f,
                        wait = (p2 ? 0.65f : 0.8f) + i * (p2 ? 0.03f : 0.045f), sp = sp * 1.3f, g = 0f
                    });
                }
                next += 1f;
            }
            else
            {
                int n = p2 ? 7 : 4;
                for (int i = 0; i < n; i++)
                    After(i * (p2 ? 0.11f : 0.14f), () =>
                    {
                        var m2 = MouthPx; float a = AimFrom(m2);
                        ShootFrom(m2.x, m2.y, a + Rand(-0.06f, 0.06f), sp * 1.2f);
                        if (p2) { ShootFrom(m2.x, m2.y, a - 0.22f, sp * 1.1f); ShootFrom(m2.x, m2.y, a + 0.22f, sp * 1.1f); }
                        Snd(BossSfxId.Volley);
                    });
            }
            shootT = next * (p2 ? 0.75f : 1f);
            Snd(BossSfxId.Volley);
        }

        void UpdBullets(float dt)
        {
            float px = PX, py = PY;
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                var b = bullets[i];
                if (b.wait > 0f)
                {
                    b.wait -= dt;
                    b.vx *= Mathf.Exp(-dt * 5f); b.vy *= Mathf.Exp(-dt * 5f);
                    if (b.wait <= 0f)
                    {
                        float a = Mathf.Atan2(py - 30f - b.y, px - b.x);
                        b.vx = Mathf.Cos(a) * b.sp; b.vy = Mathf.Sin(a) * b.sp; b.flash = 0.15f;
                    }
                }
                else b.vy += b.g * dt;
                if (b.flash > 0f) b.flash -= dt;
                b.x += b.vx * dt; b.y += b.vy * dt;
                if (b.rock != null) b.rock.rot += b.rock.vr * dt;

                float cx = Clamp(b.x, px - 10f, px + 10f), cy = Clamp(b.y, py - 56f, py);
                if (Hypot(cx - b.x, cy - b.y) < b.r && !PInv)
                {
                    HurtPlayer(10f);
                    Px.Burst(b.x, b.y, 8, Px.Hex("#333333"), 60f, 200f, shard: false);
                    bullets.RemoveAt(i); continue;
                }
                if (b.y > GY)
                {
                    if (b.rock != null)
                    {
                        Px.Burst(b.x, GY - 2f, 7, Px.Hex("#7a7a7a"), 80f, 260f, 2f, 5f, dir: -PI / 2f, spread: 1.1f);
                        Px.Burst(b.x, GY, 3, Px.Hex("#3a3a3a"), 20f, 70f, shard: false, grav: -30f, dir: -PI / 2f, spread: 0.8f);
                    }
                    else Px.Burst(b.x, GY, 4, Px.Hex("#444444"), 40f, 140f, shard: false, dir: -PI / 2f, spread: 1f);
                    bullets.RemoveAt(i); continue;
                }
                if (!(b.x > -30f && b.x < W + 30f && b.y > -60f)) bullets.RemoveAt(i);
            }
        }

        void UpdWaves(float dt)
        {
            bool dust = Every(ref accWave, 3f / 60f, dt);
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.x += w.d * 660f * dt;
                if (dust) Px.Burst(w.x, GY - 4f, 2, Px.Hex("#888888"), 80f, 220f, shard: false, life: 0.6f, dir: -PI / 2f - w.d * 0.4f, spread: 0.4f);
                if (!w.hit && !PInv && Mathf.Abs(PX - w.x) < 24f && PY > GY - 34f)
                {
                    w.hit = true; HurtPlayer(15f); KnockPlayer(null, -420f);
                }
                if (!(w.x > -80f && w.x < W + 80f)) waves.RemoveAt(i);
            }
        }

        // ---------- 패턴 공통 ----------

        void ClearPatterns()
        {
            flick = null; track = null; laser = null; charge = null; hand = null; msl = null;
            queue.Clear(); ff.Clear(); hatchT = 0f;
        }

        /// 플릭(true) / 트래킹(false)
        public void StartPattern(bool isFlick)
        {
            if (!Playable || dead) return;
            ClearPatterns();
            hlT[0] = hlT[1] = 0f;
            if (isFlick)
            {
                bool sim = UnityEngine.Random.value < 0.5f;
                var cores = new Core[4];
                float px = PX, py = PY;
                for (int i = 0; i < 4; i++)
                {
                    Vector2 p; int tries = 0;
                    bool bad;
                    do
                    {
                        p = new Vector2(Rand(140f, 1140f), Rand(120f, 470f)); tries++;
                        bad = Hypot(p.x - px, p.y - py) < 120f;
                        for (int j = 0; j < i && !bad; j++) bad = Hypot(cores[j].x - p.x, cores[j].y - p.y) < 150f;
                    } while (tries < 60 && bad);
                    cores[i] = new Core { x = p.x, y = p.y, r = 19f, alive = true, born = sim ? 0.25f : 0.25f + i * 0.5f, ph = Rand(0f, 6f) };
                }
                flick = new FlickP { t = 0f, limit = 3.5f, cores = cores, sim = sim };
                state = BossState.Flick; nextIsFlick = false;
            }
            else
            {
                track = new TrackP { dur = 7f, need = 14, x = 640f, y = 390f, r = 17f };
                state = BossState.Track; shootT = 1.4f; nextIsFlick = true;
                Snd(BossSfxId.LaserCharge, 1.2f);
            }
        }

        void EndPattern()
        {
            state = BossState.Barrage; patT = 8f; shootT = 1.2f;
            hlT[0] = hlT[1] = 0f; ff.Clear();
            handT = Mathf.Max(handT, 3.5f);
        }

        void UpdFlick(float dt)
        {
            var f = flick;
            f.t += dt;
            foreach (var c in f.cores)
            {
                if (!c.sp && f.t >= c.born)
                {
                    c.sp = true; Snd(BossSfxId.CoreSpawn);
                    Px.Burst(c.x, c.y, 6, Px.Hex("#bbbbbb"), 40f, 120f, shard: false, grav: 0f);
                }
                c.ph += dt * 2f;
            }
            bool allDead = true;
            foreach (var c in f.cores) if (c.alive) { allDead = false; break; }
            if (allDead) { flick = null; Groggy(320f); }
            else if (f.t >= f.limit + 0.25f)
            {
                foreach (var c in f.cores)
                    if (c.alive && c.sp) Px.Burst(c.x, c.y, 8, Px.Hex("#666666"), 30f, 120f, shard: false, grav: 100f);
                flick = null;
                state = BossState.Laser;
                laser = new LaserP { charge = 1.15f, lockT = 0.3f, fire = 0.5f, ang = AimFrom(EyePx) };
                Snd(BossSfxId.LaserCharge, 1.4f);
            }
        }

        void UpdTrack(float dt)
        {
            // 트래킹 중에도 일반 탄막은 계속된다 (간격만 1.25배로 여유)
            shootT -= dt; if (shootT <= 0f) { BossVolley(); shootT *= 1.25f; }
            var tr = track;
            tr.t += dt; tr.ph += dt * (1.8f + tr.t * 0.08f);
            tr.x = 640f + sx + Mathf.Sin(tr.ph) * 170f;
            tr.y = 390f + oy + Mathf.Sin(tr.ph * 2f) * 70f;
            var mp = Mouse;
            tr.hover = Hypot(mp.x - tr.x, mp.y - tr.y) < tr.r + 10f;
            tr.gauge += ((float)tr.hits / tr.need * 100f - tr.gauge) * Mathf.Min(1f, dt * 12f);
            if (tr.hits >= tr.need) { track = null; Groggy(260f); }
            else if (tr.t >= tr.dur)
            {
                track = null; state = BossState.Charge;
                charge = new ChargeP(); Snd(BossSfxId.Rumble);
            }
        }

        void UpdLaser(float dt)
        {
            var L = laser;
            L.t += dt;
            if (L.sweep)
            {
                float k = Clamp((L.t - L.charge - L.lockT) / L.fire, 0f, 1f), e = k * k * (3f - 2f * k);
                L.ang = L.a0 + (L.a1 - L.a0) * e;
            }
            else if (L.t < L.charge)
            {
                float d = AimFrom(EyePx) - L.ang;
                d = Mathf.Atan2(Mathf.Sin(d), Mathf.Cos(d));
                L.ang += Clamp(d, -0.95f * dt, 0.95f * dt);
            }
            if (L.t >= L.charge + L.lockT)
            {
                if (!L.fired)
                {
                    L.fired = true; Snd(BossSfxId.LaserFire); Px.Shake(16f); Px.Flash(0.18f);
                    if (L.sweep) Snd(BossSfxId.Roar);
                }
                Px.Shake(6f);
                if (L.sweep && Every(ref accSweepDust, 2f / 60f, dt))
                {
                    float c = Mathf.Cos(L.ang), s = Mathf.Sin(L.ang);
                    if (s > 0.05f)
                    {
                        float d = (GY - ey) / s, fx = ex + c * d;
                        if (fx > -40f && fx < W + 40f) Px.Burst(fx, GY - 2f, 3, Px.Hex("#d0d0d0"), 120f, 380f, sz1: 4f, dir: -PI / 2f, spread: 0.9f);
                    }
                }
                if (!L.hit)
                {
                    float dx = PX - ex, dy = PY - 26f - ey, c = Mathf.Cos(L.ang), s = Mathf.Sin(L.ang);
                    if (dx * c + dy * s > 0f && Mathf.Abs(-dx * s + dy * c) < 38f && !PInv)
                    {
                        L.hit = true; HurtPlayer(L.sweep ? 28f : 34f);
                    }
                }
                if (L.t >= L.charge + L.lockT + L.fire)
                {
                    bool reg = L.reg;
                    laser = null;
                    if (reg) EndHand(); else EndPattern();
                }
            }
        }

        void UpdCharge(float dt)
        {
            var c = charge;
            c.t += dt;
            if (c.ph == 0)
            {
                hlT[0] = 0f; hlT[1] = 430f;
                if (c.t > 0.9f)
                {
                    c.ph = 1; c.t = 0f; Snd(BossSfxId.Rumble); Px.Shake(10f);
                    ff.Clear(); ff.Add(new Fist { x = W + 260f, y = GY - 62f, s = -1f, sc = 1.05f, fast = true });
                }
            }
            else if (c.ph == 1)
            {
                var f = ff[0];
                f.x -= 1650f * dt; Px.Shake(5f);
                if (Every(ref accChargeDust, 2f / 60f, dt))
                    Px.Burst(f.x + 60f, GY - Rand(0f, 20f), 4, Px.Hex("#777777"), 120f, 380f, shard: false, dir: -PI * 0.8f, spread: 0.5f);
                if (!c.hit && !PInv && Mathf.Abs(PX - f.x) < 140f && PY > 505f)
                {
                    c.hit = true; HurtPlayer(30f); KnockPlayer(-900f, -500f);
                }
                if (f.x < -300f) { c.ph = 2; c.t = 0f; ff.Clear(); hlT[0] = hlT[1] = 0f; }
            }
            else if (c.t > 1f) { charge = null; EndPattern(); }
        }

        // ---------- 손 패턴 / 2페이즈 특수 ----------

        /// 내려찍기(1회/3연속), 손뼉, 2페이즈 미사일·레이저·휩쓸기. kind가 null이면 순환.
        public void StartHand(string kind)
        {
            if (!Playable || dead) return;
            ClearPatterns();
            if (kind == null)
            {
                string[] rot = phase == 2
                    ? new[] { "slam1", "missile", "sweep", "clap", "laser", "missile", "slam3", "sweep" }
                    : new[] { "slam1", "clap", "slam3" };
                kind = rot[handN++ % rot.Length];
            }
            if (kind == "missile")
            {
                state = BossState.Missile; msl = new MslP(); hatchT = 1f; Snd(BossSfxId.HatchOpen);
                return;
            }
            // 휩쓸기 레이저: 플레이어 반대편 바닥에서 시작해 얼굴을 돌리며 반대쪽 끝까지 쓸어낸다
            if (kind == "sweep")
            {
                bool l2r = PX >= 640f;
                float a0 = l2r ? 2.75f : 0.39f, a1 = l2r ? 0.39f : 2.75f;
                state = BossState.Laser;
                laser = new LaserP { charge = 1.35f, lockT = 0.25f, fire = 1.75f, sweep = true, a0 = a0, a1 = a1, ang = a0, reg = true };
                Snd(BossSfxId.LaserCharge, 1.6f);
                return;
            }
            if (kind == "laser")
            {
                state = BossState.Laser;
                laser = new LaserP { charge = 1.15f, lockT = 0.3f, fire = 0.5f, ang = AimFrom(EyePx), reg = true };
                Snd(BossSfxId.LaserCharge, 1.4f);
                return;
            }
            if (kind == "clap")
            {
                hand = new HandP { clap = true, ph = "lift", mx = PX };
                hlT[0] = hlT[1] = 430f;
            }
            else
            {
                int n = kind == "slam3" ? 3 : 1, first = PX < 640f ? 0 : 1;
                var seq = new int[n];
                for (int i = 0; i < n; i++) seq[i] = (first + i) % 2;
                hand = new HandP { ph = "lift", seq = seq, x = PX };
                if (n > 1) { hlT[0] = hlT[1] = 430f; }
                else if (seq[0] == 1) { hlT[0] = 0f; hlT[1] = 430f; }
                else { hlT[0] = 430f; hlT[1] = 0f; }
            }
            state = BossState.Hand;
            Snd(BossSfxId.Rumble);
        }

        void EndHand()
        {
            hand = null; ff.Clear(); hlT[0] = hlT[1] = 0f; hatchT = 0f;
            state = BossState.Barrage;
            handT = phase == 2 ? Rand(4f, 5.5f) : Rand(5.5f, 7.5f);
            shootT = 0.9f;
        }

        void SlamImpact(float x)
        {
            Px.Shake(22f); Px.HitStop(0.05f); Snd(BossSfxId.Slam); Px.Flash(0.08f);
            Px.Burst(x, GY - 10f, 26, Px.Hex("#5a5a5a"), 200f, 700f, 3f, 9f, dir: -PI / 2f, spread: 1.3f);
            Px.Burst(x, GY - 20f, 14, min: 150f, max: 500f);
            if (Mathf.Abs(PX - x) < 125f && PY > GY - 200f) HurtPlayer(25f);
            waves.Add(new Wave { x = x - 115f, d = -1f });
            waves.Add(new Wave { x = x + 115f, d = 1f });
        }

        void UpdHand(float dt)
        {
            var h = hand;
            h.t += dt;
            if (!h.clap)
            {
                var f = ff.Count > 0 ? ff[0] : null;
                switch (h.ph)
                {
                    case "lift":
                        if (h.t > 0.5f)
                        {
                            h.ph = "track"; h.t = 0f; h.x = Clamp(PX, 110f, W - 110f);
                            ff.Clear(); ff.Add(new Fist { x = h.x, y = -240f, s = h.seq[0] == 1 ? 1f : -1f, sc = 1.1f });
                            Snd(BossSfxId.Whoosh);
                        }
                        break;
                    case "track":
                        h.x += Clamp(Clamp(PX, 110f, W - 110f) - h.x, -650f * dt, 650f * dt);
                        f.x = h.x; f.y = -240f + Mathf.Min(1f, h.t / 0.9f) * 130f;
                        if (h.t > 0.9f) { h.ph = "lock"; h.t = 0f; }
                        break;
                    case "lock":
                        f.y = -110f - h.t * 160f;
                        if (h.t > 0.24f) { h.ph = "fall"; h.t = 0f; Snd(BossSfxId.Whoosh); }
                        break;
                    case "fall":
                        f.y += 4400f * dt;
                        if (f.y >= GY - 72f) { f.y = GY - 72f; SlamImpact(h.x); h.ph = "rest"; h.t = 0f; f.core = true; }
                        break;
                    case "rest":
                        if (Mathf.Abs(PX - h.x) < 100f && PY > GY - 150f && playerMotor)
                            playerMotor.SetX((h.x + (PX < h.x ? -100f : 100f) - 640f) * 0.01f);
                        if (h.t > 1.25f || !f.core) { h.ph = "rise"; h.t = 0f; f.core = false; }
                        break;
                    case "rise":
                        f.y -= 1700f * dt;
                        if (f.y < -260f)
                        {
                            h.i++;
                            if (h.i < h.seq.Length)
                            {
                                h.ph = "track"; h.t = 0f;
                                ff.Clear(); ff.Add(new Fist { x = h.x, y = -240f, s = h.seq[h.i] == 1 ? 1f : -1f, sc = 1.1f });
                            }
                            else { ff.Clear(); h.ph = "return"; h.t = 0f; hlT[0] = hlT[1] = 0f; }
                        }
                        break;
                    default:
                        if (h.t > 0.7f) EndHand();
                        break;
                }
            }
            else
            {
                switch (h.ph)
                {
                    case "lift":
                        if (h.t > 0.5f)
                        {
                            h.ph = "warn"; h.t = 0f;
                            ff.Clear();
                            ff.Add(new Fist { x = -180f, y = GY - 62f, s = 1f, sc = 1.05f });
                            ff.Add(new Fist { x = W + 180f, y = GY - 62f, s = -1f, sc = 1.05f });
                            Snd(BossSfxId.Rumble);
                        }
                        break;
                    case "warn":
                    {
                        h.mx = Clamp(PX, 240f, W - 240f);
                        float k = Mathf.Min(1f, h.t / 0.3f) * 70f;
                        ff[0].x = -180f + k; ff[1].x = W + 180f - k;
                        if (h.t > 0.9f)
                        {
                            h.ph = "close"; h.t = 0f; h.lockX = h.mx; Snd(BossSfxId.Whoosh);
                            foreach (var f in ff) f.fast = true;
                        }
                        break;
                    }
                    case "close":
                    {
                        float sp = 1500f * dt;
                        ff[0].x = Mathf.Min(h.lockX - 118f, ff[0].x + sp);
                        ff[1].x = Mathf.Max(h.lockX + 118f, ff[1].x - sp);
                        foreach (var f in ff)
                            if (!h.hit && !PInv && Mathf.Abs(PX - f.x) < 90f && PY > GY - 100f)
                            {
                                h.hit = true; HurtPlayer(28f); KnockPlayer((PX < f.x ? -1f : 1f) * 600f, -620f);
                            }
                        if (ff[0].x >= h.lockX - 118f && ff[1].x <= h.lockX + 118f)
                        {
                            h.ph = "hold"; h.t = 0f; Snd(BossSfxId.Clap); Px.Shake(26f); Px.Flash(0.22f); Px.HitStop(0.06f);
                            foreach (var f in ff) f.fast = false;
                            Px.Burst(h.lockX, GY - 70f, 40, min: 200f, max: 850f, sz1: 8f);
                            Px.Burst(h.lockX, GY - 70f, 20, Px.Hex("#555555"), 100f, 500f, shard: false);
                        }
                        break;
                    }
                    case "hold":
                        if (!h.hit && !PInv && Mathf.Abs(PX - h.lockX) < 190f && PY > GY - 100f && h.t < 0.12f)
                        {
                            h.hit = true; HurtPlayer(28f); KnockPlayer(null, -620f);
                        }
                        if (h.t > 0.45f) { h.ph = "open"; h.t = 0f; }
                        break;
                    case "open":
                        ff[0].x -= 1300f * dt; ff[1].x += 1300f * dt;
                        if (h.t > 0.8f) { ff.Clear(); h.ph = "return"; h.t = 0f; hlT[0] = hlT[1] = 0f; }
                        break;
                    default:
                        if (h.t > 0.7f) EndHand();
                        break;
                }
            }
        }

        /// 2페이즈 미사일 폭격: 가슴 발사구 개방(약점) → 6발 상승 → 바닥 표식 → 낙하 폭발 → 발사구 닫힘
        Vector2 HatchPos(int s) => new Vector2(640f + sx + s * 110f, 292f + oy);

        void UpdMissile(float dt)
        {
            var m = msl;
            m.t += dt;
            if (m.ph == 0) { if (m.t > 1.1f) { m.ph = 1; m.t = 0f; } }
            else if (m.ph == 1)
            {
                if (m.fired < 6 && m.t >= m.fired * 0.22f)
                {
                    int s = m.fired % 2 == 1 ? 1 : -1;
                    var h = HatchPos(s);
                    missiles.Add(new Missile { x = h.x, y = h.y - 10f, vx = s * Rand(50f, 130f), vy = -260f, ph = 0 });
                    m.fired++;
                    Snd(BossSfxId.MissileLaunch); Px.Shake(6f);
                    Px.Burst(h.x, h.y, 10, Px.Hex("#9a9a9a"), 100f, 320f, shard: false, grav: -80f, dir: -PI / 2f, spread: 0.6f);
                }
                if (m.fired >= 6 && m.t > 1.5f)
                {
                    m.ph = 2; m.t = 0f;
                    float px = PX, lead = Clamp(PVx * 0.55f, -180f, 180f);
                    float[] xs = { px + lead, px - 175f, px + 175f, px + lead * 0.4f + Rand(-70f, 70f), px - 340f, px + 340f };
                    for (int i = 0; i < xs.Length; i++) xs[i] = Clamp(xs[i], 60f, W - 60f);
                    for (int i = 0; i < missiles.Count; i++)
                        if (!missiles[i].tx.HasValue) { missiles[i].tx = xs[i % 6]; missiles[i].d = 1f + (i % 6) * 0.26f; }
                }
            }
            else if (m.ph == 2) { if (missiles.Count == 0 && m.t > 0.4f) { m.ph = 3; m.t = 0f; } }
            else if (m.t > 1.5f) { msl = null; EndHand(); }
        }

        void MissileBoom(float x, float y)
        {
            Px.Shake(16f); Px.Flash(0.06f); Snd(BossSfxId.MissileBoom);
            Px.Burst(x, y, 24, Px.Hex("#555555"), 150f, 600f, 3f, 8f, dir: -PI / 2f, spread: 1.4f);
            Px.Burst(x, y, 18, min: 200f, max: 650f);
            if (Mathf.Abs(PX - x) < 82f && PY > y - 120f) HurtPlayer(22f);
        }

        void UpdMissiles(float dt)
        {
            bool smoke = Every(ref accMslSmoke, 2f / 60f, dt);
            var fx = FxManager.Instance;
            for (int i = missiles.Count - 1; i >= 0; i--)
            {
                var ms = missiles[i];
                if (ms.ph == 0)
                {
                    ms.vy -= 1500f * dt; ms.x += ms.vx * dt; ms.y += ms.vy * dt;
                    if (smoke && fx) Smoke(fx, ms.x, ms.y + 14f, 0.35f, 10f, 30f);
                    if (ms.y < -140f) { ms.ph = 1; ms.vx = 0f; }
                    continue;
                }
                if (ms.ph == 1)
                {
                    if (!ms.tx.HasValue) continue;
                    ms.d -= dt;
                    if (ms.d <= 0f) { ms.ph = 2; ms.x = ms.tx.Value; ms.y = -90f; ms.vy = 950f; Snd(BossSfxId.Whoosh); }
                    continue;
                }
                ms.vy += 2400f * dt; ms.y += ms.vy * dt;
                if (smoke && fx) Smoke(fx, ms.x, ms.y - 20f, 0.3f, -20f, -20f);
                if (ms.y >= GY - 8f || (Mathf.Abs(PX - ms.x) < 14f && ms.y > PY - 60f && ms.y < PY))
                {
                    MissileBoom(ms.x, Mathf.Min(ms.y, GY - 8f));
                    missiles.RemoveAt(i);
                }
            }
        }

        static void Smoke(FxManager fx, float x, float y, float a, float vyMin, float vyMax)
            => fx.Puff(Px.ToWorld(x, y), Rand(5f, 9f) * 0.01f, Px.Gray(140, a),
                       new Vector2(Rand(-10f, 10f) * 0.01f, -Rand(vyMin, vyMax) * 0.01f), 0.14f, a / 0.05f, -45);

        // ================= 테스트 / 흐름용 =================

        /// HP를 2페이즈 경계로 (시판 2페이즈 버튼)
        public void ForcePhase2(bool withRoar)
        {
            if (phase != 1 || dead) return;
            hp = P2HP; lagHp = hp;
            if (withRoar) EnterPhase2();
            else phase = 2;
        }

        // ================= IDamageable =================

        public float TakeHit(in HitInfo hit) => ApplyHit(hit);

        public void Flash(float strength)
        {
            hitT = 0.06f;
            hitK = Mathf.Clamp01(strength / 0.3f);
        }
    }
}
