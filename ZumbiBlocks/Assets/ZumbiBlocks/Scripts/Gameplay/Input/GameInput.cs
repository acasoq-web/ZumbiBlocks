using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Reads the actions of the local player. Windows that need the mouse or keyboard block gameplay input
    /// while they are open, which also releases the cursor.
    /// </summary>
    public class GameInput : MonoBehaviour
    {
        static GameInput instance;
        static readonly HashSet<object> blockers = new();
        static readonly HashSet<object> keyboardBlockers = new();

        [SerializeField] internal InputActionAsset actions;

        InputAction move, look, sprint, jump, crouch, leanLeft, leanRight, fire, aim, reload, drop, dropOne, interact, wheel, belt;
        InputAction chat, scoreboard, inventory, pause, startMatch;
        readonly InputAction[] slots = new InputAction[PlayerProfile.SlotCount];

        /// <summary>True while a match is running, which captures the cursor.</summary>
        public static bool CaptureCursor { get; set; }

        /// <summary>Hides the cursor while the mouse turns a camera outside of a match.</summary>
        public static bool CaptureLook { get; set; }

        /// <summary>The character obeys the player.</summary>
        public static bool Enabled => instance != null && CaptureCursor && blockers.Count == 0;

        /// <summary>Keys that open windows are read, for example while no text is being typed.</summary>
        static bool KeysEnabled => instance != null && keyboardBlockers.Count == 0;

        public static Vector2 Move => Enabled ? instance.move.ReadValue<Vector2>() : Vector2.zero;
        /// <summary>Mouse movement in pixels since the last frame.</summary>
        public static Vector2 Look => Enabled ? instance.look.ReadValue<Vector2>() : Vector2.zero;
        public static bool Sprint => Held(i => i.sprint);
        public static bool Jump => Held(i => i.jump);
        public static bool JumpPressed => Pressed(i => i.jump);
        public static bool Crouch => Held(i => i.crouch);
        public static bool LeanLeft => Held(i => i.leanLeft);
        public static bool LeanRight => Held(i => i.leanRight);
        public static bool Fire => Held(i => i.fire);
        public static bool FirePressed => Pressed(i => i.fire);
        public static bool Aim => Held(i => i.aim);
        public static bool AimPressed => Pressed(i => i.aim);
        public static bool Reload => Held(i => i.reload);
        public static bool DropPressed => Pressed(i => i.drop);
        /// <summary>Only one unit of a stack is dropped. It also counts in the inventory window.</summary>
        public static bool DropOne => KeysEnabled && instance.dropOne.IsPressed();
        public static bool InteractPressed => Pressed(i => i.interact);
        public static bool BeltPressed => Pressed(i => i.belt);

        public static bool ChatPressed => KeysEnabled && instance.chat.WasPressedThisFrame();
        public static bool Scoreboard => KeysEnabled && instance.scoreboard.IsPressed();
        public static bool InventoryPressed => KeysEnabled && instance.inventory.WasPressedThisFrame();
        public static bool PausePressed => instance != null && instance.pause.WasPressedThisFrame();
        public static bool StartMatchPressed => KeysEnabled && instance.startMatch.WasPressedThisFrame();

        /// <summary>Steps of the mouse wheel, positive when turned away from the user.</summary>
        public static int Wheel
        {
            get
            {
                if (!Enabled) return 0;
                var value = instance.wheel.ReadValue<float>();
                return value > 0 ? 1 : value < 0 ? -1 : 0;
            }
        }

        /// <summary>Slot whose key is held, or -1.</summary>
        public static int SlotKey
        {
            get
            {
                if (!Enabled) return -1;
                for (var i = 0; i < instance.slots.Length; i++)
                    if (instance.slots[i].IsPressed()) return i;
                return -1;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            blockers.Clear();
            keyboardBlockers.Clear();
            CaptureCursor = CaptureLook = false;
        }

        public static void Block(object owner, bool typing = false)
        {
            blockers.Add(owner);
            if (typing) keyboardBlockers.Add(owner);
        }

        public static void Unblock(object owner)
        {
            blockers.Remove(owner);
            keyboardBlockers.Remove(owner);
        }

        static bool Held(System.Func<GameInput, InputAction> action) => Enabled && action(instance).IsPressed();
        static bool Pressed(System.Func<GameInput, InputAction> action) => Enabled && action(instance).WasPressedThisFrame();

        void Awake()
        {
            instance = this;
            move = Find("Move");
            look = Find("Look");
            sprint = Find("Sprint");
            jump = Find("Jump");
            crouch = Find("Crouch");
            leanLeft = Find("LeanLeft");
            leanRight = Find("LeanRight");
            fire = Find("Fire");
            aim = Find("Aim");
            reload = Find("Reload");
            drop = Find("Drop");
            dropOne = Find("DropOne");
            interact = Find("Interact");
            wheel = Find("Wheel");
            belt = Find("Belt");
            chat = Find("Chat");
            scoreboard = Find("Scoreboard");
            inventory = Find("Inventory");
            pause = Find("Pause");
            startMatch = Find("StartMatch");
            for (var i = 0; i < slots.Length; i++) slots[i] = Find("Slot" + (i + 1));
            actions.Enable();
        }

        InputAction Find(string action) => actions.FindAction(action, true);

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            var locked = (Enabled || CaptureLook) && Application.isFocused;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
