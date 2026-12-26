using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Editor
{
    /// <summary>Builds the player, the zombie and the loose body from the character model.</summary>
    static class CharacterBuilder
    {
        /// <summary>Player and zombie share one model. Their material makes the difference.</summary>
        public const string Model = "SK_Human";

        /// <summary>Bones that move on their own in a loose body, with the bone they hang from.</summary>
        static readonly (string bone, string parent, float mass, float swing)[] looseBones =
        {
            ("Hips", null, 8, 0), ("Chest", "Hips", 6, 25), ("Head", "Chest", 2, 40),
            ("UpperArm_L", "Chest", 1.5f, 60), ("LowerArm_L", "UpperArm_L", 1, 60),
            ("UpperArm_R", "Chest", 1.5f, 60), ("LowerArm_R", "UpperArm_R", 1, 60),
            ("UpperLeg_L", "Hips", 2.5f, 50), ("LowerLeg_L", "UpperLeg_L", 1.5f, 50),
            ("UpperLeg_R", "Hips", 2.5f, 50), ("LowerLeg_R", "UpperLeg_R", 1.5f, 50)
        };

        /// <summary>Directions of the limbs of a body that starts to fall, seen from the body: right, up, forward.</summary>
        static readonly Dictionary<string, Vector3> standingLimbs = new()
        {
            ["UpperArm_L"] = new(-.3f, -.95f, -.11f), ["LowerArm_L"] = new(-.26f, -.94f, .21f),
            ["UpperArm_R"] = new(.26f, -.96f, 0), ["LowerArm_R"] = new(.26f, -.84f, .48f),
            ["UpperLeg_L"] = new(-.06f, -.99f, .16f), ["LowerLeg_L"] = new(-.06f, -.99f, .16f),
            ["UpperLeg_R"] = new(.06f, -.99f, .11f), ["LowerLeg_R"] = new(.06f, -.96f, -.28f)
        };

        public static GameObject BuildPlayer(GameObject bleeding)
        {
            var root = new GameObject("PlayerAvatar") { layer = GameLayers.Player };
            var controller = root.AddComponent<CharacterController>();
            controller.radius = .5f;
            controller.height = 2.15f;
            controller.center = new Vector3(0, 1.1f, 0);
            controller.stepOffset = .45f;
            controller.slopeLimit = 50;
            controller.skinWidth = .05f;
            controller.minMoveDistance = 0;
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = .5f;
            capsule.height = 2.15f;
            capsule.center = controller.center;
            capsule.enabled = false;

            AddModel(root.transform, AnimatorCullingMode.AlwaysAnimate);
            root.AddComponent<NetworkObject>();
            root.AddComponent<PlayerMotor>();
            root.AddComponent<PlayerLook>();
            root.AddComponent<PlayerArms>();
            root.AddComponent<PlayerInteractor>();
            var held = root.AddComponent<HeldItemView>();
            held.flash = AddLight(root.transform, "Muzzle Flash", Vector3.zero, new Color(1, .994f, .552f), .8f, 40);
            held.flash.enabled = false;

            var avatar = root.AddComponent<PlayerAvatar>();
            avatar.remoteBody = capsule;
            avatar.bodyLight = AddLight(root.transform, "Body Light", new Vector3(0, PlayerMotor.CentreHeight + .92f, .29f), Color.white, .6f, 280);
            avatar.bodyLight.enabled = false;
            var wound = ProjectAssets.Place(bleeding, root.transform);
            wound.transform.localPosition = new Vector3(0, 1.4f, 0);
            avatar.bleedEffect = wound.GetComponent<ParticleSystem>();
            return ProjectAssets.SavePrefab(root, "Characters/PlayerAvatar");
        }

        public static GameObject BuildZombie()
        {
            var root = new GameObject("Zombie") { layer = GameLayers.Zombie };
            var agent = root.AddComponent<NavMeshAgent>();
            // Only the server moves zombies. The others may not even have a ground for them.
            agent.enabled = false;
            agent.radius = .4f;
            agent.height = 2.2f;
            agent.acceleration = 40;
            agent.angularSpeed = 0;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            var capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = .5f;
            capsule.height = 2.3f;
            capsule.center = new Vector3(0, 1.15f, 0);

            // Moving colliders need a body. Without one they count as scenery.
            root.AddComponent<Rigidbody>().isKinematic = true;

            var rig = AddModel(root.transform, AnimatorCullingMode.CullUpdateTransforms);
            rig.Body.sharedMaterial = MaterialLibrary.Load("M_Zombie");
            root.AddComponent<Surface>().Kind = SurfaceKind.Flesh;
            root.AddComponent<NetworkObject>();
            var zombie = root.AddComponent<ZombieAgent>();
            zombie.backpack = AddBackpack(rig);
            var bones = Bones(rig.transform);
            var boxes = new List<Collider>();
            foreach (var (bone, bounds) in MeasureBones(rig.Body))
            {
                var box = bones[bone].gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
                box.gameObject.layer = GameLayers.ZombieHitbox;
                var hitbox = box.gameObject.AddComponent<Hitbox>();
                hitbox.Owner = zombie;
                hitbox.IsHead = bone == "Head";
                boxes.Add(box);
            }
            zombie.hitboxes = boxes.ToArray();
            return ProjectAssets.SavePrefab(root, "Characters/Zombie");
        }

        public static GameObject BuildRagdoll(GameObject neckEffect)
        {
            var holder = new GameObject();
            var rig = AddModel(holder.transform, AnimatorCullingMode.CullCompletely);
            var root = rig.gameObject;
            root.transform.SetParent(null, false);
            root.transform.localRotation = Quaternion.identity;
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            Object.DestroyImmediate(holder);
            Object.DestroyImmediate(root.GetComponent<CharacterAnimator>());
            Object.DestroyImmediate(root.GetComponent<Animator>());
            root.name = "Ragdoll";
            rig.Body.updateWhenOffscreen = true;

            var bones = Bones(root.transform);
            var bodies = new Dictionary<string, Rigidbody>();
            var bounds = MeasureBones(rig.Body, looseBones.Select(row => row.bone).ToArray());
            foreach (var (bone, parent, mass, swing) in looseBones)
            {
                var target = bones[bone].gameObject;
                var box = target.AddComponent<BoxCollider>();
                box.center = bounds[bone].center;
                box.size = bounds[bone].size * .9f;
                var body = target.AddComponent<Rigidbody>();
                body.mass = mass;
                body.linearDamping = .1f;
                body.angularDamping = .5f;
                bodies[bone] = body;
                if (parent == null) continue;
                var joint = target.AddComponent<CharacterJoint>();
                joint.connectedBody = bodies[parent];
                // Bones point along their Y axis, which becomes the twist axis.
                joint.axis = Vector3.up;
                joint.swingAxis = Vector3.right;
                joint.lowTwistLimit = new SoftJointLimit { limit = -20 };
                joint.highTwistLimit = new SoftJointLimit { limit = 20 };
                joint.swing1Limit = joint.swing2Limit = new SoftJointLimit { limit = swing };
                joint.enableProjection = true;
            }
            var ragdoll = root.AddComponent<Ragdoll>();
            ragdoll.parts = looseBones.Select(row => bodies[row.bone]).ToArray();
            ragdoll.knees = new[] { bodies["LowerLeg_L"], bodies["LowerLeg_R"] };
            ragdoll.standing = StandingPose(root.transform, ragdoll.parts);
            // The fountain points away from the chest and moves with it.
            var neck = ProjectAssets.Place(neckEffect, bones["Chest"]).transform;
            neck.SetPositionAndRotation(rig.Head.position, Quaternion.LookRotation(root.transform.up, root.transform.forward));
            ragdoll.neck = neck.GetComponent<ParticleSystem>();
            root.SetLayerRecursively(GameLayers.Debris);
            // Joints remember the pose in which the body wakes up, so whoever creates it decides when that happens.
            root.SetActive(false);
            return ProjectAssets.SavePrefab(root, "Characters/Ragdoll");
        }

        /// <summary>Local rotations of the parts in the pose of the table. The model itself keeps its pose.</summary>
        static Quaternion[] StandingPose(Transform root, Rigidbody[] parts)
        {
            var original = parts.Select(part => part.transform.localRotation).ToArray();
            foreach (var part in parts)
            {
                // Models look towards the back of their own transform and bones point along their Y axis.
                if (!standingLimbs.TryGetValue(part.name, out var limb)) continue;
                var direction = root.TransformDirection(new Vector3(-limb.x, limb.y, -limb.z));
                part.transform.rotation = Quaternion.FromToRotation(part.transform.up, direction) * part.transform.rotation;
            }
            var pose = parts.Select(part => part.transform.localRotation).ToArray();
            for (var i = 0; i < parts.Length; i++) parts[i].transform.localRotation = original[i];
            return pose;
        }

        /// <summary>Character without behaviour, shown in the menu.</summary>
        public static CharacterRig BuildMannequin(Transform parent) => AddModel(parent, AnimatorCullingMode.AlwaysAnimate);

        // ---------------------------------------------------------------- parts

        static CharacterRig AddModel(Transform parent, AnimatorCullingMode culling)
        {
            var body = ProjectAssets.Place(ProjectAssets.Model(Model), parent);
            body.name = "Model";
            // Character models look along their negative Z axis.
            body.transform.localRotation = Quaternion.Euler(0, 180, 0);
            var animator = body.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = culling;
            body.AddComponent<CharacterAnimator>();
            var rig = body.AddComponent<CharacterRig>();
            var bones = Bones(body.transform);
            rig.Hips = bones["Hips"];
            rig.Spine = bones["Spine"];
            rig.Chest = bones["Chest"];
            rig.Head = bones["Head"];
            rig.UpperArmRight = bones["UpperArm_R"];
            rig.UpperArmLeft = bones["UpperArm_L"];
            rig.HandRight = bones["Socket_Hand_R"];
            rig.HandLeft = bones["Socket_Hand_L"];
            rig.Eyes = bones["Socket_Eyes"];
            rig.Beard = bones["Socket_Beard"];
            rig.Belt = bones["Socket_Belt"];
            rig.Body = body.GetComponentInChildren<SkinnedMeshRenderer>();
            rig.MeasureFace();
            return rig;
        }

        static Dictionary<string, Transform> Bones(Transform root)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (var bone in root.GetComponentsInChildren<Transform>(true)) bones.TryAdd(bone.name, bone);
            return bones;
        }

        /// <summary>The backpack is a second skin moved by the bones of the zombie.</summary>
        static GameObject AddBackpack(CharacterRig rig)
        {
            var source = ProjectAssets.Model("SK_Backpack").GetComponentInChildren<SkinnedMeshRenderer>();
            var holder = new GameObject("Backpack");
            holder.transform.SetParent(rig.transform, false);
            holder.transform.localRotation = source.transform.localRotation;
            var skin = holder.AddComponent<SkinnedMeshRenderer>();
            var bones = Bones(rig.transform);
            skin.sharedMesh = source.sharedMesh;
            skin.sharedMaterials = source.sharedMaterials;
            skin.bones = source.bones.Select(bone => bones[bone.name]).ToArray();
            skin.rootBone = bones[source.rootBone.name];
            skin.localBounds = source.localBounds;
            holder.SetActive(false);
            return holder;
        }

        static Light AddLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>
        /// Box around the vertices moved by each bone, in the space of that bone. When only some bones are wanted,
        /// the vertices of the others count for the closest wanted bone above them.
        /// </summary>
        static Dictionary<string, Bounds> MeasureBones(SkinnedMeshRenderer skin, string[] wanted = null)
        {
            var mesh = skin.sharedMesh;
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var poses = mesh.bindposes;
            var owners = new int[skin.bones.Length];
            for (var i = 0; i < owners.Length; i++)
            {
                var bone = skin.bones[i];
                while (wanted != null && bone != null && !wanted.Contains(bone.name)) bone = bone.parent;
                owners[i] = System.Array.IndexOf(skin.bones, bone);
            }
            var result = new Dictionary<string, Bounds>();
            for (var i = 0; i < vertices.Length; i++)
            {
                var owner = owners[weights[i].boneIndex0];
                if (owner < 0) continue;
                var point = poses[owner].MultiplyPoint3x4(vertices[i]);
                var name = skin.bones[owner].name;
                if (result.TryGetValue(name, out var bounds)) bounds.Encapsulate(point);
                else bounds = new Bounds(point, Vector3.zero);
                result[name] = bounds;
            }
            return result;
        }
    }
}
