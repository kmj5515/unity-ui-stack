namespace UIStack
{
    /// <summary>
    /// 레이어 스택에 들어가는 화면(CommonUI의 UCommonActivatableWidget). 자기가 어느 레이어인지는 모른다.
    /// 콜백은 <see cref="UILayout"/>만 부른다. 콜백 안에서 다른 화면을 열고 닫아도 된다.
    ///
    /// 상태 세 가지:
    /// - 보임: 자기 레이어의 맨 위(레이어 옵션에 따라 아래도)이고, 위 레이어가 가리지 않음
    /// - 활성: 자기 레이어의 맨 위이고, 위 레이어가 가리지 않음. 레이어마다 하나씩 있을 수 있다
    /// - 입력 포커스: 가장 위의 비어 있지 않은 레이어의 활성 화면. 전체에서 하나
    /// </summary>
    public interface IActivatableView
    {
        /// <summary>입력 포커스를 가졌을 때 적용할 입력 설정. 스택이 상태를 맞출 때마다 읽는다.</summary>
        UIInputConfig DesiredInputConfig { get; }

        /// <summary>열려 있는 동안 게임을 멈출지. 열린 화면 중 하나라도 true면 멈춘다(가려진 화면 포함).</summary>
        bool PausesGame { get; }

        /// <summary>스택에 들어왔다. 아직 보이지 않는다.</summary>
        void OnOpened();

        /// <summary>스택에서 빠졌다. 그 전에 포커스 → 활성 → 표시가 차례로 꺼진다.</summary>
        void OnClosed();

        void OnVisibilityChanged(bool visible);

        void OnActivated();

        void OnDeactivated();

        void OnInputFocusChanged(bool focused);

        /// <summary>
        /// 입력 포커스를 가진 상태에서 뒤로가기를 받았다. 처리했으면 true(닫을 거면 직접 닫는다).
        /// false면 아래로 넘기지 않고 처리 안 된 뒤로가기가 된다(게임이 일시정지 메뉴를 여는 등).
        /// </summary>
        bool HandleBack();
    }
}
