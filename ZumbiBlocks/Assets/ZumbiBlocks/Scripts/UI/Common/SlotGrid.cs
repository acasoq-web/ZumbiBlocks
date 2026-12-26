using System;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    /// <summary>The ten equipment slots in two columns. Items can be dragged from one slot to another.</summary>
    class SlotGrid : VisualElement
    {
        const float DragDistance = 6;

        readonly Slot[] slots = new Slot[PlayerProfile.SlotCount];
        readonly VisualElement ghost = new VisualElement { pickingMode = PickingMode.Ignore }.With("slot-ghost");
        readonly Func<int, ItemDefinition> read;
        readonly Func<int, int> readAmount;
        readonly Func<int, bool> isUnknown;
        int pressed = -1;
        bool dragging;
        Vector2 start;

        public event Action<int> Clicked;
        /// <summary>The pointer entered a slot. The value is -1 after it leaves.</summary>
        public event Action<int> Hovered;
        public event Action<int, int> Moved;
        /// <summary>An item was released away from every slot. The position is in panel coordinates.</summary>
        public event Action<int, Vector2> Dropped;

        /// <param name="read">Returns the item of a slot.</param>
        /// <param name="readAmount">Returns the amount shown on a slot. Zero shows nothing.</param>
        /// <param name="isUnknown">Tells whether a slot holds an item of a mod that is not in use.</param>
        public SlotGrid(Func<int, ItemDefinition> read, Func<int, int> readAmount = null, Func<int, bool> isUnknown = null)
        {
            this.isUnknown = isUnknown ?? (_ => false);
            this.read = read;
            this.readAmount = readAmount ?? (_ => 0);
            this.With("slots");
            var columns = new[] { new VisualElement().AddTo(this), new VisualElement().AddTo(this) };
            for (var i = 0; i < slots.Length; i++)
            {
                slots[i] = new Slot().AddTo(columns[i * columns.Length / slots.Length]);
                Register(i);
            }
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => Cancel());
            RegisterCallback<DetachFromPanelEvent>(_ => Cancel());
            Refresh();
        }

        public void Refresh()
        {
            for (var i = 0; i < slots.Length; i++)
                if (dragging && i == pressed) slots[i].Show(null);
                else slots[i].Show(read(i), readAmount(i), isUnknown(i));
        }

        public void Select(int slot)
        {
            for (var i = 0; i < slots.Length; i++) slots[i].Selected = i == slot;
        }

        void Register(int index)
        {
            slots[index].RegisterCallback<PointerDownEvent>(press =>
            {
                if (press.button != 0) return;
                pressed = index;
                start = press.position;
                this.CapturePointer(press.pointerId);
            });
            slots[index].RegisterCallback<PointerEnterEvent>(_ => Hovered?.Invoke(index));
            slots[index].RegisterCallback<PointerLeaveEvent>(_ => Hovered?.Invoke(-1));
        }

        void OnMove(PointerMoveEvent move)
        {
            if (pressed < 0) return;
            if (!dragging && read(pressed) != null && ((Vector2)move.position - start).magnitude > DragDistance)
            {
                dragging = true;
                ghost.style.backgroundImage = read(pressed).Icon;
                panel.visualTree.Add(ghost);
                Refresh();
            }
            if (!dragging) return;
            var place = panel.visualTree.WorldToLocal(move.position);
            ghost.style.left = place.x - 48;
            ghost.style.top = place.y - 16;
        }

        void OnUp(PointerUpEvent release)
        {
            if (pressed < 0) return;
            var (from, moved) = (pressed, dragging);
            this.ReleasePointer(release.pointerId);
            Cancel();
            var target = Array.FindIndex(slots, slot => slot.worldBound.Contains(release.position));
            if (!moved)
            {
                if (target == from) Clicked?.Invoke(from);
            }
            else if (target < 0) Dropped?.Invoke(from, release.position);
            else if (target != from) Moved?.Invoke(from, target);
            Refresh();
        }

        void Cancel()
        {
            if (pressed < 0) return;
            pressed = -1;
            dragging = false;
            ghost.RemoveFromHierarchy();
            Refresh();
        }
    }

    /// <summary>One equipment slot.</summary>
    class Slot : VisualElement
    {
        readonly VisualElement icon = new VisualElement { pickingMode = PickingMode.Ignore }.With("slot-icon");
        readonly Label mark = UiKit.Text("?", "slot-unknown");
        readonly Label amount = UiKit.Text("", "slot-amount");

        public bool Selected { set => EnableInClassList("slot--selected", value); }

        public Slot()
        {
            this.With("slot");
            Add(icon);
            Add(mark);
            Add(amount);
        }

        public void Show(ItemDefinition item, int count = 0, bool unknown = false)
        {
            mark.SetVisible(unknown);
            icon.style.backgroundImage = item != null ? item.Icon : null;
            amount.text = item != null && count > 0 ? "x" + count : "";
        }
    }
}
