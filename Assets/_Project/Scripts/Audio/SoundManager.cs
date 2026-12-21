using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Ashen
{
    /// 효과음 재생기. AudioSource 풀(보이스)을 돌려 쓰고, 모자라면 우선순위가 낮고 오래된 소리를 끊는다.
    /// AudioSource는 timeScale의 영향을 받지 않으므로 히트스톱 중에도 소리는 그대로 난다.
    /// 직접 부르지 말고 Sfx.Play(...)를 쓸 것: 매니저가 씬에 없어도 조용히 넘어간다.
    [DefaultExecutionOrder(-100)]
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        [SerializeField, Min(1)] int voiceCount = 24;
        [SerializeField, Range(0f, 1f)] float masterVolume = 1f;
        [Tooltip("큐에 출력 그룹이 없을 때 쓸 믹서 그룹 (비워도 됨)")]
        [SerializeField] AudioMixerGroup defaultOutput;

        internal sealed class Voice
        {
            public AudioSource src;
            public SfxCue cue;
            public int priority;
            public float startTime;
            public int id;
        }

        sealed class CueState
        {
            public float lastTime = float.NegativeInfinity;
            public int lastIndex = -1;
        }

        Voice[] voices;
        readonly Dictionary<SfxCue, CueState> states = new Dictionary<SfxCue, CueState>();
        readonly List<int> candidates = new List<int>(8);
        int nextId = 1;
        Camera cam;

        public float MasterVolume
        {
            get => masterVolume;
            set => masterVolume = Mathf.Clamp01(value);
        }

        void Awake()
        {
            if (Instance && Instance != this)
            {
                Debug.LogWarning("[Ashen] SoundManager가 둘 이상 있습니다. 나중 것을 끕니다.", this);
                enabled = false;
                return;
            }
            Instance = this;

            voices = new Voice[voiceCount];
            for (int i = 0; i < voiceCount; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f; // 2D
                voices[i] = new Voice { src = src };
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal SfxHandle PlayInternal(SfxCue cue, Vector2? worldPos, float volumeScale, float pitchScale)
        {
            if (!enabled || voices == null || !cue || !cue.HasClips) return default;

            if (!states.TryGetValue(cue, out var st)) states[cue] = st = new CueState();
            float now = Time.unscaledTime;
            if (cue.minInterval > 0f && now - st.lastTime < cue.minInterval) return default;

            var v = AcquireVoice(cue);
            if (v == null) return default;

            var clip = PickClip(cue, st);
            if (!clip) return default;
            st.lastTime = now;

            float vol = cue.volume * volumeScale * masterVolume;
            if (cue.volumeJitter > 0f) vol *= 1f + Random.Range(-cue.volumeJitter, cue.volumeJitter);

            var src = v.src;
            src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(vol);
            src.pitch = Random.Range(cue.pitch.x, cue.pitch.y) * pitchScale;
            src.loop = cue.loop;
            src.outputAudioMixerGroup = cue.output ? cue.output : defaultOutput;
            src.panStereo = worldPos.HasValue && cue.stereoPan > 0f ? PanFor(worldPos.Value) * cue.stereoPan : 0f;
            src.Play();

            v.cue = cue;
            v.priority = cue.priority;
            v.startTime = now;
            v.id = nextId++;
            return new SfxHandle(v, v.id);
        }

        Voice AcquireVoice(SfxCue cue)
        {
            // 1) 큐별 동시 재생 제한: 넘으면 그 큐의 가장 오래된 소리를 재사용
            if (cue.maxVoices > 0)
            {
                Voice oldest = null;
                int count = 0;
                foreach (var v in voices)
                {
                    if (v.cue != cue || !v.src.isPlaying) continue;
                    count++;
                    if (oldest == null || v.startTime < oldest.startTime) oldest = v;
                }
                if (count >= cue.maxVoices) return oldest;
            }

            // 2) 빈 보이스
            foreach (var v in voices)
                if (!v.src.isPlaying) return v;

            // 3) 모두 사용 중: 우선순위가 같거나 낮은 것 중 가장 낮고 오래된 것을 끊는다
            Voice victim = null;
            foreach (var v in voices)
            {
                if (v.priority > cue.priority) continue;
                if (victim == null || v.priority < victim.priority ||
                    (v.priority == victim.priority && v.startTime < victim.startTime))
                    victim = v;
            }
            return victim; // null이면 이번 소리는 생략
        }

        AudioClip PickClip(SfxCue cue, CueState st)
        {
            candidates.Clear();
            for (int i = 0; i < cue.clips.Length; i++)
                if (cue.clips[i] && !(cue.avoidRepeat && i == st.lastIndex)) candidates.Add(i);
            if (candidates.Count == 0 && st.lastIndex >= 0 && st.lastIndex < cue.clips.Length && cue.clips[st.lastIndex])
                candidates.Add(st.lastIndex); // 쓸 수 있는 변형이 하나뿐
            if (candidates.Count == 0) return null;

            int idx = candidates[Random.Range(0, candidates.Count)];
            st.lastIndex = idx;
            return cue.clips[idx];
        }

        float PanFor(Vector2 worldPos)
        {
            if (!cam) cam = Camera.main;
            if (!cam || !cam.orthographic) return 0f;
            float halfW = cam.orthographicSize * cam.aspect;
            if (halfW <= 0f) return 0f;
            return Mathf.Clamp((worldPos.x - cam.transform.position.x) / halfW, -1f, 1f);
        }

        /// 재생 중인 효과음을 모두 끈다 (씬 전환, 결과 화면 등)
        public void StopAll()
        {
            if (voices == null) return;
            foreach (var v in voices) v.src.Stop();
        }
    }

    /// 재생한 소리를 나중에 멈추기 위한 핸들 (루프음, 레이저 충전음 등). 기본값은 '아무것도 아님'.
    public readonly struct SfxHandle
    {
        readonly SoundManager.Voice voice;
        readonly int id;

        internal SfxHandle(SoundManager.Voice voice, int id)
        {
            this.voice = voice;
            this.id = id;
        }

        /// 이 핸들의 소리가 아직 재생 중인가 (같은 보이스가 다른 소리로 재사용되면 false)
        public bool IsPlaying => voice != null && voice.id == id && voice.src && voice.src.isPlaying;

        public void Stop()
        {
            if (IsPlaying) voice.src.Stop();
        }
    }

    /// 게임 코드용 진입점. 매니저가 없거나 큐가 비어 있으면 아무 일도 하지 않는다.
    public static class Sfx
    {
        public static SfxHandle Play(SfxCue cue, float volumeScale = 1f, float pitchScale = 1f)
            => SoundManager.Instance ? SoundManager.Instance.PlayInternal(cue, null, volumeScale, pitchScale) : default;

        /// 월드 위치를 넘기면 큐의 stereoPan 설정에 따라 좌우로 치우친다.
        public static SfxHandle PlayAt(SfxCue cue, Vector2 worldPos, float volumeScale = 1f, float pitchScale = 1f)
            => SoundManager.Instance ? SoundManager.Instance.PlayInternal(cue, worldPos, volumeScale, pitchScale) : default;
    }
}
