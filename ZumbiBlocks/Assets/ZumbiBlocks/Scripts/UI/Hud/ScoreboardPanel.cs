using System.Linq;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>List of players shown while its key is held.</summary>
    class ScoreboardPanel : HudPanel
    {
        const float RefreshTime = .25f;

        readonly VisualElement window;
        bool visible;
        float nextRefresh;

        public ScoreboardPanel(VisualElement root) => window = root.Q("scoreboard");

        public override void Update(PlayerAvatar player)
        {
            if (visible != GameInput.Scoreboard)
            {
                visible = !visible;
                window.SetVisible(visible);
                nextRefresh = 0;
            }
            if (!visible || UnityEngine.Time.unscaledTime < nextRefresh) return;
            nextRefresh = UnityEngine.Time.unscaledTime + RefreshTime;
            Refresh();
        }

        void Refresh()
        {
            window.Clear();
            var match = MatchController.Instance;
            var title = new VisualElement { pickingMode = PickingMode.Ignore }.With("score-title").AddTo(window);
            title.Add(UiKit.Text(Texts.Get("score.mode")));
            title.Add(UiKit.Text(Texts.Get("wave.title", match != null ? match.Wave : 0), "score-wave"));
            AddRow("Id", Texts.Get("servers.name.short"), Texts.Get("score.kills"), "$$$", "Ping").With("score-row--header");
            foreach (var session in PlayerSession.All.OrderByDescending(session => session.Kills).ThenBy(session => session.Number))
            {
                var row = AddRow(session.Number.ToString(), session.DisplayName, session.Kills.ToString(), session.Money.ToString(), session.Ping.ToString());
                row.EnableInClassList("score-row--local", session == PlayerSession.Local);
                row.EnableInClassList("score-row--dead", session.IsDead);
            }
        }

        VisualElement AddRow(string id, string name, string kills, string money, string ping)
        {
            var row = new VisualElement { pickingMode = PickingMode.Ignore }.With("score-row").AddTo(window);
            row.Add(UiKit.Text(id, "score-id"));
            row.Add(UiKit.Text(name, "score-name"));
            row.Add(UiKit.Text(kills, "score-kills"));
            row.Add(UiKit.Text(money, "score-money"));
            row.Add(UiKit.Text(ping, "score-ping"));
            return row;
        }
    }
}
