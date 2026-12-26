using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Hands of the local player. Exactly one action runs at a time and each action decides what follows it.</summary>
    public class PlayerArms : MonoBehaviour
    {
        const float RecoverTime = .25f;

        ReadyAction ready;
        SwitchAction switching;
        ReloadAction reload;
        MeleeAction melee;
        PushAction push;
        ConsumeAction consume;
        ThrowAction throwing;
        InteractAction interact;
        ReviveAction revive;
        WaitAction wait;
        BlockedAction blocked;
        BusyAction busy;

        ArmAction current;
        float beltTime;

        public Inventory Inventory { get; private set; }
        public PlayerAvatar Avatar { get; private set; }
        public int WantedSlot { get; internal set; }
        public float NextShotTime { get; set; }
        public bool IsAiming { get; private set; }
        /// <summary>How the sights of the aimed weapon are lined up with the eyes in the current clip.</summary>
        public SightAlignment Sight { get; internal set; }
        /// <summary>The scope picture covers the screen.</summary>
        public bool ScopeVisible { get; private set; }

        public bool AllowsLean => current is { AllowsLean: true };
        public bool CanSprint => current == ready;
        /// <summary>Strength of the prepared throw from 0 to 1, or 0 when nothing is being thrown.</summary>
        public float ThrowCharge => current == throwing ? throwing.Charge : 0;
        /// <summary>Progress of the current revive from 0 to 1, or -1 when nobody is being revived.</summary>
        public float ReviveProgress => current == revive ? revive.Progress : -1;
        /// <summary>The hands are free. A weapon points where it will shoot.</summary>
        public bool WeaponReady => current == ready;
        /// <summary>The crosshair and the interaction icon are hidden while the hands are doing something else.</summary>
        public bool ShowsCrosshair => current == ready || current == blocked || current == interact;

        void Awake()
        {
            Avatar = GetComponent<PlayerAvatar>();
            Inventory = new Inventory(GameContent.Active.Items);
            ready = new ReadyAction(this);
            switching = new SwitchAction(this);
            reload = new ReloadAction(this);
            melee = new MeleeAction(this);
            push = new PushAction(this);
            consume = new ConsumeAction(this);
            throwing = new ThrowAction(this);
            interact = new InteractAction(this);
            revive = new ReviveAction(this);
            wait = new WaitAction(this);
            blocked = new BlockedAction(this);
            busy = new BusyAction(this);
        }

        public void Begin(string[] loadout)
        {
            Inventory.Load(loadout);
            RefreshHeldItem();
            Begin(ready);
        }

        void Update()
        {
            if (current == null) return;
            if (Avatar.HasBeltLight && (beltTime -= Time.deltaTime) <= 0) Avatar.SetBelt(ItemStack.None);
            current.Tick(Time.deltaTime);
        }

        void Begin(ArmAction next)
        {
            current?.Exit();
            current = next;
            if (next != ready) StopAiming();
            next?.Begin();
        }

        // ---------------------------------------------------------------- transitions

        public void Ready() { ShowHoldClip(.2f); Begin(ready); }
        /// <summary>Goes back to the ready state without touching the running clip.</summary>
        public void ReadyQuietly() => Begin(ready);
        public void Recover() => WaitThenReady(RecoverTime, true);

        public void WaitThenReady(float seconds, bool holdClip)
        {
            if (holdClip) ShowHoldClip(.2f);
            wait.Duration = seconds;
            Begin(wait);
        }

        public void StartSwitch() => Begin(switching);
        public void StartReload() => Begin(reload);
        public void StartMelee() => Begin(melee);
        public void StartPush(bool bash = false) { push.Bash = bash; Begin(push); }
        public void StartConsume() => Begin(consume);
        public void StartThrow() => Begin(throwing);
        public void StartInteract() => Begin(interact);
        public void StartReviving(PlayerAvatar target) { revive.Target = target; Begin(revive); }
        public void StartBlocked() => Begin(blocked);

        /// <summary>The legs use the whole body, for example on a ladder.</summary>
        public void Occupy() => Begin(busy);

        public void StartSprint()
        {
            Begin(busy);
            Avatar.Play(BodyLayer.Arms, ClipNames.ArmsSprint, .3f);
        }

        /// <summary>Stops everything because the player fell.</summary>
        public void Interrupt() => Begin((ArmAction)null);

        public void Restart()
        {
            Avatar.ArmsFollowView = true;
            RefreshHeldItem();
            Begin(ready);
        }

        // ---------------------------------------------------------------- shared by the actions

        /// <summary>Reads the wheel and the number keys.</summary>
        public void ReadSlotInput()
        {
            var count = Inventory.Count;
            WantedSlot = (WantedSlot - GameInput.Wheel + count) % count;
            var key = GameInput.SlotKey;
            if (key >= 0) WantedSlot = key;
        }

        /// <summary>Starts changing items when another slot was chosen. Two empty slots are changed silently.</summary>
        public bool TrySwitch()
        {
            if (WantedSlot == Inventory.Selected) return false;
            if (Inventory[WantedSlot].IsEmpty && Inventory.Current.IsEmpty)
            {
                Inventory.Select(WantedSlot);
                return false;
            }
            StartSwitch();
            return true;
        }

        /// <summary>Shows the item of the selected slot in the hand.</summary>
        public void RefreshHeldItem()
        {
            var item = Inventory.Current.item;
            Avatar.HeldItem = item;
            Avatar.Held.Show(item);
            if (Inventory.CurrentDefinition is FirearmDefinition weapon && weapon.HideMagazineWhenEmpty && Inventory.Current.loaded <= 0)
                Avatar.Held.SetMagazineVisible(false);
            if (current == null || current == ready) ShowHoldClip(.2f);
        }

        public void ShowHoldClip(float fade)
        {
            var item = Inventory.CurrentDefinition;
            Avatar.Play(BodyLayer.Arms, item != null ? item.HoldClip : ClipNames.ArmsIdle, fade);
        }

        /// <summary>Uses one unit of the held stack and takes the next one, if any.</summary>
        public void SpendHeldItem()
        {
            if (Inventory.ConsumeOne())
            {
                RefreshHeldItem();
                Ready();
            }
            else StartSwitch();
        }

        public void WearOnBelt(ThrowableDefinition item)
        {
            Avatar.SetBelt(item.Id);
            beltTime = item.BeltLifetime;
            SpendHeldItem();
        }

        /// <summary>Drops the content of a slot, or a single unit of it. An item that is being used stays in the hand.</summary>
        public void DropSlot(int slot, bool single)
        {
            var held = slot == Inventory.Selected;
            if (Inventory[slot].IsEmpty || held && current is { UsesItem: true }) return;
            Avatar.DropRpc(Inventory.Take(slot, single),
                transform.position + Vector3.up * PlayerMotor.CentreHeight + transform.forward * .4f, transform.eulerAngles.y);
            if (held) RefreshHeldItem();
        }

        /// <summary>
        /// Moves an item to another slot. The hand keeps what it holds. An empty hand takes an item that was moved to its slot.
        /// </summary>
        public void MoveSlot(int from, int to)
        {
            var follows = !Inventory[WantedSlot].IsEmpty;
            var newPlace = Inventory.Move(from, to);
            if (follows) WantedSlot = newPlace(WantedSlot);
        }

        /// <summary>True when a wall or a zombie is between the shoulder and the muzzle.</summary>
        public bool IsWeaponBlocked(out RaycastHit hit)
        {
            var shoulder = transform.TransformPoint(.218f, PlayerMotor.CentreHeight + .495f, .031f);
            var reach = Avatar.Held.RestingMuzzle - shoulder;
            return Physics.Raycast(shoulder, reach, out hit, reach.magnitude * 1.1f, GameLayers.MuzzleBlockMask, QueryTriggerInteraction.Ignore);
        }

        // ---------------------------------------------------------------- aiming

        public void StartAiming(FirearmDefinition weapon)
        {
            if (IsAiming) return;
            IsAiming = true;
            Sight = weapon.AimSight;
            Avatar.Play(BodyLayer.Arms, weapon.AimClip, .2f);
            GameCamera.Instance.ZoomTo(PlayerAvatar.Tuning.fieldOfView - weapon.AimZoom, PlayerAvatar.Tuning.zoomSpeed);
        }

        public void StopAiming()
        {
            if (!IsAiming) return;
            IsAiming = false;
            SetScope(false);
            if (GameCamera.Instance != null)
                GameCamera.Instance.ZoomTo(PlayerAvatar.Tuning.fieldOfView, PlayerAvatar.Tuning.zoomSpeed);
        }

        public void SetScope(bool visible)
        {
            if (ScopeVisible == visible) return;
            ScopeVisible = visible;
            Avatar.Held.SetHidden(visible);
            Avatar.Rig.Body.enabled = !visible;
        }
    }
}
