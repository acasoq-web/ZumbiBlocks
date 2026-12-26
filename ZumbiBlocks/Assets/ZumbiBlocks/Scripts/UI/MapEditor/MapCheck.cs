using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    /// <summary>Something that would go wrong in a match on the map.</summary>
    sealed class MapProblem
    {
        public string Key { get; }
        /// <summary>The map cannot be played at all.</summary>
        public bool IsFatal { get; }
        /// <summary>Objects that the problem is about.</summary>
        public int[] Ids { get; }

        public MapProblem(string key, bool isFatal, params int[] ids) => (Key, IsFatal, Ids) = (key, isFatal, ids);
    }

    /// <summary>Finds mistakes in a map before it is played.</summary>
    static class MapCheck
    {
        /// <summary>Lamps that can be seen at the same time.</summary>
        const int MostLamps = 200;
        const int PointsPerSide = 5;
        const float GroundReach = 3, WalkReach = 2;

        /// <summary>The walkable ground has to be up to date.</summary>
        public static List<MapProblem> Run(MapDocument document)
        {
            var problems = new List<MapProblem>();
            var areas = document.Objects.Where(entry => entry.Value.kind == MapObjectKind.Area).ToLookup(entry => entry.Value.area);
            void Need(AreaKind area, string key, bool isFatal)
            {
                if (!areas[area].Any()) problems.Add(new MapProblem(key, isFatal));
            }
            void Report(string key, IEnumerable<KeyValuePair<int, MapObject>> wrong)
            {
                var ids = wrong.Select(entry => entry.Key).ToArray();
                if (ids.Length > 0) problems.Add(new MapProblem(key, false, ids));
            }

            Need(AreaKind.Players, "check.noplayers", true);
            Need(AreaKind.Zombies, "check.nozombies", true);
            Need(AreaKind.Items, "check.noitems", false);
            Need(AreaKind.Supplies, "check.nosupplies", false);
            Report("check.playerfall", areas[AreaKind.Players].Where(entry => !PointsOf(entry.Value).All(HasGround)));
            Report("check.itemfall", areas[AreaKind.Items].Where(entry => !PointsOf(entry.Value).Any(HasGround)));
            var lost = areas[AreaKind.Zombies].Where(entry => !PointsOf(entry.Value).Any(CanWalk)).ToArray();
            Report("check.zombieground", lost);
            Report("check.unreachable", areas[AreaKind.Zombies].Except(lost).Where(entry => !areas[AreaKind.Players].Any(players => IsConnected(entry.Value, players.Value))));
            if (document.Objects.Values.Count(entry => entry.kind == MapObjectKind.Light) > MostLamps) problems.Add(new MapProblem("check.lamps", false));
            return problems;
        }

        /// <summary>Points spread evenly over an area.</summary>
        static IEnumerable<Vector3> PointsOf(MapObject area)
        {
            for (var x = 0; x < PointsPerSide; x++)
                for (var z = 0; z < PointsPerSide; z++)
                    yield return area.position + area.Rotation * Vector3.Scale(area.size, new Vector3((x + .5f) / PointsPerSide - .5f, 0, (z + .5f) / PointsPerSide - .5f));
        }

        static bool HasGround(Vector3 point) => Physics.Raycast(point + Vector3.up * .5f, Vector3.down, GroundReach, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        static bool CanWalk(Vector3 point) => NavMesh.SamplePosition(point, out _, WalkReach, NavMesh.AllAreas);

        static bool IsConnected(MapObject zombies, MapObject players)
        {
            // An area without players on walkable ground, such as a roof, says nothing about the way there.
            if (!TryFindWalk(players, out var to)) return true;
            var path = new NavMeshPath();
            return TryFindWalk(zombies, out var from) && NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        static bool TryFindWalk(MapObject area, out Vector3 point)
        {
            foreach (var candidate in PointsOf(area))
                if (NavMesh.SamplePosition(candidate, out var hit, WalkReach, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            point = default;
            return false;
        }
    }
}
