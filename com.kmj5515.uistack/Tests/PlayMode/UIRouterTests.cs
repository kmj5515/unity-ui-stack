using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UIStack.PlayModeTests
{
    public class UIRouterTests
    {
        readonly List<GameObject> created = new List<GameObject>();
        UIRouter router;
        float timeScaleBefore;

        [SetUp]
        public void SetUp()
        {
            timeScaleBefore = Time.timeScale;
            var canvas = Make("Canvas", typeof(RectTransform), typeof(Canvas));
            router = canvas.AddComponent<UIRouter>(); // 레이어를 비워 둬서 기본 네 개를 만든다
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created)
                if (go) Object.DestroyImmediate(go);
            created.Clear();
            Time.timeScale = timeScaleBefore;
        }

        GameObject Make(string name, params System.Type[] components)
        {
            var go = new GameObject(name, components);
            created.Add(go);
            return go;
        }

        /// <summary>비활성 템플릿. 프리팹처럼 Push에 넘긴다.</summary>
        ActivatableView Template(string name, bool backHandler = true)
        {
            var go = Make(name, typeof(RectTransform));
            go.SetActive(false);
            var view = go.AddComponent<ActivatableView>();
            view.IsBackHandler = backHandler;
            return view;
        }

        UILayerDefinition Layer(string name) => router.FindLayer(name);

        [Test]
        public void DefaultLayers_AreCreatedBottomToTop()
        {
            var roots = new List<string>();
            foreach (Transform child in router.transform) roots.Add(child.name);

            CollectionAssert.AreEqual(new[] { "Layer Game", "Layer GameMenu", "Layer Menu", "Layer Modal" }, roots);
        }

        [Test]
        public void Push_InstantiatesUnderLayerRoot_AndShowsWithCanvasGroup()
        {
            var view = router.Push(Layer("Menu"), Template("Pause"));

            Assert.AreSame(router.GetLayerRoot(Layer("Menu")), view.transform.parent);
            Assert.IsTrue(view.gameObject.activeSelf);
            var group = view.GetComponent<CanvasGroup>();
            Assert.AreEqual(1f, group.alpha);
            Assert.IsTrue(group.interactable);
        }

        [Test]
        public void ViewUnderHigherLayer_IsVisibleButNotInteractable()
        {
            var pause = router.Push(Layer("Menu"), Template("Pause"));
            router.Push(Layer("Modal"), Template("Confirm"));

            var group = pause.GetComponent<CanvasGroup>();
            Assert.AreEqual(1f, group.alpha);
            Assert.IsFalse(group.interactable);
        }

        [Test]
        public void ClosedInstance_IsPooled_AndReusedByNextPush()
        {
            var prefab = Template("Pause");
            var first = router.Push(Layer("Menu"), prefab);

            first.Close();
            Assert.IsFalse(first.gameObject.activeSelf, "닫히면 비활성화해서 풀에 넣는다");

            var second = router.Push(Layer("Modal"), prefab);
            Assert.AreSame(first, second);
            Assert.AreSame(router.GetLayerRoot(Layer("Modal")), second.transform.parent, "다른 레이어로도 재사용");
            Assert.IsTrue(second.IsOpen);
        }

        [Test]
        public void PoolStats_CountInstantiationsReusesAndIdleInstances()
        {
            var prefab = Template("Pause");
            var first = router.Push(Layer("Menu"), prefab);
            var other = router.Push(Layer("Modal"), prefab);
            Assert.AreEqual(2, router.TotalInstantiateCount);
            Assert.AreEqual(0, router.PooledCount);

            other.Close();
            first.Close();
            Assert.AreEqual(2, router.PooledCount);

            router.Push(Layer("Menu"), prefab);
            Assert.AreEqual(2, router.TotalInstantiateCount, "풀에 있으면 새로 만들지 않는다");
            Assert.AreEqual(1, router.TotalPoolReuseCount);
            Assert.AreEqual(1, router.PooledCount);
        }

        [Test]
        public void Back_GoesToFocusedView_ThenUnhandledWhenOnlyHudIsLeft()
        {
            int unhandled = 0;
            router.UnhandledBack += () => unhandled++;
            var hudPrefab = Template("Hud", backHandler: false);
            hudPrefab.SetInputConfig(UIInputConfig.Game);
            router.Push(Layer("Game"), hudPrefab);
            var pause = router.Push(Layer("Menu"), Template("Pause"));

            router.Back();
            Assert.IsFalse(pause.IsOpen);
            Assert.AreEqual(0, unhandled);

            router.Back();
            Assert.AreEqual(1, unhandled, "HUD는 처리하지 않는다 → 일시정지 메뉴를 열 차례");
            Assert.AreEqual(1, router.UnhandledBackCount);
        }

        [Test]
        public void Bridge_PausesTimeScale_AndRestoresPreviousValue()
        {
            Time.timeScale = 0.5f;
            var bridge = router.gameObject.AddComponent<UIGameBridge>();
            bridge.ApplyCursor = false;
            var pauses = new List<bool>();
            bridge.OnPauseChanged.AddListener(pauses.Add);
            var prefab = Template("Pause");
            prefab.SetPausesGame(true);

            var pause = router.Push(Layer("Menu"), prefab);
            Assert.AreEqual(0f, Time.timeScale);

            pause.Close();
            Assert.AreEqual(0.5f, Time.timeScale);
            CollectionAssert.AreEqual(new[] { true, false }, pauses);
        }

        [Test]
        public void Bridge_OptionOff_LeavesTimeScaleAlone()
        {
            var bridge = router.gameObject.AddComponent<UIGameBridge>();
            bridge.PauseTimeScale = false;
            bridge.ApplyCursor = false;
            var prefab = Template("Pause");
            prefab.SetPausesGame(true);

            router.Push(Layer("Menu"), prefab);

            Assert.AreEqual(timeScaleBefore, Time.timeScale);
        }

        [Test]
        public void Focus_RestoresLastSelectedButton_AfterModalCloses()
        {
            Make("EventSystem", typeof(EventSystem));
            var prefab = Template("Menu");
            var first = new GameObject("First", typeof(RectTransform), typeof(Button));
            var second = new GameObject("Second", typeof(RectTransform), typeof(Button));
            first.transform.SetParent(prefab.transform, false);
            second.transform.SetParent(prefab.transform, false);

            var menu = router.Push(Layer("Menu"), prefab);
            var menuFirst = menu.transform.Find("First").gameObject;
            var menuSecond = menu.transform.Find("Second").gameObject;
            EventSystem.current.SetSelectedGameObject(menuSecond); // 사용자가 두 번째 버튼으로 이동

            var confirm = router.Push(Layer("Modal"), Template("Confirm"));
            Assert.AreNotSame(menuSecond, EventSystem.current.currentSelectedGameObject, "가려진 버튼은 선택에서 빠진다");

            confirm.Close();
            Assert.AreSame(menuSecond, EventSystem.current.currentSelectedGameObject);
            Assert.AreNotSame(menuFirst, EventSystem.current.currentSelectedGameObject);
        }

        [Test]
        public void ReopenedInsideClosedHandler_StaysOpen_AndIsNotPooled()
        {
            var view = router.Push(Layer("Menu"), Template("Pause"));
            bool reopened = false;
            view.Closed += () =>
            {
                if (reopened) return;
                reopened = true;
                router.Open(view, Layer("Menu"));
            };

            view.Close();

            Assert.IsTrue(view.IsOpen);
            Assert.IsTrue(view.gameObject.activeSelf, "열린 채로 풀에 들어가 꺼지면 안 된다");
            Assert.AreEqual(0, router.PooledCount);
        }

        [Test]
        public void ClosedHandlerThrows_ViewIsStillReturnedToPool()
        {
            var view = router.Push(Layer("Menu"), Template("Pause"));
            view.Closed += () => throw new System.InvalidOperationException("훅 오류");

            Assert.Throws<System.InvalidOperationException>(() => view.Close());

            Assert.IsFalse(view.IsOpen);
            Assert.IsFalse(view.gameObject.activeSelf);
            Assert.AreEqual(1, router.PooledCount, "예외가 나도 풀 반납은 한다");
        }

        [Test]
        public void DestroyedWhileOpen_LeavesStack_WithoutHooksOrPooling()
        {
            var view = router.Push(Layer("Menu"), Template("Pause"));
            int closedHooks = 0;
            view.Closed += () => closedHooks++;

            Object.DestroyImmediate(view.gameObject);

            Assert.AreEqual(0, router.Layout.Count, "스택에서는 빠진다");
            Assert.AreEqual(0, closedHooks, "파괴되는 화면의 훅은 부르지 않는다");
            Assert.AreEqual(0, router.PooledCount);
        }

        [Test]
        public void Bridge_AlreadyStoppedTime_IsLeftStoppedOnResume()
        {
            Time.timeScale = 0f; // 다른 시스템이 먼저 멈춰 둠
            var bridge = router.gameObject.AddComponent<UIGameBridge>();
            bridge.ApplyCursor = false;
            var prefab = Template("Pause");
            prefab.SetPausesGame(true);

            router.Push(Layer("Menu"), prefab).Close();

            Assert.AreEqual(0f, Time.timeScale, "내가 멈춘 게 아니면 풀지 않는다");
        }

        [Test]
        public void Bridge_TimeScaleChangedByOthersWhilePaused_IsNotOverwritten()
        {
            Time.timeScale = 1f;
            var bridge = router.gameObject.AddComponent<UIGameBridge>();
            bridge.ApplyCursor = false;
            var prefab = Template("Pause");
            prefab.SetPausesGame(true);
            var pause = router.Push(Layer("Menu"), prefab);

            Time.timeScale = 0.3f; // 멈춘 동안 다른 시스템이 바꿈
            pause.Close();

            Assert.AreEqual(0.3f, Time.timeScale, 1e-5f);
        }

        [Test]
        public void Bridge_Disabled_ReleasesItsPauseEvenIfOptionWasTurnedOff()
        {
            Time.timeScale = 1f;
            var bridge = router.gameObject.AddComponent<UIGameBridge>();
            bridge.ApplyCursor = false;
            var prefab = Template("Pause");
            prefab.SetPausesGame(true);
            router.Push(Layer("Menu"), prefab);

            bridge.PauseTimeScale = false;
            bridge.enabled = false;

            Assert.AreEqual(1f, Time.timeScale);
        }
    }
}
