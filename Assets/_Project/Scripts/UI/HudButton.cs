using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ashen
{
    /// 시판 .corner 버튼 모양: 테두리 / 바탕 / 글자 색이 보통·마우스 올림·눌림(켜짐) 상태로 바뀐다.
    /// 클릭은 같은 오브젝트의 Button이 받는다.
    [RequireComponent(typeof(Button))]
    public class HudButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] Graphic border;
        [SerializeField] Graphic fill;
        [SerializeField] TMP_Text label;

        [SerializeField] Color borderNormal = new Color32(0x33, 0x33, 0x33, 0xFF);
        [SerializeField] Color borderHover = new Color32(0x8a, 0x8a, 0x8a, 0xFF);
        [SerializeField] Color fillNormal = new Color32(0x0c, 0x0c, 0x0c, 0xCC);
        [SerializeField] Color textNormal = new Color32(0x8a, 0x8a, 0x8a, 0xFF);
        [SerializeField] Color textHover = new Color32(0xed, 0xed, 0xed, 0xFF);
        [SerializeField] Color onColor = new Color32(0xed, 0xed, 0xed, 0xFF);

        bool hover;

        /// 켜짐 상태 (시판 aria-pressed): 밝은 바탕에 검은 글자
        public bool Pressed { get; set; }
        public Button Button => GetComponent<Button>();
        public TMP_Text Label => label;

        public void Bind(Graphic borderGraphic, Graphic fillGraphic, TMP_Text text)
        {
            border = borderGraphic; fill = fillGraphic; label = text;
            Apply();
        }

        public void OnPointerEnter(PointerEventData e) => hover = true;
        public void OnPointerExit(PointerEventData e) => hover = false;
        void OnDisable() => hover = false;

        void LateUpdate() => Apply();

        void Apply()
        {
            if (border) border.color = Pressed ? onColor : hover ? borderHover : borderNormal;
            if (fill) fill.color = Pressed ? onColor : fillNormal;
            if (label) label.color = Pressed ? Color.black : hover ? textHover : textNormal;
        }
    }
}
