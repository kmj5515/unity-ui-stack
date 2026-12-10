using System;

namespace UIStack
{
    /// <summary>입력을 어디로 보낼지. CommonUI의 ECommonInputMode와 같다.</summary>
    public enum UIInputMode
    {
        /// <summary>게임플레이만. UI는 보이기만 한다(HUD).</summary>
        Game,

        /// <summary>UI만. 캐릭터 이동·카메라 같은 게임플레이 입력을 막는다.</summary>
        Menu,

        /// <summary>둘 다. 게임을 보면서 조작하는 메뉴(옷 꾸미기 미리보기 회전 등).</summary>
        All,
    }

    /// <summary>커서 상태.</summary>
    public enum UICursorMode
    {
        Visible,
        Hidden,

        /// <summary>숨기고 화면 가운데에 잠근다(1인칭 시점).</summary>
        Locked,
    }

    /// <summary>
    /// 화면이 원하는 입력 설정. 입력 포커스를 가진 화면 하나의 값이 적용된다(CommonUI의 GetDesiredInputConfig).
    /// 열린 화면이 없으면 <see cref="UILayout.DefaultInputConfig"/>.
    /// </summary>
    [Serializable]
    public struct UIInputConfig : IEquatable<UIInputConfig>
    {
        public UIInputMode Mode;
        public UICursorMode Cursor;

        public UIInputConfig(UIInputMode mode, UICursorMode cursor)
        {
            Mode = mode;
            Cursor = cursor;
        }

        public static UIInputConfig Game => new UIInputConfig(UIInputMode.Game, UICursorMode.Visible);
        public static UIInputConfig Menu => new UIInputConfig(UIInputMode.Menu, UICursorMode.Visible);
        public static UIInputConfig All => new UIInputConfig(UIInputMode.All, UICursorMode.Visible);

        /// <summary>게임플레이 입력을 받아도 되는가(Menu가 아니면 true).</summary>
        public bool AllowsGameplay => Mode != UIInputMode.Menu;

        public bool Equals(UIInputConfig other) => Mode == other.Mode && Cursor == other.Cursor;
        public override bool Equals(object obj) => obj is UIInputConfig other && Equals(other);
        public override int GetHashCode() => ((int)Mode * 397) ^ (int)Cursor;
        public static bool operator ==(UIInputConfig a, UIInputConfig b) => a.Equals(b);
        public static bool operator !=(UIInputConfig a, UIInputConfig b) => !a.Equals(b);
        public override string ToString() => $"{Mode}/{Cursor}";
    }
}
