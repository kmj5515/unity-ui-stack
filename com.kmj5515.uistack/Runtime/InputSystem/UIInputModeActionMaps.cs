using UnityEngine;
using UnityEngine.InputSystem;

namespace UIStack
{
    /// <summary>
    /// 입력 모드에 따라 게임플레이 액션 맵을 켜고 끈다. Menu면 끄고, Game·All이면 켠다.
    /// 캐릭터 이동·카메라 스크립트가 "UI가 열렸나"를 확인할 필요가 없어진다.
    ///
    /// com.unity.inputsystem이 설치돼 있을 때만 컴파일된다.
    /// </summary>
    public sealed class UIInputModeActionMaps : MonoBehaviour
    {
        [Tooltip("비워 두면 부모 → 씬 순서로 찾는다")]
        [SerializeField] UIRouter router;

        [Tooltip("PlayerInput을 쓰면 여기에. 그 인스턴스의 액션을 쓴다(아래 에셋보다 우선)")]
        [SerializeField] PlayerInput playerInput;

        [SerializeField] InputActionAsset actions;

        [Tooltip("입력 모드가 Menu일 때 끌 액션 맵 이름")]
        [SerializeField] string[] gameplayMaps = { "Player" };

        void OnEnable()
        {
            if (router == null) router = UIRouter.Find(this);
            if (router == null)
            {
                Debug.LogError($"[UIStack] {name}: 씬에 UIRouter가 없다.", this);
                return;
            }
            router.InputConfigChanged += Apply;
            Apply(router.InputConfig);
        }

        void OnDisable()
        {
            if (router == null) return;
            router.InputConfigChanged -= Apply;
            Apply(UIInputConfig.Game); // 꺼질 때 게임 입력을 막힌 채로 두지 않는다
        }

        void Apply(UIInputConfig config)
        {
            var asset = playerInput != null ? playerInput.actions : actions;
            if (asset == null) return;

            foreach (var mapName in gameplayMaps)
            {
                var map = asset.FindActionMap(mapName);
                if (map == null)
                {
                    Debug.LogWarning($"[UIStack] 액션 맵 '{mapName}'이 {asset.name}에 없다.", this);
                    continue;
                }
                if (config.AllowsGameplay) map.Enable();
                else map.Disable();
            }
        }
    }
}
