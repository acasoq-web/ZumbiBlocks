using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// Loads the assemblies of mods. They stay in the memory until the game closes, so a mod that is turned on again uses the
    /// same ones. The files themselves are not kept open. When one is replaced, its new version is loaded beside the old one.
    /// </summary>
    static class ModLoader
    {
        const string Pattern = ".dll";

        sealed class Loaded
        {
            public Assembly assembly;
            public string hash;
        }

        static readonly Dictionary<string, Loaded> loaded = new(StringComparer.OrdinalIgnoreCase);
        static readonly List<ModPackage> known = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            known.Clear();
            AppDomain.CurrentDomain.AssemblyResolve -= Resolve;
            AppDomain.CurrentDomain.AssemblyResolve += Resolve;
        }

        /// <summary>The folder of the source holds copies made by the compiler, which do not count.</summary>
        public static IEnumerable<string> AssembliesIn(ModPackage mod) => mod.Files.All.Where(path =>
            path.EndsWith(Pattern, StringComparison.OrdinalIgnoreCase) && !path.StartsWith(ModFiles.SourceFolder + "/", StringComparison.OrdinalIgnoreCase));

        /// <summary>Loads the code of a mod and returns its assemblies.</summary>
        public static List<Assembly> Load(ModPackage mod)
        {
            if (!known.Contains(mod)) known.Add(mod);
#if UNITY_EDITOR
            // Mods inside the project are compiled by the editor together with it.
            if (mod.ProjectAssemblies.Count > 0) return mod.ProjectAssemblies.Select(FindByName).Where(assembly => assembly != null).ToList();
#endif
            var result = new List<Assembly>();
            foreach (var path in AssembliesIn(mod))
                if (Load(mod, path) is { } assembly) result.Add(assembly);
            return result;
        }

        public static void Forget(ModPackage mod) => known.Remove(mod);

        /// <summary>Loads one file. Returns null for libraries that are not written for .NET and for those that the game already has.</summary>
        static Assembly Load(ModPackage mod, string path)
        {
            string name;
            try
            {
                name = AssemblyName.GetAssemblyName(mod.Files.PathOf(path)).Name;
            }
            catch (BadImageFormatException)
            {
                return null;
            }
            var bytes = mod.Files.Bytes(path);
            var hash = ModList.Short(ModList.Hash(bytes));
            if (loaded.TryGetValue(name, out var earlier))
            {
                if (earlier.hash == hash) return earlier.assembly;
            }
            else if (FindByName(name) != null) return null;
            var symbols = Path.ChangeExtension(path, ".pdb");
            var assembly = mod.Files.Has(symbols) ? Assembly.Load(bytes, mod.Files.Bytes(symbols)) : Assembly.Load(bytes);
            loaded[name] = new Loaded { assembly = assembly, hash = hash };
            RunStartMethods(assembly);
            return assembly;
        }

        static Assembly FindByName(string name) => Array.Find(AppDomain.CurrentDomain.GetAssemblies(), assembly => assembly.GetName().Name == name);

        /// <summary>An assembly of a mod needs another one, which can be in the same mod or in one that is loaded before it.</summary>
        static Assembly Resolve(object sender, ResolveEventArgs request)
        {
            var name = new AssemblyName(request.Name).Name;
            if (loaded.TryGetValue(name, out var earlier)) return earlier.assembly;
            foreach (var mod in known)
                foreach (var path in AssembliesIn(mod))
                    if (Path.GetFileNameWithoutExtension(path).Equals(name, StringComparison.OrdinalIgnoreCase)) return Load(mod, path);
            return null;
        }

        /// <summary>The engine only runs these methods in the assemblies that it was built with.</summary>
        static void RunStartMethods(Assembly assembly)
        {
            var methods = TypesOf(assembly).SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Where(method => method.IsDefined(typeof(RuntimeInitializeOnLoadMethodAttribute)) && method.GetParameters().Length == 0 && !method.ContainsGenericParameters);
            foreach (var method in methods) method.Invoke(null, null);
        }

        public static Type[] TypesOf(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException problem)
            {
                // The first cause tells which part of the game or which library is missing.
                throw problem.LoaderExceptions.FirstOrDefault(cause => cause != null) ?? problem;
            }
        }
    }
}
