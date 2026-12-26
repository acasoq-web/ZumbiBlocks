using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.SinglePlayer;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Editor
{
    /// <summary>Rebuilds data assets and prefabs from the models and tables. Existing assets keep their references.</summary>
    static class ContentBuilder
    {
        [MenuItem("ZumbiBlocks/Build/Data and Prefabs")]
        public static void Build()
        {
            MaterialLibrary.Build();
            var content = ProjectAssets.Asset<GameContent>("Resources/GameContent");

            var sounds = SoundLibrary.Build();
            content.Sounds = sounds.Values.ToArray();
            content.Effects = EffectLibrary.Build();
            content.Clips = ClipLibrary.Build();
            content.Texts = ProjectAssets.Load<TextAsset>("Data/Texts.json");
            PieceBuilder.Build(content);
            content.Materials = MaterialLibrary.All();
            content.PlacementValid = MaterialLibrary.Load("M_PlacementValid");
            content.PlacementBlocked = MaterialLibrary.Load("M_PlacementBlocked");

            var placed = new Dictionary<string, GameObject>();
            foreach (var key in new[] { "BearTrap", "BarbedWire", "Sandbags", "Barricade", "LandMine" }) placed[key] = ObjectBuilder.BuildDeployable(key);
            content.Items = ItemImporter.Build(content.Clips, sounds, key => placed[key]);

            content.Appearance = Appearance();
            content.Player = ProjectAssets.Data<PlayerTuning>("PlayerTuning");
            content.Zombie = ProjectAssets.Data<ZombieTuning>("ZombieTuning");
            content.Match = Rules(content.Items);

            GameObject Effect(string name) => content.Effects.First(effect => effect.name == name).gameObject;
            content.PlayerAvatar = CharacterBuilder.BuildPlayer(Effect("Fx_Bleeding"));
            SightLibrary.Measure(content);
            content.ZombiePrefab = CharacterBuilder.BuildZombie();
            content.Ragdoll = CharacterBuilder.BuildRagdoll(Effect(EffectNames.BloodNeck));
            content.GroundItem = ObjectBuilder.BuildGroundItem();
            content.AmmoCrate = ObjectBuilder.BuildAmmoCrate();
            content.ThrownItem = ObjectBuilder.BuildThrownItem();
            content.SupplyDrop = ObjectBuilder.BuildSupplyDrop();
            content.AppPrefab = App(content, placed.Values);
            content.Refresh();
            EditorUtility.SetDirty(content);
            AssetDatabase.SaveAssets();
            StoreNetworkIds();
        }

        /// <summary>Network prefabs calculate their id when they are loaded again. The id has to be saved with them.</summary>
        static void StoreNetworkIds()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { ProjectAssets.Root + "Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
                if (prefab == null) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(path);
                if (prefab.PrefabIdHash == 0) Debug.LogError($"{path} has no network id.");
                EditorUtility.SetDirty(prefab);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>The persistent object with the network, input, sounds and effects.</summary>
        static GameObject App(GameContent content, IEnumerable<GameObject> placed)
        {
            var player = new GameObject("PlayerSession");
            player.AddComponent<NetworkObject>();
            player.AddComponent<PlayerSession>();
            var session = ProjectAssets.SavePrefab(player, "Network/PlayerSession");

            var list = ProjectAssets.Data<NetworkPrefabsList>("NetworkPrefabs");
            foreach (var old in list.PrefabList.ToArray()) list.Remove(old);
            foreach (var prefab in placed.Concat(new[]
                     {
                         session, content.PlayerAvatar, content.ZombiePrefab, content.GroundItem, content.AmmoCrate, content.ThrownItem, content.SupplyDrop
                     }))
                list.Add(new NetworkPrefab { Prefab = prefab });
            EditorUtility.SetDirty(list);

            var root = new GameObject("App");
            var manager = root.AddComponent<NetworkManager>();
            var online = root.AddComponent<UnityTransport>();
            var solo = root.AddComponent<SinglePlayerTransport>();
            online.MaxPacketQueueSize = 512;
            online.DisconnectTimeoutMS = 10000;
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = online,
                PlayerPrefab = session,
                TickRate = 30,
                ConnectionApproval = true,
                // The session compares the mods itself and tells which ones are missing.
                ForceSamePrefabs = false,
                EnableSceneManagement = true,
                ProtocolVersion = Core.GameVersion.Protocol,
                SpawnTimeout = 10
            };
            manager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);
            manager.LogLevel = LogLevel.Error;

            var match = root.AddComponent<GameSession>();
            match.network = manager;
            match.onlineTransport = online;
            match.soloTransport = solo;
            match.discovery = root.AddComponent<LanDiscovery>();
            root.AddComponent<GameInput>().actions = ProjectAssets.Load<InputActionAsset>("Data/GameControls.inputactions");
            AddSystem<SoundPlayer>(root);
            AddSystem<EffectPlayer>(root);
            AddSystem<CasingEjector>(root).material = ObjectBuilder.Bouncy();
            AddSystem<BulletSystem>(root).tracerMaterial = MaterialLibrary.Load("M_Fx_Tracer");
            return ProjectAssets.SavePrefab(root, "Network/App");
        }

        static T AddSystem<T>(GameObject root) where T : Component
        {
            var child = new GameObject(ObjectNames.NicifyVariableName(typeof(T).Name));
            child.transform.SetParent(root.transform);
            return child.AddComponent<T>();
        }

        static AppearancePalette Appearance()
        {
            var palette = ProjectAssets.Data<AppearancePalette>("Characters/AppearancePalette");
            palette.Skins = new Color[] { new(1, .802f, .61f), new(.809f, .577f, .262f), new(.309f, .218f, .095f) };
            palette.Shirts = new Color[]
            {
                new(.297f, .175f, .507f), new(.507f, .175f, .052f), new(.274f, .249f, 0), new(.023f, 0, .301f), new(0, .048f, 1), new(1, 0, 0),
                new(1, 1, 1), new(1, .931f, 0), new(0, 1, .09f), new(.051f, .051f, .051f), new(1, .517f, 0), new(1, 0, .972f), new(.584f, 0, .75f)
            };
            palette.Hairs = new Color[] { new(.846f, .721f, .025f), new(.618f, .474f, .095f), new(.044f, .044f, .044f), new(.265f, .137f, 0), new(.64f, .199f, 0) };
            palette.Beards = Enumerable.Range(1, 6).Select(number => ProjectAssets.Model("SM_Beard" + number)).ToArray();
            palette.ZombieSkins = new Color[] { new(.442f, .458f, .136f), new(.312f, .41f, .341f), new(.56f, .332f, .246f), new(1, .997f, .478f) };
            palette.ZombieShirts = new Color[]
            {
                new(.274f, .182f, .186f), new(.328f, .336f, .296f), new(.089f, .233f, .239f), new(.108f, .201f, .089f), new(.274f, .249f, 0), new(.127f, .127f, .127f)
            };
            EditorUtility.SetDirty(palette);
            return palette;
        }

        static MatchRules Rules(ItemCatalog items)
        {
            var rules = ProjectAssets.Data<MatchRules>("MatchRules");
            rules.mapItems = Loot(items, 0, ("MedShot", 30), ("Bandage", 20), ("MilitaryRadio", 30), ("BarbedWire", 10), ("BearTrap", 10),
                ("Sandbags", 10), ("Barricade", 10), ("LandMine", 10));
            rules.supplyLoot = Loot(items, 10, ("Bandage", 10), ("MedShot", 10), ("Glowstick", 10), ("RoadFlare", 10), ("BarbedWire", 2),
                ("BearTrap", 2), ("Barricade", 2), ("Sandbags", 2), ("LandMine", 2));
            var day = new AnimationCurve(new Keyframe(0, 0), new Keyframe(50 / 240f, 0), new Keyframe(80 / 240f, .7f), new Keyframe(130 / 240f, 1),
                new Keyframe(175 / 240f, 1), new Keyframe(205 / 240f, 0), new Keyframe(1, 0));
            for (var i = 0; i < day.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(day, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(day, i, AnimationUtility.TangentMode.Linear);
            }
            rules.daylight = day;
            EditorUtility.SetDirty(rules);
            return rules;
        }

        static LootTable Loot(ItemCatalog items, int crateWeight, params (string key, int weight)[] entries) => new()
        {
            ammoCrateWeight = crateWeight,
            entries = entries.Select(entry => new LootTable.Entry { item = items.Find(entry.key), weight = entry.weight }).ToList()
        };
    }
}
