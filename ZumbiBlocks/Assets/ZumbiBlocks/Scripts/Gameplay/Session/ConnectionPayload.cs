using System;
using System.Text;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>What a player sends when connecting.</summary>
    [Serializable]
    public class ConnectionPayload
    {
        const int MaxBytes = 1024;

        public ushort protocol = GameVersion.Protocol;
        public string password = "";
        public string playerName = "";
        /// <summary>Identity in the online service, or empty in the local network.</summary>
        public string account = "";
        public AppearanceData appearance;
        /// <summary>Fingerprint of the mods that change the rules, or empty without them.</summary>
        public string mods = "";

        public static ConnectionPayload FromProfile(string password, string account) => new()
        {
            password = password,
            account = account,
            mods = ModLibrary.Fingerprint,
            playerName = ProfileStore.Current.DisplayName,
            appearance = ProfileStore.Current.appearance
        };

        public byte[] ToBytes() => Encoding.UTF8.GetBytes(JsonUtility.ToJson(this));

        /// <summary>Reads a payload received from the network. Returns null when it is not valid.</summary>
        public static ConnectionPayload Parse(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaxBytes) return null;
            try
            {
                var payload = JsonUtility.FromJson<ConnectionPayload>(Encoding.UTF8.GetString(bytes));
                if (payload == null) return null;
                payload.password ??= "";
                payload.account ??= "";
                payload.mods ??= "";
                payload.playerName = (payload.playerName ?? "").Trim();
                if (payload.playerName.Length == 0) payload.playerName = "Survivor";
                if (payload.playerName.Length > PlayerProfile.MaxNameLength) payload.playerName = payload.playerName[..PlayerProfile.MaxNameLength];
                return payload;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
