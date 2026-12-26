using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Gives a model that falls and rolls a collider of its own shape. Contact with a surface slows its rotation down,
    /// the way small objects lose their energy on the ground instead of rolling forever.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class LooseBody : MonoBehaviour
    {
        const float AirDamping = .1f;
        const float RollingDamping = 9;
        const float SlidingDamping = 1.2f;
        const float FastestSpin = 25;
        const float FastestRoll = 14;
        // Small bounces shorter than this still count as lying on the ground.
        const float ContactMemory = .12f;
        // Thin models turn at least this heavily around their long axis, compared with their heaviest axis.
        const float SmallestInertia = .4f;
        const float ThinnestSide = .025f;
        // A model counts as a cylinder when it is this much longer than wide and its other two sides are this similar.
        const float CylinderLength = 1.5f;
        const float CylinderRoundness = .7f;

        Rigidbody body;
        float groundedUntil;

        /// <summary>Size of the model in the axes of this object.</summary>
        public Vector3 Size { get; private set; }

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.maxAngularVelocity = FastestSpin;
        }

        void OnEnable() => groundedUntil = 0;

        void OnCollisionEnter() => Touch();

        void OnCollisionStay() => Touch();

        void Touch() => groundedUntil = Time.fixedTime + ContactMemory;

        void FixedUpdate()
        {
            if (body.isKinematic || body.IsSleeping()) return;
            var grounded = Time.fixedTime < groundedUntil;
            body.angularDamping = grounded ? RollingDamping : AirDamping;
            body.linearDamping = grounded ? SlidingDamping : 0;
            // An impact can turn a light object faster than its limit, so the limit is applied after every step.
            var spin = body.angularVelocity;
            var limit = grounded ? FastestRoll : FastestSpin;
            if (spin.sqrMagnitude > limit * limit) body.angularVelocity = spin.normalized * limit;
        }

        /// <summary>Centres the model on this object and wraps it in a capsule or a box.</summary>
        public void Fit(Transform model, PhysicsMaterial material)
        {
            var turned = transform.rotation;
            transform.rotation = Quaternion.identity;
            var parts = model.GetComponentsInChildren<Renderer>();
            var bounds = parts[0].bounds;
            foreach (var part in parts) bounds.Encapsulate(part.bounds);
            model.position += transform.position - bounds.center;
            transform.rotation = turned;
            Size = bounds.size;
            AddCollider(Size).sharedMaterial = material;
            body.ResetInertiaTensor();
            var inertia = body.inertiaTensor;
            body.inertiaTensor = Vector3.Max(inertia, Vector3.one * (Mathf.Max(inertia.x, inertia.y, inertia.z) * SmallestInertia));
        }

        Collider AddCollider(Vector3 size)
        {
            var axis = size.x > size.y ? size.x > size.z ? 0 : 2 : size.y > size.z ? 1 : 2;
            float first = size[(axis + 1) % 3], second = size[(axis + 2) % 3];
            var width = Mathf.Max(first, second);
            if (size[axis] > width * CylinderLength && Mathf.Min(first, second) > width * CylinderRoundness)
            {
                var capsule = gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = axis;
                capsule.radius = Mathf.Max(width, ThinnestSide) / 2;
                capsule.height = size[axis];
                return capsule;
            }
            var box = gameObject.AddComponent<BoxCollider>();
            box.size = Vector3.Max(size, Vector3.one * ThinnestSide);
            return box;
        }
    }
}
