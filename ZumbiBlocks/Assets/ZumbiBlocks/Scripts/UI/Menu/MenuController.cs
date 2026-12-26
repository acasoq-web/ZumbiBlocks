using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.UI
{
    /// <summary>Shows the pages of the main menu and reacts to the state of the session.</summary>
    public class MenuController : MonoBehaviour
    {
        [SerializeField] internal UIDocument document;
        [SerializeField] internal MenuStage stage;

        readonly Stack<MenuScreen> history = new();
        VisualElement content;
        SidePanel side;

        internal MenuStage Stage => stage;
        internal SidePanel Side => side;

        void Start()
        {
            // Files can change while a match or the map editor is open.
            ModLibrary.ReloadIfChanged();
            MapLibrary.ReloadIfChanged();
            Connect();
            history.Push(new MainScreen { Menu = this });
            if (GameSession.Instance.HasSummary) Open(new ResultScreen());
            else if (GameSession.Instance.LastError.Length > 0) Open(ErrorPage());
            else Show();
        }

        void OnEnable()
        {
            if (history.Count == 0) return;
            Connect();
            Show();
        }

        /// <summary>
        /// Finds the parts of the interface. The document can replace all of its elements while the menu is open. It turns this
        /// component off before that and on again afterwards.
        /// </summary>
        void Connect()
        {
            var root = document.rootVisualElement;
            content = root.Q("content");
            side = new SidePanel(root.Q("side"));
            stage.Follow(side.Window);
            Texts.LanguageChanged += Rebuild;
            ModLibrary.Changed += Rebuild;
            MapLibrary.Changed += Rebuild;
            GameSession.Instance.StateChanged += OnSessionChanged;
        }

        void OnDisable()
        {
            Texts.LanguageChanged -= Rebuild;
            ModLibrary.Changed -= Rebuild;
            MapLibrary.Changed -= Rebuild;
            if (GameSession.Instance != null) GameSession.Instance.StateChanged -= OnSessionChanged;
            if (history.Count > 0) history.Peek().Closed();
        }

        void Update()
        {
            history.Peek().Update();
            if (GameInput.PausePressed && history.Count > 1) Back();
        }

        // ---------------------------------------------------------------- navigation

        internal void Open(MenuScreen screen)
        {
            history.Peek().Closed();
            screen.Menu = this;
            history.Push(screen);
            Show();
        }

        /// <summary>Takes the place of the current page, which will not be returned to.</summary>
        internal void Replace(MenuScreen screen)
        {
            history.Pop().Closed();
            screen.Menu = this;
            history.Push(screen);
            Show();
        }

        internal void Back()
        {
            if (history.Count == 1) return;
            history.Pop().Closed();
            Show();
        }

        internal void Home()
        {
            history.Peek().Closed();
            while (history.Count > 1) history.Pop();
            Show();
        }

        void Show()
        {
            content.Clear();
            side.Reset();
            stage.ShowCharacter();
            history.Peek().Build(content);
        }

        void Rebuild()
        {
            history.Peek().Closed();
            side.Rebuild();
            Show();
        }

        void OnSessionChanged()
        {
            var session = GameSession.Instance;
            if (session.State == SessionState.Connecting) Open(new ConnectingScreen());
            else if (session.State == SessionState.Menu)
            {
                if (session.LastError.Length > 0) ShowOver(ErrorPage());
                else if (history.Peek() is ConnectingScreen) Back();
            }
        }

        static MenuScreen ErrorPage()
        {
            var session = GameSession.Instance;
            return session.LastError == GameSession.ModsError ? new MissingModsScreen(session.MissingMods) : new MessageScreen(session.LastError);
        }

        void ShowOver(MenuScreen screen)
        {
            if (history.Peek() is ConnectingScreen) Replace(screen);
            else Open(screen);
        }
    }

    /// <summary>Panel at the left of the menu: logo, character window, money, languages and full screen.</summary>
    class SidePanel
    {
        static readonly (string code, string flag)[] flags = { ("en", "Flag_EN"), ("pt", "Flag_PT"), ("es", "Flag_ES") };

        readonly VisualElement root;
        Label title, price, money, hint;

        /// <summary>Free area where the character or the selected item is drawn.</summary>
        public VisualElement Window { get; private set; }
        public VisualElement Stats { get; private set; }

        public SidePanel(VisualElement root)
        {
            this.root = root;
            Window = new VisualElement { pickingMode = PickingMode.Ignore };
            Rebuild();
        }

        public void Rebuild()
        {
            root.Clear();
            root.Add(new VisualElement { pickingMode = PickingMode.Ignore }.With("logo"));
            root.Add(UiKit.Text(GameVersion.Build, "build"));
            title = UiKit.Text("", "side-box", "side-name").AddTo(root);
            root.Add(Window);
            Window.style.position = Position.Absolute;
            (Window.style.left, Window.style.width, Window.style.top, Window.style.height) = (0, 220, 208, 268);
            price = UiKit.Text("", "side-box", "side-price").AddTo(root);
            money = UiKit.Text("", "side-box", "side-money").AddTo(root);
            Stats = new VisualElement { pickingMode = PickingMode.Ignore }.With("stats").AddTo(root);

            hint = UiKit.Text("", "side-hint").AddTo(root);
            var row = new VisualElement().With("side-flags").AddTo(root);
            foreach (var (code, flag) in flags)
                row.Add(WithHint(UiKit.IconButton(flag, () => Select(code)), Texts.Get("language." + code)));
            // Languages added by mods have no flag.
            foreach (var code in Texts.Languages.Where(code => flags.All(known => known.code != code)))
                row.Add(WithHint(new Button(() => Select(code)) { text = code.ToUpperInvariant() }.With("language"), NameOf(code)));
            row.Add(WithHint(UiKit.IconButton("Fullscreen", SettingsApplier.ToggleFullscreen), Texts.Get("menu.fullscreen")));
            Reset();
        }

        /// <summary>A mod names its language with the text "language." and its code.</summary>
        static string NameOf(string code) => Texts.Get("language." + code) is var name && name.StartsWith("language.") ? code : name;

        static void Select(string language)
        {
            ProfileStore.Current.settings.language = language;
            ProfileStore.Save();
            Texts.Select(language);
        }

        VisualElement WithHint(VisualElement target, string text)
        {
            target.RegisterCallback<PointerEnterEvent>(_ => hint.text = text);
            target.RegisterCallback<PointerLeaveEvent>(_ => hint.text = "");
            return target;
        }

        /// <summary>Shows the player's name and money.</summary>
        public void Reset()
        {
            title.text = ProfileStore.Current.DisplayName;
            ShowPrice(0);
            RefreshMoney();
            Stats.Clear();
        }

        public void RefreshMoney() => money.text = ProfileStore.Current.money + " $";

        /// <summary>A negative number is a cost, a positive one is a gain and zero hides the box.</summary>
        public void ShowPrice(int amount)
        {
            price.SetVisible(amount != 0);
            price.text = $"{amount:+0;-0} $";
            price.EnableInClassList("price-buy", amount < 0);
            price.EnableInClassList("price-sell", amount > 0);
        }

        public void ShowTitle(string text) => title.text = text;

        public void ShowItem(ItemDefinition item, int amount)
        {
            ShowTitle(item.DisplayName);
            ShowPrice(amount);
            Stats.Clear();
            ItemStats.Build(Stats, item);
        }
    }
}
