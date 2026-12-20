using UnityEngine;
using UnityEngine.InputSystem;

namespace Ashen
{
    /// 새 Input System 액션을 코드로 정의. (키 리바인딩 UI가 필요해지면 .inputactions 에셋으로 옮긴다)
    public class PlayerInputReader : MonoBehaviour
    {
        InputAction move, jump, dash, fire, reload, awaken, point;

        public float Move => move.ReadValue<float>();
        public bool JumpPressed => jump.WasPressedThisFrame();
        public bool DashPressed => dash.WasPressedThisFrame();
        public bool FireHeld => fire.IsPressed();
        public bool ReloadPressed => reload.WasPressedThisFrame();
        public bool AwakenPressed => awaken.WasPressedThisFrame();
        public Vector2 AimScreen => point.ReadValue<Vector2>();

        void Awake()
        {
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");
            move.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/rightArrow");

            jump = new InputAction("Jump", InputActionType.Button);
            jump.AddBinding("<Keyboard>/w");
            jump.AddBinding("<Keyboard>/space");

            dash = new InputAction("Dash", InputActionType.Button);
            dash.AddBinding("<Keyboard>/leftShift");
            dash.AddBinding("<Keyboard>/rightShift");

            fire = new InputAction("Fire", InputActionType.Button, "<Mouse>/leftButton");
            reload = new InputAction("Reload", InputActionType.Button, "<Keyboard>/r");
            awaken = new InputAction("Awaken", InputActionType.Button, "<Keyboard>/f");
            point = new InputAction("Point", InputActionType.Value, "<Pointer>/position");
        }

        void OnEnable() { foreach (var a in All()) a.Enable(); }
        void OnDisable() { foreach (var a in All()) a.Disable(); }
        void OnDestroy() { foreach (var a in All()) a.Dispose(); }

        InputAction[] All() => new[] { move, jump, dash, fire, reload, awaken, point };
    }
}
