using System.Linq;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.UI
{
    /// <summary>Matches found in the local network and in the online service.</summary>
    class ServerListScreen : MenuScreen
    {
        ScrollView list;
        Button join;
        SessionInfo selected;
        string filter = "";

        static ISessionBrowser Browser => GameSession.Instance.Browser;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            var table = new VisualElement().With("table", "servers").AddTo(column);
            var header = new VisualElement().With("table-header").AddTo(table);
            header.Add(UiKit.Text("#", "cell", "cell-number"));
            header.Add(UiKit.Text(Texts.Get("servers.name"), "cell", "cell-server"));
            header.Add(UiKit.Text(Texts.Get("servers.players"), "cell", "cell-players"));
            if (GameSession.Online != null) header.Add(UiKit.Text(Texts.Get("servers.place"), "cell", "cell-place"));
            header.Add(UiKit.Text(Texts.Get("servers.map"), "cell", "cell-map"));
            header.Add(UiKit.Text(Texts.Get("menu.mods"), "cell", "cell-mods"));
            header.Add(UiKit.Text("", "cell", "cell-lock"));
            list = new ScrollView { verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible }.AddTo(table);
            list.style.flexGrow = 1;

            var tools = new VisualElement().With("server-tools").AddTo(column);
            tools.Add(UiKit.Field("servers.search", filter, 30, text =>
            {
                filter = text;
                Refresh();
            }));
            tools.Add(UiKit.IconButton("Refresh", Browser.Refresh, "tool"));
            var buttons = new VisualElement().With("server-tools").AddTo(column);
            buttons.Add(join = UiKit.SmallButton("servers.enter", Join, false));
            buttons.Add(UiKit.SmallButton("menu.direct", () => Menu.Open(new DirectScreen())));
            buttons.Add(UiKit.SmallButton("menu.back", Menu.Back));

            Browser.SessionsChanged += Refresh;
            Browser.StartSearching();
            Refresh();
        }

        public override void Closed()
        {
            if (GameSession.Instance == null) return;
            Browser.SessionsChanged -= Refresh;
            Browser.StopSearching();
        }

        void Refresh()
        {
            list.Clear();
            var found = Browser.Sessions.Where(session => session.name.Contains(filter, System.StringComparison.OrdinalIgnoreCase)).ToList();
            if (selected != null) selected = found.Find(selected.IsSame);
            join.SetEnabled(selected != null);
            var status = GameSession.Online?.Status ?? "";
            if (status.Length > 0) list.Add(UiKit.Text(Texts.Get(status), "note"));
            else if (found.Count == 0) list.Add(UiKit.Text(Texts.Get(GameSession.Online == null ? "servers.empty" : "servers.none"), "note"));
            for (var i = 0; i < found.Count; i++)
            {
                var session = found[i];
                var row = new VisualElement().With("row").AddTo(list);
                row.EnableInClassList("row--selected", session == selected);
                row.Add(UiKit.Text((i + 1).ToString(), "cell", "cell-number"));
                row.Add(UiKit.Text(session.name, "cell", "cell-server"));
                row.Add(UiKit.Text($"{session.players}/{session.limit}", "cell", "cell-players"));
                if (GameSession.Online != null)
                    row.Add(UiKit.Text(Texts.Get(session.IsOnline ? "servers.internet" : "servers.local"), "cell", "cell-place"));
                row.Add(UiKit.Text(string.IsNullOrEmpty(session.map) ? Texts.Get("maps.city") : session.map, "cell", "cell-map"));
                row.Add(ModCount(session));
                var state = new VisualElement { pickingMode = PickingMode.Ignore }.With("cell", "cell-lock").AddTo(row);
                if (session.locked) state.Add(new VisualElement { pickingMode = PickingMode.Ignore }.With("lock"));
                row.RegisterCallback<PointerDownEvent>(press =>
                {
                    selected = session;
                    if (press.clickCount == 2) Join();
                    else Refresh();
                });
            }
        }

        /// <summary>Number of mods that a match needs: green when all of them are installed. Nothing for a match without mods.</summary>
        static VisualElement ModCount(SessionInfo session)
        {
            if (session.mods == null) return UiKit.Text("?", "cell", "cell-mods");
            if (session.mods.Length == 0) return UiKit.Text("", "cell", "cell-mods");
            return UiKit.Text(session.mods.Length.ToString(), "cell", "cell-mods", ModLibrary.IsReady(session.mods) ? "mod-installed" : "error");
        }

        void Join()
        {
            if (selected == null) return;
            if (selected.locked) Menu.Open(new PasswordScreen(selected));
            else GameSession.Instance.Join(selected, "");
        }
    }

    class PasswordScreen : MenuScreen
    {
        readonly SessionInfo session;
        string password = "";

        public PasswordScreen(SessionInfo session) => this.session = session;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(session.name, "title"));
            column.Add(UiKit.Text(Texts.Get("servers.locked"), "note"));
            column.Add(UiKit.Field("servers.password", password, 20, text => password = text, true));
            column.Add(UiKit.WideButton("servers.enter", () => GameSession.Instance.Join(session, password)));
            AddBack(column);
        }
    }

    /// <summary>Joins a match of the online service by the code its host shared.</summary>
    class CodeScreen : MenuScreen
    {
        const int CodeLength = 12;

        string code = "", password = "";

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Field("servers.code", code, CodeLength, text => code = text));
            column.Add(UiKit.Field("servers.password", password, 20, text => password = text, true));
            column.Add(UiKit.WideButton("servers.enter", Join));
            AddBack(column);
        }

        void Join()
        {
            code = code.Trim().ToUpperInvariant();
            if (code.Length > 0) GameSession.Instance.JoinWithCode(code, password);
        }
    }

    class DirectScreen : MenuScreen
    {
        string password = "", port;
        Label error;

        public override void Build(VisualElement content)
        {
            port ??= GameVersion.DefaultPort.ToString();
            var column = Column(content);
            column.Add(UiKit.Field("servers.address", Profile.server.lastAddress, 60, text => Profile.server.lastAddress = text));
            column.Add(UiKit.Field("servers.port", port, 5, text => port = text));
            column.Add(UiKit.Field("servers.password", password, 20, text => password = text, true));
            column.Add(UiKit.WideButton("servers.enter", Join));
            AddBack(column);
            error = UiKit.Text("", "note", "error").AddTo(column);
        }

        void Join()
        {
            if (!CreateServerScreen.TryReadPort(port, out var number))
            {
                error.text = Texts.Get("servers.badport");
                return;
            }
            ProfileStore.Save();
            GameSession.Instance.Join(Profile.server.lastAddress, number, password);
        }
    }

    class CreateServerScreen : MenuScreen
    {
        const int ShortestName = 4;
        const int LowestPort = 1024;

        string port;
        Label error;

        public override void Build(VisualElement content)
        {
            var server = Profile.server;
            port ??= server.port.ToString();
            if (string.IsNullOrWhiteSpace(server.name)) server.name = Profile.DisplayName + "'s server";
            var column = Column(content);
            column.Add(UiKit.Field("servers.name.short", server.name, 30, text => server.name = text));
            var portField = UiKit.Field("servers.port", port, 5, text => port = text);
            if (GameSession.Online != null)
            {
                column.Add(UiKit.Toggle("servers.online", () => server.online, value =>
                {
                    server.online = value;
                    portField.SetVisible(!value);
                }));
                portField.SetVisible(!server.online);
            }
            column.Add(portField);
            column.Add(UiKit.Field("servers.password", server.password, 20, text => server.password = text));
            column.Add(UiKit.Toggle("servers.listed", () => server.listed, value => server.listed = value));
            var needs = UiKit.Text("", "note", "mod-description");
            if (MapChoice.All.Any())
                column.Add(UiKit.Picker(() => Texts.Get("servers.usedmap", MapChoice.NameOf(MapChoice.Current)), step =>
                {
                    MapChoice.Move(step);
                    ShowNeeds(needs);
                }));
            column.Add(needs);
            ShowNeeds(needs);
            column.Add(UiKit.WideButton("servers.start", Create));
            AddBack(column);
            error = UiKit.Text("", "note", "error").AddTo(column);
        }

        /// <summary>Tells which mods the players will need for the chosen map.</summary>
        static void ShowNeeds(Label text)
        {
            ModLibrary.UseMap(MapChoice.Current?.Data);
            text.SetVisible(ModLibrary.Required.Count > 0);
            text.text = Texts.Get("servers.needs", string.Join(", ", ModLibrary.Required.Select(mod => mod.name)));
        }

        public static bool TryReadPort(string text, out ushort port) => ushort.TryParse(text, out port) && port >= LowestPort;

        void Create()
        {
            var server = Profile.server;
            server.name = server.name.Trim();
            if (server.name.Length < ShortestName) error.text = Texts.Get("servers.shortname");
            else if (!TryReadPort(port, out server.port)) error.text = Texts.Get("servers.badport");
            else
            {
                ProfileStore.Save();
                GameSession.Instance.StartServer(server, MapChoice.Current);
            }
        }
    }
}
