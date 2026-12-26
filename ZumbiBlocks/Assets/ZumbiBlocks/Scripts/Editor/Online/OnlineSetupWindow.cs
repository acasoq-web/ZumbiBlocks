using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;
using UnityEngine.UIElements;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace ZumbiBlocks.Editor
{
    /// <summary>Turns the matches over the internet on and off, one step at a time.</summary>
    class OnlineSetupWindow : EditorWindow
    {
        const string PackageName = "com.unity.services.multiplayer", PackageVersion = "2.6.0";
        const string DashboardPage = "https://cloud.unity.com";
        const string PricePage = "https://unity.com/solutions/gaming-services/pricing";
        const string ServicesSettings = "Project/Services";
        const string GuidePath = "Docs/OnlineServers.md";
        const string SettingsPath = "ProjectSettings/ProjectSettings.asset";
        const int RefreshInterval = 1000;

        static readonly string[] cloudFields = { "cloudProjectId", "projectName", "organizationId" };

        static readonly Color done = new(.35f, .75f, .35f), missing = new(.9f, .6f, .2f);

        // A request does not survive the reload of the scripts, which also comes after each installation.
        [NonSerialized] Request request;
        string failure = "", shown;

        /// <summary>The package that brings the online service is in the project.</summary>
        public static bool IsInstalled => PackageInfo.IsPackageRegistered(PackageName);
        /// <summary>The project belongs to a project of Unity Cloud, which owns its matches.</summary>
        public static bool IsLinked => !string.IsNullOrEmpty(CloudProjectSettings.projectId);
        /// <summary>
        /// Id kept in the files of the project, which is the one the game uses. It stays there when the project reaches someone
        /// who has no access to that cloud project.
        /// </summary>
        public static string SavedId => Application.cloudProjectId;

        [MenuItem("ZumbiBlocks/Online Servers")]
        static void Open() => GetWindow<OnlineSetupWindow>("Online Servers").minSize = new Vector2(440, 430);

        void CreateGUI()
        {
            Rebuild();
            // The package and the link also change in other windows.
            rootVisualElement.schedule.Execute(Follow).Every(RefreshInterval);
        }

        void Follow()
        {
            if (request is { IsCompleted: true })
            {
                failure = request.Status == StatusCode.Failure ? request.Error.message : "";
                request = null;
            }
            if (State() != shown) Rebuild();
        }

        string State() => $"{IsInstalled} {CloudProjectSettings.projectId} {CloudProjectSettings.projectName} {SavedId} {request != null} {failure}";

        void Rebuild()
        {
            shown = State();
            var root = rootVisualElement;
            root.Clear();
            (root.style.paddingLeft, root.style.paddingRight, root.style.paddingTop) = (12, 12, 10);
            var on = IsInstalled && !string.IsNullOrEmpty(SavedId);
            root.Add(Line(on ? "Matches over the internet are ON" : "Matches over the internet are OFF", true, on ? done : missing));
            root.Add(Line("Without them the game still plays alone, in the local network and by IP address."));

            AddPackageStep(root);
            AddLinkStep(root);

            var check = Step(root, "3. Try it", null);
            check.Add(Line("Press Play and open Start Game > Join server. The list shows a message when the service cannot be reached. " +
                           "Then build the game: this configuration goes with it."));

            var links = new VisualElement { style = { flexDirection = FlexDirection.Row, marginTop = 12 } };
            links.Add(new Button(OpenGuide) { text = "Open the guide" });
            links.Add(new Button(() => Application.OpenURL(PricePage)) { text = "Limits and prices" });
            root.Add(links);
        }

        void AddPackageStep(VisualElement root)
        {
            var installed = IsInstalled;
            var step = Step(root, "1. Install the package Multiplayer Services", installed);
            step.Add(Line("It is made by Unity and brings the server list (Lobby) and the connection between players (Relay)."));
            if (failure.Length > 0) step.Add(Line(failure, false, missing));
            var button = new Button(installed ? Uninstall : Install)
            {
                text = request != null ? "Working..." : installed ? "Remove, turns the online matches off" : "Install"
            };
            button.SetEnabled(request == null);
            step.Add(button);
        }

        void AddLinkStep(VisualElement root)
        {
            var step = Step(root, "2. Link the project to your Unity Cloud", IsLinked);
            step.Add(Line(IsLinked
                ? $"Linked to \"{CloudProjectSettings.projectName}\" of \"{CloudProjectSettings.organizationName}\" ({CloudProjectSettings.projectId}). " +
                  "Every match counts for the limits of that project. If it is not yours, unlink it and link your own."
                : "Sign in to Unity, choose your organization and create a cloud project. Every match counts for the limits of that project."));
            var isLeftOver = !IsLinked && !string.IsNullOrEmpty(SavedId);
            if (isLeftOver)
                step.Add(Line($"The files of the project still carry the id {SavedId}, and this editor is not linked to it. " +
                              "The game would use the limits of its owner. Link your own project, or remove the id.", false, missing));
            var buttons = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            if (isLeftOver) buttons.Add(new Button(RemoveSavedId) { text = "Remove the id" });
            buttons.Add(new Button(() => SettingsService.OpenProjectSettings(ServicesSettings)) { text = "Open Services settings" });
            buttons.Add(new Button(() => Application.OpenURL(DashboardPage)) { text = "Open Unity Cloud" });
            step.Add(buttons);
        }

        void Install()
        {
            failure = "";
            request = Client.Add($"{PackageName}@{PackageVersion}");
            Rebuild();
        }

        void Uninstall()
        {
            failure = "";
            request = Client.Remove(PackageName);
            Rebuild();
        }

        /// <summary>Takes the cloud project out of the files of this project. The cloud project itself is not changed.</summary>
        void RemoveSavedId()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(SettingsPath)[0]);
            foreach (var field in cloudFields) settings.FindProperty(field).stringValue = "";
            settings.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(settings.targetObject);
            Rebuild();
        }

        static void OpenGuide()
        {
            if (File.Exists(GuidePath)) EditorUtility.OpenWithDefaultApp(GuidePath);
            else Debug.LogWarning($"The guide is missing: {GuidePath}");
        }

        /// <summary>Block with a title. The mark is left out when the step has nothing to check.</summary>
        static VisualElement Step(VisualElement root, string title, bool? complete)
        {
            var step = new VisualElement { style = { marginTop = 14 } };
            var mark = complete switch { true => "  (done)", false => "  (to do)", _ => "" };
            step.Add(complete is { } state ? Line(title + mark, true, state ? done : missing) : Line(title, true));
            root.Add(step);
            return step;
        }

        static Label Line(string text, bool bold = false, Color? color = null)
        {
            var line = new Label(text) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 3 } };
            if (bold) line.style.unityFontStyleAndWeight = FontStyle.Bold;
            if (color is { } value) line.style.color = value;
            return line;
        }
    }
}
