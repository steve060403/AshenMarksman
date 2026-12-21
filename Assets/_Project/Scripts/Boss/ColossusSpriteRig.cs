using UnityEngine;

namespace Ashen
{
    /// 거상 부위별 스프라이트 리그. ColossusBoss.GetPose()만 읽어 부위 스프라이트를 옮긴다 (보스 로직은 건드리지 않음).
    /// 켜져 있는 동안 보스는 몸을 벡터로 그리지 않는다 (ExternalBodyArt). 끄면 원래 벡터 그림으로 돌아간다.
    /// 부위 스프라이트를 실제 아트로 바꿔 끼우려면 같은 기준점(피벗)에 맞춰 그리면 된다 (ColossusBoss.Parts.cs 좌표계 참고).
    /// 계층·연결은 에디터 메뉴 Ashen/Colossus/Export Part Sprites + Build Rig 가 만든다.
    [ExecuteAlways]
    [DefaultExecutionOrder(60)]
    public class ColossusSpriteRig : MonoBehaviour
    {
        [SerializeField] ColossusBoss boss;

        [Header("몸 (기준점 = 몸 기준)")]
        [SerializeField] Transform body;
        [Tooltip("아래팔 축: 어깨에 있고, 팔 끝을 향해 회전·늘어남 (왼쪽, 오른쪽)")]
        [SerializeField] Transform armL, armR;
        [Tooltip("뒤 주먹 (왼쪽, 오른쪽)")]
        [SerializeField] Transform fistL, fistR;
        [SerializeField] SpriteRenderer fistRendL, fistRendR;

        [Header("2페이즈")]
        [SerializeField] GameObject phase2;
        [SerializeField] SpriteRenderer cracks;
        [SerializeField] SpriteRenderer glowL, glowR;
        [SerializeField] Transform doorL, doorR;

        [Header("머리 (기준점 = 머리 기준)")]
        [SerializeField] Transform head;
        [SerializeField] GameObject headP1, headP2;

        [Header("앞 주먹 (플레이어 위)")]
        [SerializeField] SpriteRenderer[] frontFists;

        [Tooltip("투명도·피격 밝기를 받는 몸 렌더러 전부")]
        [SerializeField] SpriteRenderer[] bodyRenderers;

        static readonly int LiftId = Shader.PropertyToID("_Lift");
        MaterialPropertyBlock mpb;
        float lastLift = -1f;

        public ColossusBoss Boss => boss;

        void OnEnable()
        {
            if (boss) boss.ExternalBodyArt = true;
            lastLift = -1f;
        }

        void OnDisable()
        {
            if (boss) boss.ExternalBodyArt = false;
        }

        void LateUpdate() => Apply();

        static Vector3 Units(Vector2 px) => new Vector3(px.x * 0.01f, -px.y * 0.01f, 0f);

        void PlaceWorld(Transform t, Vector2 px)
        {
            var w = Px.ToWorld(px);
            t.position = new Vector3(w.x, w.y, transform.position.z);
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go && go.activeSelf != on) go.SetActive(on);
        }

        /// 지금 자세를 스프라이트에 반영. 에디터에서 리그를 만든 직후에도 부른다
        public void Apply()
        {
            if (!boss || !body || !head) return;
            boss.ExternalBodyArt = true;
            var p = boss.GetPose();

            SetActive(body.gameObject, p.Visible);
            SetActive(head.gameObject, p.Visible);
            ApplyFrontFists();
            if (!p.Visible) return;

            // 사망 시 흔들림 (시판: 매 프레임 ±5px)
            var jit = p.Dead ? new Vector2(Random.Range(-5f, 5f), Random.Range(-5f, 5f)) : Vector2.zero;
            PlaceWorld(body, p.BodyPx + jit);
            PlaceWorld(head, p.HeadPx + jit);
            head.rotation = Quaternion.Euler(0f, 0f, -p.HeadAngle * Mathf.Rad2Deg);
            head.localScale = new Vector3(p.HeadScaleX, 1f, 1f);
            SetActive(headP1, p.Phase != 2);
            SetActive(headP2, p.Phase == 2);

            Arm(armL, -1, p.ArmLiftL);
            Arm(armR, 1, p.ArmLiftR);

            // 몸 투명도
            if (bodyRenderers != null)
                foreach (var r in bodyRenderers)
                    if (r) r.color = new Color(1f, 1f, 1f, p.Alpha);

            Fist(fistL, fistRendL, -1, p.ArmLiftL, p.Alpha);
            Fist(fistR, fistRendR, 1, p.ArmLiftR, p.Alpha);

            SetActive(phase2, p.Phase == 2);
            if (p.Phase == 2)
            {
                if (cracks) cracks.color = new Color(1f, 1f, 1f, p.CrackGlow * p.Alpha);
                var g = new Color(1f, 1f, 1f, p.Hatch > 0.05f ? 0.25f * p.Hatch * p.Alpha : 0f);
                if (glowL) glowL.color = g;
                if (glowR) glowR.color = g;
                float dy = p.Hatch * ColossusBoss.HatchDoorTravel * 0.01f;
                if (doorL) doorL.localPosition = new Vector3(0f, dy, 0f);
                if (doorR) doorR.localPosition = new Vector3(0f, dy, 0f);
            }

            SetLift(p.HitFlash * 45f / 255f);
        }

        /// 어깨 축을 팔 끝 방향으로 돌리고 길이만큼 늘인다. 쉰 자세(들어 올림 0)에서 회전·배율이 원래 그림과 같다
        static void Arm(Transform axis, int s, float armLift)
        {
            if (!axis) return;
            Vector2 sh = ColossusBoss.ArmShoulder(s);
            Vector2 v0 = ColossusBoss.ArmTip(s, 0f) - sh;
            Vector2 v = ColossusBoss.ArmTip(s, Mathf.Min(armLift, 200f)) - sh;
            axis.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-v.y, v.x) * Mathf.Rad2Deg);
            axis.localScale = new Vector3(v.magnitude / v0.magnitude, 1f, 1f);
        }

        static void Fist(Transform t, SpriteRenderer r, int s, float armLift, float alpha)
        {
            if (!t) return;
            t.localPosition = Units(ColossusBoss.BackFistPos(s, armLift));
            if (r) r.color = new Color(1f, 1f, 1f, ColossusBoss.BackFistAlpha(armLift) * alpha);
        }

        void ApplyFrontFists()
        {
            if (frontFists == null) return;
            int n = boss.FrontFistCount;
            for (int i = 0; i < frontFists.Length; i++)
            {
                var r = frontFists[i];
                if (!r) continue;
                bool on = i < n;
                if (r.enabled != on) r.enabled = on;
                if (!on) continue;
                var f = boss.GetFrontFist(i);
                PlaceWorld(r.transform, f.PosPx);
                r.transform.localScale = new Vector3(f.Side * f.Scale, f.Scale, 1f);
            }
        }

        void SetLift(float v)
        {
            if (Mathf.Approximately(v, lastLift) || bodyRenderers == null) return;
            lastLift = v;
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in bodyRenderers)
            {
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(LiftId, v);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
