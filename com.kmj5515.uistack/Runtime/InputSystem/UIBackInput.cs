using UnityEngine;
using UnityEngine.InputSystem;

namespace UIStack
{
    /// <summary>
    /// Input System 액션 하나를 <see cref="UIRouter.Back"/>에 연결한다.
    /// 뒤로가기(Esc·게임패드 B)를 듣는 곳은 이것 하나여야 한다. 다른 스크립트가 같은 키를 따로 들으면
    /// 한 번 누름이 두 곳에 가서 화면이 두 겹 닫힌다.
    ///
    /// 액션은 이 컴포넌트에 직접 정의하거나(기본: Esc, 게임패드 B) 액션 에셋을 참조한다.
    /// com.unity.inputsystem이 설치돼 있을 때만 컴파일된다.
    /// </summary>
    [RequireComponent(typeof(UIRouter))]
    public sealed class UIBackInput : MonoBehaviour
    {
        [SerializeField] InputActionProperty back = new InputActionProperty(DefaultAction());

        UIRouter router;

        static InputAction DefaultAction()
        {
            var action = new InputAction("Back", InputActionType.Button);
            action.AddBinding("<Keyboard>/escape");
            action.AddBinding("<Gamepad>/buttonEast");
            return action;
        }

        void Awake() => router = GetComponent<UIRouter>();

        void OnEnable()
        {
            var action = back.action;
            if (action == null) return;
            action.performed += OnBack;
            action.Enable();
        }

        void OnDisable()
        {
            var action = back.action;
            if (action == null) return;
            action.performed -= OnBack;
            if (back.reference == null) action.Disable(); // 직접 정의한 액션만 끈다(에셋 액션은 다른 곳도 쓴다)
        }

        void OnBack(InputAction.CallbackContext _) => router.Back();
    }
}
