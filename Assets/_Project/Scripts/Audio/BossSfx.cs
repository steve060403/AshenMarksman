using System;
using UnityEngine;

namespace Ashen
{
    /// 거상 / 보스전 흐름 이벤트 → 효과음. PlayerSfx와 같은 방식: 로직은 BossSfxId만 내고 소리는 여기서 고른다.
    /// 비어 있는 칸, 연결 안 된 보스/게임은 모두 소리 없이 넘어간다.
    [DisallowMultipleComponent]
    public class BossSfx : MonoBehaviour
    {
        [Serializable]
        public struct Entry
        {
            public BossSfxId id;
            public SfxCue cue;
            [Tooltip("0보다 크면, 이벤트가 길이(초)를 알려 줄 때 이 길이에 맞춰 피치를 바꾼다 (예: 레이저 충전 1.4초 음원)")]
            public float nominalDuration;
        }

        [SerializeField] ColossusBoss boss;
        [SerializeField] BossFightGame game;
        [SerializeField] Entry[] cues;

        bool subscribed;

        public ColossusBoss Boss { get => boss; set => boss = value; }
        public BossFightGame Game { get => game; set => game = value; }

        void Start()
        {
            if (!boss) boss = FindAnyObjectByType<ColossusBoss>();
            if (!game) game = FindAnyObjectByType<BossFightGame>();
            Subscribe();
        }

        void OnEnable() { if (boss || game) Subscribe(); }
        void OnDisable() => Unsubscribe();

        void Subscribe()
        {
            if (subscribed) return;
            if (boss) boss.Sound += Play;
            if (game) game.Sound += Play;
            subscribed = true;
        }

        void Unsubscribe()
        {
            if (!subscribed) return;
            if (boss) boss.Sound -= Play;
            if (game) game.Sound -= Play;
            subscribed = false;
        }

        public void Play(BossSfxId id, float duration)
        {
            if (cues == null) return;
            for (int i = 0; i < cues.Length; i++)
            {
                if (cues[i].id != id) continue;
                var cue = cues[i].cue;
                if (!cue) return;
                float pitch = 1f;
                if (cues[i].nominalDuration > 0f && duration > 0.05f)
                    pitch = Mathf.Clamp(cues[i].nominalDuration / duration, 0.5f, 2f);
                Sfx.Play(cue, 1f, pitch);
                return;
            }
        }
    }
}
