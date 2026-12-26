using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace Brute
{
    /// <summary>
    /// The special attacks. The server chooses and moves the zombie, and tells every computer what to show.
    /// </summary>
    public class BruteAbility : ZombieAbility
    {
        enum Move : byte { None, Slam, Roar, Charge, Dizzy }

        /// <summary>Messages besides the moves.</summary>
        const byte LandMessage = 10, HealthMessage = 11;

        const float SlamDistance = 4.5f, SlamRadius = 7, SlamDamage = 45, SlamWait = 6;
        const float SlamLands = .95f, SlamTime = 1.8f;
        const float ChargeNearest = 8, ChargeFarthest = 35, ChargeWait = 11;
        const float RoarTime = 1.3f, ChargeSpeed = 12, ChargeTime = 2.4f, ChargeReach = 2.3f, ChargeDamage = 35, BarrierDamage = 400;
        const float DizzyTime = 2.5f, DizzyDamageFactor = 2;
        const float Stun = 20, BlockedTime = .12f;
        const int Reward = 200;
        /// <summary>The health is sent again after this time, for players who joined later.</summary>
        const float HealthInterval = 3;

        Move move;
        float time, blocked, nextSlam, nextCharge, nextHealth, fullHealth, shownHealth = 1;
        Vector3 direction;
        bool landed;
        HealthBars.Bar bar;

        // ---------------------------------------------------------------- all computers

        public override void OnSpawned()
        {
            bar = HealthBars.Add("brute.name");
            fullHealth = Zombie.Health;
        }

        public override void OnRemoved() => HealthBars.Remove(bar);

        public override void OnMessage(byte message, Vector3 value)
        {
            switch (message)
            {
                case (byte)Move.Slam:
                    Zombie.Show(ClipNames.ZombieAttack, .6f);
                    break;
                case (byte)Move.Roar:
                    Zombie.Show(ClipNames.ZombieLook, .8f);
                    SoundPlayer.Play(BruteMod.RoarSound, transform.position, transform);
                    break;
                case (byte)Move.Charge:
                    Zombie.Show(ClipNames.ZombieRun, 1.5f);
                    break;
                case (byte)Move.Dizzy:
                    Zombie.Show(ClipNames.ZombieStagger, .35f);
                    SoundPlayer.Play(SoundNames.MeleeWall, transform.position);
                    break;
                case LandMessage:
                    ShowLanding();
                    break;
                case HealthMessage:
                    bar.Share = value.x;
                    break;
            }
        }

        void ShowLanding()
        {
            const int bursts = 8;
            var up = Quaternion.LookRotation(Vector3.up);
            for (var i = 0; i < bursts; i++)
            {
                var side = Quaternion.Euler(0, i * 360f / bursts, 0) * Vector3.forward;
                EffectPlayer.Play(EffectNames.GroundBurst, transform.position + side * (SlamRadius * .5f), up);
            }
            SoundPlayer.Play(SoundNames.Explosion, transform.position);
        }

        // ---------------------------------------------------------------- decisions, only on the server

        public override void OnThink(float interval)
        {
            ShowHealth();
            if (move != Move.None || Zombie.Target == null) return;
            var distance = Vector3.Distance(transform.position, Zombie.Target.transform.position);
            if (distance < SlamDistance && Time.time > nextSlam) Begin(Move.Slam);
            else if (distance > ChargeNearest && distance < ChargeFarthest && Time.time > nextCharge && IsWayFree()) Begin(Move.Roar);
        }

        bool IsWayFree() => !Physics.Linecast(transform.position + Vector3.up, Zombie.Target.Centre, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);

        void ShowHealth()
        {
            var share = Mathf.Clamp01(Zombie.Health / fullHealth);
            if (Mathf.Approximately(share, shownHealth) && Time.time < nextHealth) return;
            shownHealth = share;
            nextHealth = Time.time + HealthInterval;
            Tell(HealthMessage, new Vector3(share, 0, 0));
        }

        void Begin(Move next)
        {
            move = next;
            time = blocked = 0;
            landed = false;
            Zombie.TakeControl();
            Tell((byte)next);
        }

        void Finish()
        {
            move = Move.None;
            Zombie.GiveBackControl();
        }

        void Update()
        {
            if (!IsServer || move == Move.None) return;
            time += Time.deltaTime;
            switch (move)
            {
                case Move.Slam:
                    if (!landed) FaceTarget();
                    if (!landed && time > SlamLands) Land();
                    if (time > SlamTime) Finish();
                    break;
                case Move.Roar:
                    FaceTarget();
                    if (time > RoarTime) BeginCharge();
                    break;
                case Move.Charge:
                    Charge();
                    break;
                case Move.Dizzy:
                    if (time > DizzyTime) Finish();
                    break;
            }
        }

        void FaceTarget()
        {
            if (Zombie.Target != null) Zombie.TurnTowards(Zombie.Target.transform.position - transform.position, Time.deltaTime);
        }

        void Land()
        {
            landed = true;
            nextSlam = Time.time + SlamWait;
            Tell(LandMessage);
            foreach (var player in PlayerAvatar.All)
            {
                var strength = 1 - Vector3.Distance(player.transform.position, transform.position) / SlamRadius;
                if (!player.IsAlive || strength <= 0) continue;
                player.TakeDamage(SlamDamage * strength, false);
                player.StunRpc(Stun * strength);
            }
            Smash(SlamDistance);
        }

        /// <summary>Breaks the barricades that are close.</summary>
        void Smash(float radius)
        {
            foreach (var hit in Physics.OverlapSphere(transform.position + Vector3.up, radius, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                if (hit.GetComponentInParent<BreakableBarrier>() is { } barrier && barrier != null) barrier.TakeDamage(BarrierDamage);
        }

        void BeginCharge()
        {
            nextCharge = Time.time + ChargeWait;
            direction = Zombie.Target != null ? Zombie.Target.transform.position - transform.position : transform.forward;
            direction.y = 0;
            direction.Normalize();
            Begin(Move.Charge);
        }

        /// <summary>Runs straight ahead, so a player can step aside and let it hit a wall.</summary>
        void Charge()
        {
            var before = transform.position;
            var step = ChargeSpeed * Time.deltaTime;
            Zombie.TurnTowards(direction, Time.deltaTime);
            Zombie.Step(direction * step);
            foreach (var player in PlayerAvatar.All)
            {
                if (!player.IsAlive || Vector3.Distance(player.transform.position, transform.position) > ChargeReach) continue;
                player.TakeDamage(ChargeDamage, true);
                player.StunRpc(Stun);
                Finish();
                return;
            }
            blocked = Vector3.Distance(before, transform.position) < step * .4f ? blocked + Time.deltaTime : 0;
            if (blocked > BlockedTime)
            {
                Smash(ChargeReach);
                Begin(Move.Dizzy);
            }
            else if (time > ChargeTime) Finish();
        }

        // ---------------------------------------------------------------- damage, only on the server

        public override void OnDamage(ref DamageInfo hit)
        {
            hit.stagger = false;
            if (move == Move.Dizzy) hit.amount *= DizzyDamageFactor;
        }

        public override void OnDeath()
        {
            foreach (var session in PlayerSession.All) session.AddMoney(Reward);
            LootDirector.Instance.OpenSupplies(transform.position + Vector3.up);
        }
    }
}
