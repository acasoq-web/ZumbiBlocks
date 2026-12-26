using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Builds the chosen map before the match begins. The host sends the list of its objects to everyone who joins. It also
    /// takes care of what falls off the map.
    /// </summary>
    public class MapStage : NetworkBehaviour
    {
        const float DropBelowMap = 25;
        const float DropDamage = 35;
        const float CleaningInterval = 1;

        byte[] parcel;
        MapBuilder builder;
        float floor = MapData.Highest, cleaningTimer;

        /// <summary>Everything that belongs to the map.</summary>
        public Transform World { get; private set; }

        /// <summary>The map travels with the message that prepares the scene for a new player.</summary>
        protected override void OnSynchronize<T>(ref BufferSerializer<T> serializer)
        {
            if (serializer.IsWriter) parcel ??= MapParcel.Pack(GameSession.Instance.Map);
            serializer.SerializeValue(ref parcel);
        }

        public override void OnNetworkSpawn()
        {
            var session = GameSession.Instance;
            var map = IsServer ? session.Map : MapParcel.Unpack(parcel, GameContent.Active.Pieces);
            if (map == null)
            {
                session.Fail("error.map");
                return;
            }
            World = new GameObject("World").transform;
            builder = new MapBuilder(GameContent.Active.Pieces);
            builder.Build(map, World);
            foreach (var entry in map.objects) floor = Mathf.Min(floor, entry.position.y - entry.size.y);
            floor -= DropBelowMap;
            // Only the server moves zombies.
            if (IsServer) MapNavigation.Build(World.gameObject);
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            builder?.Release();
            if (World != null) MapNavigation.Remove(World.gameObject);
        }

        void Update()
        {
            if (!IsSpawned || builder == null) return;
            BringPlayerBack();
            if (!IsServer || (cleaningTimer += Time.deltaTime) < CleaningInterval) return;
            cleaningTimer = 0;
            RemoveLostObjects();
        }

        void BringPlayerBack()
        {
            var player = PlayerAvatar.Local;
            if (player == null || !player.IsAlive || player.transform.position.y > floor || !SpawnArea.TryPick(SpawnKind.Player, out var area)) return;
            player.Motor.Teleport(area.RandomPoint());
            player.FallRpc(DropDamage);
        }

        /// <summary>Items that fell off the map would count against the limit of items forever.</summary>
        void RemoveLostObjects()
        {
            var objects = NetworkManager.SpawnManager.SpawnedObjectsList;
            NetworkObject lost = null;
            foreach (var candidate in objects)
                if (candidate.transform.position.y < floor && !candidate.InScenePlaced && !candidate.IsPlayerObject && !candidate.TryGetComponent<PlayerAvatar>(out _))
                {
                    lost = candidate;
                    break;
                }
            if (lost != null) lost.Despawn();
        }
    }
}
