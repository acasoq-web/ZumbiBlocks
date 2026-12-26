using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>What a surface is made of. Decides the particles and the sound of an impact.</summary>
    public enum SurfaceKind : byte { Default, Metal, Wood, Flesh }

    public enum MapObjectKind { Piece, Block, Light, Area }

    public enum BlockShape { Box, Ramp, Stairs, Cylinder }

    /// <summary>Where a lamp shines: to every side, or only forward.</summary>
    public enum LampShape { Point, Cone }

    /// <summary>How the light of a lamp changes.</summary>
    public enum LampEffect { Steady, Flicker, Pulse }

    /// <summary>What an area of a map is for.</summary>
    public enum AreaKind { Players, Zombies, Items, Supplies, Ladder }

    /// <summary>One thing of a map: a finished model, a plain block, a lamp or an area with a purpose.</summary>
    [Serializable]
    public sealed class MapObject
    {
        public const float DefaultRange = 10, DefaultStrength = 1.5f, DefaultCone = 60, DefaultSoftness = .4f;

        public MapObjectKind kind;
        public Vector3 position;
        /// <summary>Degrees around each axis.</summary>
        public Vector3 rotation;
        /// <summary>Metres for a block or an area, a multiple of the original size for a piece.</summary>
        public Vector3 size = Vector3.one;

        /// <summary>Name of the model in the catalogue.</summary>
        public string piece = "";
        /// <summary>Colour set of the model.</summary>
        public int paint;
        public BlockShape shape;
        public SurfaceKind surface;
        /// <summary>Colour of a block or of a lamp.</summary>
        public Color color = Color.white;
        /// <summary>Reach of a lamp in metres.</summary>
        public float range = DefaultRange;
        public float strength = DefaultStrength;
        /// <summary>The lamp only shines in the dark.</summary>
        public bool nightOnly;
        public LampShape light;
        /// <summary>Width of the light in degrees, when it is a cone.</summary>
        public float cone = DefaultCone;
        /// <summary>Part of the cone in which the light fades, from 0 to 1.</summary>
        public float softness = DefaultSoftness;
        public LampEffect effect;
        public AreaKind area;

        public Quaternion Rotation
        {
            get => Quaternion.Euler(rotation);
            set => rotation = value.eulerAngles;
        }

        /// <summary>Turning the object makes a difference.</summary>
        public bool HasDirection => kind != MapObjectKind.Light || light == LampShape.Cone;

        public MapObject Copy() => (MapObject)MemberwiseClone();

        public bool IsSame(MapObject other) =>
            other != null && kind == other.kind && position == other.position && rotation == other.rotation && size == other.size && piece == other.piece &&
            paint == other.paint && shape == other.shape && surface == other.surface && color == other.color && range == other.range &&
            strength == other.strength && nightOnly == other.nightOnly && light == other.light && cone == other.cone && softness == other.softness &&
            effect == other.effect && area == other.area;
    }

    /// <summary>A place to play in. Maps are built from this list when a match starts.</summary>
    public sealed class MapData
    {
        /// <summary>Largest distance from the centre. Positions of zombies are sent to the players within these limits.</summary>
        public const float Reach = 300;
        public const float Lowest = -50, Highest = 200;
        public const float Smallest = .01f, Largest = Reach * 2;
        public const int MostObjects = 5000;

        public string name = "";
        public string description = "";
        /// <summary>Time at the start of the match, from 0 to 24. Negative uses the time of the game.</summary>
        public float hour = -1;
        /// <summary>The time does not pass.</summary>
        public bool hourStays;
        public List<MapObject> objects = new();

        public bool HasArea(AreaKind area) => objects.Exists(entry => entry.kind == MapObjectKind.Area && entry.area == area);

        /// <summary>A match needs a place for the players and one for the zombies.</summary>
        public bool IsPlayable => HasArea(AreaKind.Players) && HasArea(AreaKind.Zombies);

        public static bool IsInside(Vector3 position) =>
            Mathf.Abs(position.x) <= Reach && Mathf.Abs(position.z) <= Reach && position.y >= Lowest && position.y <= Highest;

        public static Vector3 Limit(Vector3 position) =>
            new(Mathf.Clamp(position.x, -Reach, Reach), Mathf.Clamp(position.y, Lowest, Highest), Mathf.Clamp(position.z, -Reach, Reach));
    }
}
