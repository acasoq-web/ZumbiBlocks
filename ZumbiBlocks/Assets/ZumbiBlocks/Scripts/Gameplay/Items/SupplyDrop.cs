using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Bag that falls slowly with a parachute and a signal light, and scatters items when it is opened.</summary>
    public class SupplyDrop : NetworkBehaviour, IInteractable
    {
        [SerializeField] internal GameObject parachute;
        [SerializeField] internal ScreenFlare signal;

        readonly NetworkVariable<bool> landed = new();
        bool opened;

        public InteractionKind Interaction => InteractionKind.Supply;
        public bool CanUse(PlayerAvatar player, float distance) => true;

        public override void OnNetworkSpawn()
        {
            landed.OnValueChanged += (_, value) => ShowFalling(!value);
            ShowFalling(!landed.Value);
        }

        void ShowFalling(bool falling)
        {
            parachute.SetActive(falling);
            signal.gameObject.SetActive(falling);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || landed.Value) return;
            var step = GameContent.Active.Match.supplyFallSpeed * Time.deltaTime;
            if (Physics.Raycast(transform.position + Vector3.up * .5f, Vector3.down, out var hit, step + .5f, Core.GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point;
                landed.Value = true;
            }
            else transform.position += Vector3.down * step;
        }

        public void Interact(PlayerAvatar player) => OpenRpc();

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        void OpenRpc()
        {
            if (opened) return;
            opened = true;
            LootDirector.Instance.OpenSupplies(transform.position + Vector3.up);
            NetworkObject.Despawn();
        }
    }
}
