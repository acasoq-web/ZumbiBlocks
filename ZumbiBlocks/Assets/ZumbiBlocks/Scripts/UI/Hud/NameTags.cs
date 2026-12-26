using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Names over the other players and over the items on the ground.</summary>
    class NameTags : HudPanel
    {
        const float ItemRange = 25;
        const float ItemNear = 2.7f;
        const float ItemAlpha = .3f;
        const float NameHeight = 2.4f;

        static readonly Color playerColor = new(0, 1, .16f);

        readonly VisualElement layer;
        readonly List<Label> tags = new();
        int used;

        public NameTags(VisualElement root) => layer = root.Q("tags");

        public override void Update(PlayerAvatar player)
        {
            used = 0;
            var camera = GameCamera.Current;
            if (camera != null)
            {
                var eyes = camera.transform.position;
                foreach (var other in PlayerAvatar.All) ShowPlayer(other);
                if (player != null)
                    foreach (var item in GroundLabels.All) ShowItem(item, eyes);
            }
            for (var i = used; i < tags.Count; i++) tags[i].SetVisible(false);
        }

        void ShowPlayer(PlayerAvatar other)
        {
            if (other.IsOwner || other.Session == null) return;
            if (!TryProject(layer, other.transform.position + Vector3.up * NameHeight, out var position)) return;
            // Names are clear near the centre of the view and vanish at its edges.
            var centre = layer.layout.size / 2;
            var alpha = 1 - (position - centre).magnitude / centre.y;
            if (alpha > 0) Show(other.Session.DisplayName, position, playerColor, alpha);
        }

        void ShowItem(Collectable item, Vector3 eyes)
        {
            var distance = Vector3.Distance(eyes, item.transform.position);
            if (distance is < ItemNear or > ItemRange) return;
            if (TryProject(layer, item.transform.position + Vector3.up * .3f, out var position))
                Show(item.Label, position, Color.white, ItemAlpha * (ItemRange - distance) / ItemRange);
        }

        void Show(string text, Vector2 position, Color color, float alpha)
        {
            if (used == tags.Count) tags.Add(UiKit.Text("", "tag").AddTo(layer));
            var tag = tags[used++];
            tag.SetVisible(true);
            tag.text = text;
            tag.style.left = position.x;
            tag.style.top = position.y;
            tag.style.color = color;
            tag.style.opacity = alpha;
        }
    }
}
