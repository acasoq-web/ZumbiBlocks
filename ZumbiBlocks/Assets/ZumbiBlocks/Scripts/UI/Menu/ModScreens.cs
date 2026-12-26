using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Base of the pages about mods and maps. Installing one means copying a file with another program, so the folders are read
    /// again whenever the player comes back to the game.
    /// </summary>
    abstract class ModListScreen : MenuScreen
    {
        protected ScrollView List { get; private set; }

        protected ScrollView AddList(VisualElement column)
        {
            var table = new VisualElement().With("table", "mods").AddTo(column);
            List = new ScrollView { verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible, mouseWheelScrollSize = 120 }.AddTo(table);
            List.style.flexGrow = 1;
            Application.focusChanged += OnFocusChanged;
            return List;
        }

        public override void Closed() => Application.focusChanged -= OnFocusChanged;

        static void OnFocusChanged(bool focused)
        {
            if (!focused) return;
            ModLibrary.ReloadIfChanged();
            MapLibrary.ReloadIfChanged();
        }

        protected static void OpenFolder(string folder)
        {
            Directory.CreateDirectory(folder);
            Application.OpenURL(new System.Uri(folder).AbsoluteUri);
        }

        /// <summary>Button of a row that turns a mod on or off.</summary>
        protected static void AddSwitch(VisualElement row, ModPackage mod)
        {
            var on = ModLibrary.IsOn(mod);
            var state = new Button(() => ModLibrary.SetOn(mod, !on)) { text = Texts.Get(on ? "common.on" : "common.off") }.With("mod-switch").AddTo(row);
            state.EnableInClassList("mod-switch--on", on);
        }

        /// <summary>Row with a picture, a title and a smaller line below it.</summary>
        internal static VisualElement Row(Texture2D picture, string name, string details)
        {
            var row = new VisualElement().With("row", "mod-row");
            var frame = new VisualElement { pickingMode = PickingMode.Ignore }.With("mod-picture").AddTo(row);
            if (picture != null) frame.style.backgroundImage = picture;
            else frame.Add(UiKit.Text(name[..1].ToUpperInvariant(), "mod-letter"));
            var texts = new VisualElement { pickingMode = PickingMode.Ignore }.With("mod-texts").AddTo(row);
            texts.Add(UiKit.Text(name, "mod-name"));
            texts.Add(UiKit.Text(details, "mod-details"));
            return row;
        }
    }

    /// <summary>Installed mods. Each one can be turned on and off, which takes effect at once.</summary>
    class ModsScreen : ModListScreen
    {
        string selected;
        Vector2 scroll;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("menu.mods"), "title"));
            var list = AddList(column);
            var description = UiKit.Text(Texts.Get(ModLibrary.IsPaused ? "mods.paused" : "mods.warning"), "note", "mod-description").AddTo(column);
            foreach (var mod in ModLibrary.All.OrderBy(mod => mod.Manifest.Name, System.StringComparer.CurrentCultureIgnoreCase)) AddRow(mod, description);
            if (ModLibrary.All.Count == 0) list.Add(UiKit.Text(Texts.Get("mods.empty"), "note", "mods-empty"));
            list.schedule.Execute(() => list.scrollOffset = scroll);
            list.verticalScroller.valueChanged += _ => scroll = list.scrollOffset;

            var tools = new VisualElement().With("server-tools").AddTo(column);
            tools.Add(UiKit.IconButton("Refresh", ModLibrary.Reload, "tool"));
            tools.Add(UiKit.SmallButton("menu.maps", () => Menu.Open(new MapsScreen())));
            tools.Add(UiKit.SmallButton("mods.new", () => Menu.Open(new NewModScreen())));
            var more = new VisualElement().With("server-tools").AddTo(column);
            more.Add(UiKit.SmallButton("mods.folder", () => OpenFolder(ModLibrary.Folder)));
            if (ModLibrary.IsPaused) more.Add(UiKit.SmallButton("mods.resume", ModLibrary.Resume));
            more.Add(UiKit.SmallButton("menu.back", Menu.Back));
        }

        void AddRow(ModPackage mod, Label description)
        {
            var author = mod.Manifest.Author.Length > 0 ? Texts.Get("mods.by", mod.Manifest.Author) : "";
            var row = Row(mod.Picture, mod.Manifest.Name, $"{mod.Manifest.Version} {author}").AddTo(List);
            var usable = mod.Problem == null;
            row.EnableInClassList("mod-row--off", usable && !ModLibrary.IsOn(mod));
            if (!usable) row.Q<Label>(className: "mod-details").With("error").text = mod.Problem.Message;
            if (mod.HasOptions) new Button(() => Menu.Open(new ModOptionsScreen(mod))) { text = Texts.Get("menu.options") }.With("mod-switch").AddTo(row);
            if (mod.CanToggle) AddSwitch(row, mod);
            void Describe()
            {
                foreach (var other in List.Children()) other.EnableInClassList("row--selected", other == row);
                var kind = usable && ModLibrary.IsOn(mod) ? Texts.Get(!mod.HasCode ? "mods.sent" : !mod.IsClientSide ? "mods.rules" : mod.HasMaps ? "mods.maps" : "mods.looks") : "";
                description.text = $"{mod.Problem?.Message ?? mod.Manifest.Description}\n{kind}".Trim();
            }
            if (mod.Folder == selected) Describe();
            row.RegisterCallback<PointerDownEvent>(_ =>
            {
                selected = mod.Folder;
                Describe();
            });
        }
    }

    /// <summary>Page that a mod fills with its own options.</summary>
    class ModOptionsScreen : MenuScreen
    {
        readonly string id;

        public ModOptionsScreen(ModPackage mod) => id = mod.Manifest.Id;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            // The page can be built again after the mods were loaded another time.
            var mod = ModLibrary.Active.FirstOrDefault(other => other.Manifest.Id == id);
            column.Add(UiKit.Text(mod?.Manifest.Name ?? id, "title"));
            var page = new ScrollView { mouseWheelScrollSize = 120 }.With("mod-options").AddTo(column);
            mod?.ShowOptions(page);
            AddBack(column);
        }
    }

    /// <summary>Creates a small mod as a start for its author.</summary>
    class NewModScreen : MenuScreen
    {
        string name;

        public override void Build(VisualElement content)
        {
            name ??= Texts.Get("mods.newname", Profile.DisplayName);
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("mods.new"), "title"));
            column.Add(UiKit.Field("look.name", name, ModManifest.LongestName, text => name = text));
            column.Add(UiKit.Text(Texts.Get("mods.newhelp"), "note"));
            column.Add(UiKit.WideButton("mods.create", () =>
            {
                var folder = ModStarter.Create(ModLibrary.Folder, name, Profile.DisplayName, false);
                Menu.Back();
                ModLibrary.Reload();
                Application.OpenURL(new System.Uri(folder).AbsoluteUri);
            }));
            AddBack(column);
        }
    }

    /// <summary>
    /// Tells which mods a match needs. Each one is marked as soon as it is installed. Mods that the player turned off are only
    /// used after the player turns them on.
    /// </summary>
    class MissingModsScreen : ModListScreen
    {
        readonly IReadOnlyList<ModReference> wanted;

        public MissingModsScreen(IReadOnlyList<ModReference> wanted) => this.wanted = wanted;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("error.mods"), "title"));
            AddList(column).AddToClassList("mods--short");
            foreach (var mod in wanted)
            {
                var installed = ModLibrary.Find(mod);
                var state = installed == null ? ModLibrary.FindAnyVersion(mod) is { } other ? Texts.Get("mods.have", other.Manifest.Version) : Texts.Get("mods.absent")
                    : !ModLibrary.IsOn(installed) ? Texts.Get("mods.off")
                    : installed.Problem?.Message ?? Texts.Get("mods.installed");
                var row = Row(installed?.Picture, mod.ToString(), $"{mod.id} - {state}").AddTo(List);
                row.Q<Label>(className: "mod-details").AddToClassList(ModLibrary.IsReady(new[] { mod }) && installed.Problem == null ? "mod-installed" : "error");
                if (installed != null) AddSwitch(row, installed);
            }
            column.Add(UiKit.Text(Texts.Get("mods.install"), "note"));
            var tools = new VisualElement().With("server-tools").AddTo(column);
            tools.Add(UiKit.SmallButton("mods.folder", () => OpenFolder(ModLibrary.Folder)));
            tools.Add(UiKit.SmallButton("mods.copy", () => GUIUtility.systemCopyBuffer = string.Join("\n", wanted.Select(mod => $"{mod.name} {mod.version} ({mod.id})"))));
            var buttons = new VisualElement().With("server-tools").AddTo(column);
            buttons.Add(UiKit.SmallButton("mods.retry", Retry));
            buttons.Add(UiKit.SmallButton("menu.back", Menu.Back));
        }

        public override void Closed()
        {
            base.Closed();
            // The session is already gone when the game closes on this page.
            if (GameSession.Instance != null) GameSession.Instance.DismissSummary();
        }

        static void Retry()
        {
            ModLibrary.ReloadIfChanged();
            ModLibrary.Resume();
            GameSession.Instance.JoinAgain();
        }
    }
}
