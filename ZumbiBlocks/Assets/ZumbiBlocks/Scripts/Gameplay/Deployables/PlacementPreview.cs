using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Transparent copy that shows where a deployable will stand. Holding fire places it.</summary>
    public sealed class PlacementPreview
    {
        const float FallbackDrop = 3;
        const float HoldTime = .1f;

        DeployableDefinition shown;
        GameObject model;
        Renderer[] parts;
        float hold;
        bool holding;

        public void Hide()
        {
            if (model != null) Object.Destroy(model);
            model = null;
            shown = null;
            holding = false;
        }

        /// <summary>Moves the copy with the view. Returns true when the object must be placed.</summary>
        public bool Update(PlayerAvatar player, DeployableDefinition item, float delta, out Vector3 position)
        {
            if (shown != item) Show(item);
            var turn = Quaternion.Euler(0, player.transform.eulerAngles.y, 0);
            var found = FindGround(player.Look.View, out position);
            model.transform.SetPositionAndRotation(position + turn * item.PreviewOffset, turn);
            var free = found && IsFree(item, position, turn);
            var material = free ? GameContent.Active.PlacementValid : GameContent.Active.PlacementBlocked;
            foreach (var part in parts) part.sharedMaterial = material;

            if (!free) holding = false;
            else if (GameInput.FirePressed)
            {
                holding = true;
                hold = 0;
            }
            if (!holding) return false;
            hold += delta;
            return hold > HoldTime;
        }

        void Show(DeployableDefinition item)
        {
            Hide();
            shown = item;
            model = Object.Instantiate(item.PreviewModel);
            parts = model.GetComponentsInChildren<Renderer>();
        }

        static bool FindGround(Ray view, out Vector3 position)
        {
            var range = PlayerAvatar.Tuning.placeRange;
            if (Physics.Raycast(view, out var hit, range, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                position = hit.point;
                return true;
            }
            position = view.GetPoint(range);
            if (!Physics.Raycast(position, Vector3.down, out hit, FallbackDrop, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) return false;
            position = hit.point;
            return true;
        }

        static bool IsFree(DeployableDefinition item, Vector3 position, Quaternion turn)
        {
            const int mask = 1 << GameLayers.World | 1 << GameLayers.Player | 1 << GameLayers.Zombie | 1 << GameLayers.Trap;
            var space = item.Clearance;
            var centre = position + Vector3.up * item.PlacementHeight + turn * space.center;
            return !Physics.CheckBox(centre, space.extents, turn, mask, QueryTriggerInteraction.Collide);
        }
    }
}
