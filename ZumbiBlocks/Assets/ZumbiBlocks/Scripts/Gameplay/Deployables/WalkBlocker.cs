using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Upright box that walkers of the navigation mesh cannot enter. The mesh knows only the scenery of the city, so
    /// objects placed during a match hold the walkers back with this component.
    /// </summary>
    public sealed class WalkBlocker : MonoBehaviour
    {
        const float Gap = .001f;

        static readonly List<WalkBlocker> active = new();

        [SerializeField] internal Vector3 center;
        [SerializeField] internal Vector3 size = Vector3.one;

        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        /// <summary>
        /// Returns where a walker that moves between two points really arrives. It slides along the blockers in its way.
        /// A walker that is already inside a blocker is pushed out by no more than the given distance.
        /// </summary>
        public static Vector3 Constrain(Vector3 from, Vector3 to, float radius, float push)
        {
            foreach (var blocker in active) to = blocker.Stop(from, to, radius, push);
            // Sliding along one blocker can lead into its neighbour.
            if (active.Count > 1)
                foreach (var blocker in active) to = blocker.Stop(from, to, radius, push);
            return to;
        }

        Vector3 Stop(Vector3 from, Vector3 to, float radius, float push)
        {
            var start = transform.InverseTransformPoint(from) - center;
            var end = transform.InverseTransformPoint(to) - center;
            // Feet above the box pass over it. Feet far below it belong to another floor.
            if (Mathf.Abs(end.y + size.y / 2) > size.y) return to;
            var x = size.x / 2 + radius;
            var z = size.z / 2 + radius;
            var depthX = x - Mathf.Abs(start.x);
            var depthZ = z - Mathf.Abs(start.z);
            if (depthX > 0 && depthZ > 0)
            {
                if (depthX < depthZ) end.x = start.x + Side(start.x) * Mathf.Min(depthX + Gap, push);
                else end.z = start.z + Side(start.z) * Mathf.Min(depthZ + Gap, push);
            }
            else
            {
                var enterX = Entry(start.x, end.x, x, out var leaveX);
                var enterZ = Entry(start.z, end.z, z, out var leaveZ);
                if (Mathf.Max(enterX, enterZ) >= Mathf.Min(leaveX, leaveZ)) return to;
                // The side reached last is the one that stops the walker.
                if (enterX > enterZ) end.x = Side(start.x) * (x + Gap);
                else end.z = Side(start.z) * (z + Gap);
            }
            return transform.TransformPoint(end + center);
        }

        /// <summary>Part of a step, from 0 to 1, that one axis spends between the two faces of the box.</summary>
        static float Entry(float start, float end, float limit, out float leave)
        {
            var step = end - start;
            if (Mathf.Abs(step) < 1e-6f)
            {
                var between = Mathf.Abs(start) < limit;
                leave = between ? 1 : 0;
                return between ? -1 : 1;
            }
            var first = (-limit - start) / step;
            var second = (limit - start) / step;
            leave = Mathf.Min(1, Mathf.Max(first, second));
            return Mathf.Max(-1, Mathf.Min(first, second));
        }

        static float Side(float value) => value < 0 ? -1 : 1;
    }
}
