using System.Collections;
using System.Collections.Generic;

namespace ZumbiBlocks.Core
{
    /// <summary>
    /// View of a list that others can read but not change. Going through it with foreach creates no garbage, so it suits
    /// lists that are read in every frame.
    /// </summary>
    public readonly struct ReadOnlyItems<T> : IReadOnlyList<T>
    {
        readonly List<T> items;

        ReadOnlyItems(List<T> items) => this.items = items;

        public int Count => items.Count;
        public T this[int index] => items[index];

        public List<T>.Enumerator GetEnumerator() => items.GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();

        public static implicit operator ReadOnlyItems<T>(List<T> items) => new(items);
    }
}
