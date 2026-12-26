using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Editor
{
    /// <summary>
    /// Creates mods in the project and builds them for the game. Mods in the project are also active when the game is played in
    /// the editor, without being built.
    /// </summary>
    class ModKitWindow : EditorWindow
    {
        const string GuidePath = "Docs/Modding.md";
        const string ModKey = "ZumbiBlocks.Mod";

        static readonly Color good = new(.35f, .75f, .35f), bad = new(.95f, .5f, .3f);

        string modName = "My Mod";
        GameObject model;
        Label status;

        /// <summary>Folder of the mod that is being made.</summary>
        static string Current
        {
            get => SessionState.GetString(ModKey, "");
            set => SessionState.SetString(ModKey, value);
        }

        [MenuItem("ZumbiBlocks/Mod Kit")]
        static void Open() => GetWindow<ModKitWindow>("Mod Kit").minSize = new Vector2(420, 480);

        void OnProjectChange() => Rebuild();

        void Rebuild()
        {
            rootVisualElement.Clear();
            CreateGUI();
        }

        void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = root.style.paddingTop = 10;

            Title(root, "New mod");
            var name = new TextField("Name") { value = modName };
            name.RegisterValueChangedCallback(change => modName = change.newValue);
            root.Add(name);
            root.Add(Button("Create in " + ModKit.ProjectFolder, () => Select(ModStarter.Create(ModKit.ProjectFolder, modName, ProfileStore.Current.DisplayName, true))));
            if (Directory.Exists(ModKit.ExampleFolder))
            {
                var examples = Directory.GetDirectories(ModKit.ExampleFolder).ToList();
                if (examples.Count > 0)
                {
                    var row = Row(root);
                    var picked = new DropdownField("Example", examples.Select(Path.GetFileName).ToList(), 0) { style = { flexGrow = 1 } };
                    row.Add(picked);
                    row.Add(Button("Copy to the project", () => Select(ModKit.Import(examples[picked.index]))));
                }
            }

            Title(root, "Mods in the project");
            var mods = ModKit.FindMods().ToList();
            if (mods.Count == 0) root.Add(Note("There is none yet."));
            else
            {
                var chosen = Mathf.Max(0, mods.IndexOf(Current));
                Current = mods[chosen];
                var list = new DropdownField("Mod", mods.Select(Path.GetFileName).ToList(), chosen);
                list.RegisterValueChangedCallback(_ => Current = mods[list.index]);
                root.Add(list);
                var tools = Row(root);
                tools.Add(Button("Build and install", Install));
                tools.Add(Button("Build a .zip to share", Share));
                tools.Add(Button("Open folder", () => EditorUtility.RevealInFinder(Current + "/" + ModManifest.FileName)));
                Title(root, "Export a model to this mod");
                root.Add(Note("Saves any model of the project as .glb. Code loads it with Files.Model."));
                var field = new UnityEditor.UIElements.ObjectField("Model") { objectType = typeof(GameObject), allowSceneObjects = false, value = model };
                field.RegisterValueChangedCallback(change => model = (GameObject)change.newValue);
                root.Add(field);
                root.Add(Button("Export model", ExportModel));
            }
            root.Add(status = Note(""));

            Title(root, "For creators without this project");
            root.Add(Note("Guide, examples, models, pictures, sounds, texts and names of the game."));
            root.Add(Button("Export the content of the game", ExportContent));
            root.Add(Button("Open the guide", () => Application.OpenURL(new Uri(Path.GetFullPath(GuidePath)).AbsoluteUri)));
        }

        static void Title(VisualElement parent, string text) =>
            parent.Add(new Label(text) { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 14, marginTop = 12, marginBottom = 4 } });

        static Label Note(string text) => new(text) { style = { whiteSpace = WhiteSpace.Normal, marginTop = 4, marginBottom = 4 } };

        static VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            parent.Add(row);
            return row;
        }

        /// <summary>Button that shows the reason in the window when its action does not work.</summary>
        Button Button(string text, Action action) => new(() =>
        {
            // The game loads its texts when it starts. Without it, the messages about problems need them here.
            if (!Application.isPlaying) Texts.Load(GameContent.Original.Texts.text, "en");
            try
            {
                action();
            }
            catch (Exception error)
            {
                Say(error.Message, false);
                Debug.LogException(error);
            }
        }) { text = text };

        void Say(string text, bool fine)
        {
            status.text = text;
            status.style.color = fine ? good : bad;
        }

        void Select(string folder)
        {
            Current = folder.Replace('\\', '/');
            AssetDatabase.Refresh();
            Rebuild();
        }

        void Install()
        {
            var folder = ModKit.Build(new[] { Current }, ModKit.InstallFolder)[0];
            Say($"Installed in {folder}", true);
        }

        void Share()
        {
            var archive = EditorUtility.SaveFilePanel("Build the mod", "", Path.GetFileName(Current), "zip");
            if (archive.Length == 0) return;
            ModKit.Pack(ModKit.Build(new[] { Current }, "Temp/ModKitOutput")[0], archive);
            EditorUtility.RevealInFinder(archive);
        }

        void ExportModel()
        {
            if (model == null) return;
            var file = $"models/{model.name}.glb";
            GlbWriter.Write(model, Path.Combine(Current, file));
            AssetDatabase.Refresh();
            Say($"Saved. Use it with Files.Model(\"{file}\")", true);
        }

        static void ExportContent()
        {
            var parent = EditorUtility.SaveFolderPanel("Folder for the content", "", "");
            if (parent.Length == 0) return;
            var folder = Path.Combine(parent, "ZumbiBlocks Content");
            ModKit.Export(folder);
            EditorUtility.RevealInFinder(folder);
        }
    }
}
