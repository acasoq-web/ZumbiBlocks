using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Editor
{
    /// <summary>Builds the network objects that are not characters: items, supplies, grenades and deployables.</summary>
    static class ObjectBuilder
    {
        // ---------------------------------------------------------------- items

        public static GameObject BuildGroundItem()
        {
            var root = Loose("GroundItem", 1);
            root.AddComponent<LooseBody>();
            root.AddComponent<GroundItem>().material = Falling();
            return ProjectAssets.SavePrefab(root, "Items/GroundItem");
        }

        public static GameObject BuildAmmoCrate()
        {
            var root = Loose("AmmoCrate", 2);
            ProjectAssets.Place(ProjectAssets.Model("SM_AmmoCrate"), root.transform);
            AddBox(root, new Vector3(-.1f, .06f, 0), new Vector3(.6f, .28f, .4f), false);
            root.AddComponent<AmmoCrate>();
            root.SetLayerRecursively(GameLayers.Interactable);
            return ProjectAssets.SavePrefab(root, "Items/AmmoCrate");
        }

        public static GameObject BuildThrownItem()
        {
            var root = Loose("ThrownItem", .4f);
            root.GetComponent<Rigidbody>().linearDamping = .3f;
            root.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            root.AddComponent<LooseBody>();
            root.AddComponent<ThrownItem>().material = Bouncy();
            root.layer = GameLayers.Debris;
            return ProjectAssets.SavePrefab(root, "Items/ThrownItem");
        }

        public static GameObject BuildSupplyDrop()
        {
            var root = Network("SupplyDrop");
            var model = ProjectAssets.Place(ProjectAssets.Model("SM_SupplyDrop"), root.transform);
            model.transform.localPosition = Vector3.up * .2f;
            AddBox(root, new Vector3(0, .25f, 0), new Vector3(.6f, .7f, .95f), true);
            AddTransform(root);
            var drop = root.AddComponent<SupplyDrop>();
            foreach (var part in model.GetComponentsInChildren<Transform>())
                if (part.name.EndsWith("_Parachute")) drop.parachute = part.gameObject;
            var signal = new GameObject("Signal");
            signal.transform.SetParent(root.transform, false);
            signal.transform.localPosition = new Vector3(.07f, .29f, .39f);
            drop.signal = AddFlare(signal, "SignalFlare");
            root.SetLayerRecursively(GameLayers.Interactable);
            return ProjectAssets.SavePrefab(root, "Items/SupplyDrop");
        }

#pragma warning disable 649
        [System.Serializable] class FlareTable { public FlareRow[] elements; }

        [System.Serializable]
        class FlareRow
        {
            public float[] area, color;
            public float position, size;
            public bool turns, grows;
        }
#pragma warning restore 649

        /// <summary>Reads the elements of a flare from the content table with the same name.</summary>
        static ScreenFlare AddFlare(GameObject target, string name)
        {
            var flare = target.AddComponent<ScreenFlare>();
            var view = target.GetComponent<MeshRenderer>();
            view.sharedMaterial = MaterialLibrary.Load("M_Fx_" + name);
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            var picture = view.sharedMaterial.GetTexture("_BaseMap");
            var table = JsonUtility.FromJson<FlareTable>(ProjectAssets.Load<TextAsset>("Editor/Content/" + name + ".json").text);
            flare.elements = table.elements.Select(row => new ScreenFlare.Element
            {
                // The table counts pixels from the top of the picture.
                area = new Rect(row.area[0] / picture.width, 1 - (row.area[1] + row.area[3]) / picture.height,
                    row.area[2] / picture.width, row.area[3] / picture.height),
                position = row.position, size = row.size, turns = row.turns, grows = row.grows,
                color = new Color(row.color[0], row.color[1], row.color[2])
            }).ToArray();
            return flare;
        }

        /// <summary>Thrown items and casings jump off hard surfaces.</summary>
        public static PhysicsMaterial Bouncy() => Physical("Bouncy", .6f, .4f);

        /// <summary>Dropped items come to rest almost where they fall.</summary>
        static PhysicsMaterial Falling() => Physical("Falling", .2f, .6f);

        static PhysicsMaterial Physical(string name, float bounce, float friction)
        {
            var path = ProjectAssets.Root + "Data/" + name + ".physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null) AssetDatabase.CreateAsset(material = new PhysicsMaterial(), path);
            material.bounciness = bounce;
            material.dynamicFriction = material.staticFriction = friction;
            EditorUtility.SetDirty(material);
            return material;
        }

        // ---------------------------------------------------------------- deployables

        public static GameObject BuildDeployable(string key)
        {
            var root = Network(key);
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var model = ProjectAssets.Place(ProjectAssets.Model("SM_" + key), root.transform);
            Rest(model);
            switch (key)
            {
                case "BearTrap":
                    root.layer = GameLayers.Trap;
                    AddSphere(root, .19f, .56f);
                    var trap = root.AddComponent<BearTrap>();
                    trap.jaws = model.AddComponent<Animator>();
                    trap.snapClip = ProjectAssets.Clip("A_BearTrap_Snap");
                    trap.snapSpeed = 10;
                    break;
                case "LandMine":
                    root.layer = GameLayers.Trap;
                    AddSphere(root, .1f, .25f);
                    root.AddComponent<LandMine>().blast = new BlastSettings { damage = 200, radius = 7, push = 150, effect = EffectNames.Explosion };
                    break;
                case "BarbedWire":
                    root.layer = GameLayers.Trap;
                    AddCapsule(root, new Vector3(0, .5f, 0), .51f, 4.04f, 0, true);
                    var solid = new GameObject("Solid") { layer = GameLayers.World };
                    solid.transform.SetParent(root.transform, false);
                    AddCapsule(solid, new Vector3(0, .5f, 0), .23f, 3.44f, 0, false);
                    AddCapsule(solid, new Vector3(1.55f, .6f, 0), .32f, 1.25f, 1, false);
                    AddCapsule(solid, new Vector3(-1.55f, .6f, 0), .32f, 1.25f, 1, false);
                    root.AddComponent<BarbedWire>();
                    break;
                case "Barricade":
                    root.SetLayerRecursively(GameLayers.World);
                    AddBox(root, new Vector3(-.1f, 1, 0), new Vector3(1.74f, 2, .3f), false);
                    root.AddComponent<BreakableBarrier>().strength = 1000;
                    root.AddComponent<Surface>().Kind = SurfaceKind.Wood;
                    break;
                case "Sandbags":
                    root.SetLayerRecursively(GameLayers.World);
                    AddBox(root, new Vector3(0, .85f, 0), new Vector3(3.46f, 1.7f, 1.09f), false);
                    root.AddComponent<BreakableBarrier>().strength = 2000;
                    root.AddComponent<Surface>().Kind = SurfaceKind.Default;
                    break;
            }
            StopWalkers(root);
            return ProjectAssets.SavePrefab(root, "Deployables/" + key);
        }

        /// <summary>Makes the solid part of an object hold back everything that walks on the navigation mesh.</summary>
        static void StopWalkers(GameObject root)
        {
            var solids = root.GetComponentsInChildren<Collider>().Where(collider => !collider.isTrigger).ToArray();
            if (solids.Length == 0) return;
            Physics.SyncTransforms();
            var bounds = solids[0].bounds;
            foreach (var solid in solids) bounds.Encapsulate(solid.bounds);
            var blocker = root.AddComponent<WalkBlocker>();
            blocker.center = bounds.center;
            blocker.size = bounds.size;
        }

        /// <summary>Raises a model until its lowest point touches the ground.</summary>
        static void Rest(GameObject model)
        {
            var lowest = float.MaxValue;
            foreach (var part in model.GetComponentsInChildren<Renderer>()) lowest = Mathf.Min(lowest, part.bounds.min.y);
            model.transform.localPosition = Vector3.down * lowest;
        }

        // ---------------------------------------------------------------- shared parts

        static GameObject Network(string name)
        {
            var root = new GameObject(name);
            root.AddComponent<NetworkObject>();
            return root;
        }

        /// <summary>Object that falls and rolls on the server and is followed by the clients.</summary>
        static GameObject Loose(string name, float mass)
        {
            var root = Network(name);
            root.layer = GameLayers.Interactable;
            root.AddComponent<Rigidbody>().mass = mass;
            AddTransform(root);
            return root;
        }

        static void AddTransform(GameObject root)
        {
            var sync = root.AddComponent<NetworkTransform>();
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            sync.UseHalfFloatPrecision = true;
            sync.UseQuaternionSynchronization = true;
            sync.PositionThreshold = .01f;
            sync.RotAngleThreshold = 1;
        }

        static void AddBox(GameObject target, Vector3 centre, Vector3 size, bool trigger)
        {
            var box = target.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
            box.isTrigger = trigger;
        }

        static void AddSphere(GameObject target, float height, float radius)
        {
            var sphere = target.AddComponent<SphereCollider>();
            sphere.center = Vector3.up * height;
            sphere.radius = radius;
            sphere.isTrigger = true;
        }

        static void AddCapsule(GameObject target, Vector3 centre, float radius, float length, int axis, bool trigger)
        {
            var capsule = target.AddComponent<CapsuleCollider>();
            capsule.center = centre;
            capsule.radius = radius;
            capsule.height = length;
            capsule.direction = axis;
            capsule.isTrigger = trigger;
        }
    }
}
