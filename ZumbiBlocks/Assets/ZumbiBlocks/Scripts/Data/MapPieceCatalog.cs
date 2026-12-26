using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    public enum PieceGroup { Buildings, Fences, Street, Nature, Objects, Mods }

    /// <summary>A model that maps are made of.</summary>
    [Serializable]
    public sealed class MapPiece
    {
        [field: SerializeField] public string Key { get; set; }
        [field: SerializeField] public PieceGroup Group { get; set; }
        [field: Tooltip("Object with its colliders and surfaces.")]
        [field: SerializeField] public GameObject Prefab { get; set; }
        [field: Tooltip("The model has parts that change with the colour set.")]
        [field: SerializeField] public bool CanPaint { get; set; }
        [field: Tooltip("Depth of the foundation, which the editor puts below the ground.")]
        [field: SerializeField] public float Sink { get; set; }

        [field: Tooltip("Part of the city that is no use anywhere else. The editor does not offer it.")]
        [field: SerializeField] public bool IsHidden { get; set; }

        /// <summary>Name given by a mod, or empty. The pieces of the game are named by a text.</summary>
        public string DisplayName { get; set; } = "";
        /// <summary>The model came from a file and still needs its colliders.</summary>
        public bool IsBare { get; set; }
        public bool IsSolid { get; set; } = true;
        public SurfaceKind Surface { get; set; }
    }

    /// <summary>Every model that maps can use, and the colour sets that repaint them.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Map Pieces")]
    public class MapPieceCatalog : ScriptableObject
    {
        [SerializeField] MapPiece[] pieces = Array.Empty<MapPiece>();
        [Tooltip("Colour sets of the models. The first one is the original.")]
        [SerializeField] Material[] paints = Array.Empty<Material>();
        [Tooltip("Material of plain blocks. Each colour gets a copy.")]
        [SerializeField] Material block;

        readonly Dictionary<string, MapPiece> byKey = new();

        public IReadOnlyList<MapPiece> Pieces => pieces;
        public IReadOnlyList<Material> Paints => paints;
        public Material Block => block;

        void OnEnable() => Refresh();

        /// <summary>Replaces the whole catalogue.</summary>
        public void Set(IEnumerable<MapPiece> all, IEnumerable<Material> colourSets, Material blocks)
        {
            (pieces, paints, block) = (all.ToArray(), colourSets.ToArray(), blocks);
            Refresh();
        }

        void Refresh()
        {
            byKey.Clear();
            foreach (var piece in pieces) byKey[piece.Key] = piece;
        }

        public void Add(MapPiece piece)
        {
            pieces = pieces.Append(piece).ToArray();
            byKey[piece.Key] = piece;
        }

        public MapPiece Find(string key) => string.IsNullOrEmpty(key) ? null : byKey.GetValueOrDefault(key);
    }
}
