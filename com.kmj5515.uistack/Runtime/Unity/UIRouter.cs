using System;
using System.Collections.Generic;
using UnityEngine;

namespace UIStack
{
    /// <summary>
    /// 씬에 하나 두는 UI 레이아웃(Lyra의 PrimaryGameLayout).
    ///
    /// - 시작할 때 레이어마다 자식 오브젝트(레이어 루트)를 만든다. 열린 화면은 그 아래로 옮겨진다.
    ///   목록이 비어 있으면 Game, GameMenu, Menu, Modal 네 개를 만든다.
    /// - uGUI(<see cref="ActivatableView"/>)와 UI Toolkit(<see cref="ToolkitActivatableView"/>)을 함께 쓸 수 있다.
    ///   uGUI를 쓰면 이 오브젝트를 Canvas 아래(RectTransform)에 둔다. 그러면 레이어 루트도 화면을 덮는 RectTransform이 된다.
    /// - <see cref="Push{T}(UILayerDefinition,T)"/>: 프리팹을 레이어에 연다. 닫히면 비활성화해서 풀에 넣고 다음 Push에 재사용한다.
    /// - <see cref="Open(ActivatableViewBase,UILayerDefinition)"/>: 씬에 미리 둔 화면을 레이어에 연다.
    /// - 뒤로가기는 <see cref="Back"/>으로 보낸다(Input System이면 <c>UIBackInput</c>).
    ///   처리하는 화면이 없으면 <see cref="UnhandledBack"/>이 온다. 보통 일시정지 메뉴를 연다.
    /// - 게임 쪽 반영(시간·커서)은 <see cref="UIGameBridge"/>가 옵션으로 한다.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class UIRouter : MonoBehaviour
    {
        static readonly string[] DefaultLayerNames = { "Game", "GameMenu", "Menu", "Modal" };

        /// <summary>UI Toolkit 화면의 sortingOrder = 기준 + 레이어 순서 × 이 값 + 레이어 안 위치.</summary>
        public const int SortingOrderPerLayer = 100;

        [Tooltip("아래에서 위 순서. 비워 두면 Game, GameMenu, Menu, Modal")]
        [SerializeField] List<UILayerDefinition> layers = new List<UILayerDefinition>();

        [Tooltip("열린 화면이 없을 때의 입력 설정")]
        [SerializeField] UIInputConfig defaultInputConfig = UIInputConfig.Game;

        [Tooltip("Push로 만든 화면을 닫을 때 파괴하지 않고 재사용한다")]
        [SerializeField] bool poolClosedViews = true;

        [Tooltip("UI Toolkit 화면 sortingOrder의 기준값. 레이어에 넣지 않는 다른 UIDocument와 순서를 맞출 때")]
        [SerializeField] float sortingOrderBase;

        sealed class LayerEntry
        {
            public UILayerDefinition Definition;
            public UILayer Layer;
            public Transform Root;
        }

        UILayout layout;
        readonly List<LayerEntry> entries = new List<LayerEntry>();
        readonly Dictionary<ActivatableViewBase, ActivatableViewBase> prefabOf = new Dictionary<ActivatableViewBase, ActivatableViewBase>();
        readonly Dictionary<ActivatableViewBase, Stack<ActivatableViewBase>> pool = new Dictionary<ActivatableViewBase, Stack<ActivatableViewBase>>();
        readonly HashSet<(UnityEngine.UIElements.PanelSettings, UnityEngine.UIElements.PanelSettings)> warnedPanelPairs =
            new HashSet<(UnityEngine.UIElements.PanelSettings, UnityEngine.UIElements.PanelSettings)>();

        /// <summary>적용할 입력 설정이 실제로 바뀌었다. 구독은 레이아웃에 그대로 넘긴다(구독자마다 따로 불린다).</summary>
        public event Action<UIInputConfig> InputConfigChanged
        {
            add => Layout.InputConfigChanged += value;
            remove { if (layout != null) layout.InputConfigChanged -= value; }
        }

        /// <summary>일시정지 여부가 실제로 바뀌었다. 구독은 레이아웃에 그대로 넘긴다.</summary>
        public event Action<bool> PauseChanged
        {
            add => Layout.PauseChanged += value;
            remove { if (layout != null) layout.PauseChanged -= value; }
        }

        /// <summary>뒤로가기를 처리한 화면이 없다(열린 화면이 없거나, 포커스 화면이 처리하지 않음).</summary>
        public event Action UnhandledBack;

        public UILayout Layout
        {
            get
            {
                EnsureLayout();
                return layout;
            }
        }

        public UIInputConfig InputConfig => Layout.InputConfig;
        public bool PausesGame => Layout.PausesGame;
        public bool GameplayInputAllowed => Layout.InputConfig.AllowsGameplay;

        /// <summary>디버그 표시용: Push가 새로 만든 인스턴스 수.</summary>
        public int TotalInstantiateCount { get; private set; }

        /// <summary>디버그 표시용: Push가 풀에서 꺼내 재사용한 수.</summary>
        public int TotalPoolReuseCount { get; private set; }

        /// <summary>디버그 표시용: 처리하는 화면이 없어 <see cref="UnhandledBack"/>으로 넘어간 뒤로가기 수.</summary>
        public int UnhandledBackCount { get; private set; }

        /// <summary>디버그 표시용: 지금 풀에서 쉬고 있는 인스턴스 수.</summary>
        public int PooledCount
        {
            get
            {
                int count = 0;
                foreach (var stack in pool.Values) count += stack.Count;
                return count;
            }
        }

        void Awake() => EnsureLayout();

        void EnsureLayout()
        {
            if (layout != null) return;
            layout = new UILayout { DefaultInputConfig = defaultInputConfig };

            if (layers.Count == 0)
                foreach (var layerName in DefaultLayerNames)
                    layers.Add(UILayerDefinition.CreateRuntime(layerName));

            foreach (var definition in layers)
            {
                if (definition == null) continue;
                entries.Add(new LayerEntry
                {
                    Definition = definition,
                    Layer = layout.AddLayer(definition.name, definition.KeepLowerVisible, definition.HidesLowerLayers),
                    Root = CreateRoot(definition.name),
                });
            }
        }

        Transform CreateRoot(string layerName)
        {
            var name = "Layer " + layerName;
            if (!(transform is RectTransform))
            {
                var plain = new GameObject(name).transform;
                plain.SetParent(transform, false);
                return plain;
            }

            var root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            root.SetParent(transform, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;
            return root;
        }

        /// <summary>이름으로 레이어 정의를 찾는다.</summary>
        public UILayerDefinition FindLayer(string layerName) => FindEntry(layerName)?.Definition;

        /// <summary>레이어 루트. 화면은 열릴 때 여기로 옮겨진다.</summary>
        public Transform GetLayerRoot(UILayerDefinition layer) => Resolve(layer).Root;

        /// <summary>프리팹을 레이어 맨 위에 연다. 풀에 있으면 재사용한다. 만든 인스턴스를 돌려준다.</summary>
        public T Push<T>(UILayerDefinition layer, T prefab) where T : ActivatableViewBase
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            var entry = Resolve(layer);

            var instance = TakeFromPool(prefab);
            if (instance != null) TotalPoolReuseCount++;
            else
            {
                instance = Instantiate(prefab, entry.Root, false);
                TotalInstantiateCount++;
            }
            prefabOf[instance] = prefab;
            if (!instance.gameObject.activeSelf) instance.gameObject.SetActive(true);

            Place(instance, entry);
            Layout.Push(entry.Layer, instance);
            return instance;
        }

        public T Push<T>(string layerName, T prefab) where T : ActivatableViewBase => Push(RequireLayer(layerName), prefab);

        /// <summary>이미 있는 화면(씬에 둔 것)을 레이어 맨 위에 연다. 이미 열려 있으면 false.</summary>
        public bool Open(ActivatableViewBase view, UILayerDefinition layer)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (Layout.IsOpen(view)) return false;
            var entry = Resolve(layer);
            if (!view.gameObject.activeSelf) view.gameObject.SetActive(true);
            Place(view, entry);
            return Layout.Push(entry.Layer, view);
        }

        /// <summary>
        /// 직접 <see cref="IActivatableView"/>를 구현한 화면을 연다. 위치·그리기 순서는 화면이 알아서 한다.
        /// </summary>
        public bool Open(IActivatableView view, UILayerDefinition layer)
        {
            if (view is ActivatableViewBase behaviour) return Open(behaviour, layer);
            if (view == null) throw new ArgumentNullException(nameof(view));
            return Layout.Push(Resolve(layer).Layer, view);
        }

        public bool Close(IActivatableView view) => view != null && Layout.Close(view);

        public bool IsOpen(IActivatableView view) => Layout.IsOpen(view);

        /// <summary>뒤로가기 한 번. 입력 포커스를 가진 화면 하나에만 간다.</summary>
        public void Back()
        {
            if (Layout.Back()) return;
            UnhandledBackCount++;
            UnhandledBack?.Invoke();
        }

        public void Clear(UILayerDefinition layer) => Layout.Clear(Resolve(layer).Layer);

        public void CloseAll() => Layout.CloseAll();

        /// <summary>
        /// UI Toolkit 화면끼리 PanelSettings가 다르면 겹침 순서는 스택이 아니라 PanelSettings.sortingOrder가 정한다.
        /// 위 레이어 화면의 패널이 아래 레이어 화면의 패널보다 뒤에 그려지면(순서가 뒤집히면) 패널 쌍마다 한 번 경고한다.
        /// </summary>
        void WarnIfPanelOrderContradictsLayers()
        {
            ToolkitActivatableView frontmost = null; // 지금까지(아래 레이어부터) 본 화면 중 패널이 가장 앞에 그려지는 것
            foreach (var layer in Layout.Layers)
            {
                foreach (var v in layer.Views)
                {
                    if (!(v is ToolkitActivatableView view) || !view || view.Document == null) continue;
                    var panel = view.Document.panelSettings;
                    if (panel == null) continue;

                    if (frontmost != null && frontmost.Document.panelSettings != panel &&
                        panel.sortingOrder < frontmost.Document.panelSettings.sortingOrder &&
                        warnedPanelPairs.Add((frontmost.Document.panelSettings, panel)))
                    {
                        Debug.LogWarning(
                            $"[UIStack] '{view.name}'({layer.Name})이 아래 레이어의 '{frontmost.name}'보다 뒤에 그려진다. " +
                            $"PanelSettings가 달라서 순서를 패널 값이 정한다: {panel.name} {panel.sortingOrder} < {frontmost.Document.panelSettings.name} {frontmost.Document.panelSettings.sortingOrder}. " +
                            "같은 PanelSettings를 쓰거나 패널 sortingOrder를 레이어 순서에 맞춘다.", view);
                    }
                    if (frontmost == null || panel.sortingOrder >= frontmost.Document.panelSettings.sortingOrder) frontmost = view;
                }
            }
        }

        /// <summary>화면이 열렸다. 그 레이어의 화면 전부의 그리기 순서를 아래부터 다시 맞춘다.</summary>
        internal void ReorderLayerOf(ActivatableViewBase opened)
        {
            if (opened is ToolkitActivatableView) WarnIfPanelOrderContradictsLayers();
            var layer = Layout.LayerOf(opened);
            if (layer == null) return;
            var views = layer.Views;
            for (int i = 0; i < views.Count; i++)
            {
                if (views[i] is ActivatableViewBase view && view)
                    view.ApplyLayerOrder(sortingOrderBase + layer.Index * SortingOrderPerLayer + i);
            }
        }

        /// <summary>
        /// 화면이 닫혔다. Push로 만든 것이면 풀에 넣거나 파괴한다.
        /// 닫힘 훅 안에서 다시 열렸으면(재진입) 아무것도 하지 않는다. 열린 채로 풀에 들어가면 안 된다.
        /// 파괴되는 중이면 기록만 지운다.
        /// </summary>
        internal void OnViewClosed(ActivatableViewBase view, bool destroying)
        {
            if (!prefabOf.TryGetValue(view, out var prefab)) return;
            if (Layout.IsOpen(view)) return;
            prefabOf.Remove(view);
            if (destroying || !view) return;

            if (poolClosedViews && prefab != null)
            {
                view.gameObject.SetActive(false);
                if (!pool.TryGetValue(prefab, out var stack)) pool[prefab] = stack = new Stack<ActivatableViewBase>();
                stack.Push(view);
            }
            else
            {
                Destroy(view.gameObject);
            }
        }

        T TakeFromPool<T>(T prefab) where T : ActivatableViewBase
        {
            if (!pool.TryGetValue(prefab, out var stack)) return null;
            while (stack.Count > 0)
            {
                var pooled = stack.Pop();
                if (pooled) return (T)pooled;
            }
            return null;
        }

        void Place(ActivatableViewBase view, LayerEntry entry)
        {
            view.BindRouter(this);
            if (view.transform.parent != entry.Root) view.transform.SetParent(entry.Root, false);
        }

        LayerEntry FindEntry(string layerName)
        {
            EnsureLayout();
            foreach (var entry in entries)
                if (entry.Definition.name == layerName) return entry;
            return null;
        }

        /// <summary>같은 에셋이 아니어도 이름이 같으면 같은 레이어로 본다(기본 레이어를 런타임에 만든 경우).</summary>
        LayerEntry Resolve(UILayerDefinition layer)
        {
            if (layer == null) throw new ArgumentNullException(nameof(layer), "레이어가 지정되지 않았다.");
            return FindEntry(layer.name) ?? throw new ArgumentException($"이 라우터에 '{layer.name}' 레이어가 없다.", nameof(layer));
        }

        UILayerDefinition RequireLayer(string layerName) =>
            FindLayer(layerName) ?? throw new ArgumentException($"이 라우터에 '{layerName}' 레이어가 없다.", nameof(layerName));

        /// <summary>이 오브젝트의 부모에서 라우터를 찾고, 없으면 씬에서 찾는다.</summary>
        public static UIRouter Find(Component from)
        {
            var router = from != null ? from.GetComponentInParent<UIRouter>(true) : null;
            return router != null ? router : FindAnyObjectByType<UIRouter>(FindObjectsInactive.Include);
        }
    }
}
