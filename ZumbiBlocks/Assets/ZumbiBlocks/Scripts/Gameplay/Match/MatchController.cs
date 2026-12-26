using System;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Outcome of a finished match.</summary>
    public struct MatchResult : INetworkSerializeByMemcpy
    {
        public int zombiesKilled, seconds;
    }

    /// <summary>Runs the match on the server: spawns players, starts waves, counts kills and detects the end.</summary>
    public class MatchController : NetworkBehaviour
    {
        /// <summary>Attacker of damage that belongs to no player.</summary>
        public const ulong Nobody = ulong.MaxValue;
        const int SpawnsPerFrame = 3;
        const float ShutdownDelay = 1;

        readonly NetworkVariable<bool> started = new();
        readonly NetworkVariable<bool> ended = new();
        internal readonly NetworkVariable<int> wave = new();
        readonly NetworkVariable<int> zombiesKilled = new();
        readonly NetworkVariable<int> seconds = new();
        readonly NetworkVariable<float> speed = new(1);

        internal float waveTime;
        float clock, endTime;
        bool longWaveAllowed = true, resultsSent;
        internal int waitingZombies;

        public static MatchController Instance { get; private set; }

        public bool HasStarted => started.Value;
        public bool IsRunning => started.Value && !ended.Value;
        public bool HasEnded => ended.Value;
        public int Wave => wave.Value;
        public int ZombiesKilled => zombiesKilled.Value;
        public int Seconds => seconds.Value;

        /// <summary>How fast the game runs for every player. 1 is the normal speed and 0 stops it. Only the server can change it.</summary>
        public float Speed
        {
            get => speed.Value;
            set => speed.Value = value;
        }

        /// <summary>Large text for the middle of the screen.</summary>
        public static event Action<string> BigMessage;

        static MatchRules Rules => GameContent.Active.Match;

        void Awake() => Instance = this;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => BigMessage = null;

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
        }

        public override void OnNetworkSpawn()
        {
            GameInput.CaptureCursor = true;
            wave.OnValueChanged += (_, number) =>
            {
                BigMessage?.Invoke(Texts.Get("wave.title", number));
                GameEvents.RaiseWaveStarted(number);
            };
            speed.OnValueChanged += (_, scale) => Time.timeScale = scale;
            if (speed.Value != 1) Time.timeScale = speed.Value;
            started.OnValueChanged += (_, _) => GameEvents.RaiseMatchStarted();
            GameEvents.RaiseMatchLoaded();
        }

        public override void OnNetworkDespawn()
        {
            GameInput.CaptureCursor = false;
            if (speed.Value != 1) Time.timeScale = 1;
            GameEvents.RaiseMatchLeft();
        }

        /// <summary>Starts the first wave. Until then players cannot die.</summary>
        public void Begin()
        {
            if (IsServer && !started.Value) started.Value = true;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            SpawnPlayers();
            if (!started.Value) return;
            if (ended.Value)
            {
                UpdateEnd();
                return;
            }
            clock += Time.deltaTime;
            if ((int)clock != seconds.Value) seconds.Value = (int)clock;
            UpdateWaves();
            if (!AnyoneLeft()) ended.Value = true;
        }

        void SpawnPlayers()
        {
            foreach (var session in PlayerSession.All)
            {
                if (!session.UpdateSpawnTimer(Time.deltaTime) || !SpawnArea.TryPick(SpawnKind.Player, out var area)) continue;
                var avatar = Instantiate(GameContent.Active.PlayerAvatar, area.RandomPoint(), Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0));
                avatar.GetComponent<NetworkObject>().SpawnWithOwnership(session.OwnerClientId, true);
                session.MarkSpawned();
            }
        }

        static bool AnyoneLeft()
        {
            foreach (var player in PlayerAvatar.All)
                if (player.IsAlive) return true;
            foreach (var session in PlayerSession.All)
                if (session.IsWaitingToSpawn) return true;
            return false;
        }

        // ---------------------------------------------------------------- waves

        void UpdateWaves()
        {
            var alive = ZombieDirector.Instance.Zombies.Count;
            if (waitingZombies > 0)
            {
                // The wave appears over several frames to keep the frame time even.
                for (var i = 0; i < SpawnsPerFrame && waitingZombies > 0; i++)
                {
                    waitingZombies--;
                    if (alive + i < Rules.zombieLimit) ZombieDirector.Instance.Spawn(wave.Value);
                }
                return;
            }
            if (longWaveAllowed) waveTime += Time.deltaTime;
            var fewLeft = alive <= Rules.zombiesLeftForNextWave;
            if (!fewLeft && waveTime <= Rules.longestWave) return;

            // A wave that started because of the time limit has to be beaten before the limit applies again.
            longWaveAllowed = fewLeft;
            waveTime = 0;
            wave.Value++;
            waitingZombies = Rules.ZombiesInWave(wave.Value);
            MatchChat.Announce("chat.wave", wave.Value.ToString(), ChatColor.Green);
        }

        public void ZombieKilled(ulong killer)
        {
            zombiesKilled.Value++;
            var session = PlayerSession.Find(killer);
            if (session != null) session.AddKill(Rules.KillReward(wave.Value));
        }

        // ---------------------------------------------------------------- end

        void UpdateEnd()
        {
            endTime += Time.deltaTime;
            if (!resultsSent && endTime > Rules.endDelay)
            {
                resultsSent = true;
                EndRpc(new MatchResult { zombiesKilled = zombiesKilled.Value, seconds = seconds.Value });
            }
            // The host leaves last so that everyone receives the results.
            if (resultsSent && (endTime > Rules.endDelay + ShutdownDelay || NetworkManager.ConnectedClientsIds.Count <= 1))
                GameSession.Instance.Leave();
        }

        [Rpc(SendTo.ClientsAndHost)]
        void EndRpc(MatchResult result)
        {
            GameSession.Instance.SetResult(result);
            if (!IsServer) GameSession.Instance.Leave();
        }

        /// <summary>Shows a large text to everyone.</summary>
        public void Broadcast(string text) => BroadcastRpc(text);

        [Rpc(SendTo.ClientsAndHost)]
        void BroadcastRpc(string text) => BigMessage?.Invoke(text);
    }
}
