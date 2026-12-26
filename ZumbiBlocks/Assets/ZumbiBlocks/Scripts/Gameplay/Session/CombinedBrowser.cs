using System;
using System.Collections.Generic;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Joins the matches of several sources in one list.</summary>
    public class CombinedBrowser : ISessionBrowser
    {
        readonly ISessionBrowser[] sources;
        readonly List<SessionInfo> sessions = new();
        bool searching;

        public CombinedBrowser(params ISessionBrowser[] sources) => this.sources = sources;

        public IReadOnlyList<SessionInfo> Sessions => sessions;
        public event Action SessionsChanged;

        public void StartSearching()
        {
            StopSearching();
            searching = true;
            foreach (var source in sources) source.SessionsChanged += Collect;
            foreach (var source in sources) source.StartSearching();
            Collect();
        }

        public void StopSearching()
        {
            if (!searching) return;
            searching = false;
            foreach (var source in sources)
            {
                source.SessionsChanged -= Collect;
                source.StopSearching();
            }
        }

        public void Refresh()
        {
            foreach (var source in sources) source.Refresh();
        }

        void Collect()
        {
            sessions.Clear();
            foreach (var source in sources) sessions.AddRange(source.Sessions);
            SessionsChanged?.Invoke();
        }
    }
}
