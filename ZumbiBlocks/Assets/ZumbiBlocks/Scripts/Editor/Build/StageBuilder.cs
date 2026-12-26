using System.Linq;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Editor
{
    /// <summary>Builds what the scenes have in common: light, sky, camera and the objects that run a match.</summary>
    static class StageBuilder
    {
        const float SunTurn = 48, SunHeight = 45;
        const string MapScenePath = ProjectAssets.Root + "Scenes/Map.unity", EditorScenePath = ProjectAssets.Root + "Scenes/MapEditor.unity";

        [MenuItem("ZumbiBlocks/Build/Map Scene")]
        public static void BuildMapScene()
        {
            var scene = NewScene();
            BuildMatch(BuildSun(), true);
            BuildCamera().AddComponent<Spectator>();
            InterfaceBuilder.BuildHud();
            Save(scene, MapScenePath);
        }

        /// <summary>Scene where players make their own maps.</summary>
        [MenuItem("ZumbiBlocks/Build/Map Editor Scene")]
        public static void BuildEditorScene()
        {
            var scene = NewScene();
            var sun = BuildSun();
            InterfaceBuilder.BuildMapEditor(BuildCamera().GetComponent<Camera>(), sun);
            Save(scene, EditorScenePath);
        }

        public static Scene NewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.skybox = MaterialLibrary.Load("M_Sky");
            return scene;
        }

        public static void Save(Scene scene, string path)
        {
            EditorSceneManager.SaveScene(scene, path);
            RegisterScenes();
        }

        /// <summary>Keeps the menu first in the build.</summary>
        static void RegisterScenes() => EditorBuildSettings.scenes = new[] { GameSession.MenuScene, GameSession.CityScene, GameSession.MapScene, GameSession.EditorScene }
            .Select(name => ProjectAssets.Root + "Scenes/" + name + ".unity")
            .Where(path => AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null)
            .Select(path => new EditorBuildSettingsScene(path, true)).ToArray();

        /// <param name="buildsMap">The scene has no scenery of its own and gets a map when the match starts.</param>
        public static void BuildMatch(Light sun, bool buildsMap)
        {
            var match = new GameObject("Match");
            match.AddComponent<NetworkObject>();
            // The map has to exist before the match looks for places on it.
            if (buildsMap) match.AddComponent<MapStage>();
            match.AddComponent<MatchController>();
            match.AddComponent<ZombieDirector>();
            match.AddComponent<LootDirector>();
            match.AddComponent<MatchEffects>();
            match.AddComponent<MatchChat>();
            var cycle = match.AddComponent<DayNightCycle>();
            cycle.sun = sun;
            cycle.skyMaterial = MaterialLibrary.Load("M_Sky");
        }

        public static Light BuildSun() => BuildLight("Sun", Quaternion.Euler(SunHeight, SunTurn, 0));

        public static Light BuildLight(string name, Quaternion rotation)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.rotation = rotation;
            light.type = LightType.Directional;
            light.shadows = LightShadows.None;
            light.color = Color.white;
            light.intensity = DayNightCycle.SunIntensity;
            return light;
        }

        public static GameObject BuildCamera()
        {
            var holder = new GameObject("Game Camera") { tag = "MainCamera" };
            holder.transform.SetPositionAndRotation(new Vector3(0, 30, -60), Quaternion.Euler(20, 0, 0));
            var camera = holder.AddComponent<Camera>();
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 600;
            camera.fieldOfView = 70;
            holder.AddComponent<AudioListener>();
            holder.AddComponent<UniversalAdditionalCameraData>();
            return holder;
        }
    }
}
