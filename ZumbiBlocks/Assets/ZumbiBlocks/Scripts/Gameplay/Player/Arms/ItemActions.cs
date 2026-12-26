using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Replaces the magazine, or adds single rounds to weapons without one.</summary>
    public sealed class ReloadAction : ArmAction
    {
        FirearmDefinition weapon;
        bool inserting;

        public override bool AllowsLean => true;
        public override bool UsesItem => true;

        public ReloadAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            weapon = (FirearmDefinition)Inventory.CurrentDefinition;
            inserting = false;
            Avatar.Play(BodyLayer.Arms, weapon.RemoveMagazineClip, .2f, 0, true);
            Avatar.Held.PlayReload(weapon);
            Avatar.ReloadRpc(weapon.Id);
        }

        protected override void Update(float delta)
        {
            if (Reached(weapon.Reload.removeDuration, ref inserting))
                Avatar.Play(BodyLayer.Arms, weapon.InsertMagazineClip, .2f, 0, true);
            if (time < weapon.Reload.removeDuration + weapon.Reload.insertDuration) return;
            Inventory.Reload(weapon);
            arms.Ready();
        }

        public override void Exit() => Avatar.Held.StopReload();
    }

    /// <summary>Swings a melee weapon and checks the hit once during the swing.</summary>
    public sealed class MeleeAction : ArmAction
    {
        const float RecoverTime = .21f;

        MeleeDefinition weapon;
        bool hitChecked;

        public override bool UsesItem => true;

        public MeleeAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            weapon = (MeleeDefinition)Inventory.CurrentDefinition;
            hitChecked = false;
            Avatar.Play(BodyLayer.Arms, weapon.AttackClip, .1f, weapon.AttackClipSpeed, true);
        }

        protected override void Update(float delta)
        {
            if (time >= weapon.HitMoment && !hitChecked) hitChecked = CheckHit();
            if (time >= weapon.SwingDuration) arms.WaitThenReady(RecoverTime, true);
        }

        /// <summary>The blow keeps looking for a target until it finds one or the swing ends.</summary>
        bool CheckHit()
        {
            if (!Physics.Raycast(Avatar.Look.View, out var hit, weapon.Range, GameLayers.ShotMask, QueryTriggerInteraction.Ignore)) return false;
            Avatar.ShareEffect(Surface.EffectFor(hit), hit.point, Quaternion.LookRotation(hit.normal));
            if (hit.collider.TryGetComponent<Hitbox>(out var target))
            {
                if (target.Owner.IsRising) return true;
                Avatar.ShareSound(weapon.Blunt ? SoundNames.MeleeBlunt : SoundNames.MeleeFlesh, Avatar.Centre);
                Avatar.HitZombieRpc(target.Owner, weapon.Id, false, Avatar.Look.View.direction);
            }
            else
            {
                Avatar.HitBarrier(weapon, hit);
                Avatar.ShareSound(Surface.KindOf(hit) == SurfaceKind.Metal ? SoundNames.MeleeMetal : SoundNames.MeleeWall, Avatar.Centre);
            }
            return true;
        }
    }

    /// <summary>Pushes a zombie away with the hands or with the weapon.</summary>
    public sealed class PushAction : ArmAction
    {
        bool hitDone;

        public bool Bash { get; set; }
        public override bool AllowsLean => true;

        public PushAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            hitDone = false;
            Avatar.Play(BodyLayer.Arms, Bash ? ClipNames.ArmsBash : ClipNames.ArmsPush, .2f, 0, true);
        }

        protected override void Update(float delta)
        {
            if (!hitDone && time >= Tuning.pushHitMoment &&
                Physics.Raycast(Avatar.Look.View, out var hit, Tuning.pushRange, GameLayers.ZombieMask, QueryTriggerInteraction.Ignore) &&
                hit.collider.TryGetComponent<ZombieAgent>(out var zombie))
            {
                hitDone = true;
                Avatar.ShareSound(SoundNames.MeleeBlunt, Avatar.Centre);
                Avatar.PushZombieRpc(zombie);
            }
            if (time >= Tuning.pushTime) arms.Recover();
        }
    }

    /// <summary>Uses a bandage, an injection or the radio.</summary>
    public sealed class ConsumeAction : ArmAction
    {
        ConsumableDefinition item;

        public override bool UsesItem => true;

        public ConsumeAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            item = (ConsumableDefinition)Inventory.CurrentDefinition;
            Avatar.ArmsFollowView = item.ArmsFollowView;
            Avatar.Play(BodyLayer.Arms, item.UseClip, .1f, 0, true);
        }

        protected override void Update(float delta)
        {
            if (time < item.Duration) return;
            Avatar.ConsumeRpc(item.Id);
            if (item.CallsSupplies) Avatar.ShowMessage("S.O.S", Color.red);
            else if (item.Healing > 0) Avatar.ShowMessage("+" + (int)item.Healing, Color.red);
            arms.SpendHeldItem();
        }

        public override void Exit() => Avatar.ArmsFollowView = true;
    }

    /// <summary>Holds a throwable to gain strength and throws it on release.</summary>
    public sealed class ThrowAction : ArmAction
    {
        const float ChargeDelay = .3f;
        const float ReleaseMoment = .2f;
        const float ReleaseTime = .5f;

        ThrowableDefinition item;
        float releaseTime;
        bool released, thrown;

        public float Charge { get; private set; }
        public override bool UsesItem => true;

        public ThrowAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            item = (ThrowableDefinition)Inventory.CurrentDefinition;
            released = thrown = false;
            Charge = Tuning.throwChargeMinimum;
            Avatar.Play(BodyLayer.Arms, ClipNames.ArmsThrowHold, .3f);
        }

        protected override void Update(float delta)
        {
            if (!released)
            {
                if (time < ChargeDelay) return;
                Charge = Mathf.Min(1, Charge + Tuning.throwChargeSpeed * delta);
                if (GameInput.Fire) return;
                released = true;
                releaseTime = time;
                Avatar.Play(BodyLayer.Arms, ClipNames.ArmsThrow, .1f, 0, true);
                return;
            }
            if (!thrown && time - releaseTime > ReleaseMoment)
            {
                thrown = true;
                var hand = Avatar.Rig.HandRight;
                Avatar.ThrowRpc(item.Id, SafeOrigin(hand.position), hand.rotation, Avatar.Look.View.direction * (Charge * item.ThrowSpeed));
                Avatar.Held.Show(ItemStack.None);
            }
            if (time - releaseTime > ReleaseTime) arms.SpendHeldItem();
        }

        /// <summary>Keeps the item from starting on the other side of a wall.</summary>
        Vector3 SafeOrigin(Vector3 hand)
        {
            var eyes = Avatar.Look.View.origin;
            return Physics.Linecast(eyes, hand, out var hit, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                ? Vector3.MoveTowards(hit.point, eyes, .15f)
                : hand;
        }
    }

    /// <summary>Reaches for whatever the player is looking at.</summary>
    public sealed class InteractAction : ArmAction
    {
        const float UseMoment = .3f;
        const float Duration = .5f;
        const float RecoverTime = .2f;

        bool used;

        public InteractAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            used = false;
            Avatar.Play(BodyLayer.Arms, ClipNames.ArmsInteract, .2f, 0, true);
        }

        protected override void Update(float delta)
        {
            if (!used && time >= UseMoment && Avatar.Interactor.Target != null)
            {
                used = true;
                // The target may start another action, which ends this one.
                Avatar.Interactor.Target.Interact(Avatar);
                return;
            }
            if (time >= Duration) arms.WaitThenReady(RecoverTime, true);
        }
    }

    /// <summary>Repeated presses fill a bar until the other player stands up again.</summary>
    public sealed class ReviveAction : ArmAction
    {
        float bar;

        public PlayerAvatar Target { get; set; }
        public float Progress => bar / Tuning.reviveGoal;

        public ReviveAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            bar = 0;
            Avatar.ArmsFollowView = false;
            Avatar.Motor.StartKneeling();
            Avatar.Play(BodyLayer.Arms, ClipNames.ArmsRevive, .3f);
        }

        protected override void Update(float delta)
        {
            bar = Mathf.Max(0, bar - Tuning.reviveDecay * delta);
            if (GameInput.FirePressed) bar += Tuning.revivePerPress;
            var gone = Target == null || Target.Life != LifeState.Downed;
            var success = !gone && bar >= Tuning.reviveGoal;
            if (!gone && !success && !GameInput.InteractPressed) return;
            if (!gone) Target.EndReviveRpc(success);
            Target = null;
            arms.Recover();
        }

        public override void Exit()
        {
            if (Target != null) Target.EndReviveRpc(false);
            Target = null;
            Avatar.ArmsFollowView = true;
            Avatar.Motor.StopKneeling();
        }
    }
}
