using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ZumbiBlocks.Editor
{
    /// <summary>Creates or refreshes every shared material of the project.</summary>
    public static class MaterialLibrary
    {
        const string Folder = ArtImportRules.Root + "Art/Materials/";
        const string Textures = ArtImportRules.Root + "Art/Textures/";

        /// <summary>Colours per side of the palette texture.</summary>
        public const int PaletteSide = 16;

        /// <summary>Colour sets of the scenery: textures with the same places and other colours. The first one is the original.</summary>
        static readonly string[] PaletteSets = { "Palette", "Palette_B", "Palette_C", "Palette_D", "Palette_E", "Palette_F" };

        public static int PaletteSetCount => PaletteSets.Length;

        public static Material PaletteSet(int set) => Load("M_" + PaletteSets[set]);

        /// <summary>Every shared material, ordered by name.</summary>
        public static Material[] All() => AssetDatabase.FindAssets("t:Material", new[] { Folder.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(path => path, System.StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();

        public static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat");
        static Texture Map(string name) => AssetDatabase.LoadAssetAtPath<Texture>(Textures + name + ".png");

        [MenuItem("ZumbiBlocks/Build/Materials")]
        public static void Build()
        {
            MakeTransparent(Lit("M_PaletteGlass", "T_Palette", Color.white));
            Lit("M_PaletteEmissive", "T_Palette", Color.white).SetFloat("_Glow", 1);
            Lit("M_FireAxeHandle", "T_FireAxeHandle", Color.white);
            Shiny(Lit("M_FireAxeHead", "T_FireAxeHead", Grey(.82f)), null, Grey(.86f), .078f);
            Lit("M_BarricadeWood", "T_BarricadeWood", Color.white);
            Shiny(Lit("M_Crowbar", "T_Crowbar", Grey(.8f)), null, Color.white, .09f);
            Cutout(Lit("M_AmmoLabel", "T_AmmoLabel", Color.white));
            Cutout(Lit("M_SignStop", "T_SignStop", Color.white));
            Cutout(Lit("M_SignTurn", "T_SignTurn", Color.white));
            var leaves = Lit("M_Leaves", "T_Leaves", new Color(.201f, .537f, .174f));
            Cutout(leaves);
            leaves.SetFloat("_Cull", (float)CullMode.Off);
            Lit("M_FacialHair", null, new Color(.265f, .137f, 0));
            foreach (var name in new[] { "Player", "Zombie" })
            {
                var material = Get("M_" + name, "ZumbiBlocks/Character");
                material.SetTexture("_BaseMap", Map("T_" + name));
                EditorUtility.SetDirty(material);
            }
            Ghost("M_PlacementValid", new Color(0, 1, .007f, .49f));
            Ghost("M_PlacementBlocked", new Color(1, 0, 0, .54f));
            Particle("M_Fx_Block", null, Color.white, false);
            Particle("M_Fx_Smoke", "T_Smoke", Color.white, true);
            Particle("M_Fx_Fire", "T_Fire", new Color(2, 2, 2, 2), true);
            Particle("M_Fx_Spark", "T_Spark", new Color(2, .89f, .37f, 1.8f), true);
            Particle("M_Fx_Glow", "T_Glow", Color.white, true);
            Particle("M_Fx_Tracer", "T_Halo", new Color(1, .93f, .7f, .8f), true);
            var signal = Get("M_Fx_SignalFlare", "ZumbiBlocks/Screen Flare");
            signal.SetTexture("_BaseMap", Map("T_ScreenFlare"));
            signal.SetColor("_BaseColor", new Color(.665f, 0, 0));
            signal.SetFloat("_Brightness", .4f);
            EditorUtility.SetDirty(signal);
            var sky = Get("M_Sky", "ZumbiBlocks/Sky Blend");
            sky.SetTexture("_Night", AssetDatabase.LoadAssetAtPath<Cubemap>(ArtImportRules.Root + "Art/Sky/T_Sky_Night.png"));
            sky.SetTexture("_Day", AssetDatabase.LoadAssetAtPath<Cubemap>(ArtImportRules.Root + "Art/Sky/T_Sky_Day.png"));
            EditorUtility.SetDirty(sky);
            BuildForMaps();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Colours of the scenery, water, plain blocks, and the marks that the map editor draws over the scene.</summary>
        public static void BuildForMaps()
        {
            foreach (var name in PaletteSets)
            {
                var palette = Lit("M_" + name, "T_" + name, Color.white);
                Shiny(palette, "T_" + name + "_Shine", Color.white, 1);
                AssetDatabase.SaveAssetIfDirty(palette);
            }
            AssetDatabase.SaveAssetIfDirty(Get("M_Water", "ZumbiBlocks/Water"));
            var block = Lit("M_Block", null, Color.white);
            Overlay("M_Overlay", CompareFunction.LessEqual, 0);
            Overlay("M_OverlayTop", CompareFunction.Always, .5f);
            AssetDatabase.SaveAssetIfDirty(block);
        }

        /// <summary>Flat transparent colour. It can be drawn in front of everything.</summary>
        static void Overlay(string name, CompareFunction test, float shade)
        {
            var material = Get(name, "ZumbiBlocks/Overlay");
            material.SetFloat("_ZTest", (float)test);
            material.SetFloat("_Shade", shade);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        static Color Grey(float value) => new(value, value, value);

        static Material Get(string name, string shader)
        {
            var material = Load(name);
            if (material == null)
            {
                material = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(material, Folder + name + ".mat");
            }
            else
            {
                // Starts from a fresh copy, so that nothing of an earlier version stays behind.
                var fresh = new Material(Shader.Find(shader)) { name = name };
                EditorUtility.CopySerialized(fresh, material);
                Object.DestroyImmediate(fresh);
            }
            material.enableInstancing = true;
            return material;
        }

        static Material Lit(string name, string texture, Color color)
        {
            var material = Get(name, "ZumbiBlocks/Surface");
            if (texture != null) material.SetTexture("_BaseMap", Map(texture));
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Adds highlights. The map holds a different colour and sharpness for each part of the texture.</summary>
        static void Shiny(Material material, string map, Color color, float sharpness)
        {
            if (map != null) material.SetTexture("_ShineMap", Map(map));
            color.a = sharpness;
            material.SetColor("_ShineColor", color);
        }

        static void Cutout(Material material)
        {
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", .5f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }

        static void MakeTransparent(Material material, bool additive = false)
        {
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", additive ? 2 : 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
        }

        static void Ghost(string name, Color color)
        {
            var material = Get(name, "Universal Render Pipeline/Unlit");
            material.SetColor("_BaseColor", color);
            MakeTransparent(material);
            EditorUtility.SetDirty(material);
        }

        static void Particle(string name, string texture, Color color, bool additive)
        {
            var material = Get(name, "Universal Render Pipeline/Particles/Unlit");
            if (texture != null) material.SetTexture("_BaseMap", Map(texture));
            material.SetColor("_BaseColor", color);
            MakeTransparent(material, additive);
            EditorUtility.SetDirty(material);
        }
    }
}
