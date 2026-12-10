using UnityEngine;
using UnityEngine.UIElements;

namespace UIStack
{
    /// <summary>
    /// UI Toolkit 화면. 공통 동작은 <see cref="ActivatableViewBase"/>.
    ///
    /// - 표시: 루트 요소의 <c>style.display</c>
    /// - 입력 포커스: 루트 요소의 <c>SetEnabled</c>. 위에 다른 화면이 있으면 보이기만 하고 누를 수 없다
    ///   (USS의 <c>:disabled</c> 스타일이 적용되므로 어둡게 보이게 할 수도 있다).
    /// - 그리기 순서: <see cref="UIDocument.sortingOrder"/> = 레이어 순서 × 100 + 레이어 안 위치.
    ///   <b>레이어에 넣는 UIDocument들은 같은 PanelSettings를 써야 한다</b>(PanelSettings가 다르면 패널끼리의 순서를 따른다).
    /// - 포커스: 포커스를 얻으면 직전에 포커스가 있던 요소, 없으면 <see cref="firstFocused"/> 이름의 요소에 <c>Focus()</c>.
    ///
    /// UIDocument는 켜질 때마다 요소 트리를 새로 만든다. 그때도 상태를 다시 반영한다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ToolkitActivatableView : ActivatableViewBase
    {
        [Tooltip("상태를 반영할 요소 이름. 비우면 UIDocument의 루트")]
        [SerializeField] string rootElement;

        [Tooltip("처음 포커스를 줄 요소 이름")]
        [SerializeField] string firstFocused;

        UIDocument document;
        Focusable lastFocused;
        bool pendingApply;

        public UIDocument Document
        {
            get
            {
                if (document == null) document = GetComponent<UIDocument>();
                return document;
            }
        }

        /// <summary>
        /// 상태를 반영할 요소 이름. 비면 문서 루트. 한 문서에 화면 밖 요소(닫혀 있을 때 보이는 버튼 등)가
        /// 같이 들어 있으면 화면 부분만 가리키게 덮어쓴다.
        /// </summary>
        protected virtual string RootElementName => rootElement;

        /// <summary>처음 포커스를 줄 요소 이름.</summary>
        protected virtual string FirstFocusedName => firstFocused;

        /// <summary>상태를 반영하는 요소. UIDocument가 꺼져 있으면 null.</summary>
        public VisualElement Root
        {
            get
            {
                var root = Document != null ? Document.rootVisualElement : null;
                var elementName = RootElementName;
                if (root == null || string.IsNullOrEmpty(elementName)) return root;
                return root.Q(elementName) ?? root;
            }
        }

        /// <summary>처음 포커스를 줄 요소. 상속해서 바꿀 수 있다.</summary>
        protected virtual Focusable DesiredFocusTarget =>
            string.IsNullOrEmpty(FirstFocusedName) ? null : Root?.Q(FirstFocusedName);

        protected virtual void OnEnable()
        {
            // UIDocument가 이번에 트리를 새로 만들었을 수 있다. 아직이면 다음 프레임에 반영한다.
            pendingApply = true;
            TryApplyPending();
        }

        protected virtual void Update() => TryApplyPending();

        void TryApplyPending()
        {
            if (!pendingApply || Root == null) return;
            pendingApply = false;
            ReapplyPresentation();
        }

        protected override void ApplyPresentation(bool visible, bool focused)
        {
            var root = Root;
            if (root == null)
            {
                pendingApply = true;
                return;
            }
            root.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            root.SetEnabled(focused);
        }

        protected override void RememberSelection()
        {
            var root = Root;
            var focused = root?.panel?.focusController?.focusedElement as VisualElement;
            if (focused == null || !root.Contains(focused)) return;
            lastFocused = focused;
            focused.Blur(); // 누를 수 없는 요소가 포커스를 쥔 채로 남지 않게
        }

        protected override void ApplySelection(bool restore)
        {
            var root = Root;
            if (root == null) return;

            bool canRestore = restore && lastFocused is VisualElement last
                && last.panel != null && root.Contains(last);
            var target = canRestore ? lastFocused : DesiredFocusTarget;
            target?.Focus();
        }

        protected override void ForgetSelection() => lastFocused = null;

        internal override void ApplyLayerOrder(float sortingOrder)
        {
            if (Document != null) Document.sortingOrder = sortingOrder;
        }
    }
}
