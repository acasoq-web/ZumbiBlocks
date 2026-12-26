using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Directions of the projectiles of one shot. The same seed gives the same pattern on every machine.</summary>
    public static class ShotPattern
    {
        public static Vector3 Direction(Vector3 forward, float spread, ushort seed, int pellet)
        {
            var state = (uint)(seed * 7919 + pellet * 104729 + 1);
            var roll = Next(ref state) * 360;
            var angle = (Next(ref state) * 2 - 1) * spread;
            var side = Vector3.Cross(forward, Mathf.Abs(forward.y) > .99f ? Vector3.right : Vector3.up);
            return Quaternion.AngleAxis(roll, forward) * (Quaternion.AngleAxis(angle, side) * forward);
        }

        static float Next(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            state *= 2654435769;
            return (state >> 8) / 16777216f;
        }
    }
}
