using HazardPay.Core;
using HazardPay.Networking;
using UnityEngine;
using UnityEngine.UIElements;

namespace HazardPay.UI
{
    /// <summary>One full screen (main menu, options, inventory...). Built once, shown and hidden by <see cref="UiRoot"/>.</summary>
    public abstract class UiScreen
    {
        public VisualElement Root { get; private set; }
        public bool Visible { get; private set; }
        protected float ShownAt;

        /// <summary>In-game screens darken, desaturate and tint the game behind them (PostFx.MenuDim).</summary>
        public virtual bool DimsGame => false;

        public void Create(VisualElement layer)
        {
            Root = Ui.El(layer, "page");
            Root.pickingMode = PickingMode.Ignore;
            Build(Root);
            Root.Show(false);
        }

        protected abstract void Build(VisualElement root);

        /// <summary>Called every frame while this screen is showing (input and refresh).</summary>
        public abstract void Tick();

        protected virtual void OnShow() { }
        protected virtual void OnHide() { }

        public void SetVisible(bool on)
        {
            if (on == Visible) return;
            Visible = on;
            Root.Show(on);
            if (on)
            {
                ShownAt = Time.unscaledTime;
                OnShow();
            }
            else OnHide();
        }
    }

    /// <summary>
    /// The UI Toolkit host (docs/DESIGN-V2.md 13.9): one UIDocument made in code, with the theme stylesheet, a HUD layer,
    /// a screen layer and a top layer. Every frame it decides which full screen shows, from the game state
    /// (web analogy: a tiny router). The small in-game overlays (pings, compass, quick chat...) are still IMGUI.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class UiRoot : MonoBehaviour
    {
        public static UiRoot Instance { get; private set; }

        public VisualElement Root { get; private set; }
        public VisualElement HudLayer { get; private set; }
        public VisualElement ScreenLayer { get; private set; }
        public VisualElement TopLayer { get; private set; }

        public HudView Hud { get; private set; }
        public MainMenuScreen MainMenu { get; private set; }
        public PauseScreen Pause { get; private set; }
        public OptionsScreen Options { get; private set; }
        public InventoryScreen Inventory { get; private set; }
        public StoreScreen Store { get; private set; }
        public VatScreen Vat { get; private set; }
        public ReportScreen Report { get; private set; }
        public BenefitsScreen BenefitsPage { get; private set; }
        public EndScreen End { get; private set; }
        public LoadingScreen Loading { get; private set; }
        public MessageScreen Message { get; private set; }

        private UiScreen current;
        private static PanelSettings panelSettings;

        /// <summary>A full screen (or the loading screen) is showing: the IMGUI overlays stay hidden.</summary>
        public static bool ScreenUp => Instance != null && (Instance.current != null || LoadingScreen.IsShowing);

        /// <summary>The screen that is showing (null in play).</summary>
        public UiScreen Current => current;

        private void Awake()
        {
            Instance = this;
            var go = new GameObject("UI Document");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = Panel();
            go.SetActive(true);

            Root = doc.rootVisualElement;
            var sheet = Resources.Load<StyleSheet>("HazardPayUI/Theme");
            if (sheet != null) Root.styleSheets.Add(sheet);
            else Debug.LogWarning("[UI] Theme.uss not found in Resources/HazardPayUI.");
            Root.AddToClassList("hp-root");
            Root.pickingMode = PickingMode.Ignore;

            HudLayer = Ui.El(Root, "hp-layer");
            ScreenLayer = Ui.El(Root, "hp-layer");
            TopLayer = Ui.El(Root, "hp-layer");

            Hud = new HudView(HudLayer);
            MainMenu = Make(new MainMenuScreen());
            Pause = Make(new PauseScreen());
            Store = Make(new StoreScreen());
            Vat = Make(new VatScreen());
            Inventory = Make(new InventoryScreen());
            Report = Make(new ReportScreen());
            BenefitsPage = Make(new BenefitsScreen());
            End = Make(new EndScreen());
            Message = Make(new MessageScreen());
            Options = Make(new OptionsScreen());
            Loading = new LoadingScreen();
            Loading.Create(TopLayer);
        }

        /// <summary>
        /// Acceptance check (docs/DESIGN-V2.md 13.10), run from the bridge: every visible label whose text is wider than
        /// its box, or that runs off the screen. Returns "0 overflowing" or the offenders.
        /// </summary>
        public static string TextScan()
        {
            if (Instance == null) return "error: no UI";
            Rect screen = Instance.Root.worldBound;
            var bad = new System.Collections.Generic.List<string>();
            int checkedCount = 0;
            Instance.Root.Query<Label>().ForEach(l =>
            {
                if (string.IsNullOrEmpty(l.text) || !Shown(l)) return;
                checkedCount++;
                Vector2 size = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
                Rect r = l.worldBound;
                bool wraps = l.resolvedStyle.whiteSpace == WhiteSpace.Normal;
                bool clipped = l.resolvedStyle.textOverflow == TextOverflow.Ellipsis;
                bool tooWide = !wraps && !clipped && size.x > l.contentRect.width + 2f;
                bool offScreen = r.xMin < screen.xMin - 1f || r.xMax > screen.xMax + 1f || r.yMax > screen.yMax + 1f;
                if (tooWide || offScreen) bad.Add($"'{Trim(l.text)}' ({(tooWide ? $"text {size.x:0} > box {l.contentRect.width:0}" : "off screen")})");
            });
            return bad.Count == 0 ? $"0 overflowing ({checkedCount} labels checked)" : $"{bad.Count} overflowing: " + string.Join("; ", bad);
        }

        /// <summary>Test hook (bridge exec, editor only): sets the Game view to a resolution, e.g. "1920x1080".</summary>
        public static string TestResolution(string size)
        {
#if UNITY_EDITOR
            string[] p = (size ?? "1920x1080").ToLowerInvariant().Split('x');
            if (p.Length != 2 || !uint.TryParse(p[0], out uint w) || !uint.TryParse(p[1], out uint h)) return "error: use WIDTHxHEIGHT";
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(w, h, $"HP {w}x{h}");
            return $"game view {w}x{h}";
#else
            return "editor only";
#endif
        }

        private static bool Shown(VisualElement e)
        {
            for (VisualElement v = e; v != null; v = v.parent)
                if (v.resolvedStyle.display == DisplayStyle.None || v.resolvedStyle.visibility == Visibility.Hidden || v.resolvedStyle.opacity < 0.05f) return false;
            // Scrolled out of a clipping box (the Options rows): not on screen, not an overflow.
            for (VisualElement v = e.parent; v != null; v = v.parent)
                if (v.style.overflow.keyword == StyleKeyword.Undefined && v.style.overflow.value == Overflow.Hidden && !v.worldBound.Overlaps(e.worldBound)) return false;
            return true;
        }

        private static string Trim(string s) => s.Length > 40 ? s.Substring(0, 40) + "..." : s;

        private T Make<T>(T screen) where T : UiScreen
        {
            screen.Create(ScreenLayer);
            return screen;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// The panel settings: 1920x1080 reference, scaled by the screen height. Loaded from the saved asset
        /// (Resources/HazardPayUI/PanelSettings, made by Editor/PanelSettingsMaker) because only a saved asset carries the
        /// text-shaping (ICU) data a standalone build needs; a runtime-made one breaks every UI text in builds.
        /// </summary>
        private static PanelSettings Panel()
        {
            if (panelSettings != null) return panelSettings;
            panelSettings = Resources.Load<PanelSettings>("HazardPayUI/PanelSettings");
            if (panelSettings != null) return panelSettings;
            Debug.LogWarning("[UiRoot] PanelSettings asset missing: UI text will fail in builds. Run PanelSettingsMaker.Make.");
            panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
            panelSettings.name = "HazardPay Panel";
            panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>("HazardPayUI/Theme");
            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 1f;
            panelSettings.sortingOrder = 0;
            panelSettings.clearColor = false;
            return panelSettings;
        }

        private void Update()
        {
            UiScreen want = Decide();
            if (want != current)
            {
                current?.SetVisible(false);
                current = want;
                current?.SetVisible(true);
            }
            current?.Tick();
            MapTracker.Tick();
            Loading?.TickAlways();
            Hud?.Tick(current);
            PostFx.MenuDim = Mathf.MoveTowards(PostFx.MenuDim, current != null && current.DimsGame ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        }

        /// <summary>Which full screen should show right now.</summary>
        private UiScreen Decide()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return null;
            if (Loading.Active) return null;
            if (ShipCinematic.Playing) return null;
            HazardPay.UI.Hud hud = HazardPay.UI.Hud.Instance;
            if (hud != null && hud.ShowSettings) return Options;

            NetSession session = NetSession.Instance;
            if (session != null && session.State == NetSession.Status.Failed && gm.State != RunState.Briefing)
            {
                UIState.OverlayOpen = true;
                Message.ShowConnectionLost(session);
                return Message;
            }

            switch (gm.State)
            {
                case RunState.Briefing: return MainMenu;
                case RunState.GameOver:
                case RunState.Victory: return End;
            }
            if (UIState.Paused) return Pause;
            if (HazardPay.Core.Benefits.OfferActive && gm.State == RunState.Orbit) return BenefitsPage;
            if (UIState.TerminalOpen) return Store;
            if (UIState.VatOpen) return Vat;
            if (UIState.BagOpen) return Inventory;
            if (DaySummary.Showing) return Report;
            return null;
        }
    }
}
