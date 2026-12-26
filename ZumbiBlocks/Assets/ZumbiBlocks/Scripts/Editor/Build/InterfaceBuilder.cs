using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.UI;

namespace ZumbiBlocks.Editor
{
    /// <summary>Builds the menu scene and the assets shared by every interface document.</summary>
    static class InterfaceBuilder
    {
        const string ScenePath = ProjectAssets.Root + "Scenes/Menu.unity";
        const string PanelPath = "Settings/InterfacePanel";
        const string IconsPath = "Resources/UiIcons";
        const string IconFolder = ProjectAssets.Root + "UI/Icons/Hud";

        [MenuItem("ZumbiBlocks/Build/Menu Scene")]
        public static void Build()
        {
            BuildIcons();
            var scene = StageBuilder.NewScene();
            RenderSettings.ambientLight = Color.white * .301f;
            StageBuilder.BuildLight("Light", new Quaternion(.133f, -.349f, .0607f, .9257f).normalized).intensity = 1;

            var holder = new GameObject("Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var camera = holder.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 70;
            camera.nearClipPlane = .05f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            var stage = new GameObject("Stage").AddComponent<MenuStage>();
            stage.view = camera;
            stage.character = CharacterBuilder.BuildMannequin(stage.transform);
            // The camera sees the character from the side of the screen, this turn makes it face the viewer.
            stage.character.transform.localRotation = Quaternion.Euler(0, 320, 0);

            var document = AddDocument(new GameObject("Menu"), "Menu");
            var menu = document.gameObject.AddComponent<MenuController>();
            menu.document = document;
            menu.stage = stage;

            StageBuilder.Save(scene, ScenePath);
        }

        public static void BuildHud()
        {
            var document = AddDocument(new GameObject("Hud"), "Hud");
            document.gameObject.AddComponent<HudController>().document = document;
        }

        public static void BuildMapEditor(Camera view, Light sun)
        {
            var document = AddDocument(new GameObject("Map Editor"), "MapEditor");
            var editor = document.gameObject.AddComponent<MapEditorController>();
            editor.document = document;
            editor.view = view;
            editor.sun = sun;
            editor.skyMaterial = MaterialLibrary.Load("M_Sky");
            editor.behindMaterial = MaterialLibrary.Load("M_Overlay");
            editor.frontMaterial = MaterialLibrary.Load("M_OverlayTop");
        }

        static UIDocument AddDocument(GameObject holder, string name)
        {
            var document = holder.AddComponent<UIDocument>();
            document.panelSettings = Panel();
            document.visualTreeAsset = ProjectAssets.Load<VisualTreeAsset>("UI/Documents/" + name + ".uxml");
            return document;
        }

        static PanelSettings Panel()
        {
            var panel = ProjectAssets.Asset<PanelSettings>(PanelPath);
            panel.themeStyleSheet = ProjectAssets.Load<ThemeStyleSheet>("UI/Styles/Game.tss");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 1;
            EditorUtility.SetDirty(panel);
            return panel;
        }

        static void BuildIcons()
        {
            var icons = ProjectAssets.Asset<UiIcons>(IconsPath);
            icons.drawings = IconFiles<VectorImage>("*.svg");
            icons.pictures = IconFiles<Texture2D>("*.png");
            EditorUtility.SetDirty(icons);
            AssetDatabase.SaveAssets();
        }

        static T[] IconFiles<T>(string pattern) where T : Object => Directory.GetFiles(IconFolder, pattern).OrderBy(file => file)
            .Select(file => AssetDatabase.LoadAssetAtPath<T>(file.Replace('\\', '/'))).ToArray();
    }
}
