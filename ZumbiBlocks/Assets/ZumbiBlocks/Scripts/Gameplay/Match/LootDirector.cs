using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Creates every item that appears during a match: map items, drops, backpacks and supplies.</summary>
    public class LootDirector : NetworkBehaviour
    {
        const float ScatterRadius = 1.2f;

        float timer;

        public static LootDirector Instance { get; private set; }

        static MatchRules Rules => GameContent.Active.Match;

        void Awake() => Instance = this;

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || !MatchController.Instance.IsRunning) return;
            timer += Time.deltaTime;
            if (timer < Rules.itemInterval) return;
            timer = 0;
            if (GroundLabels.All.Count >= Rules.itemLimit || !SpawnArea.TryPick(SpawnKind.Item, out var area)) return;
            var position = area.RandomPoint() + Vector3.up * .6f;
            var item = Random.value < Rules.itemChance ? Rules.mapItems.Pick(Random.value) : null;
            if (item != null) SpawnItem(item.CreateStack(), position, Random.Range(0, 360f), 0);
            else SpawnCrate(position);
        }

        /// <summary>Places an item on the ground. A lifetime of zero keeps it until someone takes it.</summary>
        public void SpawnItem(ItemStack stack, Vector3 position, float yaw, float lifetime)
        {
            var item = Instantiate(GameContent.Active.GroundItem, position, Quaternion.Euler(0, yaw, 0)).GetComponent<GroundItem>();
            item.Content = stack;
            item.Lifetime = lifetime;
            item.NetworkObject.Spawn(true);
        }

        public void SpawnCrate(Vector3 position)
        {
            var crate = Instantiate(GameContent.Active.AmmoCrate, position, Quaternion.Euler(0, Random.Range(0, 360f), 0));
            crate.GetComponent<NetworkObject>().Spawn(true);
        }

        public void DropBackpackItem(Vector3 position) =>
            SpawnItem(RandomShopItem().CreateStack(), position, Random.Range(0, 360f), Rules.droppedItemLifetime);

        /// <summary>Sends a supply bag to a random open area.</summary>
        public void DropSupplies()
        {
            if (!IsServer || !SpawnArea.TryPick(SpawnKind.Supply, out var area)) return;
            var position = area.RandomPoint() + Vector3.up * Rules.supplyHeight;
            Instantiate(GameContent.Active.SupplyDrop, position, Quaternion.Euler(0, Random.Range(0, 360f), 0)).GetComponent<NetworkObject>().Spawn(true);
        }

        public void OpenSupplies(Vector3 position)
        {
            for (var i = 0; i < Rules.supplyItems; i++)
            {
                var angle = i * Mathf.PI * 2 / Rules.supplyItems;
                var point = position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * ScatterRadius;
                var item = Random.value < Rules.supplyShopItemChance ? RandomShopItem() : Rules.supplyLoot.Pick(Random.value);
                if (item != null) SpawnItem(item.CreateStack(), point, Random.Range(0, 360f), 0);
                else SpawnCrate(point);
            }
        }

        static ItemDefinition RandomShopItem()
        {
            var shop = GameContent.Active.Items.Shop;
            return shop[Random.Range(0, shop.Count)];
        }
    }
}
