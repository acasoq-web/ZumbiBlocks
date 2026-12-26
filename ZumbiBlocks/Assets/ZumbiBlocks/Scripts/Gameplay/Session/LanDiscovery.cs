using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Finds matches in the local network. Players broadcast a question and every host answers it.</summary>
    public class LanDiscovery : MonoBehaviour, ISessionBrowser
    {
        const int DiscoveryPort = 50558;
        const string Question = "ZumbiBlocks?";
        const float AskInterval = 1;
        const float ForgetTime = 4;
        const int PacketsPerFrame = 16;

        static readonly byte[] questionBytes = Encoding.UTF8.GetBytes(Question);

        readonly List<SessionInfo> sessions = new();
        UdpClient host, seeker;
        ServerSettings announced;
        string mapName;
        Func<int> playerCount;
        Func<bool> isLocked;
        float askTimer;

        public IReadOnlyList<SessionInfo> Sessions => sessions;
        public event Action SessionsChanged;

        // ---------------------------------------------------------------- host side

        public void Announce(ServerSettings settings, string map, Func<int> players, Func<bool> locked)
        {
            StopAnnouncing();
            announced = settings;
            mapName = map;
            playerCount = players;
            isLocked = locked;
            try
            {
                host = new UdpClient { ExclusiveAddressUse = false };
                host.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                host.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            }
            catch (SocketException error)
            {
                Debug.LogWarning($"The match cannot be listed in the local network: {error.Message}");
                StopAnnouncing();
            }
        }

        public void StopAnnouncing()
        {
            host?.Close();
            host = null;
        }

        void Answer()
        {
            for (var i = 0; i < PacketsPerFrame && host.Available > 0; i++)
            {
                if (!TryReceive(host, out var bytes, out var sender) || bytes.Length != questionBytes.Length || Encoding.UTF8.GetString(bytes) != Question) continue;
                var answer = Encoding.UTF8.GetBytes(JsonUtility.ToJson(new SessionInfo
                {
                    name = announced.name,
                    players = playerCount(),
                    limit = GameVersion.MaxPlayers,
                    locked = isLocked(),
                    port = announced.port,
                    protocol = GameVersion.Protocol,
                    map = mapName,
                    mods = ModLibrary.Required.ToArray()
                }));
                TrySend(host, answer, sender);
            }
        }

        // ---------------------------------------------------------------- player side

        public void StartSearching()
        {
            StopSearching();
            sessions.Clear();
            try
            {
                seeker = new UdpClient(0) { EnableBroadcast = true };
            }
            catch (SocketException error)
            {
                Debug.LogWarning($"The local network cannot be searched: {error.Message}");
            }
            askTimer = AskInterval;
            SessionsChanged?.Invoke();
        }

        public void StopSearching()
        {
            seeker?.Close();
            seeker = null;
        }

        public void Refresh() => StartSearching();

        void Search()
        {
            askTimer += Time.unscaledDeltaTime;
            if (askTimer >= AskInterval)
            {
                askTimer = 0;
                TrySend(seeker, questionBytes, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
                TrySend(seeker, questionBytes, new IPEndPoint(IPAddress.Loopback, DiscoveryPort));
            }
            var changed = false;
            for (var i = 0; i < PacketsPerFrame && seeker.Available > 0; i++)
                if (TryReceive(seeker, out var bytes, out var sender)) changed |= Add(bytes, sender);
            changed |= sessions.RemoveAll(session => Time.unscaledTime - session.lastSeen > ForgetTime) > 0;
            if (changed) SessionsChanged?.Invoke();
        }

        bool Add(byte[] bytes, IPEndPoint sender)
        {
            SessionInfo found;
            try
            {
                found = JsonUtility.FromJson<SessionInfo>(Encoding.UTF8.GetString(bytes));
            }
            catch (ArgumentException)
            {
                return false;
            }
            if (found == null || found.protocol != GameVersion.Protocol) return false;
            found.mods = ModList.Clean(found.mods);
            if (found.mods == null) return false;
            found.map = Texts.Clean(found.map, MapFile.LongestName);
            found.address = sender.Address.ToString();
            found.lastSeen = Time.unscaledTime;
            // A host on this computer answers through several addresses, the first one is kept.
            var index = sessions.FindIndex(session => session.port == found.port && session.name == found.name &&
                (session.address == found.address || IPAddress.IsLoopback(IPAddress.Parse(session.address)) || IPAddress.IsLoopback(sender.Address)));
            if (index < 0)
            {
                sessions.Add(found);
                return true;
            }
            found.address = sessions[index].address;
            var changed = sessions[index].players != found.players || sessions[index].locked != found.locked || sessions[index].map != found.map;
            sessions[index] = found;
            return changed;
        }

        // ---------------------------------------------------------------- shared

        void Update()
        {
            if (host != null) Answer();
            if (seeker != null) Search();
        }

        void OnDestroy()
        {
            StopAnnouncing();
            StopSearching();
        }

        static bool TryReceive(UdpClient client, out byte[] bytes, out IPEndPoint sender)
        {
            sender = new IPEndPoint(IPAddress.Any, 0);
            try
            {
                bytes = client.Receive(ref sender);
                return true;
            }
            catch (SocketException)
            {
                bytes = null;
                return false;
            }
        }

        static void TrySend(UdpClient client, byte[] bytes, IPEndPoint target)
        {
            try
            {
                client.Send(bytes, bytes.Length, target);
            }
            catch (SocketException)
            {
                // The network may be unavailable for a moment, the next question tries again.
            }
        }
    }
}
