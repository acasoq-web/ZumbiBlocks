using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.Scripting;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

// Nothing refers to this assembly, it has to be asked for to be part of a build.
[assembly: AlwaysLinkAssembly]

namespace ZumbiBlocks.Online
{
    /// <summary>
    /// Matches over the internet with Unity Gaming Services: the list comes from Lobby and the traffic goes through Relay,
    /// so nobody opens ports. This assembly is only compiled when the package "Multiplayer Services" is installed.
    /// </summary>
    class UnityOnlineService : IOnlineService
    {
        const string ProtocolKey = "protocol", LockedKey = "locked", ModsKey = "mods", MapKey = "map";
        /// <summary>Longest text that the service keeps with a match.</summary>
        const int LongestProperty = 2048;
        const float SearchInterval = 10;
        /// <summary>The service accepts one search per second.</summary>
        const float ShortestInterval = 1.2f;
        const int LongestProfile = 30;

        readonly List<SessionInfo> sessions = new();
        CancellationTokenSource search;
        Task signIn;
        ISession current;
        Task farewell = Task.CompletedTask;
        float nextSearch;

        public IReadOnlyList<SessionInfo> Sessions => sessions;
        public event Action SessionsChanged;
        public string Status { get; private set; } = "";
        public string JoinCode => current?.Code ?? "";
        public string Account => current?.CurrentPlayer?.Id ?? "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
                Debug.LogWarning("Matches over the internet are off because the project is not linked to Unity Cloud. See ZumbiBlocks > Online Servers.");
            else GameSession.Online = new UnityOnlineService();
        }

        // ---------------------------------------------------------------- search

        public void StartSearching()
        {
            StopSearching();
            sessions.Clear();
            Show("servers.searching");
            search = CancellationTokenSource.CreateLinkedTokenSource(Application.exitCancellationToken);
            Search(search.Token);
        }

        public void StopSearching()
        {
            search?.Cancel();
            search = null;
        }

        public void Refresh() => StartSearching();

        async void Search(CancellationToken cancel)
        {
            try
            {
                while (true)
                {
                    var wait = nextSearch - Time.realtimeSinceStartup;
                    if (wait > 0) await Task.Delay(TimeSpan.FromSeconds(wait), cancel);
                    nextSearch = Time.realtimeSinceStartup + ShortestInterval;
                    await SearchOnce(cancel);
                    await Task.Delay(TimeSpan.FromSeconds(SearchInterval), cancel);
                }
            }
            catch (OperationCanceledException)
            {
                // The list was closed or restarted.
            }
        }

        async Task SearchOnce(CancellationToken cancel)
        {
            var options = new QuerySessionsOptions
            {
                FilterOptions = { new FilterOption(FilterField.StringIndex1, GameVersion.Protocol.ToString(), FilterOperation.Equal) },
                SortOptions = { new SortOption(SortOrder.Descending, SortField.CreationTime) }
            };
            try
            {
                var found = await Ask(() => MultiplayerService.Instance.QuerySessionsAsync(options, cancel), "error.online", cancel);
                sessions.Clear();
                sessions.AddRange(found.Sessions.Select(Describe));
                Show("");
            }
            catch (OnlineException error)
            {
                sessions.Clear();
                Show(error.TextKey);
            }
        }

        void Show(string status)
        {
            Status = status;
            SessionsChanged?.Invoke();
        }

        static SessionInfo Describe(ISessionInfo found) => new()
        {
            onlineId = found.Id,
            name = found.Name,
            players = found.MaxPlayers - found.AvailableSlots,
            limit = found.MaxPlayers,
            locked = found.Properties != null && found.Properties.TryGetValue(LockedKey, out var locked) && locked.Value == bool.TrueString,
            protocol = GameVersion.Protocol,
            map = found.Properties != null && found.Properties.TryGetValue(MapKey, out var map) ? Texts.Clean(map.Value, MapFile.LongestName) : "",
            mods = ReadMods(found)
        };

        /// <summary>Mods shown by the host. Null when they are not known, then the host tells them when the player joins.</summary>
        static ModReference[] ReadMods(ISessionInfo found) =>
            found.Properties != null && found.Properties.TryGetValue(ModsKey, out var mods) ? ModList.Read(mods.Value) : null;

        // ---------------------------------------------------------------- matches

        public Task HostAsync(UnityTransport transport, ServerSettings settings, string map, IReadOnlyList<ModReference> mods, CancellationToken cancel)
        {
            // The password is checked by the host of the match, like in the local network. The service only shows the lock.
            var options = new SessionOptions
            {
                Name = settings.name,
                MaxPlayers = GameVersion.MaxPlayers,
                IsPrivate = !settings.listed,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    [ProtocolKey] = new(GameVersion.Protocol.ToString(), VisibilityPropertyOptions.Public, PropertyIndex.String1),
                    [LockedKey] = Locked(settings.password.Length > 0),
                    [MapKey] = new(map)
                }
            };
            // A long list does not fit. The host then tells it to each player who tries to join.
            var list = ModList.Write(mods);
            if (list.Length <= LongestProperty) options.SessionProperties[ModsKey] = new SessionProperty(list);
            options = options.WithRelayNetwork().WithNetworkHandler(new RelayAddress(transport));
            return Enter(async () => await MultiplayerService.Instance.CreateSessionAsync(options, cancel), "error.online", cancel);
        }

        public Task JoinAsync(UnityTransport transport, string id, CancellationToken cancel) =>
            Enter(() => MultiplayerService.Instance.JoinSessionByIdAsync(id, JoinOptions(transport), cancel), "error.refused", cancel);

        public Task JoinWithCodeAsync(UnityTransport transport, string code, CancellationToken cancel) =>
            Enter(() => MultiplayerService.Instance.JoinSessionByCodeAsync(code, JoinOptions(transport), cancel), "error.refused", cancel);

        static JoinSessionOptions JoinOptions(UnityTransport transport) =>
            new JoinSessionOptions().WithNetworkHandler(new RelayAddress(transport));

        static SessionProperty Locked(bool locked) => new(locked.ToString());

        async Task Enter(Func<Task<ISession>> request, string refusal, CancellationToken cancel)
        {
            Leave();
            // The service refuses a player who still belongs to the match.
            await farewell;
            var session = await Ask(request, refusal, cancel);
            if (cancel.IsCancellationRequested)
            {
                _ = Leave(session);
                throw new OperationCanceledException(cancel);
            }
            current = session;
        }

        public void SetLocked(bool locked)
        {
            if (current is not { IsHost: true }) return;
            var host = current.AsHost();
            host.SetProperty(LockedKey, Locked(locked));
            _ = RunInBackground(host.SavePropertiesAsync());
        }

        public void Remove(string account)
        {
            if (current is { IsHost: true } && current.HasPlayer(account)) _ = RunInBackground(current.AsHost().RemovePlayerAsync(account));
        }

        public void Leave()
        {
            if (current == null) return;
            farewell = Leave(current);
            current = null;
        }

        static Task Leave(ISession session) => RunInBackground(session.IsHost ? session.AsHost().DeleteAsync() : session.LeaveAsync());

        // ---------------------------------------------------------------- service

        /// <summary>
        /// Signs in, sends a request and turns the failures of the service into reasons the player can read.
        /// The refusal is the reason shown when the service works but does not accept the request.
        /// </summary>
        async Task<T> Ask<T>(Func<Task<T>> request, string refusal, CancellationToken cancel)
        {
            try
            {
                if (signIn is not { IsCompleted: false }) signIn = SignIn();
                await signIn;
                cancel.ThrowIfCancellationRequested();
                return await request();
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                cancel.ThrowIfCancellationRequested();
                Report(error);
                throw new OnlineException(Reason(error, refusal), error);
            }
        }

        /// <summary>Every player gets an anonymous account, kept on this machine for each profile.</summary>
        static async Task SignIn()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(AccountProfile(ProfileStore.FileName)));
            if (!AuthenticationService.Instance.IsAuthorized) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        /// <summary>The service only accepts short names with letters, digits, dashes and underscores.</summary>
        static string AccountProfile(string file)
        {
            var name = Regex.Replace(file, "[^a-zA-Z0-9_-]", "_");
            return name.Length > LongestProfile ? name[..LongestProfile] : name;
        }

        static string Reason(Exception error, string refusal) => error switch
        {
            SessionException { Error: SessionError.RateLimitExceeded } => "error.busy",
            SessionException => refusal,
            _ => "error.online"
        };

        static void Report(Exception error)
        {
            var code = error is RequestFailedException failure ? $" {failure.ErrorCode}" : "";
            Debug.LogWarning($"The online service failed. {error.GetType().Name}{code}: {error.Message}");
        }

        static async Task RunInBackground(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception error)
            {
                // The match goes on without it, and the service forgets matches whose host is gone.
                Report(error);
            }
        }

        /// <summary>Gives the address in the relay to the transport. The game starts the network by itself.</summary>
        class RelayAddress : INetworkHandler
        {
            readonly UnityTransport transport;

            public RelayAddress(UnityTransport transport) => this.transport = transport;

            public Task StartAsync(NetworkConfiguration configuration) => StartAsync(configuration, CancellationToken.None);

            public Task StartAsync(NetworkConfiguration configuration, CancellationToken cancel)
            {
                cancel.ThrowIfCancellationRequested();
                transport.SetRelayServerData(configuration.RelayServerData);
                return Task.CompletedTask;
            }

            public Task StopAsync() => Task.CompletedTask;
        }
    }
}
