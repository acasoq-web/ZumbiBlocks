using System;
using System.Collections.Generic;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>A match that can be joined.</summary>
    [Serializable]
    public class SessionInfo
    {
        public string name;
        public int players, limit;
        public bool locked;
        public ushort port, protocol;
        /// <summary>Name of the map, or empty for the city.</summary>
        public string map = "";
        /// <summary>Mods that a player needs to join.</summary>
        public ModReference[] mods = Array.Empty<ModReference>();

        [NonSerialized] public string address;
        /// <summary>Identity in the online service, or null for a match in the local network.</summary>
        [NonSerialized] public string onlineId;
        [NonSerialized] public float lastSeen;

        public bool IsOnline => !string.IsNullOrEmpty(onlineId);

        public bool IsSame(SessionInfo other) =>
            other != null && onlineId == other.onlineId && address == other.address && port == other.port;
    }

    /// <summary>Source of joinable matches.</summary>
    public interface ISessionBrowser
    {
        IReadOnlyList<SessionInfo> Sessions { get; }
        event Action SessionsChanged;
        void StartSearching();
        void StopSearching();
        void Refresh();
    }
}
