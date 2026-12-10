using System;
using System.Collections.Generic;

namespace UIStack.Tests
{
    /// <summary>받은 콜백을 공용 로그에 "이름:콜백" 형식으로 남긴다.</summary>
    sealed class FakeView : IActivatableView
    {
        readonly string name;
        readonly List<string> log;
        readonly UILayout layout;

        public FakeView(string name, UILayout layout, List<string> log)
        {
            this.name = name;
            this.layout = layout;
            this.log = log;
        }

        public UIInputConfig DesiredInputConfig { get; set; } = UIInputConfig.Menu;
        public bool PausesGame { get; set; }

        /// <summary>CommonUI의 bIsBackHandler. 켜져 있으면 뒤로가기에 자기를 닫는다.</summary>
        public bool IsBackHandler { get; set; } = true;

        /// <summary>뒤로가기를 처리만 하고 닫지 않는다(확인 창 등).</summary>
        public bool StayOpenOnBack { get; set; }

        public bool Visible { get; private set; }
        public bool Active { get; private set; }
        public bool Focused { get; private set; }

        public Action WhenOpened;
        public Action WhenClosed;
        public Action WhenBack;

        public void OnOpened()
        {
            log.Add(name + ":open");
            WhenOpened?.Invoke();
        }

        public void OnClosed()
        {
            log.Add(name + ":close");
            WhenClosed?.Invoke();
        }

        public void OnVisibilityChanged(bool visible)
        {
            Visible = visible;
            log.Add(name + (visible ? ":show" : ":hide"));
        }

        public void OnActivated()
        {
            Active = true;
            log.Add(name + ":activate");
        }

        public void OnDeactivated()
        {
            Active = false;
            log.Add(name + ":deactivate");
        }

        public void OnInputFocusChanged(bool focused)
        {
            Focused = focused;
            log.Add(name + (focused ? ":focus" : ":blur"));
        }

        public bool HandleBack()
        {
            if (!IsBackHandler) return false;
            log.Add(name + ":back");
            WhenBack?.Invoke();
            if (!StayOpenOnBack) layout.Close(this);
            return true;
        }

        public override string ToString() => name;
    }
}
