using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.UI
{
    class MainScreen : MenuScreen
    {
        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.WideButton("menu.start", () => Menu.Open(new PlayScreen())));
            column.Add(UiKit.WideButton("menu.character", () => Menu.Open(new CharacterScreen())));
            column.Add(UiKit.WideButton("menu.options", () => Menu.Open(new OptionsScreen())));
            column.Add(UiKit.WideButton("menu.mods", () => Menu.Open(new ModsScreen())));
            column.Add(UiKit.WideButton("menu.credits", null, false));
            column.Add(UiKit.WideButton("menu.exit", Quit));
            var authors = new VisualElement { pickingMode = PickingMode.Ignore }.With("authors").AddTo(content);
            authors.Add(UiKit.Text(Texts.Get("menu.updater")));
            authors.Add(UiKit.Text(Texts.Get("menu.author")));
            if (ModLibrary.Active.Count > 0) content.Add(UiKit.Text(Texts.Get("mods.active", ModLibrary.Active.Count), "mods-active"));
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    class PlayScreen : MenuScreen
    {
        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.WideButton("menu.solo", PlaySolo));
            column.Add(UiKit.WideButton("menu.create", () => Menu.Open(new CreateServerScreen())));
            column.Add(UiKit.WideButton("menu.join", () => Menu.Open(new ServerListScreen())));
            if (GameSession.Online != null) column.Add(UiKit.WideButton("menu.code", () => Menu.Open(new CodeScreen())));
            column.Add(UiKit.WideButton("menu.direct", () => Menu.Open(new DirectScreen())));
            AddBack(column);
        }

        /// <summary>Asks for the map when there is more than the city.</summary>
        void PlaySolo()
        {
            if (MapChoice.All.Any()) Menu.Open(new MapChoiceScreen());
            else GameSession.Instance.StartSolo();
        }
    }

    class OptionsScreen : MenuScreen
    {
        public override void Build(VisualElement content) => OptionsPages.ShowMain(Column(content), Menu.Back);
    }

    class ConnectingScreen : MenuScreen
    {
        Label title;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            title = UiKit.Text("", "title").AddTo(column);
            column.Add(UiKit.WideButton("connect.cancel", () => GameSession.Instance.Leave()));
        }

        public override void Update() => title.text = Texts.Get("connect.wait") + new string('.', (int)(Time.unscaledTime * 2) % 4);
    }

    /// <summary>Explains why a match could not be started or joined.</summary>
    class MessageScreen : MenuScreen
    {
        readonly string key;

        public MessageScreen(string key) => this.key = key;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get(key), "title"));
            AddBack(column);
        }

        public override void Closed()
        {
            // The session is already gone when the game closes on this page.
            if (GameSession.Instance != null) GameSession.Instance.DismissSummary();
        }
    }

    /// <summary>Summary of the last match.</summary>
    class ResultScreen : MenuScreen
    {
        public override void Build(VisualElement content)
        {
            var column = Column(content);
            var session = GameSession.Instance;
            var problem = session.LastError.Length > 0;
            if (session.LastResult is { } result)
            {
                column.Add(UiKit.Text(Texts.Get("result.everyone"), "title"));
                column.Add(UiKit.Text(Texts.Get("result.kills", result.zombiesKilled), "note"));
                column.Add(UiKit.Text(Texts.Get("result.time", $"{result.seconds / 60}:{result.seconds % 60:00}"), "note"));
            }
            else column.Add(UiKit.Text(Texts.Get(problem ? session.LastError : "result.left"), "title"));
            column.Add(UiKit.Text(Texts.Get("result.money", session.LastMoney), "title"));
            column.Add(UiKit.WideButton("menu.back", Menu.Home));
        }

        public override void Closed()
        {
            // The session is already gone when the game closes on this page.
            if (GameSession.Instance != null) GameSession.Instance.DismissSummary();
        }
    }
}
