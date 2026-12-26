using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Base of the objects lying on the ground that a player can collect once.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public abstract class Collectable : NetworkBehaviour, IInteractable
    {
        const float SettleTime = 6;

        bool collected;
        float age;

        /// <summary>Seconds until the object disappears. Zero keeps it forever.</summary>
        public float Lifetime { get; set; }

        public abstract InteractionKind Interaction { get; }
        /// <summary>Name shown near the object.</summary>
        public abstract string Label { get; }
        public abstract bool CanUse(PlayerAvatar player, float distance);

        public override void OnNetworkSpawn()
        {
            GetComponent<Rigidbody>().isKinematic = !IsServer;
            GroundLabels.Add(this);
        }

        public override void OnNetworkDespawn() => GroundLabels.Remove(this);

        public void Interact(PlayerAvatar player)
        {
            player.ShareSound(SoundNames.ItemGrab, player.Centre);
            CollectRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void CollectRpc(RpcParams request = default)
        {
            if (collected || !PlayerAvatar.TryGet(request.Receive.SenderClientId, out var player) || !player.IsAlive) return;
            if (Vector3.Distance(player.transform.position, transform.position) > PlayerAvatar.Tuning.interactRange + 3) return;
            collected = true;
            Give(player);
            NetworkObject.Despawn();
        }

        /// <summary>Hands the content to a player. Runs on the server.</summary>
        protected abstract void Give(PlayerAvatar player);

        protected virtual void Update()
        {
            if (!IsSpawned || !IsServer) return;
            age += Time.deltaTime;
            if (Lifetime > 0 && age > Lifetime) NetworkObject.Despawn();
            // Resting objects leave the physics simulation.
            else if (age > SettleTime && TryGetComponent<Rigidbody>(out var body) && !body.isKinematic && body.linearVelocity.sqrMagnitude < .01f) body.isKinematic = true;
        }
    }

    /// <summary>An item stack lying on the ground.</summary>
    [RequireComponent(typeof(LooseBody))]
    public class GroundItem : Collectable
    {
        const float SmallestReach = .2f;

        [SerializeField] internal PhysicsMaterial material;

        readonly NetworkVariable<ItemStack> content = new(ItemStack.Empty);

        ItemStack pending = ItemStack.Empty;
        ItemDefinition definition;

        /// <summary>What the player receives. Set on the server before spawning.</summary>
        public ItemStack Content { set => pending = value; }
        public override InteractionKind Interaction => InteractionKind.Item;
        public override string Label => definition != null ? definition.DisplayName : "";
        public override bool CanUse(PlayerAvatar player, float distance) => player.Arms.Inventory.HasRoomFor(content.Value.item);

        public override void OnNetworkSpawn()
        {
            if (IsServer) content.Value = pending;
            definition = GameContent.Active.Items.Get(content.Value.item);
            if (definition != null) CreateModel();
            base.OnNetworkSpawn();
        }

        /// <summary>Adds the model, and around it a larger box that makes small items easy to point at.</summary>
        void CreateModel()
        {
            var model = Instantiate(definition.Model, transform);
            // Weapons lie flat on their side.
            model.transform.localRotation = definition is FirearmDefinition or MeleeDefinition ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
            var shape = GetComponent<LooseBody>();
            shape.Fit(model.transform, material);
            var reach = gameObject.AddComponent<BoxCollider>();
            reach.isTrigger = true;
            reach.size = Vector3.Max(shape.Size, Vector3.one * SmallestReach);
            gameObject.SetLayerRecursively(GameLayers.Interactable);
        }

        protected override void Give(PlayerAvatar player) => player.ReceiveItemRpc(content.Value);
    }
}
