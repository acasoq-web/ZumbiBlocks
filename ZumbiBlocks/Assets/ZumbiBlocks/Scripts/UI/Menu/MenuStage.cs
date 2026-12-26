using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Draws the player's character or the selected item in the free window of the side panel.</summary>
    public class MenuStage : MonoBehaviour
    {
        const float CharacterHeight = 2.6f;
        const float ItemFill = .85f;
        const float TurnSpeed = 50;
        const float IdleSpeed = .2f;

        [SerializeField] internal Camera view;
        [SerializeField] internal CharacterRig character;

        VisualElement window;
        GameObject item;
        Transform pivot;
        float itemSize;

        void Awake()
        {
            var animator = character.GetComponent<CharacterAnimator>();
            animator.Initialise(GameContent.Active.Clips, true);
            animator.Play(BodyLayer.Legs, ClipNames.LegsIdle, 0, IdleSpeed);
            animator.Play(BodyLayer.Arms, ClipNames.ArmsCrossed, 0, 1);
            pivot = new GameObject("Item").transform;
            pivot.SetParent(transform, false);
        }

        internal void Follow(VisualElement area) => window = area;

        public void RefreshCharacter() => character.SetAppearance(ProfileStore.Current.appearance, GameContent.Active.Appearance);

        public void ShowCharacter()
        {
            if (item != null) Destroy(item);
            item = null;
            character.gameObject.SetActive(true);
            RefreshCharacter();
        }

        /// <summary>Shows a turning item. Items that stand upright in the hand lie on their side, where their shape is easier to see.</summary>
        public void ShowItem(ItemDefinition definition)
        {
            if (item != null) Destroy(item);
            character.gameObject.SetActive(false);
            pivot.localRotation = Quaternion.identity;
            item = Instantiate(definition.Model, pivot);
            item.transform.SetLocalPositionAndRotation(Vector3.zero, definition is MeleeDefinition ? Quaternion.Euler(0, 0, 90) : Quaternion.identity);
            var bounds = new Bounds(item.transform.position, Vector3.zero);
            var first = true;
            foreach (var part in item.GetComponentsInChildren<Renderer>())
            {
                if (first) bounds = part.bounds;
                else bounds.Encapsulate(part.bounds);
                first = false;
            }
            item.transform.position += pivot.position - bounds.center;
            itemSize = bounds.size.magnitude;
        }

        void LateUpdate()
        {
            if (window?.panel == null || float.IsNaN(window.worldBound.width) || window.worldBound.width <= 0) return;
            var screen = window.panel.visualTree.worldBound;
            var area = window.worldBound;
            var centre = new Vector2(area.center.x / screen.width, 1 - area.center.y / screen.height);
            if (item != null)
            {
                pivot.Rotate(0, TurnSpeed * Time.deltaTime, 0, Space.World);
                pivot.position = PointAt(centre, itemSize, area.width * ItemFill / screen.height);
            }
            else character.transform.position = PointAt(centre, CharacterHeight, area.height / screen.height) + Vector3.down * CharacterHeight / 2;
        }

        /// <summary>Place where an object of the given size covers a fraction of the height of the screen.</summary>
        Vector3 PointAt(Vector2 centre, float size, float fraction)
        {
            var distance = size / (fraction * 2 * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad));
            return view.ViewportToWorldPoint(new Vector3(centre.x, centre.y, distance));
        }
    }
}
