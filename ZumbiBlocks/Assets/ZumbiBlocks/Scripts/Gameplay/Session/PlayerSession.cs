using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>A connected player: name, look, score and money. Exists even while the player has no body.</summary>
    public class PlayerSession : NetworkBehaviour
    {
        const float PingInterval = 2;

        internal struct Look : INetworkSerializeByMemcpy, System.IEquatable<Look>
        {
            public sbyte beard;
            public byte beardColor, shirt, skin;
            public bool Equals(Look other) => beard == other.beard && beardColor == other.beardColor && shirt == other.shirt && skin == other.skin;
        }

        internal enum SpawnState { Loading, Waiting, Spawned }

        static readonly List<PlayerSession> all = new();

        readonly NetworkVariable<FixedString64Bytes> playerName = new();
        readonly NetworkVariable<Look> look = new();
        readonly NetworkVariable<int> kills = new();
        readonly NetworkVariable<int> money = new();
        readonly NetworkVariable<ushort> ping = new();
        readonly NetworkVariable<byte> number = new();
        internal readonly NetworkVariable<bool> dead = new();

        internal SpawnState spawnState;
        internal float spawnTimer;
        float pingTimer, readyTime;
        bool reportedReady;

        public static ReadOnlyItems<PlayerSession> All => all;
        public static PlayerSession Local { get; private set; }

        public string DisplayName => playerName.Value.ToString();
        /// <summary>Small number shown in the scoreboard and used by the host's commands.</summary>
        public int Number => number.Value;
        public int Kills => kills.Value;
        public int Money => money.Value;
        public int Ping => ping.Value;
        public bool IsDead => dead.Value;
        /// <summary>Seconds until the local player receives a body.</summary>
        public float SpawnTimeLeft => reportedReady ? Mathf.Max(0, readyTime + PlayerAvatar.Tuning.spawnDelay - Time.time) : 0;
        public bool IsWaitingToSpawn => spawnState != SpawnState.Spawned;
        public AppearanceData Appearance => new()
        {
            beard = look.Value.beard, beardColor = look.Value.beardColor, shirt = look.Value.shirt, skin = look.Value.skin
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            all.Clear();
            Local = null;
        }

        public static PlayerSession Find(ulong clientId) => all.Find(session => session.OwnerClientId == clientId);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                var payload = GameSession.Instance.TakePayload(OwnerClientId);
                playerName.Value = payload.playerName;
                var data = payload.appearance;
                look.Value = new Look { beard = data.beard, beardColor = data.beardColor, shirt = data.shirt, skin = data.skin };
                number.Value = FreeNumber();
            }
            all.Add(this);
            if (IsOwner) Local = this;
            look.OnValueChanged += (_, _) =>
            {
                if (PlayerAvatar.TryGet(OwnerClientId, out var avatar)) avatar.RefreshAppearance();
            };
        }

        public override void OnNetworkDespawn()
        {
            all.Remove(this);
            if (IsServer && !NetworkManager.ShutdownInProgress) MatchChat.Announce("chat.left", DisplayName, ChatColor.Cyan);
            if (Local != this) return;
            Local = null;
            GameSession.Instance.Bank(money.Value);
        }

        static byte FreeNumber()
        {
            byte candidate = 0;
            while (all.Exists(session => session.Number == candidate)) candidate++;
            return candidate;
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner && !reportedReady && MatchController.Instance != null && MatchController.Instance.IsSpawned)
            {
                reportedReady = true;
                readyTime = Time.time;
                ReadyRpc();
            }
            if (!IsServer || (pingTimer += Time.unscaledDeltaTime) < PingInterval) return;
            pingTimer = 0;
            ping.Value = OwnerClientId == NetworkManager.ServerClientId
                ? (ushort)0
                : (ushort)Mathf.Min(999, NetworkManager.NetworkConfig.NetworkTransport.GetCurrentRtt(OwnerClientId));
        }

        /// <summary>Tells the server that the city is loaded on this machine.</summary>
        [Rpc(SendTo.Server)]
        void ReadyRpc()
        {
            if (spawnState != SpawnState.Loading) return;
            spawnState = SpawnState.Waiting;
            MatchChat.Announce("chat.joined", DisplayName, ChatColor.Cyan);
        }

        /// <summary>Returns true once the player can receive a body.</summary>
        public bool UpdateSpawnTimer(float delta)
        {
            if (spawnState != SpawnState.Waiting) return false;
            spawnTimer += delta;
            return spawnTimer >= PlayerAvatar.Tuning.spawnDelay;
        }

        public void MarkSpawned() => spawnState = SpawnState.Spawned;
        public void MarkDead() => dead.Value = true;

        public void AddMoney(int amount) => money.Value += amount;

        public void AddKill(int reward)
        {
            kills.Value++;
            money.Value += reward;
        }

        /// <summary>Items chosen by the local player in the menu.</summary>
        public string[] TakeLoadout() => ProfileStore.Current.loadout;
    }
}
