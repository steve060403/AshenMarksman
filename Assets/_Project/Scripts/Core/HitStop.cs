using System.Collections;
using UnityEngine;

namespace Ashen
{
    /// Time.timeScale = 0 으로 잠깐 멈춤. 실행 중 다시 호출하면 끝나는 시각만 늘린다.
    public class HitStop : MonoBehaviour
    {
        public static HitStop Instance { get; private set; }

        float endTime;
        bool running;

        void Awake() => Instance = this;

        public void Do(float duration)
        {
            if (duration <= 0f) return;
            endTime = Mathf.Max(endTime, Time.unscaledTime + duration);
            if (!running) StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            running = true;
            Time.timeScale = 0f;
            while (Time.unscaledTime < endTime) yield return null;
            Time.timeScale = 1f;
            running = false;
        }

        void OnDisable()
        {
            if (running) Time.timeScale = 1f;
            running = false;
        }
    }
}
