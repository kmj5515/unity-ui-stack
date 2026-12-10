using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace UIStack
{
    /// <summary>
    /// 레이어들의 묶음(Lyra의 PrimaryGameLayout). 엔진과 무관한 순수 C#.
    ///
    /// 규칙:
    /// - 레이어마다 독립된 스택. 먼저 추가한 레이어가 아래.
    /// - 레이어 안에서는 맨 위 화면만 활성이고 보인다(<see cref="UILayer.KeepLowerVisible"/>면 아래도 보이기만 함).
    /// - <see cref="UILayer.HidesLowerLayers"/> 레이어에 화면이 있으면 아래 레이어는 전부 숨고 비활성.
    /// - 입력 포커스는 가장 위의 비어 있지 않은 레이어의 맨 위 화면 하나. 뒤로가기도 그 화면에만 간다.
    /// - 입력 설정은 포커스를 가진 화면의 것(없으면 <see cref="DefaultInputConfig"/>).
    /// - 일시정지는 열린 화면 전부의 OR(가려진 화면 포함).
    /// - 두 이벤트는 값이 실제로 바뀔 때만 온다.
    ///
    /// 구조를 바꾼 뒤 "지금 상태"와 "화면에 알린 상태"의 차이를 콜백 하나씩 메우고 매번 다시 계산한다.
    /// 그래서 콜백 안에서 스택을 바꿔도 순서가 꼬이지 않고, 콜백이 예외를 던져도 다음 호출에서 이어서 맞춘다.
    /// </summary>
    public sealed class UILayout
    {
        const int MaxSteps = 10000;

        struct Sent
        {
            public bool Visible;
            public bool Active;
            public bool Focused;
            public int Z;
        }

        readonly List<UILayer> layers = new List<UILayer>();
        readonly Dictionary<IActivatableView, Sent> sent = new Dictionary<IActivatableView, Sent>();
        UIInputConfig defaultInputConfig = UIInputConfig.Game;
        UIInputConfig sentInputConfig = UIInputConfig.Game;
        bool sentPause;
        bool syncing;

        // 한 단계 계산용. 동기화는 재진입하지 않으므로 재사용해도 된다.
        readonly List<IActivatableView> order = new List<IActivatableView>();
        readonly HashSet<IActivatableView> present = new HashSet<IActivatableView>();
        readonly HashSet<IActivatableView> visible = new HashSet<IActivatableView>();
        readonly HashSet<IActivatableView> active = new HashSet<IActivatableView>();

        /// <summary>적용할 입력 설정이 실제로 바뀌었다.</summary>
        public event Action<UIInputConfig> InputConfigChanged;

        /// <summary>일시정지 여부가 실제로 바뀌었다.</summary>
        public event Action<bool> PauseChanged;

        public IReadOnlyList<UILayer> Layers => layers;

        /// <summary>열린 화면이 없을 때의 입력 설정. 기본은 <see cref="UIInputConfig.Game"/>.</summary>
        public UIInputConfig DefaultInputConfig
        {
            get => defaultInputConfig;
            set
            {
                defaultInputConfig = value;
                Sync();
            }
        }

        /// <summary>입력 포커스를 가진 화면. 열린 화면이 없으면 null.</summary>
        public IActivatableView Focused
        {
            get
            {
                for (int i = layers.Count - 1; i >= 0; i--)
                {
                    var top = layers[i].Top;
                    if (top != null) return top;
                }
                return null;
            }
        }

        public UIInputConfig InputConfig
        {
            get
            {
                var focused = Focused;
                return focused != null ? focused.DesiredInputConfig : defaultInputConfig;
            }
        }

        public bool PausesGame
        {
            get
            {
                foreach (var layer in layers)
                    foreach (var view in layer.Items)
                        if (view.PausesGame) return true;
                return false;
            }
        }

        /// <summary>열린 화면 수(모든 레이어).</summary>
        public int Count
        {
            get
            {
                int count = 0;
                foreach (var layer in layers) count += layer.Count;
                return count;
            }
        }

        /// <summary>레이어를 맨 위에 추가한다.</summary>
        public UILayer AddLayer(string name, bool keepLowerVisible = false, bool hidesLowerLayers = false)
        {
            if (string.IsNullOrEmpty(name)) throw new ArgumentException("레이어 이름이 비어 있다.", nameof(name));
            if (FindLayer(name) != null) throw new ArgumentException($"레이어 '{name}'가 이미 있다.", nameof(name));
            var layer = new UILayer(this, name, layers.Count, keepLowerVisible, hidesLowerLayers);
            layers.Add(layer);
            return layer;
        }

        public UILayer FindLayer(string name)
        {
            foreach (var layer in layers)
                if (string.Equals(layer.Name, name, StringComparison.Ordinal)) return layer;
            return null;
        }

        public UILayer LayerOf(IActivatableView view)
        {
            if (view == null) return null;
            foreach (var layer in layers)
                if (layer.Items.Contains(view)) return layer;
            return null;
        }

        public bool IsOpen(IActivatableView view) => LayerOf(view) != null;

        /// <summary>레이어 맨 위에 연다. 이미 어딘가 열려 있으면 아무것도 안 하고 false.</summary>
        public bool Push(UILayer layer, IActivatableView view)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer));
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (layer.Owner != this) throw new ArgumentException($"레이어 '{layer.Name}'는 이 레이아웃의 것이 아니다.", nameof(layer));
            if (IsOpen(view)) return false;

            layer.Items.Add(view);
            Sync();
            return true;
        }

        /// <summary>닫는다. 맨 위가 아니어도 된다. 열려 있지 않으면 false.</summary>
        public bool Close(IActivatableView view)
        {
            var layer = LayerOf(view);
            if (layer == null) return false;
            layer.Items.Remove(view);
            Sync();
            return true;
        }

        /// <summary>
        /// 뒤로가기를 입력 포커스를 가진 화면 하나에만 보낸다.
        /// 화면이 처리했으면 true. 열린 화면이 없거나 처리하지 않았으면 false.
        /// </summary>
        public bool Back()
        {
            var target = Focused;
            return target != null && target.HandleBack();
        }

        /// <summary>한 레이어를 비운다(위에서부터 닫힘).</summary>
        public void Clear(UILayer layer)
        {
            if (layer == null || layer.Owner != this || layer.Count == 0) return;
            layer.Items.Clear();
            Sync();
        }

        /// <summary>전부 닫는다(위에서부터). 씬 전환 등에 쓴다.</summary>
        public void CloseAll()
        {
            foreach (var layer in layers) layer.Items.Clear();
            Sync();
        }

        /// <summary>화면의 입력 설정이나 일시정지 값이 바뀌었을 때 다시 맞춘다.</summary>
        public void Refresh() => Sync();

        /// <summary>
        /// 구독자를 하나씩 부른다. 한 구독자가 예외를 내도 나머지는 모두 받는다(값은 이미 "보냄"으로 기록되므로
        /// 여기서 멈추면 남은 구독자는 다음 변경까지 영영 모른다). 예외는 모두 부른 뒤에 다시 던진다.
        /// </summary>
        static void InvokeEach<T>(Action<T> handlers, T arg)
        {
            if (handlers == null) return;
            List<Exception> errors = null;
            foreach (var handler in handlers.GetInvocationList())
            {
                try { ((Action<T>)handler)(arg); }
                catch (Exception e) { (errors ??= new List<Exception>()).Add(e); }
            }

            if (errors == null) return;
            if (errors.Count == 1) ExceptionDispatchInfo.Capture(errors[0]).Throw();
            throw new AggregateException(errors);
        }

        void Sync()
        {
            if (syncing) return; // 콜백 안에서 바꾼 것은 바깥 루프가 이어서 맞춘다
            syncing = true;
            try
            {
                int steps = 0;
                while (Step())
                {
                    if (++steps > MaxSteps)
                        throw new InvalidOperationException(
                            "화면 콜백이 스택을 끝없이 바꾸고 있다(예: OnClosed에서 자기 자신을 다시 연다).");
                }
            }
            finally
            {
                syncing = false;
            }
        }

        void Rebuild()
        {
            order.Clear();
            present.Clear();
            visible.Clear();
            active.Clear();

            int hiddenBelow = -1;
            for (int i = layers.Count - 1; i >= 0; i--)
            {
                if (layers[i].HidesLowerLayers && layers[i].Count > 0)
                {
                    hiddenBelow = i;
                    break;
                }
            }

            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                bool covered = i < hiddenBelow;
                for (int j = 0; j < layer.Items.Count; j++)
                {
                    var view = layer.Items[j];
                    bool isTop = j == layer.Items.Count - 1;
                    order.Add(view);
                    present.Add(view);
                    if (covered) continue;
                    if (isTop || layer.KeepLowerVisible) visible.Add(view);
                    if (isTop) active.Add(view);
                }
            }
        }

        /// <summary>알린 상태와 지금 상태의 차이 하나를 메운다. 메울 게 없으면 false.</summary>
        bool Step()
        {
            Rebuild();
            var focused = Focused;

            // 1. 닫힌 화면: 위에서부터, 포커스 → 활성 → 표시 → OnClosed
            IActivatableView closing = null;
            int closingZ = int.MinValue;
            foreach (var pair in sent)
            {
                if (!present.Contains(pair.Key) && pair.Value.Z > closingZ)
                {
                    closing = pair.Key;
                    closingZ = pair.Value.Z;
                }
            }
            if (closing != null)
            {
                var state = sent[closing];
                if (state.Focused)
                {
                    state.Focused = false;
                    sent[closing] = state;
                    closing.OnInputFocusChanged(false);
                }
                else if (state.Active)
                {
                    state.Active = false;
                    sent[closing] = state;
                    closing.OnDeactivated();
                }
                else if (state.Visible)
                {
                    state.Visible = false;
                    sent[closing] = state;
                    closing.OnVisibilityChanged(false);
                }
                else
                {
                    sent.Remove(closing);
                    closing.OnClosed();
                }
                return true;
            }

            // 2~4. 끄는 쪽은 위에서부터: 포커스 → 활성 → 표시
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var view = order[i];
                if (view != focused && sent.TryGetValue(view, out var state) && state.Focused)
                {
                    state.Focused = false;
                    sent[view] = state;
                    view.OnInputFocusChanged(false);
                    return true;
                }
            }
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var view = order[i];
                if (!active.Contains(view) && sent.TryGetValue(view, out var state) && state.Active)
                {
                    state.Active = false;
                    sent[view] = state;
                    view.OnDeactivated();
                    return true;
                }
            }
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var view = order[i];
                if (!visible.Contains(view) && sent.TryGetValue(view, out var state) && state.Visible)
                {
                    state.Visible = false;
                    sent[view] = state;
                    view.OnVisibilityChanged(false);
                    return true;
                }
            }

            // 5~8. 켜는 쪽은 아래에서부터: 열림 → 표시 → 활성 → 포커스
            for (int i = 0; i < order.Count; i++)
            {
                var view = order[i];
                if (!sent.ContainsKey(view))
                {
                    sent[view] = new Sent { Z = i };
                    view.OnOpened();
                    return true;
                }
            }
            for (int i = 0; i < order.Count; i++)
            {
                var view = order[i];
                var state = sent[view];
                if (visible.Contains(view) && !state.Visible)
                {
                    state.Visible = true;
                    sent[view] = state;
                    view.OnVisibilityChanged(true);
                    return true;
                }
            }
            for (int i = 0; i < order.Count; i++)
            {
                var view = order[i];
                var state = sent[view];
                if (active.Contains(view) && !state.Active)
                {
                    state.Active = true;
                    sent[view] = state;
                    view.OnActivated();
                    return true;
                }
            }
            if (focused != null && !sent[focused].Focused)
            {
                var state = sent[focused];
                state.Focused = true;
                sent[focused] = state;
                focused.OnInputFocusChanged(true);
                return true;
            }

            // 9. 입력 설정
            var config = InputConfig;
            if (config != sentInputConfig)
            {
                sentInputConfig = config;
                InvokeEach(InputConfigChanged, config);
                return true;
            }

            // 10. 일시정지
            bool pause = PausesGame;
            if (pause != sentPause)
            {
                sentPause = pause;
                InvokeEach(PauseChanged, pause);
                return true;
            }

            // 다 맞았으면 다음 닫힘 순서를 위해 위치만 갱신
            for (int i = 0; i < order.Count; i++)
            {
                var view = order[i];
                var state = sent[view];
                if (state.Z != i)
                {
                    state.Z = i;
                    sent[view] = state;
                }
            }
            return false;
        }
    }
}
