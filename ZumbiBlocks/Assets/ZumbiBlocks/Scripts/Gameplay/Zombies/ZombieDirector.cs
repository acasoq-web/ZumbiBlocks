using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Creates zombies, limits the cost of their senses and sends all of them in a single message.</summary>
    public class ZombieDirector : NetworkBehaviour, INetworkPrefabInstanceHandler
    {
        const int SlotCount = 64;
        const float SpawnSearch = 3;

        /// <summary>Positions and states of all zombies, packed in nine bytes each.</summary>
        struct Snapshot : INetworkSerializable
        {
            public byte count;
            public Entry[] entries;

            public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
            {
                serializer.SerializeValue(ref count);
                if (serializer.IsReader && (entries == null || entries.Length < count)) entries = new Entry[count];
                for (var i = 0; i < count; i++)
                {
                    serializer.SerializeValue(ref entries[i].slot);
                    serializer.SerializeValue(ref entries[i].x);
                    serializer.SerializeValue(ref entries[i].y);
                    serializer.SerializeValue(ref entries[i].z);
                    serializer.SerializeValue(ref entries[i].yaw);
                    serializer.SerializeValue(ref entries[i].state);
                }
            }
        }

        struct Entry
        {
            public byte slot, yaw, state;
            public short x, y, z;
        }

        readonly ZombieAgent[] slots = new ZombieAgent[SlotCount];
        readonly List<ZombieAgent> zombies = new();
        readonly Stack<NetworkObject> pool = new();
        readonly Entry[] outgoing = new Entry[SlotCount];
        float sendTimer;
        int sightChecks;

        public static ZombieDirector Instance { get; private set; }
        public ReadOnlyItems<ZombieAgent> Zombies => zombies;

        void Awake() => Instance = this;

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
        }

        protected override void OnNetworkPreSpawn(ref NetworkManager networkManager)
        {
            Instance = this;
            networkManager.PrefabHandler.AddHandler(GameContent.Active.ZombiePrefab, this);
        }

        public override void OnNetworkDespawn()
        {
            if (NetworkManager != null) NetworkManager.PrefabHandler.RemoveHandler(GameContent.Active.ZombiePrefab);
        }

        NetworkObject INetworkPrefabInstanceHandler.Instantiate(ulong ownerClientId, Vector3 position, Quaternion rotation)
        {
            while (pool.Count > 0)
            {
                var reused = pool.Pop();
                if (reused == null) continue;
                reused.transform.SetPositionAndRotation(position, rotation);
                reused.gameObject.SetActive(true);
                return reused;
            }
            return Instantiate(GameContent.Active.ZombiePrefab, position, rotation).GetComponent<NetworkObject>();
        }

        void INetworkPrefabInstanceHandler.Destroy(NetworkObject instance)
        {
            if (this == null || instance == null) return;
            instance.gameObject.SetActive(false);
            pool.Push(instance);
        }

        public void Register(ZombieAgent zombie)
        {
            zombies.Add(zombie);
            slots[zombie.Slot] = zombie;
        }

        public void Unregister(ZombieAgent zombie)
        {
            zombies.Remove(zombie);
            if (slots[zombie.Slot] == zombie) slots[zombie.Slot] = null;
        }

        /// <summary>Creates a zombie of a wave in a random spawn area. Returns false when there is no room for it.</summary>
        public bool Spawn(int wave) =>
            SpawnArea.TryPick(SpawnKind.Zombie, out var area) && Spawn(wave, GameContent.Active.PickZombieKind(wave, Random.value), area.RandomPoint()) != null;

        /// <summary>Creates a zombie of a certain kind. Returns null when there are too many or no ground is near the point.</summary>
        /// <param name="wave">Wave that decides its strength.</param>
        public ZombieAgent Spawn(int wave, ZombieKind kind, Vector3 point) => Spawn(wave, GameContent.Active.ZombieKinds.IndexOf(kind) + 1, point);

        ZombieAgent Spawn(int wave, int kind, Vector3 point)
        {
            var slot = System.Array.FindIndex(slots, zombie => zombie == null);
            if (slot < 0 || !NavMesh.SamplePosition(point, out var ground, SpawnSearch, NavMesh.AllAreas)) return null;
            var zombie = ((INetworkPrefabInstanceHandler)this).Instantiate(NetworkManager.ServerClientId, ground.position, Quaternion.Euler(0, Random.Range(0, 360f), 0)).GetComponent<ZombieAgent>();
            zombie.Prepare((byte)slot, wave, Random.value < GameContent.Active.Match.backpackChance, kind);
            zombie.NetworkObject.Spawn(true);
            return zombie;
        }

        public void HearNoise(PlayerAvatar player, float distance)
        {
            foreach (var zombie in zombies)
                if ((zombie.transform.position - player.transform.position).sqrMagnitude < distance * distance) zombie.Hear(player);
        }

        /// <summary>Reserves one line of sight check of this frame.</summary>
        public bool TakeSightCheck() => sightChecks-- > 0;

        void Update()
        {
            sightChecks = GameContent.Active.Zombie.sightChecksPerFrame;
            if (!IsSpawned || !IsServer) return;
            sendTimer += Time.deltaTime;
            if (sendTimer < 1 / GameContent.Active.Zombie.sendRate) return;
            sendTimer = 0;
            if (NetworkManager.ConnectedClientsIds.Count > 1) SendSnapshot();
        }

        void SendSnapshot()
        {
            byte count = 0;
            foreach (var zombie in zombies)
            {
                var position = zombie.transform.position;
                outgoing[count++] = new Entry
                {
                    slot = zombie.Slot,
                    x = Pack(position.x),
                    y = Pack(position.y),
                    z = Pack(position.z),
                    yaw = (byte)(Mathf.Repeat(zombie.transform.eulerAngles.y, 360) / 360 * 256),
                    state = (byte)((int)zombie.State | zombie.Sequence << 4)
                };
            }
            if (count > 0) SnapshotRpc(new Snapshot { count = count, entries = outgoing });
        }

        static short Pack(float metres) => (short)Mathf.Clamp(metres * 100, short.MinValue, short.MaxValue);

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        void SnapshotRpc(Snapshot snapshot)
        {
            for (var i = 0; i < snapshot.count; i++)
            {
                var entry = snapshot.entries[i];
                if (entry.slot >= SlotCount || slots[entry.slot] == null) continue;
                slots[entry.slot].Receive(new Vector3(entry.x, entry.y, entry.z) / 100, entry.yaw / 256f * 360,
                    (ZombieState)(entry.state & 15), (byte)(entry.state >> 4));
            }
        }
    }
}
