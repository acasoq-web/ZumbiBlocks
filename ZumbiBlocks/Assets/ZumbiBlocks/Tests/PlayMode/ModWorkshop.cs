using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ZumbiBlocks.Tests
{
    /// <summary>A temporary folder of mods. Their code is compiled in the same way as outside of the editor.</summary>
    public sealed class ModWorkshop : IDisposable
    {
        static readonly string[] libraries = { "mscorlib", "netstandard", "System", "Unity", "ZumbiBlocks.", "0Harmony", "Newtonsoft." };
        static string references;

        public string Root { get; } = Path.Combine(Application.temporaryCachePath, "Mods-" + Guid.NewGuid().ToString("N"));
        public string Mods => Path.Combine(Root, "mods");
        public string Cache => Path.Combine(Root, "cache");

        public ModWorkshop() => Directory.CreateDirectory(Mods);

        public void Dispose() => Directory.Delete(Root, true);

        /// <summary>Writes the files of a mod. A manifest is added when there is none.</summary>
        public string Write(string id, params (string path, string text)[] files)
        {
            var folder = Path.Combine(Mods, id);
            foreach (var (path, text) in files.Prepend(("mod.json", $"{{ \"id\": \"{id}\", \"name\": \"Test\", \"version\": \"2\" }}")))
            {
                var file = Path.Combine(folder, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, text);
            }
            return folder;
        }

        /// <summary>Writes a mod with one class that derives from Mod and has the given members.</summary>
        public string WriteCode(string id, string members, string manifest = "", string more = "")
        {
            var folder = Write(id, ("mod.json", $"{{ \"id\": \"{id}\", \"name\": \"{id}\", \"version\": \"3\"{manifest} }}"));
            Compile(Path.Combine(folder, id + ".dll"), "using System; using System.Linq; using HarmonyLib; using UnityEngine; using ZumbiBlocks.Core; using ZumbiBlocks.Data; using ZumbiBlocks.Gameplay; using ZumbiBlocks.Mods;"
                + $"public class TestMod : Mod {{ {members} }} {more}");
            return folder;
        }

        /// <summary>Copies an example that comes with the project.</summary>
        public string CopyExample(string id)
        {
            var source = Path.Combine("ModExamples", id);
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(Mods, id, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target);
            }
            return Path.Combine(Mods, id);
        }

        /// <summary>Compiles code with the compiler of the editor.</summary>
        public static void Compile(string target, params string[] sources)
        {
            var work = Path.Combine(Application.temporaryCachePath, "Compile-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            var arguments = new StringBuilder($"-nologo -noconfig -nostdlib+ -langversion:latest -t:library -out:\"{Path.GetFullPath(target)}\"\n");
            references ??= string.Join("\n", AppDomain.CurrentDomain.GetAssemblies().Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
                .Where(assembly => libraries.Any(assembly.GetName().Name.StartsWith)).Select(assembly => $"-r:\"{assembly.Location}\""));
            arguments.Append(references);
            for (var i = 0; i < sources.Length; i++)
            {
                var file = Path.Combine(work, i + ".cs");
                File.WriteAllText(file, sources[i]);
                arguments.Append($"\n\"{file}\"");
            }
            var response = Path.Combine(work, "arguments.rsp");
            File.WriteAllText(response, arguments.ToString());
            var tools = Path.Combine(EditorApplication.applicationContentsPath, "DotNetSdk");
            var compiler = Directory.GetFiles(Path.Combine(tools, "sdk"), "csc.dll", SearchOption.AllDirectories)[0];
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(tools, "dotnet"), $"\"{compiler}\" \"@{response}\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Directory.Delete(work, true);
            Assert.AreEqual(0, process.ExitCode, output);
        }
    }
}
