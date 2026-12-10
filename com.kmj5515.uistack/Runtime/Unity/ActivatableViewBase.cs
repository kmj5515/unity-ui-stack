using System;
using UnityEngine;

namespace UIStack
{
    /// <summary>
    /// 레이어에 들어가는 화면의 공통 부분(CommonUI의 UCommonActivatableWidget).
    /// 입력 설정 · 일시정지 · 뒤로가기 · 열고 닫기 · 상태 이벤트는 여기 있고,
    /// 표시와 포커스 같은 "어떻게 그리나"는 UI 기술별 하위 클래스가 맡는다.
    ///
    /// - <see cref="ActivatableView"/>: uGUI (Canvas, CanvasGroup)
    /// - <see cref="ToolkitActivatableView"/>: UI Toolkit (UIDocument)
    ///
    /// 자기가 Popup인지 Modal인지는 모른다. 어느 레이어에 여느냐가 정한다.
    /// </summary>
    public abstract class ActivatableViewBase : MonoBehaviour, IActivatableView
    {
        [Tooltip("Open()으로 열 때 쓸 레이어")]
        [SerializeField] UILayerDefinition defaultLayer;

        [Header("입력")]
        [Tooltip("이 화면이 입력 포커스를 가졌을 때의 입력 모드와 커서")]
        [SerializeField] UIInputConfig inputConfig = UIInputConfig.Menu;

        [Tooltip("열려 있는 동안 게임을 멈춘다(가려져 있어도)")]
        [SerializeField] bool pausesGame;

        [Tooltip("뒤로가기를 받으면 닫는다. 끄면 처리하지 않고 넘긴다(HUD 등)")]
        [SerializeField] bool isBackHandler = true;

        [Header("포커스")]
        [Tooltip("다시 포커스를 얻으면 직전에 선택했던 요소로 돌아간다")]
        [SerializeField] bool restoreSelection = true;

        [Tooltip("비워 두면 부모 → 씬 순서로 찾는다")]
        [SerializeField] UIRouter router;

        public event Action Opened;
        public event Action Closed;
        public event Action<bool> VisibilityChanged;
        public event Action Activated;
        public event Action Deactivated;
        public event Action<bool> InputFocusChanged;

        public UIInputConfig DesiredInputConfig => inputConfig;
        public bool PausesGame => pausesGame;

        public bool IsBackHandler
        {
            get => isBackHandler;
            set => isBackHandler = value;
        }

        public bool RestoreSelection
        {
            get => restoreSelection;
            set => restoreSelection = value;
        }

        public bool IsOpen { get; private set; }
        public bool IsVisible { get; private set; }
        public bool IsActive { get; private set; }
        public bool HasInputFocus { get; private set; }

        public UILayerDefinition DefaultLayer => defaultLayer;

        public UIRouter Router
        {
            get
            {
                if (router == null) router = UIRouter.Find(this);
                return router;
            }
        }

        /// <summary>OnDestroy가 시작됐다. Unity는 OnDestroy 안에서 자기 자신을 아직 null로 보지 않으므로 따로 표시한다.</summary>
        bool destroying;

        /// <summary>훅·표시를 실행해도 되는가. 파괴됐거나 파괴되는 중이면 false.</summary>
        bool Alive => this && !destroying;

        protected virtual void OnDestroy()
        {
            // 열린 채로 파괴되면(씬 언로드 등) 스택에서 뺀다. 상태만 바뀌고 훅은 불리지 않으며 풀에도 넣지 않는다.
            destroying = true;
            if (!IsOpen) return;
            var r = router != null ? router : UIRouter.Find(this);
            if (r != null) r.Close(this);
        }

        /// <summary>
        /// 인스펙터의 기본 레이어가 비어 있을 때 쓸 레이어 이름. 코드로 만드는 화면이 레이어를 정할 때 덮어쓴다.
        /// </summary>
        protected virtual string DefaultLayerName => null;

        /// <summary>기본 레이어(인스펙터, 없으면 <see cref="DefaultLayerName"/>)에 연다.</summary>
        public bool Open()
        {
            var layer = defaultLayer;
            if (layer == null && !string.IsNullOrEmpty(DefaultLayerName) && Router != null)
                layer = Router.FindLayer(DefaultLayerName);
            if (layer == null)
            {
                Debug.LogError($"[UIStack] {name}: 기본 레이어가 지정되지 않았다.", this);
                return false;
            }
            return Open(layer);
        }

        public bool Open(UILayerDefinition layer)
        {
            var r = Router;
            if (r == null)
            {
                Debug.LogError($"[UIStack] {name}: 씬에 UIRouter가 없다.", this);
                return false;
            }
            return r.Open(this, layer);
        }

        public bool Close() => Router != null && Router.Close(this);

        public void SetInputConfig(UIInputConfig value)
        {
            if (inputConfig == value) return;
            inputConfig = value;
            if (IsOpen) Router.Layout.Refresh();
        }

        public void SetPausesGame(bool value)
        {
            if (pausesGame == value) return;
            pausesGame = value;
            if (IsOpen) Router.Layout.Refresh();
        }

        internal void BindRouter(UIRouter value) => router = value;

        // ── UI 기술별로 구현 ──

        /// <summary>보임·포커스 상태를 화면에 반영한다. 상태가 바뀔 때마다 불린다.</summary>
        protected abstract void ApplyPresentation(bool visible, bool focused);

        /// <summary>포커스를 잃을 때: 이 화면 안에서 선택돼 있던 요소를 기억하고 선택을 푼다.</summary>
        protected abstract void RememberSelection();

        /// <summary>포커스를 얻을 때: 기억한 요소(<paramref name="restore"/>가 true일 때) 또는 첫 요소를 선택한다.</summary>
        protected abstract void ApplySelection(bool restore);

        /// <summary>닫힐 때 기억한 선택을 버린다.</summary>
        protected abstract void ForgetSelection();

        /// <summary>
        /// 같은 레이어 안의 그리기 순서를 맞춘다. 라우터가 열릴 때마다 레이어의 화면 전부에 아래부터 부른다.
        /// <paramref name="sortingOrder"/>는 레이어 순서와 레이어 안 위치로 계산한 값이다.
        /// </summary>
        internal abstract void ApplyLayerOrder(float sortingOrder);

        /// <summary>현재 상태를 다시 반영한다(UI 트리가 새로 만들어졌을 때 등).</summary>
        protected void ReapplyPresentation() => ApplyPresentation(IsVisible, HasInputFocus);

        // ── 하위 클래스용 훅 ──

        protected virtual void OnOpened() { }
        protected virtual void OnClosed() { }
        protected virtual void OnVisibilityChanged(bool visible) { }
        protected virtual void OnActivated() { }
        protected virtual void OnDeactivated() { }
        protected virtual void OnInputFocusChanged(bool focused) { }

        /// <summary>
        /// 뒤로가기. 기본은 <see cref="IsBackHandler"/>면 닫고 true.
        /// 안쪽 작은 창을 먼저 닫는 식으로 덮어쓴다. false면 <see cref="UIRouter.UnhandledBack"/>으로 간다.
        /// </summary>
        protected virtual bool HandleBack()
        {
            if (!isBackHandler) return false;
            Close();
            return true;
        }

        // ── 스택 콜백 ──

        void IActivatableView.OnOpened()
        {
            IsOpen = true;
            if (!Alive) return;
            if (router != null) router.ReorderLayerOf(this);
            OnOpened();
            Opened?.Invoke();
        }

        void IActivatableView.OnClosed()
        {
            IsOpen = false;
            try
            {
                if (Alive)
                {
                    ForgetSelection();
                    OnClosed();
                    Closed?.Invoke();
                }
            }
            finally
            {
                // 훅이 예외를 내도 풀 반납·파괴는 한다. 훅 안에서 다시 열었으면 라우터가 알아서 건너뛴다.
                if (router != null) router.OnViewClosed(this, destroying);
            }
        }

        void IActivatableView.OnVisibilityChanged(bool visible)
        {
            IsVisible = visible;
            if (!Alive) return;
            ReapplyPresentation();
            OnVisibilityChanged(visible);
            VisibilityChanged?.Invoke(visible);
        }

        void IActivatableView.OnActivated()
        {
            IsActive = true;
            if (!Alive) return;
            OnActivated();
            Activated?.Invoke();
        }

        void IActivatableView.OnDeactivated()
        {
            IsActive = false;
            if (!Alive) return;
            OnDeactivated();
            Deactivated?.Invoke();
        }

        void IActivatableView.OnInputFocusChanged(bool focused)
        {
            HasInputFocus = focused;
            if (!Alive) return;
            if (!focused) RememberSelection();
            ReapplyPresentation();
            if (focused) ApplySelection(restoreSelection);
            OnInputFocusChanged(focused);
            InputFocusChanged?.Invoke(focused);
        }

        bool IActivatableView.HandleBack() => Alive && HandleBack();
    }
}
