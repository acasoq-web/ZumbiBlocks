using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Loose body left by a character. It exists only on the local machine.</summary>
    [RequireComponent(typeof(CharacterRig))]
    public class Ragdoll : MonoBehaviour
    {
        const int BodyLimit = 10;
        const float StiffHop = 6;

        static readonly Queue<Ragdoll> bodies = new();

        [SerializeField] internal Rigidbody[] parts;
        [SerializeField] internal Rigidbody[] knees;
        [Tooltip("Local rotation of every part when a stiff body starts to fall.")]
        [SerializeField] internal Quaternion[] standing;
        [SerializeField] internal ParticleSystem neck;

        CharacterRig rig;

        public CharacterRig Rig => rig != null ? rig : rig = GetComponent<CharacterRig>();
        public Rigidbody Core => parts[0];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => bodies.Clear();

        /// <summary>Creates a loose body with the look and the current pose of a character.</summary>
        public static Ragdoll Spawn(CharacterRig source, Vector3 impulse)
        {
            var body = Create(source);
            body.gameObject.SetActive(true);
            body.Rig.CopyPose(source);
            Physics.SyncTransforms();
            foreach (var part in body.parts) part.AddForce(impulse / body.parts.Length, ForceMode.Impulse);
            return body;
        }

        /// <summary>Removes the body after some time. Old bodies go first when there are too many.</summary>
        public void Expire(float lifetime)
        {
            bodies.Enqueue(this);
            while (bodies.Count > BodyLimit)
            {
                var oldest = bodies.Dequeue();
                if (oldest != null) Destroy(oldest.gameObject);
            }
            Destroy(gameObject, lifetime);
        }

        /// <summary>
        /// Creates a stiff body with the look of a character. It stands with loose arms for a moment, gives way at the
        /// knees and falls on its back.
        /// </summary>
        public static Ragdoll SpawnStiff(CharacterRig source)
        {
            var body = Create(source);
            for (var i = 0; i < body.parts.Length; i++) body.parts[i].transform.localRotation = body.standing[i];
            foreach (var part in body.parts) body.Stiffen(part);
            body.gameObject.SetLayerRecursively(GameLayers.Body);
            body.gameObject.SetActive(true);
            body.Core.AddForce(Vector3.up * StiffHop, ForceMode.Impulse);
            return body;
        }

        static Ragdoll Create(CharacterRig source)
        {
            var body = Instantiate(GameContent.Active.Ragdoll, source.transform.position, source.transform.rotation).GetComponent<Ragdoll>();
            body.transform.localScale = source.transform.lossyScale;
            body.Rig.CopyColors(source);
            return body;
        }

        void Stiffen(Rigidbody part)
        {
            part.mass = 1;
            part.linearDamping = 0;
            part.angularDamping = .05f;
            if (!part.TryGetComponent<CharacterJoint>(out var joint)) return;
            var bone = part.transform;
            // Models look towards the back of their own transform.
            var forward = bone.InverseTransformDirection(-transform.forward);
            var knee = System.Array.IndexOf(knees, part) >= 0;
            joint.axis = knee ? bone.InverseTransformDirection(-transform.right) : Vector3.down;
            joint.swingAxis = knee ? Vector3.down : forward;
            var chest = part == parts[1];
            joint.lowTwistLimit = new SoftJointLimit { limit = chest ? -5 : -20 };
            joint.highTwistLimit = new SoftJointLimit { limit = chest ? 10 : 70 };
            joint.swing1Limit = new SoftJointLimit { limit = chest ? 20 : 40 };
            joint.swing2Limit = new SoftJointLimit { limit = 0 };
        }

        /// <summary>Moves the body smoothly between physics steps, for a camera that follows it.</summary>
        public void Smooth()
        {
            foreach (var part in parts) part.interpolation = RigidbodyInterpolation.Interpolate;
        }

        /// <summary>Hides the head.</summary>
        public void RemoveHead() => Rig.SetHeadVisible(false);

        /// <summary>Starts the fountain of blood that follows the body where the head was.</summary>
        public void BleedFromNeck() => neck.Play();
    }
}
