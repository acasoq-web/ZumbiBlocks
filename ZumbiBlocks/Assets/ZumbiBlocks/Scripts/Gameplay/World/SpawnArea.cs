using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    public enum SpawnKind { Player, Zombie, Item, Supply }

    /// <summary>Rectangle on the ground where something can appear. Its size is the scale of the object.</summary>
    public class SpawnArea : MonoBehaviour
    {
        static readonly List<SpawnArea>[] areas = { new(), new(), new(), new() };

        [field: SerializeField] public SpawnKind Kind { get; internal set; }

        void OnEnable() => areas[(int)Kind].Add(this);
        void OnDisable() => areas[(int)Kind].Remove(this);

        /// <summary>Random point inside this area at ground height.</summary>
        public Vector3 RandomPoint() =>
            transform.TransformPoint(new Vector3(Random.Range(-.5f, .5f), 0, Random.Range(-.5f, .5f)));

        public static bool TryPick(SpawnKind kind, out SpawnArea area)
        {
            var list = areas[(int)kind];
            area = list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
            return area != null;
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Kind switch
            {
                SpawnKind.Player => new Color(0, .6f, 1, .5f),
                SpawnKind.Zombie => new Color(1, .1f, .1f, .5f),
                SpawnKind.Item => new Color(1, .9f, 0, .5f),
                _ => new Color(.2f, 1, .3f, .5f)
            };
            Gizmos.DrawCube(Vector3.zero, new Vector3(1, .05f, 1));
        }
    }
}
