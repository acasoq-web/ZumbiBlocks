using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ZumbiBlocks.UI
{
    /// <summary>Pictures of the interface that are chosen by code. Most are vector drawings, sharp at any resolution.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Interface Icons")]
    public class UiIcons : ScriptableObject
    {
        const string ResourceName = "UiIcons";

        [SerializeField] internal VectorImage[] drawings = Array.Empty<VectorImage>();
        [SerializeField] internal Texture2D[] pictures = Array.Empty<Texture2D>();

        static UiIcons active;
        readonly Dictionary<string, Background> byName = new();

        void OnEnable()
        {
            byName.Clear();
            foreach (var drawing in drawings)
                if (drawing != null) byName[drawing.name] = Background.FromVectorImage(drawing);
            foreach (var picture in pictures)
                if (picture != null) byName[picture.name] = Background.FromTexture2D(picture);
        }

        /// <summary>Finds an icon by its name without the "UI_" prefix.</summary>
        public static Background Load(string icon)
        {
            if (active == null) active = Resources.Load<UiIcons>(ResourceName);
            return active.byName["UI_" + icon];
        }
    }
}
