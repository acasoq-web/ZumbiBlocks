using System;
using System.Collections.Generic;
using System.Linq;

namespace ZumbiBlocks.UI
{
    /// <summary>Numbers of the objects that the next command is for.</summary>
    sealed class MapSelection
    {
        readonly HashSet<int> ids = new();

        public IReadOnlyCollection<int> Ids => ids;
        public int Count => ids.Count;
        public event Action Changed;

        public bool Contains(int id) => ids.Contains(id);

        public void Set(IEnumerable<int> chosen)
        {
            var next = chosen.ToArray();
            if (ids.SetEquals(next)) return;
            ids.Clear();
            ids.UnionWith(next);
            Changed?.Invoke();
        }

        public void Set(int id) => Set(new[] { id });
        public void Clear() => Set(Array.Empty<int>());

        /// <summary>Adds objects, or takes them out when all of them are already chosen.</summary>
        public void Toggle(IReadOnlyCollection<int> chosen)
        {
            if (chosen.Count == 0) return;
            if (chosen.All(ids.Contains)) ids.ExceptWith(chosen);
            else ids.UnionWith(chosen);
            Changed?.Invoke();
        }

        /// <summary>Forgets objects that no longer exist.</summary>
        public void Keep(Func<int, bool> exists) => Set(ids.Where(exists));
    }
}
