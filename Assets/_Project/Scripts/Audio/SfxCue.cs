using UnityEngine;
using UnityEngine.Audio;

namespace Ashen
{
    /// 효과음 하나의 정의 (변형 클립 묶음 + 재생 규칙). 게임 코드는 이 에셋만 들고 Sfx.Play(cue)를 부른다.
    /// 실행 중 상태(마지막 재생 시각 등)는 SoundManager가 따로 들고 있으므로 에셋은 읽기 전용으로 쓰인다.
    /// 메뉴 Ashen > Sound > Build Cues 가 Sound 폴더의 wav를 묶어 자동 생성한다 (이미 있으면 클립만 갱신, 튜닝 값 유지).
    [CreateAssetMenu(menuName = "Ashen/Sfx Cue", fileName = "sfx_")]
    public class SfxCue : ScriptableObject
    {
        [Tooltip("변형 클립. 재생할 때마다 하나를 고른다. 비어 있으면 아무 소리도 나지 않는다")]
        public AudioClip[] clips;

        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("재생마다 볼륨을 ±이 비율만큼 흔든다")]
        [Range(0f, 0.5f)] public float volumeJitter = 0f;
        [Tooltip("재생마다 이 범위에서 피치를 고른다")]
        public Vector2 pitch = new Vector2(1f, 1f);
        [Tooltip("변형이 2개 이상이면 직전과 같은 클립은 피한다")]
        public bool avoidRepeat = true;

        [Header("재생 제한")]
        [Tooltip("같은 큐를 이 시간(초, 실시간) 안에 다시 부르면 무시. 0이면 제한 없음")]
        [Min(0f)] public float minInterval = 0f;
        [Tooltip("이 큐가 동시에 낼 수 있는 최대 소리 수. 넘으면 가장 오래된 것을 끊는다. 0이면 제한 없음")]
        [Min(0)] public int maxVoices = 0;
        [Tooltip("보이스가 모자랄 때 높은 쪽이 낮은 쪽을 끊는다")]
        [Range(0, 100)] public int priority = 50;

        [Header("기타")]
        public bool loop;
        [Tooltip("위치를 넘겨 재생할 때 화면 좌우 위치에 따라 스테레오로 치우치는 정도. 0이면 항상 가운데")]
        [Range(0f, 1f)] public float stereoPan = 0f;
        [Tooltip("비어 있으면 SoundManager의 기본 출력 그룹")]
        public AudioMixerGroup output;

        public bool HasClips
        {
            get
            {
                if (clips == null) return false;
                foreach (var c in clips) if (c) return true;
                return false;
            }
        }

        void OnValidate()
        {
            if (pitch.y < pitch.x) pitch.y = pitch.x;
            pitch.x = Mathf.Max(0.01f, pitch.x);
        }
    }
}
