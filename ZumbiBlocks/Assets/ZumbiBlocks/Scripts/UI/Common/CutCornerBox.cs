using UnityEngine;
using UnityEngine.UIElements;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Draws a box with two cut corners behind the content of an element. It fits any size and stays sharp at any
    /// resolution. The style sheet sets its colours and measures with the --box properties.
    /// </summary>
    class CutCornerBox
    {
        static readonly CustomStyleProperty<Color> fillProperty = new("--box-fill"), edgeProperty = new("--box-edge");
        static readonly CustomStyleProperty<float> widthProperty = new("--box-edge-width"),
            topCutProperty = new("--box-cut-top-left"), bottomCutProperty = new("--box-cut-bottom-right");

        readonly VisualElement element;
        Color fill = Color.black, edge = Color.white;
        float width = 2, topCut = 10, bottomCut = 10;

        public CutCornerBox(VisualElement element)
        {
            this.element = element;
            // The box comes first, so the text of the element stays over it.
            element.generateVisualContent = Draw + element.generateVisualContent;
            element.RegisterCallback<CustomStyleResolvedEvent>(ReadStyle);
        }

        void ReadStyle(CustomStyleResolvedEvent change)
        {
            var style = change.customStyle;
            if (style.TryGetValue(fillProperty, out var color)) fill = color;
            if (style.TryGetValue(edgeProperty, out color)) edge = color;
            if (style.TryGetValue(widthProperty, out var number)) width = number;
            if (style.TryGetValue(topCutProperty, out number)) topCut = number;
            if (style.TryGetValue(bottomCutProperty, out number)) bottomCut = number;
            element.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            // The line is drawn on both sides of the path, so the path runs half a line inside the element.
            var area = new Rect(Vector2.zero, element.layout.size);
            var (left, top, right, bottom) = (width / 2, width / 2, area.width - width / 2, area.height - width / 2);
            if (right <= left || bottom <= top) return;
            var painter = context.painter2D;
            painter.fillColor = fill;
            painter.strokeColor = edge;
            painter.lineWidth = width;
            painter.lineJoin = LineJoin.Miter;
            painter.BeginPath();
            painter.MoveTo(new Vector2(left + topCut, top));
            painter.LineTo(new Vector2(right, top));
            painter.LineTo(new Vector2(right, bottom - bottomCut));
            painter.LineTo(new Vector2(right - bottomCut, bottom));
            painter.LineTo(new Vector2(left, bottom));
            painter.LineTo(new Vector2(left, top + topCut));
            painter.ClosePath();
            painter.Fill();
            painter.Stroke();
        }
    }
}
