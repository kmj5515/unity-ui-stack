using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace UIStack.PlayModeTests
{
    /// <summary>UI Toolkit 화면(UIDocument)이 같은 레이어 규칙을 따르는지.</summary>
    public class ToolkitViewTests
    {
        readonly List<Object> created = new List<Object>();
        UIRouter router;
        PanelSettings panel;

        [SetUp]
        public void SetUp()
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            created.Add(panel);
            var host = new GameObject("UI");
            created.Add(host);
            router = host.AddComponent<UIRouter>(); // Canvas 없이: 레이어 루트가 일반 Transform
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created)
                if (obj) Object.DestroyImmediate(obj);
            created.Clear();
        }

        /// <summary>비활성 템플릿. 프리팹처럼 Push에 넘긴다.</summary>
        ToolkitActivatableView Template(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            go.SetActive(false);
            go.AddComponent<UIDocument>().panelSettings = panel;
            return go.AddComponent<ToolkitActivatableView>();
        }

        UILayerDefinition Layer(string name) => router.FindLayer(name);

        [UnityTest]
        public IEnumerator TopIsShown_BelowIsHidden_UnderModalIsDisabled()
        {
            var a = router.Push(Layer("Menu"), Template("A"));
            yield return null; // UIDocument가 트리를 만들 시간
            Assert.AreEqual(DisplayStyle.Flex, a.Root.resolvedStyle.display);
            Assert.IsTrue(a.Root.enabledSelf);

            var b = router.Push(Layer("Menu"), Template("B"));
            yield return null;
            Assert.AreEqual(DisplayStyle.None, a.Root.resolvedStyle.display, "같은 레이어 아래 화면은 숨는다");

            router.Push(Layer("Modal"), Template("C"));
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex, b.Root.resolvedStyle.display);
            Assert.IsFalse(b.Root.enabledSelf, "위 레이어가 포커스를 가져가면 보이기만 하고 누를 수 없다");
        }

        [UnityTest]
        public IEnumerator SortingOrder_FollowsLayerOrder_ThenPositionInLayer()
        {
            var dress = router.Push(Layer("GameMenu"), Template("Dress"));
            var pause = router.Push(Layer("Menu"), Template("Pause"));
            var options = router.Push(Layer("Menu"), Template("Options"));
            yield return null;

            Assert.AreEqual(1 * UIRouter.SortingOrderPerLayer + 0, dress.Document.sortingOrder);
            Assert.AreEqual(2 * UIRouter.SortingOrderPerLayer + 0, pause.Document.sortingOrder);
            Assert.AreEqual(2 * UIRouter.SortingOrderPerLayer + 1, options.Document.sortingOrder);
        }

        [UnityTest]
        public IEnumerator ClosedView_IsPooled_AndShownAgainAfterTreeRebuild()
        {
            var prefab = Template("Pause");
            var first = router.Push(Layer("Menu"), prefab);
            yield return null;

            first.Close();
            Assert.IsFalse(first.gameObject.activeSelf);

            var second = router.Push(Layer("Menu"), prefab);
            yield return null; // 다시 켜지면서 UIDocument가 트리를 새로 만든다
            Assert.AreSame(first, second);
            Assert.AreEqual(DisplayStyle.Flex, second.Root.resolvedStyle.display, "새 트리에도 상태가 다시 반영된다");
            Assert.IsTrue(second.Root.enabledSelf);
        }

        [UnityTest]
        public IEnumerator Focus_RestoresLastFocusedElement_AfterModalCloses()
        {
            // 씬에 둔 화면(Open). 트리를 한 번만 만들게 켜 둔 채로 쓴다.
            var go = new GameObject("Menu");
            created.Add(go);
            go.AddComponent<UIDocument>().panelSettings = panel;
            var menu = go.AddComponent<ToolkitActivatableView>();
            yield return null;
            var first = new Button { name = "First" };
            var second = new Button { name = "Second" };
            menu.Root.Add(first);
            menu.Root.Add(second);

            Assert.IsTrue(menu.Open(Layer("Menu")));
            yield return null;
            second.Focus(); // 사용자가 두 번째 버튼으로 이동
            var focus = menu.Root.panel.focusController;
            Assert.AreSame(second, focus.focusedElement);

            var confirm = router.Push(Layer("Modal"), Template("Confirm"));
            yield return null;
            Assert.AreNotSame(second, focus.focusedElement, "가려진 요소는 포커스에서 빠진다");

            confirm.Close();
            yield return null;
            Assert.AreSame(second, focus.focusedElement);
        }

        [Test]
        public void LayerRoots_ArePlainTransforms_WithoutCanvas()
        {
            foreach (Transform child in router.transform)
                Assert.IsFalse(child is RectTransform, child.name);
        }
    }
}
