using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Editor
{
    /// <summary>
    /// Builds the mods that are made in the folder "Assets/Mods" and exports the content of the game for creators who work
    /// without this project.
    /// </summary>
    static class ModKit
    {
        /// <summary>Folder of the project with one folder for each mod.</summary>
        public const string ProjectFolder = "Assets/Mods";
        public const string ExampleFolder = "ModExamples";
        const string GuideFolder = "Docs", WorkFolder = "Temp/ModKit";
        static readonly string[] guides = { "Modding.md", "Modding.pt-BR.md" };

        /// <summary>Folder where the game on this computer looks for mods.</summary>
        public static string InstallFolder => Path.Combine(Application.persistentDataPath, "Mods");

        /// <summary>Folders of the mods in the project.</summary>
        public static string[] FindMods() => Directory.Exists(ProjectFolder)
            ? Directory.GetDirectories(ProjectFolder).Select(folder => folder.Replace('\\', '/')).Where(folder => File.Exists(Path.Combine(folder, ModManifest.FileName))).ToArray()
            : Array.Empty<string>();

        // ---------------------------------------------------------------- building

        /// <summary>Compiles mods and writes each one to its own folder inside the target. Returns these folders.</summary>
        public static string[] Build(IReadOnlyList<string> mods, string target)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Leave the play mode first.");
            if (EditorUtility.scriptCompilationFailed) throw new InvalidOperationException("The code has errors. They are listed in the console.");
            var packages = mods.Select(folder => new ModPackage(folder)).ToArray();
            foreach (var mod in packages)
                if (mod.Problem != null) throw mod.Problem;
            FileUtil.DeleteFileOrDirectory(WorkFolder);
            var scripts = Path.Combine(WorkFolder, "Scripts");
            if (packages.Any(mod => mod.ProjectAssemblies.Count > 0)) Compile(scripts);
            return packages.Select(mod => Write(mod, scripts, Path.Combine(target, mod.Manifest.Id))).ToArray();
        }

        /// <summary>Compiles the code of the project for the game, and with it that of the mods.</summary>
        static void Compile(string output)
        {
            Directory.CreateDirectory(output);
            var target = EditorUserBuildSettings.activeBuildTarget;
            var settings = new ScriptCompilationSettings
            {
                target = target,
                group = BuildPipeline.GetBuildTargetGroup(target),
                extraScriptingDefines = new[] { ModStarter.Symbol }
            };
            if (PlayerBuildInterface.CompilePlayerScripts(settings, output).assemblies is not { Count: > 0 }) throw new InvalidOperationException("The code could not be compiled. The errors are listed in the console.");
        }

        static string Write(ModPackage mod, string scripts, string folder)
        {
            // The new version is complete before the old one is removed.
            var draft = Path.Combine(WorkFolder, mod.Manifest.Id);
            Directory.CreateDirectory(draft);
            foreach (var file in mod.Files.All.Where(IsForPlayers)) Copy(mod.Files.PathOf(file), Path.Combine(draft, file));
            foreach (var assembly in mod.ProjectAssemblies)
                foreach (var type in new[] { ".dll", ".pdb" }) Copy(Path.Combine(scripts, assembly + type), Path.Combine(draft, assembly + type));
            BuildBundle(mod, draft);
            var built = new ModPackage(draft);
            if (built.Problem != null) throw built.Problem;
            FileUtil.DeleteFileOrDirectory(folder);
            CopyFolder(draft, folder);
            return folder;
        }

        /// <summary>Code and assets of the project are replaced by the assembly and the bundle.</summary>
        static bool IsForPlayers(string file) =>
            !file.EndsWith(".meta") && !file.StartsWith(ModFiles.SourceFolder + "/", StringComparison.OrdinalIgnoreCase) && !file.StartsWith(ModFiles.BundleFolder + "/", StringComparison.OrdinalIgnoreCase);

        static void BuildBundle(ModPackage mod, string target)
        {
            var folder = $"{mod.Folder}/{ModFiles.BundleFolder}";
            if (!AssetDatabase.IsValidFolder(folder)) return;
            var assets = AssetDatabase.FindAssets("", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Where(path => !AssetDatabase.IsValidFolder(path)).Distinct().ToArray();
            if (assets.Length == 0) return;
            var work = Path.Combine(WorkFolder, "Bundles");
            Directory.CreateDirectory(work);
            var name = mod.Manifest.Id + ".bundle";
            var build = new AssetBundleBuild { assetBundleName = name, assetNames = assets };
            if (BuildPipeline.BuildAssetBundles(work, new[] { build }, BuildAssetBundleOptions.None, EditorUserBuildSettings.activeBuildTarget) == null)
                throw new InvalidOperationException("The assets could not be built. The errors are listed in the console.");
            Copy(Path.Combine(work, name), Path.Combine(target, name));
        }

        /// <summary>Packs a built mod in the file that players put in their folder.</summary>
        public static void Pack(string folder, string archive)
        {
            var mod = new ModPackage(folder);
            if (mod.Problem != null) throw mod.Problem;
            if (File.Exists(archive)) File.Delete(archive);
            using var zip = ZipFile.Open(archive, ZipArchiveMode.Create);
            foreach (var file in mod.Files.All) zip.CreateEntryFromFile(mod.Files.PathOf(file), $"{mod.Manifest.Id}/{file}", System.IO.Compression.CompressionLevel.Optimal);
        }

        /// <summary>Copies an example to the project, where it can be changed. The project compiles its code again.</summary>
        public static string Import(string example)
        {
            var target = $"{ProjectFolder}/{Path.GetFileName(example)}";
            if (Directory.Exists(target)) throw new InvalidOperationException($"{target} exists already.");
            foreach (var file in Directory.GetFiles(example, "*", SearchOption.AllDirectories))
                if (!IsCompiled(example, file)) Copy(file, Path.Combine(target, Path.GetRelativePath(example, file)));
            AssetDatabase.Refresh();
            return target;
        }

        static bool IsCompiled(string example, string file) =>
            Path.GetExtension(file) is ".dll" or ".pdb" && File.Exists(Path.Combine(example, ModFiles.SourceFolder, Path.GetFileNameWithoutExtension(file) + ".asmdef"));

        // ---------------------------------------------------------------- export

        /// <summary>Writes the guide, the examples and the models, pictures, sounds and names of the game to a folder.</summary>
        public static void Export(string folder)
        {
            var content = GameContent.Original;
            Directory.CreateDirectory(folder);
            foreach (var guide in guides) Copy(Path.Combine(GuideFolder, guide), Path.Combine(folder, guide));
            CopyFolder(ExampleFolder, Path.Combine(folder, "Examples"));
            foreach (var item in content.Items.Items)
            {
                GlbWriter.Write(item.Model, Path.Combine(folder, "Models", item.Key + ".glb"));
                CopyAsset(item.Icon, Path.Combine(folder, "Icons", item.Key));
            }
            foreach (var piece in content.Pieces.Pieces) GlbWriter.Write(piece.Prefab, Path.Combine(folder, "Models", "Pieces", piece.Key + ".glb"));
            foreach (var texture in content.Materials.SelectMany(MaterialPaint.TexturesOf).Select(entry => entry.texture).Distinct())
                CopyAsset(texture, Path.Combine(folder, "Textures", texture.name));
            foreach (var cue in content.Sounds)
                foreach (var clip in cue.Clips) CopyAsset(clip, Path.Combine(folder, "Sounds", cue.name, clip.name));
            WriteTexts(content, Path.Combine(folder, "Texts"));
            WriteNames(content, Path.Combine(folder, "Names.md"));
        }

        /// <summary>One file for each language, in the format that mods load.</summary>
        static void WriteTexts(GameContent content, string folder)
        {
            Directory.CreateDirectory(folder);
            var texts = JObject.Parse(content.Texts.text);
            var languages = texts["languages"].Select(language => (string)language).ToArray();
            for (var i = 0; i < languages.Length; i++)
                File.WriteAllText(Path.Combine(folder, languages[i] + ".json"), new JObject(texts["entries"].Select(entry => new JProperty((string)entry["key"], entry["text"][i]))).ToString());
        }

        /// <summary>Lists everything that code finds by its name.</summary>
        static void WriteNames(GameContent content, string file)
        {
            var names = new StringBuilder("# Names\n");
            void List(string title, IEnumerable<string> entries) => names.Append($"\n## {title}\n\n{string.Join("\n", entries.Select(entry => "- " + entry))}\n");
            List("Items", content.Items.Items.Select(item => $"`{item.Key}` – {item.DisplayName} ({item.GetType().Name})"));
            List("Map pieces", content.Pieces.Pieces.Select(piece => $"`{piece.Key}` – {Texts.Get("piece." + piece.Key)}"));
            List("Character clips", content.Clips.Names.Select(clip => $"`{clip}`"));
            List("Effects", content.Effects.Select(effect => $"`{effect.name}`"));
            List("Sounds", content.Sounds.Select(cue => $"`{cue.name}`"));
            List("Textures", content.Materials.SelectMany(MaterialPaint.TexturesOf).Select(entry => entry.texture.name).Distinct().Select(name => $"`{name}`"));
            File.WriteAllText(file, names.ToString());
        }

        static void CopyAsset(UnityEngine.Object asset, string target)
        {
            var path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path)) Copy(path, target + Path.GetExtension(path));
        }

        static void Copy(string source, string target)
        {
            if (!File.Exists(source)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(source, target, true);
        }

        static void CopyFolder(string source, string target)
        {
            if (!Directory.Exists(source)) return;
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories)) Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)));
        }
    }
}
