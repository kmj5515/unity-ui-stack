using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIStack
{
    /// <summary>
    /// uGUI 화면. 공통 동작은 <see cref="ActivatableViewBase"/>.
    ///
    /// - 표시: <see cref="CanvasGroup"/> alpha와 레이캐스트
    /// - 입력 포커스: <see cref="CanvasGroup.interactable"/>. 위에 다른 화면이 있으면 보이기만 하고 누를 수 없다.
    /// - 그리기 순서: 레이어 루트 안의 형제 순서(열릴 때마다 아래부터 맨 뒤로 옮김)
    /// - 게임패드 포커스: <see cref="EventSystem"/>. 포커스를 얻으면 직전 버튼, 없으면 <see cref="firstSelected"/>.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class ActivatableView : ActivatableViewBase
    {
        [Tooltip("처음 포커스를 줄 버튼")]
        [SerializeField] Selectable firstSelected;

        CanvasGroup group;
        GameObject lastSelected;

        /// <summary>처음 포커스를 줄 오브젝트. 상속해서 바꿀 수 있다.</summary>
        protected virtual GameObject DesiredFocusTarget => firstSelected != null ? firstSelected.gameObject : null;

        CanvasGroup Group
        {
            get
            {
                if (group == null) group = GetComponent<CanvasGroup>();
                return group;
            }
        }

        protected virtual void Awake() => ReapplyPresentation();

        protected override void ApplyPresentation(bool visible, bool focused)
        {
            Group.alpha = visible ? 1f : 0f;
            Group.blocksRaycasts = visible;
            Group.interactable = focused;
        }

        protected override void RememberSelection()
        {
            var events = EventSystem.current;
            if (events == null) return;

            var selected = events.currentSelectedGameObject;
            if (selected == null || !selected.transform.IsChildOf(transform)) return;
            lastSelected = selected;
            events.SetSelectedGameObject(null); // 누를 수 없는 버튼이 선택된 채로 남지 않게
        }

        protected override void ApplySelection(bool restore)
        {
            var events = EventSystem.current;
            if (events == null) return;

            bool canRestore = restore && lastSelected != null && lastSelected.activeInHierarchy
                && lastSelected.transform.IsChildOf(transform);
            var target = canRestore ? lastSelected : DesiredFocusTarget;
            if (target != null) events.SetSelectedGameObject(target);
        }

        protected override void ForgetSelection() => lastSelected = null;

        internal override void ApplyLayerOrder(float sortingOrder) => transform.SetAsLastSibling();
    }
}
