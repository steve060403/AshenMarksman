using UnityEngine;

namespace Ashen
{
    /// 피격 판정. 시판 fire()의 판정 순서(플릭 코어 > 주먹 코어 > 발사구 > 트래킹 > 눈 > 몸체)는
    /// Hurtbox.Priority와 같으므로 HitResolver에 그대로 맡긴다. 여기서는 모양과 위치만 매 프레임 맞춘다.
    public partial class ColossusBoss
    {
        [Header("판정")]
        [SerializeField] int hurtboxLayer = 10;

        sealed class Hb
        {
            public GameObject go;
            public CircleCollider2D circle;
            public Hurtbox box;
        }

        Hb hHead, hTorso, hEye, hTrack;
        readonly Hb[] hShoulder = new Hb[2], hBackFist = new Hb[2], hFrontFist = new Hb[2], hHandCore = new Hb[2],
                      hHatch = new Hb[2], hCore = new Hb[4];
        bool hurtboxesBuilt;

        void BuildHurtboxes()
        {
            if (hurtboxesBuilt) return;
            hurtboxesBuilt = true;
            var root = new GameObject("Hurtboxes").transform;
            root.SetParent(transform, false);

            hHead = MakeCircle(root, "Head", HurtboxKind.Body);
            hTorso = MakeEllipse(root, "Torso", 285f, 185f);
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "L" : "R";
                hShoulder[i] = MakeCircle(root, "Shoulder" + side, HurtboxKind.Body);
                hBackFist[i] = MakeCircle(root, "BackFist" + side, HurtboxKind.Body);
                hFrontFist[i] = MakeCircle(root, "FrontFist" + i, HurtboxKind.Body);
                hHandCore[i] = MakeCircle(root, "FistCore" + i, HurtboxKind.FistCore);
                hHatch[i] = MakeCircle(root, "Hatch" + side, HurtboxKind.MissilePort);
            }
            hEye = MakeCircle(root, "Eye", HurtboxKind.Eye);
            hTrack = MakeCircle(root, "TrackCore", HurtboxKind.TrackingCore);
            for (int i = 0; i < 4; i++) hCore[i] = MakeCircle(root, "FlickCore" + i, HurtboxKind.FlickCore);
            SyncHurtboxes();
        }

        Hb MakeCircle(Transform root, string name, HurtboxKind kind)
        {
            var go = new GameObject(name) { layer = hurtboxLayer };
            go.transform.SetParent(root, false);
            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            var box = go.AddComponent<Hurtbox>();
            box.kind = kind;
            go.SetActive(false);
            return new Hb { go = go, circle = col, box = box };
        }

        Hb MakeEllipse(Transform root, string name, float rx, float ry)
        {
            var go = new GameObject(name) { layer = hurtboxLayer };
            go.transform.SetParent(root, false);
            var col = go.AddComponent<PolygonCollider2D>();
            col.isTrigger = true;
            var pts = new Vector2[28];
            for (int i = 0; i < pts.Length; i++)
            {
                float a = i * Mathf.PI * 2f / pts.Length;
                pts[i] = new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry) * 0.01f;
            }
            col.points = pts;
            var box = go.AddComponent<Hurtbox>();
            box.kind = HurtboxKind.Body;
            go.SetActive(false);
            return new Hb { go = go, box = box };
        }

        static void Place(Hb h, bool on, float x, float y, float r = 0f)
        {
            if (h == null) return;
            if (h.go.activeSelf != on) h.go.SetActive(on);
            if (!on) return;
            h.go.transform.position = Px.ToWorld(x, y);
            if (h.circle) h.circle.radius = r * 0.01f;
        }

        /// 시판 inBoss + fire() 약점 판정의 모양을 현재 자세에 맞춘다.
        void SyncHurtboxes()
        {
            if (!hurtboxesBuilt) return;
            bool alive = !dead;
            float bx = 640f + sx;
            Place(hHead, alive, bx, hy + 10f, 120f);
            Place(hTorso, alive, bx, 400f + oy);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? -1f : 1f;
                Place(hShoulder[i], alive, bx + s * 330f, 265f + oy, 130f);
                Place(hBackFist[i], alive && !hh[i], bx + s * 470f, 480f + oy - hl[i], 115f);
                var f = i < ff.Count ? ff[i] : null;
                Place(hFrontFist[i], alive && f != null, f?.x ?? 0f, f?.y ?? 0f, 112f);
                Place(hHandCore[i], alive && f != null && f.core, f?.x ?? 0f, (f?.y ?? 0f) - 96f, 24f);
                var hp2 = HatchPos((int)s);
                Place(hHatch[i], alive && state == BossState.Missile && hatch > 0.6f, hp2.x, hp2.y, 22f);
            }
            Place(hEye, EyeOpen, ex, ey, EyeR + 4f);
            Place(hTrack, alive && track != null, track?.x ?? 0f, track?.y ?? 0f, (track?.r ?? 0f) + 10f);
            for (int i = 0; i < 4; i++)
            {
                var c = flick != null && i < flick.cores.Length ? flick.cores[i] : null;
                Place(hCore[i], alive && c != null && c.alive && flick.t >= c.born, c?.x ?? 0f, c?.y ?? 0f, (c?.r ?? 0f) + 5f);
            }
            Physics2D.SyncTransforms();
        }

        /// 맞은 부위별 처리 (시판 fire()의 hit.k 분기). 데미지는 HitResolver가 총 데미지 × 방어 배율로 계산해 넘긴다.
        float ApplyHit(in HitInfo hit)
        {
            if (dead) return 0f;
            var hb = hit.hurtbox;
            var p = Px.FromWorld(hit.point);
            switch (hit.kind)
            {
                case HurtboxKind.FlickCore:
                    if (flick != null)
                        for (int i = 0; i < 4 && i < flick.cores.Length; i++)
                            if (hCore[i].box == hb) flick.cores[i].alive = false;
                    return HurtBoss(hit.damage, p.x, p.y, true, false);
                case HurtboxKind.FistCore:
                    for (int i = 0; i < 2 && i < ff.Count; i++)
                        if (hHandCore[i].box == hb) ff[i].core = false;
                    return HurtBoss(hit.damage, p.x, p.y, true, false);
                case HurtboxKind.TrackingCore:
                    if (track != null) track.hits = Mathf.Min(track.need, track.hits + 1);
                    return HurtBoss(hit.damage, p.x, p.y, true, false);
                case HurtboxKind.Body:
                    return HurtBoss(hit.damage, p.x, p.y, false, false);
                default: // 눈, 발사구
                    return HurtBoss(hit.damage, p.x, p.y, true, false);
            }
        }
    }
}
