using System;
using System.IO;
using System.Linq;
using Unity.VectorGraphics;
using Unity.VectorGraphics.Editor;
using UnityEditor;
using UnityEngine;

namespace ZumbiBlocks.Editor
{
    /// <summary>Applies the same import settings to every model, texture and sound of the project.</summary>
    public sealed class ArtImportRules : AssetPostprocessor
    {
        public const string Root = "Assets/ZumbiBlocks/";
        const string ArtRoot = Root + "Art/";

        static readonly string[] LoopingClips =
        {
            "Idle", "Walk", "Sprint", "Run", "Fall", "CPR", "Crouch", "Climb", "HandsBehindBack", "ArmsCrossed", "RPG_Aim",
        };

        /// <summary>Poses that move into place once and then stay still.</summary>
        static readonly string[] HeldPoses = { "Rifle_Idle", "Ladder_Idle" };

        const string PartClips = Root + "Editor/Content/PartClips.json";

#pragma warning disable 649
        [Serializable]
        class PartClipList
        {
            public PartClip[] clips;
        }

        /// <summary>Clip of the moving parts of a model, with its place on the timeline of the file.</summary>
        [Serializable]
        class PartClip
        {
            public string model, clip;
            public int first, last;
        }
#pragma warning restore 649

        public override uint GetVersion() => 8;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var importer = (ModelImporter)assetImporter;
            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.importVisibility = false;
            bool scenery = assetPath.Contains("/Buildings/") || assetPath.Contains("/Props/");
            // Maps are built while the game runs, which needs the triangles of their pieces.
            importer.isReadable = scenery;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;

            bool character = assetPath.Contains("/Characters/");
            bool clip = Path.GetFileName(assetPath).StartsWith("A_") || MechanismClips().Length > 0;
            importer.importAnimation = clip;
            importer.animationType = character || clip ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.generateSecondaryUV = false;
            importer.addCollider = false;
            // Scenery collides with its own triangles. Baking them during the build makes the city load faster.
            importer.SetPreBakeCollisionMesh(false, scenery);
            importer.preserveHierarchy = true;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            importer.animationRotationError = importer.animationPositionError = .1f;
        }

        PartClip[] MechanismClips()
        {
            context.DependsOnSourceAsset(PartClips);
            if (!File.Exists(PartClips)) return Array.Empty<PartClip>();
            string model = Path.GetFileNameWithoutExtension(assetPath);
            return JsonUtility.FromJson<PartClipList>(File.ReadAllText(PartClips)).clips.Where(clip => clip.model == model).ToArray();
        }

        /// <summary>
        /// Gives clips their short name and marks the repeating ones as loops. The timeline of a model with moving parts
        /// is cut into its clips.
        /// </summary>
        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(ArtRoot)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            var parts = MechanismClips();
            if (parts.Length > 0)
            {
                string take = clips[0].takeName;
                clips = parts.Select(part => new ModelImporterClipAnimation
                {
                    name = "A_" + part.model.Substring(3) + "_" + part.clip, takeName = take, firstFrame = part.first, lastFrame = part.last
                }).ToArray();
            }
            foreach (var clip in clips)
            {
                clip.name = clip.name.Split('|').Last();
                clip.loopTime = parts.Length == 0 && LoopingClips.Any(clip.name.Contains) && !clip.name.EndsWith("Exit") &&
                                !HeldPoses.Any(clip.name.EndsWith);
                clip.wrapMode = clip.loopTime ? WrapMode.Loop : WrapMode.ClampForever;
            }
            importer.clipAnimations = clips;
        }

        /// <summary>Models never create materials: they use the shared material with the same name.</summary>
        Material OnAssignMaterialModel(Material source, Renderer renderer)
        {
            if (!assetPath.StartsWith(ArtRoot)) return null;
            string path = ArtRoot + "Materials/" + source.name + ".mat";
            context.DependsOnArtifact(path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            if (assetPath.Contains("/Sky/"))
            {
                importer.textureShape = TextureImporterShape.TextureCube;
                importer.generateCubemap = TextureImporterGenerateCubemap.FullCubemap;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                return;
            }
            if (assetPath.Contains("/UI/"))
            {
                importer.textureType = TextureImporterType.GUI;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                if (name.StartsWith("UI_Flag_")) importer.maxTextureSize = 128;
                return;
            }
            bool palette = name.StartsWith("T_Palette");
            bool sheet = name is "T_Player" or "T_Zombie";
            importer.alphaIsTransparency = !palette && !sheet;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.textureCompression = palette || sheet
                ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            // Palette cells and character sheets must not bleed into their neighbours.
            if (palette || sheet)
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
            }
        }

        /// <summary>Drawings of the interface become vector images with smooth edges.</summary>
        void OnPreprocessAsset()
        {
            if (!assetPath.StartsWith(Root) || assetImporter is not SVGImporter importer) return;
            importer.SvgType = SVGType.VectorImage;
            importer.TessellationMode = TessellationMode.AntialiasedArcEncodings;
            importer.ViewportOptions = ViewportOptions.PreserveViewport;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = true;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.ADPCM;
            importer.defaultSampleSettings = settings;
        }
    }
}
