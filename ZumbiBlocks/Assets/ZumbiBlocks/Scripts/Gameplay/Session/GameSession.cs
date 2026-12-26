using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Gameplay
{
    public enum SessionState { Menu, Connecting, Playing }

    /// <summary>A player who cannot come back, known by the address or by the online account.</summary>
    public readonly struct Ban
    {
        public readonly string identity, name;

        public Ban(string identity, string name) => (this.identity, this.name) = (identity, name);

        public override string ToString() => $"{name} ({identity})";
    }

    /// <summary>
    /// Starts, joins and leaves matches. Keeps what has to survive the change between the menu and the city,
    /// such as the result of the last match and the money earned in it.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public const string MenuScene = "Menu";
        public const string CityScene = "City";
        /// <summary>Scene without scenery, where <see cref="MapStage"/> builds the map that was chosen.</summary>
        public const string MapScene = "Map";
        public const string EditorScene = "MapEditor";
        /// <summary>The match needs mods that this player does not have. They are listed in <see cref="MissingMods"/>.</summary>
        public const string ModsError = "error.mods";
        /// <summary>Start of the refusal that carries the mods of the host.</summary>
        const string ModsReason = "mods:";

        [SerializeField] internal NetworkManager network;
        [SerializeField] internal UnityTransport onlineTransport;
        [SerializeField] internal SinglePlayerTransport soloTransport;
        [SerializeField] internal LanDiscovery discovery;

        readonly Dictionary<ulong, ConnectionPayload> payloads = new();
        readonly Dictionary<ulong, string> accounts = new();
        readonly List<Ban> bans = new();
        ISessionBrowser browser;
        CancellationTokenSource contact;
        string password = "";
        bool leaving;
        Action join;
        bool usedModsOfHost;
        IReadOnlyList<ModReference> modsOfHost;

        public static GameSession Instance { get; private set; }
        /// <summary>Service for matches over the internet, or null when the game only plays in the local network.</summary>
        public static IOnlineService Online { get; set; }

        public SessionState State { get; private set; }
        public bool IsSolo { get; private set; }
        /// <summary>The map editor started this match to try a map. It leads back to the editor and earns no money.</summary>
        public bool IsTest { get; private set; }
        /// <summary>Map of the match that this player hosts, or null for the city.</summary>
        public MapData Map { get; private set; }
        /// <summary>The current match uses the online service.</summary>
        public bool IsOnline { get; private set; }
        /// <summary>Code that other players can type to join the current match, or empty.</summary>
        public string JoinCode => IsOnline ? Online.JoinCode : "";
        public IReadOnlyList<Ban> Bans => bans;
        public ISessionBrowser Browser => browser ??= Online == null ? discovery : new CombinedBrowser(discovery, Online);

        public string Password
        {
            get => password;
            set
            {
                password = value;
                if (IsOnline) Online.SetLocked(value.Length > 0);
            }
        }

        /// <summary>Result of the last match, or null when it was left early.</summary>
        public MatchResult? LastResult { get; private set; }
        public int LastMoney { get; private set; }
        /// <summary>Text key of the reason for the last disconnection, or empty.</summary>
        public string LastError { get; private set; } = "";
        /// <summary>Mods that the player needs before joining the last match again.</summary>
        public IReadOnlyList<ModReference> MissingMods { get; private set; } = Array.Empty<ModReference>();
        /// <summary>The menu opens on the summary of the last match.</summary>
        public bool HasSummary { get; private set; }

        public event Action StateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => Online = null;

        void Awake()
        {
            Instance = this;
            Application.runInBackground = true;
            network.ConnectionApprovalCallback = Approve;
            network.OnClientDisconnectCallback += OnClientDisconnected;
            network.OnClientConnectedCallback += OnClientConnected;
        }

        void Start()
        {
            // Allows the city scene to be played directly from the editor.
            if (SceneManager.GetActiveScene().name == CityScene && !network.IsListening) StartSolo();
        }

        void OnDestroy()
        {
            contact?.Cancel();
            if (Instance == this) Instance = null;
        }

        /// <summary>Notices that the online service was changed.</summary>
        internal void ResetBrowser() => browser = null;

        // ---------------------------------------------------------------- starting

        public bool StartSolo(MapInfo map = null)
        {
            Choose(map);
            return StartAlone();
        }

        /// <summary>Tries a map that is being made.</summary>
        public bool StartTest(MapData map)
        {
            Choose(null);
            Map = map;
            IsTest = true;
            return StartAlone();
        }

        /// <summary>Sets the map of the next match. Null stands for the city.</summary>
        void Choose(MapInfo map)
        {
            IsTest = false;
            Map = map?.Data;
            ModLibrary.UseMap(Map);
        }

        bool StartAlone()
        {
            IsSolo = true;
            IsOnline = false;
            Password = "";
            network.NetworkConfig.NetworkTransport = soloTransport;
            return StartHosting();
        }

        /// <summary>Starts a match for the local network or, when the settings ask for it, for the internet.</summary>
        public bool StartServer(ServerSettings settings, MapInfo map = null)
        {
            Choose(map);
            var mapName = map?.Name ?? "";
            if (settings.online && Online != null)
            {
                UseService(cancel => Online.HostAsync(onlineTransport, settings, mapName, ModLibrary.Required, cancel), settings.password, StartHosting);
                return true;
            }
            IsSolo = false;
            IsOnline = false;
            Password = settings.password;
            network.NetworkConfig.NetworkTransport = onlineTransport;
            onlineTransport.SetConnectionData("127.0.0.1", settings.port, "0.0.0.0");
            if (!StartHosting()) return false;
            if (settings.listed) discovery.Announce(settings, mapName, () => network.ConnectedClientsIds.Count, () => Password.Length > 0);
            return true;
        }

        bool StartHosting()
        {
            Prepare();
            if (!network.StartHost())
            {
                Fail("error.host");
                return false;
            }
            SetState(SessionState.Playing);
            var scene = Map == null ? CityScene : MapScene;
            if (SceneManager.GetActiveScene().name != scene) network.SceneManager.LoadScene(scene, LoadSceneMode.Single);
            return true;
        }

        /// <summary>Joins a match found by the browser. The list already tells which mods it needs.</summary>
        public void Join(SessionInfo match, string password)
        {
            if (match.IsOnline) Begin(() => UseService(cancel => Online.JoinAsync(onlineTransport, match.onlineId, cancel), password, StartClient), match.mods);
            else Begin(() => Connect(match.address, match.port, password), match.mods);
        }

        /// <summary>Joins a match of the online service by the code its host shared.</summary>
        public void JoinWithCode(string code, string password) =>
            Begin(() => UseService(cancel => Online.JoinWithCodeAsync(onlineTransport, code, cancel), password, StartClient));

        public void Join(string address, ushort port, string password) => Begin(() => Connect(address, port, password));

        /// <summary>Tries the last match again, for example after installing its mods.</summary>
        public void JoinAgain()
        {
            if (join != null) Begin(join, modsOfHost);
        }

        /// <summary>
        /// Joins with the mods of the host when they are known. Otherwise the host refuses the first try and answers with its
        /// mods, and the second try uses them.
        /// </summary>
        void Begin(Action request, IReadOnlyList<ModReference> mods = null)
        {
            Choose(null);
            join = request;
            modsOfHost = mods;
            usedModsOfHost = false;
            if (mods == null || TakeMods(mods)) request();
            else Fail(ModsError);
        }

        /// <summary>Changes to the mods of a host. Returns false when some are not installed.</summary>
        bool TakeMods(IReadOnlyList<ModReference> mods)
        {
            modsOfHost = mods;
            MissingMods = ModLibrary.TryUse(mods);
            return MissingMods.Count == 0;
        }

        bool Connect(string address, ushort port, string password)
        {
            IsSolo = false;
            IsOnline = false;
            network.NetworkConfig.NetworkTransport = onlineTransport;
            Password = password;
            if (!AddressResolver.TryResolve(address, out var resolved))
            {
                Fail("error.address");
                return false;
            }
            onlineTransport.SetConnectionData(resolved, port);
            return StartClient();
        }

        bool StartClient()
        {
            Prepare();
            if (!network.StartClient())
            {
                Fail("error.connection");
                return false;
            }
            SetState(SessionState.Connecting);
            return true;
        }

        /// <summary>Asks the online service for a match and starts the network once the transport knows its address.</summary>
        async void UseService(Func<CancellationToken, Task> request, string password, Func<bool> start)
        {
            IsSolo = false;
            IsOnline = false;
            Password = password;
            network.NetworkConfig.NetworkTransport = onlineTransport;
            Prepare();
            SetState(SessionState.Connecting);
            contact?.Cancel();
            var attempt = contact = new CancellationTokenSource();
            var problem = "";
            try
            {
                await request(attempt.Token);
            }
            catch (OperationCanceledException)
            {
                // The player gave up, the menu is already open.
                return;
            }
            catch (OnlineException error)
            {
                problem = error.TextKey;
            }
            if (attempt.IsCancellationRequested) return;
            if (problem.Length > 0)
            {
                Fail(problem);
                return;
            }
            IsOnline = true;
            start();
        }

        void Prepare()
        {
            leaving = false;
            LastError = "";
            LastResult = null;
            LastMoney = 0;
            HasSummary = false;
            payloads.Clear();
            accounts.Clear();
            SpawnablePrefabs.Apply(network);
            network.NetworkConfig.ConnectionApproval = true;
            network.NetworkConfig.ConnectionData = ConnectionPayload.FromProfile(Password, IsOnline ? Online.Account : "").ToBytes();
        }

        // ---------------------------------------------------------------- approval

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            var payload = ConnectionPayload.Parse(request.Payload);
            response.Reason = FindProblem(request.ClientNetworkId, payload);
            response.Approved = response.Reason.Length == 0;
            response.CreatePlayerObject = response.Approved;
            if (!response.Approved) return;
            payloads[request.ClientNetworkId] = payload;
            accounts[request.ClientNetworkId] = payload.account;
        }

        string FindProblem(ulong client, ConnectionPayload payload)
        {
            if (client == NetworkManager.ServerClientId) return "";
            if (payload == null || payload.protocol != GameVersion.Protocol) return "error.version";
            var identity = IsOnline ? payload.account : AddressOf(client);
            if (IsOnline && identity.Length == 0) return "error.connection";
            if (bans.Exists(ban => ban.identity == identity)) return "error.banned";
            if (network.ConnectedClientsIds.Count >= GameVersion.MaxPlayers) return "error.full";
            if (payload.password != Password) return "error.password";
            return payload.mods == ModLibrary.Fingerprint ? "" : ModsReason + ModList.Write(ModLibrary.Required);
        }

        public ConnectionPayload TakePayload(ulong client)
        {
            if (payloads.Remove(client, out var payload)) return payload;
            return new ConnectionPayload { playerName = "Survivor" };
        }

        string AddressOf(ulong client)
        {
            if (IsSolo) return "";
            var endpoint = onlineTransport.GetEndpoint(client).ToString();
            var separator = endpoint.LastIndexOf(':');
            return separator > 0 ? endpoint[..separator] : endpoint;
        }

        /// <summary>
        /// What a ban remembers. Players of the online service share the address of its server, so they are known by their account.
        /// </summary>
        string IdentityOf(ulong client) => IsOnline ? accounts.GetValueOrDefault(client, "") : AddressOf(client);

        public void Kick(ulong client, bool ban)
        {
            if (ban)
            {
                var identity = IdentityOf(client);
                if (identity.Length > 0 && !bans.Exists(known => known.identity == identity))
                    bans.Add(new Ban(identity, PlayerSession.Find(client)?.DisplayName));
                if (IsOnline) Online.Remove(identity);
            }
            network.DisconnectClient(client, ban ? "error.banned" : "error.kicked");
        }

        public bool Unban(int index, out string name)
        {
            name = "";
            if (index < 0 || index >= bans.Count) return false;
            name = bans[index].ToString();
            bans.RemoveAt(index);
            return true;
        }

        // ---------------------------------------------------------------- leaving

        void OnClientConnected(ulong client)
        {
            if (client == network.LocalClientId) SetState(SessionState.Playing);
        }

        void OnClientDisconnected(ulong client)
        {
            if (network.IsServer || leaving) return;
            var reason = network.DisconnectReason;
            if (State == SessionState.Connecting && reason != null && reason.StartsWith(ModsReason))
            {
                AnswerModsRefusal(ModList.Read(reason[ModsReason.Length..]));
                return;
            }
            var known = !string.IsNullOrEmpty(reason) && reason.StartsWith("error.");
            LastError = known ? reason : State == SessionState.Connecting ? "error.connection" : "error.lost";
            HasSummary = State == SessionState.Playing;
            ReturnToMenu();
        }

        /// <summary>The host uses other mods. Changes to them and joins again, or tells which ones are missing.</summary>
        void AnswerModsRefusal(ModReference[] mods)
        {
            if (mods == null || usedModsOfHost) Fail("error.refused");
            else if (!TakeMods(mods)) Fail(ModsError);
            else StartCoroutine(JoinWithMods());
        }

        System.Collections.IEnumerator JoinWithMods()
        {
            leaving = usedModsOfHost = true;
            Disconnect();
            while (network.ShutdownInProgress) yield return null;
            join();
        }

        /// <summary>Leaves the current match and goes back to the menu.</summary>
        public void Leave()
        {
            if (leaving || State == SessionState.Menu) return;
            HasSummary = State == SessionState.Playing && !IsTest;
            ReturnToMenu();
        }

        /// <summary>Ends the match with a reason that the menu shows.</summary>
        internal void Fail(string error)
        {
            LastError = error;
            HasSummary = false;
            ReturnToMenu();
        }

        void Disconnect()
        {
            contact?.Cancel();
            discovery.StopAnnouncing();
            network.Shutdown();
            if (IsOnline) Online.Leave();
            IsOnline = false;
        }

        void ReturnToMenu()
        {
            leaving = true;
            Disconnect();
            StartCoroutine(FinishLeaving());
        }

        System.Collections.IEnumerator FinishLeaving()
        {
            while (network.ShutdownInProgress) yield return null;
            GameInput.CaptureCursor = false;
            var scene = IsTest ? EditorScene : MenuScene;
            if (SceneManager.GetActiveScene().name != scene) yield return SceneManager.LoadSceneAsync(scene);
            // Nothing of the match is left, so its mods can give way to those of the player.
            Choose(null);
            ModLibrary.UseOwn();
            leaving = false;
            SetState(SessionState.Menu);
        }

        void SetState(SessionState state)
        {
            State = state;
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- results

        public void SetResult(MatchResult result) => LastResult = result;

        /// <summary>Adds the money earned in a match to the profile.</summary>
        public void Bank(int money)
        {
            if (IsTest) return;
            LastMoney = money;
            if (money <= 0) return;
            ProfileStore.Current.money += money;
            ProfileStore.Save();
        }

        /// <summary>The player has read the summary or the reason for the disconnection.</summary>
        public void DismissSummary()
        {
            HasSummary = false;
            LastError = "";
        }
    }
}
