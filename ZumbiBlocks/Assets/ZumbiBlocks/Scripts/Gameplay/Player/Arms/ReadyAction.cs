using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>The hands are free: reads the input and starts what the held item allows.</summary>
    public sealed class ReadyAction : ArmAction
    {
        readonly PlacementPreview preview = new();
        bool aimToggle;
        float aimTime;

        public override bool AllowsLean => true;

        public ReadyAction(PlayerArms arms) : base(arms) { }

        protected override void Enter() => aimToggle = false;

        public override void Exit() => preview.Hide();

        protected override void Update(float delta)
        {
            arms.ReadSlotInput();
            if (GameInput.InteractPressed)
            {
                arms.StartInteract();
                return;
            }
            var item = Inventory.CurrentDefinition;
            if (item != null && GameInput.DropPressed)
            {
                arms.StopAiming();
                arms.DropSlot(Inventory.Selected, GameInput.DropOne);
                item = Inventory.CurrentDefinition;
            }
            if (item is not DeployableDefinition) preview.Hide();
            if (!UseItem(item, delta)) arms.TrySwitch();
        }

        /// <summary>Returns true when another action was started.</summary>
        bool UseItem(ItemDefinition item, float delta)
        {
            switch (item)
            {
                case FirearmDefinition firearm:
                    return UseFirearm(firearm, delta);
                case MeleeDefinition when GameInput.Fire:
                    arms.StartMelee();
                    return true;
                case ConsumableDefinition when GameInput.Fire:
                    arms.StartConsume();
                    return true;
                case ThrowableDefinition throwable:
                    if (GameInput.Fire)
                    {
                        arms.StartThrow();
                        return true;
                    }
                    if (throwable.EmitsLight && GameInput.BeltPressed)
                    {
                        arms.WearOnBelt(throwable);
                        return true;
                    }
                    break;
                case DeployableDefinition deployable:
                    if (preview.Update(Avatar, deployable, delta, out var position))
                    {
                        Avatar.PlaceRpc(deployable.Id, position, Avatar.transform.eulerAngles.y);
                        preview.Hide();
                        if (Inventory.ConsumeOne()) arms.RefreshHeldItem();
                        return false;
                    }
                    return false;
            }
            if (!GameInput.AimPressed) return false;
            arms.StartPush();
            return true;
        }

        bool UseFirearm(FirearmDefinition weapon, float delta)
        {
            UpdateAim(weapon, delta);
            if (arms.IsWeaponBlocked(out _))
            {
                arms.StartBlocked();
                return true;
            }
            var stack = Inventory.Current;
            var trigger = weapon.Automatic ? GameInput.Fire : GameInput.FirePressed;
            if (trigger && Time.time >= arms.NextShotTime && stack.loaded > 0) Shoot(weapon);

            var wantsReload = GameInput.Reload || GameInput.Fire && Inventory.Current.loaded <= 0 && ProfileStore.Current.settings.autoReload;
            if (!wantsReload || !Inventory.CanReload(weapon)) return false;
            arms.StartReload();
            return true;
        }

        void UpdateAim(FirearmDefinition weapon, float delta)
        {
            if (!ProfileStore.Current.settings.holdToAim && GameInput.AimPressed) aimToggle = !aimToggle;
            var aiming = ProfileStore.Current.settings.holdToAim ? GameInput.Aim : aimToggle;
            if (aiming && !arms.IsAiming)
            {
                aimTime = 0;
                arms.StartAiming(weapon);
            }
            else if (!aiming && arms.IsAiming)
            {
                arms.StopAiming();
                arms.ShowHoldClip(.2f);
            }
            if (!arms.IsAiming) return;
            aimTime += delta;
            if (weapon.HasScope && aimTime > .1f) arms.SetScope(true);
        }

        void Shoot(FirearmDefinition weapon)
        {
            // Shots keep an even rhythm even when the frame rate is lower than the rate of fire.
            arms.NextShotTime = Mathf.Max(arms.NextShotTime, Time.time - Time.deltaTime) + weapon.ShotInterval;
            var spread = (arms.IsAiming ? weapon.Spread : weapon.Spread + weapon.HipSpread) * (Avatar.Motor.IsCrouching ? .5f : 1);
            Avatar.PlayLocal(BodyLayer.Arms, arms.IsAiming ? weapon.AimFireClip : weapon.FireClip, 0,
                arms.IsAiming ? weapon.AimFireClipSpeed : weapon.FireClipSpeed);
            if (arms.IsAiming) arms.Sight = weapon.AimFireSight;
            Avatar.Fire(weapon, spread, arms.IsAiming);
            Avatar.SetNoise(weapon.Noise * Tuning.gunNoiseFactor);
            Inventory.SpendRound();
            if (weapon.HideMagazineWhenEmpty && Inventory.Current.loaded <= 0) Avatar.Held.SetMagazineVisible(false);
            Avatar.Look.Recoil(weapon.VerticalRecoil, Random.Range(-weapon.HorizontalRecoil, weapon.HorizontalRecoil));
        }
    }

    /// <summary>The weapon has no room: it is held back until the space in front is free again.</summary>
    public sealed class BlockedAction : ArmAction
    {
        public override bool AllowsLean => true;

        public BlockedAction(PlayerArms arms) : base(arms) { }

        protected override void Enter() => Avatar.Play(BodyLayer.Arms, ClipNames.ArmsBlocked, .2f);

        protected override void Update(float delta)
        {
            var blocked = arms.IsWeaponBlocked(out var hit);
            if (GameInput.InteractPressed)
            {
                arms.StartInteract();
                return;
            }
            if ((GameInput.FirePressed || GameInput.AimPressed) && blocked && hit.collider.gameObject.layer == GameLayers.Zombie)
            {
                arms.StartPush(Inventory.CurrentDefinition is FirearmDefinition { CanBash: true });
                return;
            }
            arms.ReadSlotInput();
            if (!arms.TrySwitch() && !blocked) arms.Recover();
        }
    }
}
