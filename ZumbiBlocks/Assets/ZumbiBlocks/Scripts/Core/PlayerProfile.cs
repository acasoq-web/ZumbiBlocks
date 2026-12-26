using System;
using System.Collections.Generic;

namespace ZumbiBlocks.Core
{
    /// <summary>Indices of the colours and beard chosen by a player.</summary>
    [Serializable]
    public struct AppearanceData : IEquatable<AppearanceData>
    {
        /// <summary>Beard index, or -1 for none.</summary>
        public sbyte beard;
        public byte beardColor, shirt, skin;

        /// <summary>Look of a character whose progress was reset.</summary>
        public static AppearanceData Default => new() { beard = -1, beardColor = 2 };

        public bool Equals(AppearanceData other) =>
            beard == other.beard && beardColor == other.beardColor && shirt == other.shirt && skin == other.skin;
        public override bool Equals(object other) => other is AppearanceData data && Equals(data);
        public override int GetHashCode() => (beard, beardColor, shirt, skin).GetHashCode();
    }

    public enum TextureQuality { Low, Medium, High }

    [Serializable]
    public class GameSettings
    {
        public string language = "en";
        public float mouseSensitivity = 1;
        public bool holdToAim = true;
        public bool autoReload = true;
        public float volume = 1;
        public int width, height;
        public bool fullscreen = true;
        public bool verticalSync = true;
        public int antiAliasing = 4;
        public TextureQuality textures = TextureQuality.High;
        /// <summary>Identifiers of the installed mods that the player does not want to use.</summary>
        public List<string> modsOff = new();
    }

    [Serializable]
    public class ServerSettings
    {
        public string name = "";
        public string password = "";
        public ushort port = GameVersion.DefaultPort;
        public bool listed = true;
        /// <summary>Plays over the internet when the game has an online service.</summary>
        public bool online = true;
        public string lastAddress = "127.0.0.1";
    }

    /// <summary>Everything that is kept between sessions for one player.</summary>
    [Serializable]
    public class PlayerProfile
    {
        public const int SlotCount = 10;
        public const int MaxNameLength = 10;

        public int version = GameVersion.SaveFormat;
        public string playerName = "";
        public int money;
        /// <summary>Item keys carried into a match, one entry per slot. Empty text means a free slot.</summary>
        public string[] loadout = new string[SlotCount];
        public AppearanceData appearance = new() { beard = 3, beardColor = 2, shirt = 4, skin = 2 };
        public GameSettings settings = new();
        public ServerSettings server = new();
        /// <summary>Map chosen for the last match, or empty for the city.</summary>
        public string map = "";

        public string DisplayName => string.IsNullOrWhiteSpace(playerName) ? "Survivor" : playerName.Trim();

        /// <summary>Restores money and equipment to their starting state. Name, look and options are kept.</summary>
        public void ResetProgress(params string[] startingItems)
        {
            money = 0;
            loadout = new string[SlotCount];
            for (var i = 0; i < SlotCount; i++) loadout[i] = i < startingItems.Length ? startingItems[i] : "";
        }

        /// <summary>Repairs missing or out of range data after loading.</summary>
        public void Validate(string[] startingItems)
        {
            settings ??= new GameSettings();
            settings.modsOff ??= new List<string>();
            server ??= new ServerSettings();
            playerName ??= "";
            map ??= "";
            if (playerName.Length > MaxNameLength) playerName = playerName[..MaxNameLength];
            if (money < 0) money = 0;
            if (loadout is not { Length: SlotCount }) ResetProgress(startingItems);
            for (var i = 0; i < SlotCount; i++) loadout[i] ??= "";
            settings.mouseSensitivity = Math.Clamp(settings.mouseSensitivity, .2f, 3);
            settings.volume = Math.Clamp(settings.volume, 0, 1);
        }
    }

    public static class GameVersion
    {
        public const string Build = "alpha 0.7.0";
        /// <summary>Only clients and hosts with the same number can play together.</summary>
        public const ushort Protocol = 4;
        public const int SaveFormat = 1;
        public const ushort DefaultPort = 50557;
        public const int MaxPlayers = 16;
    }
}
