using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Throws empty casings out of weapons. Each model keeps a small ring of reused bodies.</summary>
    public class CasingEjector : SceneEffects
    {
        const int CasingsPerModel = 24;
        const float Lifetime = 3;
        const float SpinSpeed = 18;

        sealed class Ring
        {
            public readonly Rigidbody[] bodies = new Rigidbody[CasingsPerModel];
            public readonly float[] hideAt = new float[CasingsPerModel];
            public int next;
        }

        [SerializeField] internal PhysicsMaterial material;

        static CasingEjector instance;

        readonly Dictionary<GameObject, Ring> rings = new();

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public static void Eject(GameObject model, Vector3 position, Quaternion rotation, Vector3 direction)
        {
            if (instance == null || model == null) return;
            if (!instance.rings.TryGetValue(model, out var ring)) instance.rings[model] = ring = new Ring();
            var body = ring.bodies[ring.next];
            if (body == null) body = ring.bodies[ring.next] = instance.Create(model);
            ring.hideAt[ring.next] = Time.time + Lifetime;
            ring.next = (ring.next + 1) % CasingsPerModel;
            body.gameObject.SetActive(true);
            body.transform.SetPositionAndRotation(position, rotation);
            body.linearVelocity = direction * 5 + Vector3.up;
            body.angularVelocity = Random.insideUnitSphere * SpinSpeed;
        }

        Rigidbody Create(GameObject model)
        {
            var holder = new GameObject("Casing");
            holder.transform.SetParent(transform);
            var shape = Instantiate(model, holder.transform).transform;
            var body = holder.AddComponent<Rigidbody>();
            body.mass = .05f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            holder.AddComponent<LooseBody>().Fit(shape, material);
            holder.SetLayerRecursively(GameLayers.Debris);
            return body;
        }

        protected override void Clear()
        {
            foreach (var ring in rings.Values)
                foreach (var body in ring.bodies)
                    if (body != null) Destroy(body.gameObject);
            rings.Clear();
        }

        void Update()
        {
            foreach (var ring in rings.Values)
                for (var i = 0; i < CasingsPerModel; i++)
                    if (ring.bodies[i] != null && ring.bodies[i].gameObject.activeSelf && Time.time > ring.hideAt[i])
                        ring.bodies[i].gameObject.SetActive(false);
        }
    }
}
