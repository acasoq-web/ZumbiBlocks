using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Crosshair, hit marker, interaction icon and the progress of a revive. They are hidden while a window is open.
    /// </summary>
    class CentrePanel : HudPanel
    {
        const float AimRange = 80;
        const float MarkerFade = 5;
        const float ReviveWidth = 500;

        static readonly string[] interactionIcons = { "Hand", "Revive", "Ammo", "Backpack", "Ladder" };

        readonly VisualElement layer, dot, crosshair, marker, interact, revive, reviveBar;
        float markerAlpha;
        InteractionKind? shownKind;

        public CentrePanel(VisualElement root)
        {
            layer = root.Q("body");
            dot = root.Q("dot");
            crosshair = root.Q("crosshair");
            marker = root.Q("hit-marker");
            interact = root.Q("interact");
            revive = root.Q("revive");
            reviveBar = root.Q("revive-bar");
        }

        public override void Attach(PlayerAvatar player) => player.HitConfirmed += ShowMarker;
        public override void Detach(PlayerAvatar player) => player.HitConfirmed -= ShowMarker;

        void ShowMarker() => markerAlpha = 2;

        public override void Update(PlayerAvatar player)
        {
            markerAlpha = Mathf.Max(0, markerAlpha - MarkerFade * Time.deltaTime);
            if (player == null) return;
            var shown = GameInput.Enabled && player.Arms.ShowsCrosshair;
            var target = shown ? player.Interactor.Target : null;
            var item = player.Arms.Inventory.CurrentDefinition;
            var weapon = item as FirearmDefinition;
            var aimed = shown && !player.Arms.IsAiming && target == null && (weapon == null ? item != null : weapon.Crosshair);
            dot.SetVisible(aimed);
            crosshair.SetVisible(aimed);
            marker.SetVisible(aimed && markerAlpha > 0);
            if (aimed) PlaceCrosshair(player, weapon != null && player.Arms.WeaponReady);
            ShowInteraction(target);

            var progress = GameInput.Enabled ? player.Arms.ReviveProgress : -1;
            revive.SetVisible(progress >= 0);
            if (progress >= 0) reviveBar.style.width = 10 + ReviveWidth * Mathf.Clamp01(progress);
        }

        /// <summary>The crosshair shows where the barrel points, which is not always the centre of the view.</summary>
        void PlaceCrosshair(PlayerAvatar player, bool followBarrel)
        {
            var position = layer.layout.size / 2;
            var held = player.Held;
            if (followBarrel && Physics.Raycast(held.Muzzle.position, held.MuzzleDirection, out var hit, AimRange, GameLayers.ShotMask, QueryTriggerInteraction.Ignore) &&
                TryProject(layer, hit.point, out var aimed)) position = aimed;
            if (float.IsNaN(position.x)) return;
            crosshair.style.left = marker.style.left = position.x;
            crosshair.style.top = marker.style.top = position.y;
            marker.style.opacity = Mathf.Min(1, markerAlpha);
        }

        void ShowInteraction(IInteractable target)
        {
            interact.SetVisible(target != null);
            if (target == null || shownKind == target.Interaction) return;
            shownKind = target.Interaction;
            interact.style.backgroundImage = UiIcons.Load(interactionIcons[(int)target.Interaction]);
        }
    }
}
