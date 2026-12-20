using UnityEngine;

namespace Ashen
{
    /// 시판(index.html)과 같은 방식: shake = max(shake, v), 매 프레임 ±shake 랜덤 오프셋, 초당 decay만큼 선형 감소.
    /// 값 단위는 유닛 (시판 px / 100). 히트스톱(timeScale 0) 중에는 줄지 않고 계속 흔들린다.
    /// 본편에서는 Cinemachine Impulse로 교체 예정. Add(amount) 인터페이스는 유지.
    public class CameraShake : MonoBehaviour
    {
        public static CameraShake Instance { get; private set; }

        [Tooltip("초당 감소량 (유닛). 시판 45px/s")]
        [SerializeField] float decayPerSec = 0.45f;

        Vector3 basePos;
        float shake;

        public float Amount => shake;

        void Awake()
        {
            Instance = this;
            basePos = transform.localPosition;
        }

        public void Add(float amount) => shake = Mathf.Max(shake, amount);

        void LateUpdate()
        {
            if (shake <= 0f)
            {
                transform.localPosition = basePos;
                return;
            }
            transform.localPosition = basePos + new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake), 0f);
            shake = Mathf.Max(0f, shake - decayPerSec * Time.deltaTime);
        }
    }
}
