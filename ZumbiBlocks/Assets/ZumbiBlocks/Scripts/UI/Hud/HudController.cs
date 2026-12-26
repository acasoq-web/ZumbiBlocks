using System;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// Updates every part of the match interface and tells them which body the local player has.
    /// It runs after the bodies and the camera took their places, because the crosshair follows the barrel.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class HudController : MonoBehaviour
    {
        [SerializeField] internal UIDocument document;

        HudPanel[] panels;
        PlayerAvatar player;

        /// <summary>
        /// The match interface was created. The element fills the screen below the windows and does not catch the pointer, and
        /// mods can put anything in it. This happens again whenever the document replaces its elements.
        /// </summary>
        public static event Action<VisualElement> Created;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => Created = null;

        /// <summary>
        /// The document can replace all of its elements during the match. It turns this component off before that and on again
        /// afterwards, so the panels are created here.
        /// </summary>
        void OnEnable()
        {
            var root = document.rootVisualElement;
            var pause = new PauseWindow(root);
            var inventory = new InventoryWindow(root);
            var chat = new ChatPanel(root);
            panels = new HudPanel[]
            {
                new ScreenEffects(root), new NameTags(root), new StatusPanel(root), new WeaponPanel(root), new CentrePanel(root),
                new MatchPanel(root), new ScoreboardPanel(root), chat, inventory, pause
            };
            // The same key closes the open window or shows the pause window.
            pause.IsKeyTaken = () => chat.TakesPauseKey || inventory.TakesPauseKey;
            AddLayer(root);
        }

        static void AddLayer(VisualElement root)
        {
            var layer = new VisualElement { name = "added", pickingMode = PickingMode.Ignore };
            layer.StretchToParentSize();
            root.Insert(0, layer);
            try
            {
                Created?.Invoke(layer);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }

        void OnDisable()
        {
            foreach (var panel in panels)
            {
                if (player != null) panel.Detach(player);
                panel.Dispose();
            }
            player = null;
        }

        void LateUpdate()
        {
            var current = PlayerAvatar.Local;
            if (current != player)
            {
                foreach (var panel in panels)
                {
                    if (!ReferenceEquals(player, null)) panel.Detach(player);
                    if (current != null) panel.Attach(current);
                }
                player = current;
            }
            foreach (var panel in panels) panel.Update(player);
        }
    }

    /// <summary>One part of the match interface.</summary>
    abstract class HudPanel
    {
        /// <summary>The local player received a body.</summary>
        public virtual void Attach(PlayerAvatar player) { }

        /// <summary>The body was removed. It may already be destroyed.</summary>
        public virtual void Detach(PlayerAvatar player) { }

        /// <summary>Called every frame. The player is null while the local player has no body.</summary>
        public virtual void Update(PlayerAvatar player) { }

        public virtual void Dispose() { }

        protected static bool TryProject(VisualElement layer, Vector3 point, out Vector2 position)
        {
            position = default;
            var camera = GameCamera.Current;
            if (camera == null || layer.panel == null) return false;
            var view = camera.WorldToViewportPoint(point);
            var size = layer.layout.size;
            position = new Vector2(view.x * size.x, (1 - view.y) * size.y);
            return view.z > 0 && !float.IsNaN(size.x);
        }
    }
}
