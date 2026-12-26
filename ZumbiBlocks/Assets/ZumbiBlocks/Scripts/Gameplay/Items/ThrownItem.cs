using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Grenade or light in flight. Its physics runs on the server.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(LooseBody))]
    public class ThrownItem : NetworkBehaviour
    {
        const float SpinSpeed = 6;

        [SerializeField] internal PhysicsMaterial material;

        readonly NetworkVariable<ushort> item = new(ItemStack.None);

        ThrowableDefinition definition;
        ulong thrower;
        float age;

        public static void Spawn(ThrowableDefinition definition, Vector3 position, Quaternion rotation, Vector3 velocity, ulong thrower)
        {
            var thrown = Instantiate(GameContent.Active.ThrownItem, position, rotation).GetComponent<ThrownItem>();
            thrown.definition = definition;
            thrown.thrower = thrower;
            thrown.NetworkObject.Spawn(true);
            var body = thrown.GetComponent<Rigidbody>();
            body.linearVelocity = velocity;
            // Thrown objects turn end over end in the direction of the throw.
            body.angularVelocity = Vector3.Cross(Vector3.up, velocity.normalized) * SpinSpeed;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) item.Value = definition.Id;
            definition = (ThrowableDefinition)GameContent.Active.Items.Get(item.Value);
            GetComponent<Rigidbody>().isKinematic = !IsServer;
            var model = CharacterRig.Attach(definition.Model, transform);
            GetComponent<LooseBody>().Fit(model.transform, material);
            if (definition.EmitsLight) LightStick.AddLight(model.transform, definition);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer) return;
            age += Time.deltaTime;
            if (definition.Explodes)
            {
                if (age < definition.FuseTime) return;
                Explosion.Detonate(transform.position + Vector3.up * .1f, definition.Blast, thrower);
            }
            else if (age < definition.GroundLifetime) return;
            NetworkObject.Despawn();
        }
    }
}
