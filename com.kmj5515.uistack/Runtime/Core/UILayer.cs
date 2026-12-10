using System.Collections.Generic;

namespace UIStack
{
    /// <summary>
    /// 레이어 하나 = 독립된 스택 하나(CommonUI의 UCommonActivatableWidgetStack).
    /// <see cref="UILayout.AddLayer"/>로만 만든다. 먼저 만든 레이어가 아래에 그려진다.
    /// </summary>
    public sealed class UILayer
    {
        internal readonly List<IActivatableView> Items = new List<IActivatableView>();

        internal UILayer(UILayout owner, string name, int index, bool keepLowerVisible, bool hidesLowerLayers)
        {
            Owner = owner;
            Name = name;
            Index = index;
            KeepLowerVisible = keepLowerVisible;
            HidesLowerLayers = hidesLowerLayers;
        }

        internal UILayout Owner { get; }

        public string Name { get; }

        /// <summary>아래에서부터 0.</summary>
        public int Index { get; }

        /// <summary>
        /// 맨 위가 아닌 화면도 보이게 둔다(입력은 맨 위만). 기본은 false로 CommonUI와 같다(맨 위만 보임).
        /// 인벤토리 위에 아이템 상세를 띄울 때 인벤토리가 보여야 하면 켠다.
        /// </summary>
        public bool KeepLowerVisible { get; }

        /// <summary>
        /// 이 레이어에 화면이 하나라도 있으면 아래 레이어 전부를 숨기고 비활성화한다.
        /// 메뉴가 열리면 HUD를 숨기고 싶을 때 쓴다. 기본 false(CommonUI는 덮기만 함).
        /// </summary>
        public bool HidesLowerLayers { get; }

        /// <summary>아래에서 위 순서의 열린 화면.</summary>
        public IReadOnlyList<IActivatableView> Views => Items;

        public int Count => Items.Count;

        public IActivatableView Top => Items.Count > 0 ? Items[Items.Count - 1] : null;

        public override string ToString() => Name;
    }
}
