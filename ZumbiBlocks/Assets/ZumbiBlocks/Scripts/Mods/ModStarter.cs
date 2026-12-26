using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>Creates small working mods, which their authors then change step by step.</summary>
    public static class ModStarter
    {
        /// <summary>Leaves room for the number of a copy.</summary>
        const int LongestId = 36;
        /// <summary>Symbol that is only defined when the mod kit compiles mods, so that the game never contains them.</summary>
        public const string Symbol = "ZUMBIBLOCKS_MODS";

        static readonly string[] references =
        {
            "ZumbiBlocks.Core", "ZumbiBlocks.Data", "ZumbiBlocks.Maps", "ZumbiBlocks.Mods", "ZumbiBlocks.Gameplay", "ZumbiBlocks.UI",
            "Unity.Netcode.Runtime", "Unity.Collections", "Unity.InputSystem", "Unity.RenderPipelines.Core.Runtime", "Unity.RenderPipelines.Universal.Runtime"
        };

        /// <summary>Makes an identifier from any name.</summary>
        public static string IdFrom(string name)
        {
            var id = MapLibrary.FileNameFrom(name);
            if (id.Length > LongestId) id = id[..LongestId].Trim('-');
            return id.Length < 3 ? "my-mod" : id;
        }

        /// <summary>Name for the class and the assembly of a mod.</summary>
        public static string ClassFrom(string id)
        {
            var name = string.Concat(id.Split('-', '_').Where(word => word.Length > 0).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
            return char.IsDigit(name[0]) ? "Mod" + name : name;
        }

        /// <summary>
        /// Writes a mod with a new weapon in a new folder and returns its path. A mod outside of a Unity project gets a project
        /// for the .NET tools in place of an assembly definition.
        /// </summary>
        public static string Create(string root, string name, string author, bool inUnity)
        {
            var id = IdFrom(name);
            var folder = Path.Combine(root, id);
            for (var number = 2; Directory.Exists(folder); number++) folder = Path.Combine(root, $"{id}-{number}");
            // Every copy gets its own identifier, otherwise only one of them would be used.
            id = Path.GetFileName(folder);
            var title = ClassFrom(id);
            Write(Path.Combine(folder, ModManifest.FileName), new JObject
            {
                ["id"] = id,
                ["name"] = name,
                ["version"] = "1.0",
                ["author"] = author,
                ["description"] = ""
            }.ToString(Formatting.Indented));
            var source = Path.Combine(folder, ModFiles.SourceFolder);
            Write(Path.Combine(source, title + ".cs"), Code(title));
            if (inUnity) Write(Path.Combine(source, title + ".asmdef"), Definition(title));
            else Write(Path.Combine(source, title + ".csproj"), Project(title));
            return folder;
        }

        static void Write(string file, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, text.Replace("\r\n", "\n").TrimEnd() + "\n", new UTF8Encoding(false));
        }

        static string Code(string title) => $@"using HarmonyLib;
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

namespace {title}
{{
    /// <summary>The game creates this class when the mod is turned on.</summary>
    public class {title}Mod : Mod
    {{
        /// <summary>Adds things to the game or changes the ones it has.</summary>
        public override void OnContent(ModContent content)
        {{
            var gun = content.AddItem<FirearmDefinition>(""MyPistol"", ""Glock"");
            gun.DisplayName = ""My Pistol"";
            gun.Price = 100;
            gun.Damage = 90;
        }}

        /// <summary>Listens to what happens in a match.</summary>
        public override void OnLoad() => GameEvents.WaveStarted += OnWave;

        /// <summary>Everything that was started in OnLoad ends here.</summary>
        public override void OnUnload() => GameEvents.WaveStarted -= OnWave;

        void OnWave(int wave) => Debug.Log($""Wave {{wave}} started"");
    }}

    /// <summary>Changes a method of the game: players take half of the damage.</summary>
    [HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.TakeDamage))]
    static class HalfDamage
    {{
        static void Prefix(ref float amount) => amount /= 2;
    }}
}}
";

        static string Definition(string title) => new JObject
        {
            ["name"] = title,
            ["rootNamespace"] = title,
            ["references"] = new JArray(references),
            ["overrideReferences"] = true,
            ["precompiledReferences"] = new JArray("0Harmony.dll", "Newtonsoft.Json.dll"),
            ["autoReferenced"] = false,
            ["defineConstraints"] = new JArray($"UNITY_EDITOR || {Symbol}")
        }.ToString(Formatting.Indented);

        /// <summary>The project uses the libraries of the installed game, so nothing else has to be downloaded.</summary>
        static string Project(string title) => $@"<!-- Compile with ""dotnet build"" in this folder. The result goes to the folder of the mod. -->
<Project Sdk=""Microsoft.NET.Sdk"">
  <PropertyGroup>
    <GameFolder>{Application.dataPath}/Managed</GameFolder>
    <AssemblyName>{title}</AssemblyName>
    <TargetFramework>netstandard2.1</TargetFramework>
    <LangVersion>latest</LangVersion>
    <OutputPath>..</OutputPath>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
    <GenerateDependencyFile>false</GenerateDependencyFile>
    <GenerateTargetFrameworkAttribute>false</GenerateTargetFrameworkAttribute>
    <NoStdLib>true</NoStdLib>
    <!-- The libraries of the game know each other in different versions, which makes no difference. -->
    <MSBuildWarningsAsMessages>MSB3277</MSBuildWarningsAsMessages>
  </PropertyGroup>
  <ItemGroup>
    <Reference Include=""$(GameFolder)/*.dll"" Private=""false"" />
  </ItemGroup>
</Project>
";
    }
}
