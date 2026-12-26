using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace Brute
{
    /// <summary>Bars at the top of the screen, one for each boss.</summary>
    static class HealthBars
    {
        public sealed class Bar
        {
            readonly VisualElement fill;

            public VisualElement Root { get; }

            /// <summary>Health that is left, from 0 to 1.</summary>
            public float Share
            {
                set => fill.style.width = Length.Percent(value * 100);
            }

            public Bar(string text)
            {
                Root = new VisualElement { pickingMode = PickingMode.Ignore, style = { width = 520, marginTop = 8, alignItems = Align.Center } };
                Root.Add(new Label(Texts.Get(text)) { pickingMode = PickingMode.Ignore, style = { fontSize = 22, color = new Color(1, .3f, .2f) } });
                var frame = new VisualElement { style = { width = Length.Percent(100), height = 16, backgroundColor = new Color(0, 0, 0, .7f), paddingLeft = 2, paddingRight = 2, paddingTop = 2, paddingBottom = 2 } };
                frame.Add(fill = new VisualElement { style = { height = Length.Percent(100), width = Length.Percent(100), backgroundColor = new Color(.75f, .08f, .05f) } });
                Root.Add(frame);
            }
        }

        static readonly List<Bar> bars = new();
        static VisualElement list;

        /// <summary>The interface of the match was created. The bars that exist already move to it.</summary>
        public static void Show(VisualElement layer)
        {
            list = new VisualElement { pickingMode = PickingMode.Ignore, style = { position = Position.Absolute, left = 0, right = 0, top = 70, alignItems = Align.Center } };
            layer.Add(list);
            foreach (var bar in bars) list.Add(bar.Root);
        }

        public static Bar Add(string text)
        {
            var bar = new Bar(text);
            bars.Add(bar);
            list?.Add(bar.Root);
            return bar;
        }

        public static void Remove(Bar bar)
        {
            bars.Remove(bar);
            bar.Root.RemoveFromHierarchy();
        }
    }
}
