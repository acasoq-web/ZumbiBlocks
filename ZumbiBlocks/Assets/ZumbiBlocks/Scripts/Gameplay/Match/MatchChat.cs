using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    public enum ChatColor : byte { White, Yellow, Red, Cyan, Magenta, Green }

    /// <summary>Text messages between players, match announcements and the commands of the host.</summary>
    public class MatchChat : NetworkBehaviour
    {
        public const int MaxLength = 100;

        static MatchChat instance;

        public static event Action<string, ChatColor> Received;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => Received = null;

        void Awake() => instance = this;

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (instance == this) instance = null;
        }

        /// <summary>Sends a line typed by the local player. The host can also type commands.</summary>
        public static void Send(string text)
        {
            text = text.Trim();
            if (text.Length == 0 || instance == null || !instance.IsSpawned) return;
            if (text.Length > MaxLength) text = text[..MaxLength];
            if (text[0] == '/' && instance.IsServer) instance.Execute(text);
            else instance.SayRpc(text);
        }

        /// <summary>Shows a translated announcement to everyone. Call on the server.</summary>
        public static void Announce(string key, string argument, ChatColor color)
        {
            if (instance != null && instance.IsSpawned && instance.IsServer) instance.AnnounceRpc(key, argument, color);
        }

        static void ShowLocal(string text, ChatColor color) => Received?.Invoke(text, color);

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void SayRpc(string text, RpcParams request = default)
        {
            var sender = PlayerSession.Find(request.Receive.SenderClientId);
            if (sender == null || text.Length > MaxLength) return;
            LineRpc($"{sender.DisplayName}: {text}", sender.IsDead ? ChatColor.Magenta : ChatColor.White);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void LineRpc(string text, ChatColor color) => ShowLocal(text, color);

        [Rpc(SendTo.ClientsAndHost)]
        void AnnounceRpc(string key, string argument, ChatColor color) => ShowLocal(Texts.Get(key, argument), color);

        void Execute(string line)
        {
            var parts = line.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            var argument = parts.Length > 1 ? parts[1].Trim() : "";
            switch (parts[0].ToLowerInvariant())
            {
                case "/kick": Remove(argument, false); break;
                case "/ban": Remove(argument, true); break;
                case "/say": MatchController.Instance.Broadcast(argument); break;
                case "/password":
                    GameSession.Instance.Password = argument;
                    ShowLocal(argument.Length > 0 ? Texts.Get("chat.password", argument) : Texts.Get("chat.password.none"), ChatColor.Green);
                    break;
                case "/unban":
                    if (int.TryParse(argument, out var index) && GameSession.Instance.Unban(index, out var player))
                        ShowLocal(Texts.Get("chat.unbanned", player), ChatColor.Green);
                    else ShowBans();
                    break;
                default:
                    ShowLocal("/kick <id>  /ban <id>  /unban <n>  /say <text>  /password <text>", ChatColor.Yellow);
                    break;
            }
        }

        void Remove(string argument, bool ban)
        {
            var session = int.TryParse(argument, out var number) ? FindByNumber(number) : null;
            if (session == null)
            {
                ShowLocal(Texts.Get("chat.invalid"), ChatColor.Red);
                return;
            }
            if (session.IsOwner)
            {
                ShowLocal(Texts.Get("chat.yourself"), ChatColor.Red);
                return;
            }
            AnnounceRpc(ban ? "chat.banned" : "chat.kicked", session.DisplayName, ChatColor.Red);
            GameSession.Instance.Kick(session.OwnerClientId, ban);
        }

        static PlayerSession FindByNumber(int number)
        {
            foreach (var session in PlayerSession.All)
                if (session.Number == number) return session;
            return null;
        }

        static void ShowBans()
        {
            IReadOnlyList<Ban> bans = GameSession.Instance.Bans;
            for (var i = 0; i < bans.Count; i++) ShowLocal($"{i}: {bans[i]}", ChatColor.Yellow);
            if (bans.Count == 0) ShowLocal(Texts.Get("chat.nobans"), ChatColor.Yellow);
        }
    }
}
