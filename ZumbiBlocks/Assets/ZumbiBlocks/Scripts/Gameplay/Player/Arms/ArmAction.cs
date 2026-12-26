using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>One activity of the hands.</summary>
    public abstract class ArmAction
    {
        protected readonly PlayerArms arms;

        /// <summary>Seconds since the action began.</summary>
        protected float time;

        protected ArmAction(PlayerArms arms) => this.arms = arms;

        protected PlayerAvatar Avatar => arms.Avatar;
        protected Inventory Inventory => arms.Inventory;
        protected static PlayerTuning Tuning => PlayerAvatar.Tuning;

        /// <summary>The player can lean sideways during this action.</summary>
        public virtual bool AllowsLean => false;

        /// <summary>The action needs the held item until it ends.</summary>
        public virtual bool UsesItem => false;

        public void Begin()
        {
            time = 0;
            Enter();
        }

        public void Tick(float delta)
        {
            time += delta;
            Update(delta);
        }

        protected virtual void Enter() { }
        protected virtual void Update(float delta) { }
        public virtual void Exit() { }

        /// <summary>Changes a flag the first time the given moment is reached.</summary>
        protected bool Reached(float moment, ref bool done)
        {
            if (done || time < moment) return false;
            return done = true;
        }
    }

    /// <summary>The hands follow the legs, for example while sprinting or climbing.</summary>
    public sealed class BusyAction : ArmAction
    {
        public BusyAction(PlayerArms arms) : base(arms) { }
    }

    /// <summary>Short pause before the hands can be used again.</summary>
    public sealed class WaitAction : ArmAction
    {
        public float Duration { get; set; }
        public override bool AllowsLean => true;

        public WaitAction(PlayerArms arms) : base(arms) { }

        protected override void Update(float delta)
        {
            if (time >= Duration) arms.ReadyQuietly();
        }
    }

    /// <summary>Puts the current item away and takes the chosen one.</summary>
    public sealed class SwitchAction : ArmAction
    {
        bool taken;

        public override bool AllowsLean => true;

        public SwitchAction(PlayerArms arms) : base(arms) { }

        protected override void Enter()
        {
            taken = false;
            Avatar.Play(BodyLayer.Arms, ClipNames.ArmsSwitch, .2f, 0, true);
        }

        protected override void Update(float delta)
        {
            arms.ReadSlotInput();
            if (Reached(Tuning.switchTime, ref taken))
            {
                Inventory.Select(arms.WantedSlot);
                arms.RefreshHeldItem();
                arms.ShowHoldClip(.2f);
            }
            if (time >= Tuning.switchTime * 2) arms.ReadyQuietly();
        }
    }
}
