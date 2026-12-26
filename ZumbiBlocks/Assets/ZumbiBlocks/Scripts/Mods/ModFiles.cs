using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// The folder of one mod. Paths start inside this folder and use forward slashes. Pictures, sounds and models are loaded
    /// once and freed when the mod is turned off.
    /// </summary>
    public sealed class ModFiles
    {
        /// <summary>Folder with the code of a mod and the one with the assets of its bundle. The game does not need them.</summary>
        internal const string SourceFolder = "Source", BundleFolder = "Bundle";
        const string BundleType = ".bundle";
        /// <summary>Kinds of file that make no difference to the match.</summary>
        static readonly string[] notes = { ".md", ".txt", ".pdb", ".meta" };

        readonly Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Texture2D> pictures = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Sound> sounds = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, GameObject> models = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, AssetBundle> bundles = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<(GameObject, Texture2D), GameObject> painted = new();
        readonly List<Object> owned = new();
        Transform shelf;
        /// <summary>Increases when everything is freed, so that a sound that was still loading is not kept.</summary>
        int age;

        sealed class Sound
        {
            public AudioClip clip;
            public Action<AudioClip> ready;
        }

        public string Folder { get; }

        /// <summary>Every file of the mod, in a fixed order.</summary>
        public IReadOnlyList<string> All { get; }

        internal ModFiles(string folder)
        {
            Folder = folder;
            var root = Path.GetFullPath(folder).TrimEnd('\\', '/');
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
                files[file.FullName[(root.Length + 1)..].Replace('\\', '/')] = file.FullName;
            All = files.Keys.OrderBy(path => path.ToLowerInvariant(), StringComparer.Ordinal).ToArray();
        }

        /// <summary>Fingerprint of all files that matter in a match.</summary>
        internal string ComputeHash(params string[] ignored)
        {
            using var sha = SHA256.Create();
            using (var stream = new CryptoStream(Stream.Null, sha, CryptoStreamMode.Write))
                foreach (var path in All)
                {
                    if (ignored.Contains(path, StringComparer.OrdinalIgnoreCase) || notes.Contains(Path.GetExtension(path).ToLowerInvariant())) continue;
                    if (path.StartsWith(SourceFolder + "/", StringComparison.OrdinalIgnoreCase)) continue;
                    using var file = File.OpenRead(files[path]);
                    var header = Encoding.UTF8.GetBytes($"{path.ToLowerInvariant()}\n{file.Length}\n");
                    stream.Write(header, 0, header.Length);
                    file.CopyTo(stream);
                }
            return ModList.Short(sha.Hash);
        }

        // ---------------------------------------------------------------- plain files

        public bool Has(string path) => files.ContainsKey(path);

        /// <summary>Place of a file on this computer.</summary>
        public string PathOf(string path) => files.TryGetValue(path, out var file) ? file : throw ContentException.In(path, "file.error.missing");

        public byte[] Bytes(string path) => File.ReadAllBytes(PathOf(path));

        public string Text(string path) => File.ReadAllText(PathOf(path));

        T Own<T>(T asset) where T : Object
        {
            asset.hideFlags = HideFlags.DontSave;
            owned.Add(asset);
            return asset;
        }

        // ---------------------------------------------------------------- pictures

        /// <param name="crisp">Pixels keep hard edges, like in the pictures of the models of the game.</param>
        public Texture2D Picture(string path, bool crisp = false) =>
            pictures.TryGetValue(path, out var known) ? known : pictures[path] = Own(PictureFile.Decode(Bytes(path), path, crisp));

        /// <summary>Empty picture that is drawn later.</summary>
        internal Texture2D Canvas(string name, int width, int height)
        {
            var picture = Own(new Texture2D(width, height, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp });
            picture.SetPixels32(new Color32[width * height]);
            picture.Apply();
            return picture;
        }

        // ---------------------------------------------------------------- sounds

        /// <summary>
        /// Loads a sound (.wav, .ogg or .mp3) without stopping the game. The action receives it as soon as it can be played.
        /// </summary>
        public void LoadSound(string path, Action<AudioClip> ready)
        {
            if (sounds.TryGetValue(path, out var known))
            {
                if (known.clip != null) ready(known.clip);
                else known.ready += ready;
                return;
            }
            var type = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".ogg" => AudioType.OGGVORBIS,
                ".wav" => AudioType.WAV,
                ".mp3" => AudioType.MPEG,
                _ => throw ContentException.In(path, "file.error.sound")
            };
            var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(PathOf(path)).AbsoluteUri, type);
            var sound = sounds[path] = new Sound { ready = ready };
            var requested = age;
            request.SendWebRequest().completed += _ =>
            {
                using (request)
                {
                    var clip = request.result == UnityWebRequest.Result.Success ? DownloadHandlerAudioClip.GetContent(request) : null;
                    if (clip == null || clip.samples == 0)
                    {
                        Debug.LogWarning($"The sound {PathOf(path)} could not be loaded: {request.error}");
                        return;
                    }
                    if (requested != age)
                    {
                        AssetCleaner.Remove(clip);
                        return;
                    }
                    clip.name = Path.GetFileNameWithoutExtension(path);
                    sound.clip = Own(clip);
                    sound.ready(clip);
                    sound.ready = null;
                }
            };
        }

        // ---------------------------------------------------------------- models

        /// <summary>Inactive parent of the models. Copies of them become active because the models themselves are.</summary>
        Transform Shelf
        {
            get
            {
                if (shelf != null) return shelf;
                var holder = new GameObject("Models of " + Path.GetFileName(Folder)) { hideFlags = HideFlags.HideAndDontSave };
                holder.SetActive(false);
                if (Application.isPlaying) Object.DontDestroyOnLoad(holder);
                return shelf = holder.transform;
            }
        }

        /// <summary>
        /// Loads a model from a binary glTF file (.glb). It is a template: use it for an item or a piece, or make copies of it
        /// with Instantiate.
        /// </summary>
        public GameObject Model(string path)
        {
            if (models.TryGetValue(path, out var model)) return model;
            var file = new GlbFile(path, Bytes(path), bytes => Own(PictureFile.Decode(bytes, path)));
            model = new GlbModel(file, GameContent.Original.Materials, asset => Own(asset)).Create(Shelf);
            model.name = Path.GetFileNameWithoutExtension(path);
            return models[path] = model;
        }

        /// <summary>
        /// Makes a model from one object of another one. It keeps its size and direction, and its own origin becomes the origin
        /// of the new model.
        /// </summary>
        public GameObject Part(GameObject model, string name)
        {
            var source = Array.Find(model.GetComponentsInChildren<Transform>(true), child => child.name == name) ?? throw ContentException.In(model.name, "file.error.part", name);
            var single = new GameObject(name);
            single.transform.SetParent(Shelf, false);
            var copy = Object.Instantiate(source.gameObject, single.transform).transform;
            copy.name = source.name;
            copy.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Inverse(model.transform.rotation) * source.rotation);
            copy.localScale = source.lossyScale;
            return single;
        }

        /// <summary>Copy of a model or prefab that is never active itself, so that components can be added before it is used.</summary>
        public GameObject Template(GameObject source, string name)
        {
            var copy = Object.Instantiate(source, Shelf);
            copy.name = name;
            return copy;
        }

        /// <summary>Copy of a model that shows another picture on its surfaces.</summary>
        public GameObject Paint(GameObject model, Texture2D picture)
        {
            if (model == null) return null;
            if (painted.TryGetValue((model, picture), out var known)) return known;
            var copy = Template(model, model.name);
            var materials = new Dictionary<Material, Material>();
            foreach (var part in copy.GetComponentsInChildren<Renderer>(true))
            {
                var shared = part.sharedMaterials;
                for (var i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null || shared[i].mainTexture == null) continue;
                    if (!materials.TryGetValue(shared[i], out var material))
                    {
                        material = Own(new Material(shared[i]) { name = shared[i].name });
                        material.mainTexture = picture;
                        materials[shared[i]] = material;
                    }
                    shared[i] = material;
                }
                part.sharedMaterials = shared;
            }
            return painted[(model, picture)] = copy;
        }

        // ---------------------------------------------------------------- bundles

        /// <summary>
        /// Finds an asset made with the Unity editor: a prefab, a material, a shader, an animation, a scene and so on. The mod kit
        /// puts everything from the folder "Bundle" of a mod in a file that this method searches.
        /// </summary>
        public T Asset<T>(string name) where T : Object
        {
#if UNITY_EDITOR
            // Mods inside the project use their assets directly.
            foreach (var path in All.Where(path => path.StartsWith(BundleFolder + "/") && !path.EndsWith(".meta") && Path.GetFileNameWithoutExtension(path) == name))
                if (UnityEditor.AssetDatabase.LoadAssetAtPath<T>(Folder.Replace('\\', '/') + "/" + path) is { } direct && direct != null) return direct;
#endif
            foreach (var path in All.Where(path => path.EndsWith(BundleType, StringComparison.OrdinalIgnoreCase)))
                if (Bundle(path).LoadAsset<T>(name) is { } asset && asset != null) return asset;
            throw ContentException.In(name, "file.error.missing");
        }

        /// <summary>Opens an asset bundle of the mod.</summary>
        public AssetBundle Bundle(string path)
        {
            if (bundles.TryGetValue(path, out var known) && known != null) return known;
            var bundle = AssetBundle.LoadFromFile(PathOf(path));
            return bundle != null ? bundles[path] = bundle : throw ContentException.In(path, "file.error.bundle");
        }

        /// <summary>Frees the memory. Nothing may use the assets of this mod afterwards.</summary>
        internal void Release()
        {
            age++;
            foreach (var asset in owned) AssetCleaner.Remove(asset);
            if (shelf != null) AssetCleaner.Remove(shelf.gameObject);
            foreach (var bundle in bundles.Values.Where(bundle => bundle != null)) bundle.Unload(true);
            shelf = null;
            owned.Clear();
            pictures.Clear();
            sounds.Clear();
            models.Clear();
            painted.Clear();
            bundles.Clear();
        }
    }
}
