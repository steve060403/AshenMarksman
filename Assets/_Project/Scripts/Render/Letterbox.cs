using UnityEngine;

namespace Ashen
{
    /// 화면 비율이 달라도 16:9 영역만 쓰도록 카메라 viewport를 맞춘다 (시판 .frame 레터박스).
    /// 남는 여백은 depth가 더 낮은 검은색 카메라가 칠한다.
    [ExecuteAlways]
    [RequireComponent(typeof(Camera))]
    public class Letterbox : MonoBehaviour
    {
        [SerializeField] float aspect = 16f / 9f;
        Camera cam;
        int lastW, lastH;

        void OnEnable() { cam = GetComponent<Camera>(); lastW = lastH = 0; }

        void Update()
        {
            if (!cam || (Screen.width == lastW && Screen.height == lastH)) return;
            lastW = Screen.width; lastH = Screen.height;
            if (lastW <= 0 || lastH <= 0) return;
            float screen = (float)lastW / lastH;
            if (screen > aspect)
            {
                float w = aspect / screen;
                cam.rect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                float h = screen / aspect;
                cam.rect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }
        }
    }
}
