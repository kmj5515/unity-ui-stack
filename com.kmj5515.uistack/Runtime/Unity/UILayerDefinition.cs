using UnityEngine;

namespace UIStack
{
    /// <summary>
    /// 레이어 하나의 정의(Lyra의 UI.Layer.* GameplayTag 역할). 에셋 이름이 레이어 이름이다.
    /// 패키지의 Runtime/Layers에 기본 네 개(Game, GameMenu, Menu, Modal)가 있다.
    /// 값은 <see cref="UIRouter"/>가 시작할 때 한 번 읽는다.
    /// </summary>
    [CreateAssetMenu(menuName = "UI Stack/Layer", fileName = "UILayer")]
    public sealed class UILayerDefinition : ScriptableObject
    {
        [Tooltip("맨 위가 아닌 화면도 보이게 둔다(입력은 맨 위만). 인벤토리 위에 아이템 상세를 띄울 때.")]
        [SerializeField] bool keepLowerVisible;

        [Tooltip("이 레이어에 화면이 있으면 아래 레이어 전부를 숨긴다. 메뉴가 열리면 HUD를 숨길 때.")]
        [SerializeField] bool hidesLowerLayers;

        public bool KeepLowerVisible => keepLowerVisible;
        public bool HidesLowerLayers => hidesLowerLayers;

        internal static UILayerDefinition CreateRuntime(string layerName)
        {
            var definition = CreateInstance<UILayerDefinition>();
            definition.name = layerName;
            definition.hideFlags = HideFlags.DontSave;
            return definition;
        }
    }
}
