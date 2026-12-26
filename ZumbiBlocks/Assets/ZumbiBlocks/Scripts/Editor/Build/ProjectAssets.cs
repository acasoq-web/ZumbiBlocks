using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ZumbiBlocks.Editor
{
    /// <summary>Finds and saves the assets used by the content builders.</summary>
    static class ProjectAssets
    {
        public const string Root = ArtImportRules.Root;

        /// <summary>Loads the only model with the given file name.</summary>
        public static GameObject Model(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var path = AssetDatabase.FindAssets(name + " t:Model", new[] { Root + "Art" }).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(file => Path.GetFileNameWithoutExtension(file) == name);
            return path != null
                ? AssetDatabase.LoadAssetAtPath<GameObject>(path)
                : throw new FileNotFoundException($"There is no model named '{name}'.");
        }

        public static AnimationClip Clip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return AssetDatabase.FindAssets(name + " t:AnimationClip", new[] { Root + "Art" }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>().FirstOrDefault(clip => clip.name == name)
                ?? throw new FileNotFoundException($"There is no clip named '{name}'.");
        }

        public static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(Root + path);
            return asset != null ? asset : throw new FileNotFoundException(Root + path);
        }

        /// <summary>Loads a data asset, or creates it when it does not exist yet.</summary>
        public static T Data<T>(string path) where T : ScriptableObject => Asset<T>("Data/" + path);

        /// <summary>Same as Data, for assets in any other folder.</summary>
        public static T Asset<T>(string path) where T : ScriptableObject
        {
            var full = Root + path + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(full);
            if (asset != null) return asset;
            CreateFolder(Path.GetDirectoryName(full));
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, full);
            return asset;
        }

        /// <summary>Stores an object as a prefab and removes it from the scene. An existing prefab keeps its references.</summary>
        public static GameObject SavePrefab(GameObject instance, string path)
        {
            var full = Root + "Prefabs/" + path + ".prefab";
            CreateFolder(Path.GetDirectoryName(full));
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, full);
            Object.DestroyImmediate(instance);
            return prefab;
        }

        public static void CreateFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path);
            CreateFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static GameObject Place(GameObject model, Transform parent)
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            copy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            return copy;
        }
    }
}
