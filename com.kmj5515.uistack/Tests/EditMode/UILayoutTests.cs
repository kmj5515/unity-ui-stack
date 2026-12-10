using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace UIStack.Tests
{
    public class UILayoutTests
    {
        List<string> log;
        UILayout layout;
        UILayer game, gameMenu, menu, modal;

        [SetUp]
        public void SetUp()
        {
            log = new List<string>();
            layout = new UILayout();
            game = layout.AddLayer("Game");
            gameMenu = layout.AddLayer("GameMenu");
            menu = layout.AddLayer("Menu");
            modal = layout.AddLayer("Modal");
        }

        FakeView View(string name) => new FakeView(name, layout, log);

        FakeView Hud()
        {
            var hud = View("Hud");
            hud.DesiredInputConfig = UIInputConfig.Game;
            hud.IsBackHandler = false;
            return hud;
        }

        void Expect(params string[] expected)
        {
            CollectionAssert.AreEqual(expected, log, "실제: " + string.Join(", ", log));
            log.Clear();
        }

        // ── 한 레이어 안 ──

        [Test]
        public void Push_OpensThenShowsThenActivatesThenFocuses()
        {
            var a = View("A");

            Assert.IsTrue(layout.Push(menu, a));

            Expect("A:open", "A:show", "A:activate", "A:focus");
            Assert.AreSame(a, layout.Focused);
            Assert.AreSame(menu, layout.LayerOf(a));
        }

        [Test]
        public void PushSameLayer_HidesAndDeactivatesBelow()
        {
            var a = View("A");
            var b = View("B");
            layout.Push(menu, a);
            log.Clear();

            layout.Push(menu, b);

            Expect("A:blur", "A:deactivate", "A:hide", "B:open", "B:show", "B:activate", "B:focus");
            Assert.IsTrue(layout.IsOpen(a));
        }

        [Test]
        public void CloseTop_RestoresBelow()
        {
            var a = View("A");
            var b = View("B");
            layout.Push(menu, a);
            layout.Push(menu, b);
            log.Clear();

            layout.Close(b);

            Expect("B:blur", "B:deactivate", "B:hide", "B:close", "A:show", "A:activate", "A:focus");
        }

        [Test]
        public void CloseBelowTop_LeavesTopUntouched()
        {
            var a = View("A");
            var b = View("B");
            layout.Push(menu, a);
            layout.Push(menu, b);
            log.Clear();

            Assert.IsTrue(layout.Close(a));

            Expect("A:close");
            Assert.IsTrue(b.Focused);
        }

        [Test]
        public void KeepLowerVisible_LowerStaysVisibleButInactive()
        {
            var popups = layout.AddLayer("Popups", keepLowerVisible: true);
            var inventory = View("Inventory");
            var detail = View("Detail");
            layout.Push(popups, inventory);
            log.Clear();

            layout.Push(popups, detail);

            Expect("Inventory:blur", "Inventory:deactivate",
                "Detail:open", "Detail:show", "Detail:activate", "Detail:focus");
            Assert.IsTrue(inventory.Visible);
        }

        // ── 레이어 사이 ──

        [Test]
        public void HigherLayer_TakesFocus_LowerStaysActiveAndVisible()
        {
            var hud = Hud();
            var pause = View("Pause");
            layout.Push(game, hud);
            log.Clear();

            layout.Push(menu, pause);

            Expect("Hud:blur", "Pause:open", "Pause:show", "Pause:activate", "Pause:focus");
            Assert.IsTrue(hud.Visible);
            Assert.IsTrue(hud.Active, "CommonUI처럼 각 레이어의 맨 위는 활성으로 남는다");
        }

        [Test]
        public void Focus_FollowsLayerOrder_NotPushOrder()
        {
            var confirm = View("Confirm");
            var pause = View("Pause");
            layout.Push(modal, confirm);
            log.Clear();

            layout.Push(menu, pause);

            Expect("Pause:open", "Pause:show", "Pause:activate");
            Assert.AreSame(confirm, layout.Focused);
        }

        [Test]
        public void HidesLowerLayers_HidesAndDeactivatesEverythingBelow_UntilEmpty()
        {
            var layout2 = new UILayout();
            var hudLayer = layout2.AddLayer("Game");
            var full = layout2.AddLayer("Menu", hidesLowerLayers: true);
            var hud = new FakeView("Hud", layout2, log);
            var pause = new FakeView("Pause", layout2, log);
            layout2.Push(hudLayer, hud);
            log.Clear();

            layout2.Push(full, pause);
            Expect("Hud:blur", "Hud:deactivate", "Hud:hide", "Pause:open", "Pause:show", "Pause:activate", "Pause:focus");

            layout2.Close(pause);
            Expect("Pause:blur", "Pause:deactivate", "Pause:hide", "Pause:close", "Hud:show", "Hud:activate", "Hud:focus");
        }

        [Test]
        public void Clear_ClosesOnlyThatLayer_TopDown()
        {
            var hud = Hud();
            var a = View("A");
            var b = View("B");
            layout.Push(game, hud);
            layout.Push(menu, a);
            layout.Push(menu, b);
            log.Clear();

            layout.Clear(menu);

            Expect("B:blur", "B:deactivate", "B:hide", "B:close", "A:close", "Hud:focus");
        }

        [Test]
        public void CloseAll_ClosesTopDown()
        {
            var hud = Hud();
            var pause = View("Pause");
            var confirm = View("Confirm");
            layout.Push(game, hud);
            layout.Push(menu, pause);
            layout.Push(modal, confirm);
            log.Clear();

            layout.CloseAll();

            Expect("Confirm:blur", "Confirm:deactivate", "Confirm:hide", "Confirm:close",
                "Pause:deactivate", "Pause:hide", "Pause:close",
                "Hud:deactivate", "Hud:hide", "Hud:close");
            Assert.IsNull(layout.Focused);
            Assert.AreEqual(0, layout.Count);
        }

        // ── 잘못된 사용 ──

        [Test]
        public void PushTwice_OrToAnotherLayer_IsIgnored()
        {
            var a = View("A");
            layout.Push(menu, a);
            log.Clear();

            Assert.IsFalse(layout.Push(menu, a));
            Assert.IsFalse(layout.Push(modal, a), "한 화면은 한 레이어에만");
            Assert.IsFalse(layout.Close(View("other")));
            Assert.IsFalse(layout.Close(null));

            Expect();
            Assert.AreSame(menu, layout.LayerOf(a));
        }

        [Test]
        public void LayerFromAnotherLayout_Throws_AndDuplicateLayerNameThrows()
        {
            var other = new UILayout().AddLayer("Menu");

            Assert.Throws<ArgumentException>(() => layout.Push(other, View("A")));
            Assert.Throws<ArgumentException>(() => layout.AddLayer("Menu"));
        }

        // ── 뒤로가기 ──

        [Test]
        public void Back_ReachesOnlyTheFocusedView_TopLayerFirst()
        {
            var hud = Hud();
            var pause = View("Pause");
            var confirm = View("Confirm");
            layout.Push(game, hud);
            layout.Push(menu, pause);
            layout.Push(modal, confirm);
            log.Clear();

            Assert.IsTrue(layout.Back());
            Expect("Confirm:back", "Confirm:blur", "Confirm:deactivate", "Confirm:hide", "Confirm:close", "Pause:focus");

            Assert.IsTrue(layout.Back());
            Expect("Pause:back", "Pause:blur", "Pause:deactivate", "Pause:hide", "Pause:close", "Hud:focus");

            Assert.IsFalse(layout.Back(), "HUD는 뒤로가기를 처리하지 않는다 → 게임이 일시정지 메뉴를 연다");
            Expect();
        }

        [Test]
        public void Back_WithNothingOpen_ReturnsFalse()
        {
            Assert.IsFalse(layout.Back());
        }

        [Test]
        public void Back_HandledWithoutClosing_DoesNotFallThrough()
        {
            var pause = View("Pause");
            var confirm = View("Confirm");
            confirm.StayOpenOnBack = true;
            layout.Push(menu, pause);
            layout.Push(modal, confirm);
            log.Clear();

            Assert.IsTrue(layout.Back());

            Expect("Confirm:back");
            Assert.IsTrue(layout.IsOpen(confirm));
        }

        // ── 입력 설정 ──

        [Test]
        public void InputConfig_ComesFromFocusedView_EventOnlyOnChange()
        {
            var events = new List<UIInputConfig>();
            layout.InputConfigChanged += events.Add;
            var hud = Hud();
            var pause = View("Pause");
            var confirm = View("Confirm");

            layout.Push(game, hud);       // Game → Game: 변화 없음
            layout.Push(menu, pause);     // Menu
            layout.Push(modal, confirm);  // Menu → Menu: 변화 없음
            layout.Close(confirm);
            layout.Close(pause);          // Game

            CollectionAssert.AreEqual(new[] { UIInputConfig.Menu, UIInputConfig.Game }, events);
        }

        [Test]
        public void InputConfig_UsesDefaultWhenEmpty()
        {
            var events = new List<UIInputConfig>();
            layout.InputConfigChanged += events.Add;
            var locked = new UIInputConfig(UIInputMode.Game, UICursorMode.Locked);

            layout.DefaultInputConfig = locked;

            Assert.AreEqual(locked, layout.InputConfig);
            CollectionAssert.AreEqual(new[] { locked }, events);
        }

        [Test]
        public void InputConfig_TopOnly_SoMenuOverAllModeBlocksGameplay()
        {
            var dress = View("Dress");
            dress.DesiredInputConfig = UIInputConfig.All;
            layout.Push(gameMenu, dress);
            Assert.IsTrue(layout.InputConfig.AllowsGameplay);

            layout.Push(menu, View("Pause"));

            Assert.IsFalse(layout.InputConfig.AllowsGameplay);
        }

        // ── 일시정지 ──

        [Test]
        public void Pause_IsOrOfAllOpenViews_IncludingHidden()
        {
            var events = new List<bool>();
            layout.PauseChanged += events.Add;
            var pause = View("Pause");
            pause.PausesGame = true;
            var options = View("Options");

            layout.Push(menu, pause);
            layout.Push(menu, options);
            Assert.IsTrue(layout.PausesGame, "가려진 일시정지 메뉴도 게임을 계속 멈춘다");

            layout.Close(options);
            layout.Close(pause);

            CollectionAssert.AreEqual(new[] { true, false }, events);
        }

        [Test]
        public void Refresh_PicksUpValuesChangedByView()
        {
            var events = new List<bool>();
            layout.PauseChanged += events.Add;
            var a = View("A");
            layout.Push(menu, a);

            a.PausesGame = true;
            layout.Refresh();

            CollectionAssert.AreEqual(new[] { true }, events);
        }

        // ── 재진입 ──

        [Test]
        public void ClosingSelfInsideOnOpened_EndsClosed()
        {
            var a = View("A");
            a.WhenOpened = () => layout.Close(a);

            Assert.IsTrue(layout.Push(menu, a));

            Expect("A:open", "A:close");
            Assert.IsFalse(layout.IsOpen(a));
        }

        [Test]
        public void PushingModalFromPauseChanged_EndsWithModalFocused()
        {
            var pause = View("Pause");
            pause.PausesGame = true;
            var notice = View("Notice");
            layout.PauseChanged += paused =>
            {
                if (paused) layout.Push(modal, notice);
            };

            layout.Push(menu, pause);

            Expect("Pause:open", "Pause:show", "Pause:activate", "Pause:focus",
                "Pause:blur", "Notice:open", "Notice:show", "Notice:activate", "Notice:focus");
            Assert.IsTrue(notice.Focused);
        }

        [Test]
        public void OpeningConfirmFromBack_KeepsScreen_AndFocusesConfirm()
        {
            var dress = View("Dress");
            var confirm = View("Confirm");
            dress.StayOpenOnBack = true;
            dress.WhenBack = () => layout.Push(modal, confirm); // "저장하지 않고 나갈까요?"
            layout.Push(gameMenu, dress);
            log.Clear();

            layout.Back();

            Expect("Dress:back", "Dress:blur", "Confirm:open", "Confirm:show", "Confirm:activate", "Confirm:focus");
            Assert.IsTrue(dress.Active);
        }

        [Test]
        public void ExceptionInCallback_DoesNotWedgeTheLayout()
        {
            var a = View("A");
            bool fail = true;
            a.WhenOpened = () =>
            {
                if (fail) throw new InvalidOperationException("boom");
            };

            Assert.Throws<InvalidOperationException>(() => layout.Push(menu, a));
            fail = false;
            layout.Refresh();

            Expect("A:open", "A:show", "A:activate", "A:focus");
            Assert.IsTrue(layout.Push(menu, View("B")), "예외 뒤에도 계속 쓸 수 있다");
        }

        [Test]
        public void EndlessReopen_ThrowsInsteadOfHanging()
        {
            var a = View("A");
            a.WhenOpened = () => layout.Close(a);
            a.WhenClosed = () => layout.Push(menu, a);

            Assert.Throws<InvalidOperationException>(() => layout.Push(menu, a));
        }

        [Test]
        public void InputConfigSubscriberThrows_OtherSubscribersStillReceive()
        {
            var received = new List<UIInputConfig>();
            layout.InputConfigChanged += _ => throw new InvalidOperationException("구독자 오류");
            layout.InputConfigChanged += received.Add;
            var pause = new FakeView("Pause", layout, log);

            Assert.Throws<InvalidOperationException>(() => layout.Push(menu, pause));

            CollectionAssert.AreEqual(new[] { UIInputConfig.Menu }, received, "앞 구독자가 던져도 뒤 구독자는 받는다");
            Assert.IsTrue(layout.IsOpen(pause), "스택은 그대로");
        }

        [Test]
        public void PauseSubscribersThrowing_AreAllCalled_AndReportedTogether()
        {
            int calls = 0;
            layout.PauseChanged += _ => { calls++; throw new InvalidOperationException("a"); };
            layout.PauseChanged += _ => { calls++; throw new ArgumentException("b"); };
            var pause = new FakeView("Pause", layout, log) { PausesGame = true };

            var error = Assert.Throws<AggregateException>(() => layout.Push(menu, pause));

            Assert.AreEqual(2, calls);
            Assert.AreEqual(2, error.InnerExceptions.Count);
        }
    }
}
