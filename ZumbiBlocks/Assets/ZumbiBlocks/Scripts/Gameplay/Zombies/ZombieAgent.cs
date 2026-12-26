using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    public enum ZombieState : byte { Rising, Idle, Looking, Chasing, Attacking, Staggered }

    /// <summary>
    /// One zombie. The server runs its senses, movement and attacks. Clients only show the state and position
    /// they receive from the <see cref="ZombieDirector"/>.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent)), DefaultExecutionOrder(-1)]
    public class ZombieAgent : NetworkBehaviour
    {
        const float EyeHeight = 2;
        const float LookChance = .05f;
        const float LookInterval = .5f;
        const float LookTime = 2.5f;
        const float BarrierCheckDistance = 1.2f;
        const float RepathDistance = .6f;
        const float PushOutSpeed = 3;

        /// <summary>Data that never changes during the life of a zombie.</summary>
        struct Traits : INetworkSerializeByMemcpy
        {
            public byte slot, skin, shirt, kind;
            public bool backpack;
            public float speed;
        }

        [SerializeField] internal GameObject backpack;
        [SerializeField] internal Collider[] hitboxes;

        readonly NetworkVariable<Traits> traits = new();
        readonly List<ZombieAbility> abilities = new();
        Traits prepared;
        ZombieKind kind;

        NavMeshAgent agent;
        CapsuleCollider capsule;
        CharacterAnimator animator;
        CharacterRig rig;
        MotionSmoother smoother;
        PlayerAvatar target;
        Vector3 pathGoal, deathForce, barrierDirection;
        /// <summary>Last position accepted by the placed objects.</summary>
        internal Vector3 standing;
        float health, headHealth, stateTime;
        float thinkTimer, switchTimer, lostTime, lookTimer;
        Vector2 damage;
        bool attackLanded, attacksBarrier;
        int sightIndex;

        public byte Slot => traits.Value.slot;
        public ZombieState State { get; private set; }
        /// <summary>Increases with every state change so that repeated states are noticed by clients.</summary>
        public byte Sequence { get; private set; }
        public bool IsRising => State == ZombieState.Rising;
        /// <summary>Seconds since the current state began.</summary>
        public float StateTime
        {
            get => stateTime;
            internal set => stateTime = value;
        }

        public ZombieKind Kind => kind;
        public CharacterRig Rig => rig;
        public CharacterAnimator Animator => animator;

        /// <summary>Player that the zombie follows. Only known on the server.</summary>
        public PlayerAvatar Target
        {
            get => target;
            set => target = value;
        }

        /// <summary>Only known on the server.</summary>
        public float Health
        {
            get => health;
            set => health = value;
        }

        /// <summary>Damage that the head still takes. Only known on the server.</summary>
        public float HeadHealth
        {
            get => headHealth;
            set => headHealth = value;
        }

        /// <summary>Code of a mod moves the zombie, which makes no decisions of its own meanwhile. Only on the server.</summary>
        public bool IsControlled { get; private set; }

        ZombieTuning Tuning => kind.tuning;

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            capsule = GetComponent<CapsuleCollider>();
            rig = GetComponentInChildren<CharacterRig>();
            animator = rig.GetComponent<CharacterAnimator>();
            agent.updateRotation = false;
        }

        /// <summary>Sets the strength of a zombie for the current wave. Call on the server before spawning.</summary>
        public void Prepare(byte slot, int wave, bool carriesBackpack, int kindNumber = 0)
        {
            kind = GameContent.Active.ZombieKindOf(kindNumber);
            health = Tuning.HealthAt(wave);
            headHealth = Tuning.HeadHealthAt(wave);
            damage = Tuning.DamageAt(wave);
            prepared = new Traits
            {
                slot = slot,
                skin = (byte)Random.Range(0, Skins.Length),
                shirt = (byte)Random.Range(0, Shirts.Length),
                kind = (byte)kindNumber,
                backpack = carriesBackpack,
                speed = Tuning.SpeedAt(wave)
            };
        }

        Color[] Skins => kind.skins ?? GameContent.Active.Appearance.ZombieSkins;
        Color[] Shirts => kind.shirts ?? GameContent.Active.Appearance.ZombieShirts;

        public override void OnNetworkSpawn()
        {
            // The values written here travel with the spawn message.
            if (IsServer) traits.Value = prepared;
            kind = GameContent.Active.ZombieKindOf(traits.Value.kind);
            transform.localScale = Vector3.one * kind.size;
            animator.Initialise(GameContent.Active.Clips, false);
            rig.SetColors(Skins[traits.Value.skin], Shirts[traits.Value.shirt]);
            backpack.SetActive(traits.Value.backpack);
            smoother.Snap(transform.position, transform.eulerAngles.y);
            target = null;
            lostTime = switchTimer = 0;
            deathForce = Vector3.zero;
            // Zombies think at different moments so that the cost is spread over many frames.
            thinkTimer = Random.value / Tuning.thinkRate;
            if (IsServer)
            {
                agent.speed = traits.Value.speed;
                agent.enabled = true;
                standing = transform.position;
            }
            State = ZombieState.Rising;
            Sequence = 0;
            stateTime = 0;
            ShowState(0);
            EffectPlayer.Play(EffectNames.GroundBurst, transform.position, Quaternion.LookRotation(Vector3.up));
            ZombieDirector.Instance.Register(this);
            IsControlled = false;
            foreach (var type in kind.abilities)
            {
                var ability = (ZombieAbility)gameObject.AddComponent(type);
                ability.Zombie = this;
                abilities.Add(ability);
            }
            foreach (var ability in abilities) ability.OnSpawned();
            GameEvents.RaiseZombieSpawned(this);
        }

        public override void OnNetworkDespawn()
        {
            agent.enabled = false;
            foreach (var ability in abilities)
            {
                ability.OnRemoved();
                // The object is used again for another zombie.
                Destroy(ability);
            }
            abilities.Clear();
            if (ZombieDirector.Instance != null) ZombieDirector.Instance.Unregister(this);
        }

        void Update()
        {
            if (!IsSpawned) return;
            stateTime += Time.deltaTime;
            if (IsServer)
            {
                StayOutOfObjects(Time.deltaTime);
                UpdateServer(Time.deltaTime);
            }
            else
            {
                smoother.Update(Time.deltaTime);
                transform.SetPositionAndRotation(smoother.Position, Quaternion.Euler(0, smoother.Yaw, 0));
            }
        }

        /// <summary>Moves the zombie without leaving the ground it can walk on. Only on the server.</summary>
        public void Step(Vector3 motion)
        {
            agent.Move(motion);
            StayOutOfObjects(0);
        }

        /// <summary>The navigation moves the zombie without knowing the placed objects, so they hold it back here.</summary>
        void StayOutOfObjects(float delta)
        {
            var reached = transform.position;
            var allowed = WalkBlocker.Constrain(standing, reached, agent.radius, PushOutSpeed * delta);
            if (allowed != reached && agent.isOnNavMesh)
            {
                agent.nextPosition = allowed;
                transform.position = allowed;
            }
            standing = allowed;
        }

        // ---------------------------------------------------------------- view

        /// <summary>Applies a state received from the server.</summary>
        public void Receive(Vector3 position, float yaw, ZombieState state, byte sequence)
        {
            smoother.Receive(position, yaw, Time.unscaledTime);
            if (sequence == Sequence && state == State) return;
            State = state;
            Sequence = sequence;
            stateTime = 0;
            ShowState(state == ZombieState.Attacking || state == ZombieState.Staggered ? .2f : .3f);
        }

        /// <summary>Plays a clip on this computer until the state changes.</summary>
        public void Show(string clip, float speed = 1, float fade = .2f) => animator.Play(BodyLayer.Legs, GameContent.Active.Clips.IndexOf(clip), fade, speed, true);

        void SetState(ZombieState next, float fade = .2f)
        {
            State = next;
            Sequence = (byte)((Sequence + 1) & 15);
            stateTime = 0;
            ShowState(fade);
        }

        void ShowState(float fade)
        {
            var (clip, speed) = State switch
            {
                ZombieState.Rising => (ClipNames.ZombieRise, 0f),
                ZombieState.Looking => (ClipNames.ZombieLook, 0),
                ZombieState.Chasing => (ClipNames.ZombieRun, .2f * traits.Value.speed),
                ZombieState.Attacking => (ClipNames.ZombieAttack, 0),
                ZombieState.Staggered => (ClipNames.ZombieStagger, 0),
                _ => (ClipNames.ZombieIdle, 0)
            };
            var index = GameContent.Active.Clips.IndexOf(clip);
            var restart = State is ZombieState.Rising or ZombieState.Attacking or ZombieState.Staggered;
            animator.Play(BodyLayer.Legs, index, fade, speed > 0 ? speed : GameContent.Active.Clips.SpeedOf(index), restart);
        }

        // ---------------------------------------------------------------- behaviour, only on the server

        void UpdateServer(float delta)
        {
            if (target != null && !target.IsAlive) target = null;
            if (IsControlled) return;
            if (State != ZombieState.Rising && (thinkTimer -= delta) <= 0)
            {
                thinkTimer += 1 / Tuning.thinkRate;
                Think(1 / Tuning.thinkRate);
            }
            switch (State)
            {
                case ZombieState.Rising:
                    if (stateTime >= Tuning.riseTime) SetState(ZombieState.Idle);
                    break;
                case ZombieState.Idle:
                    if (target != null) StartChase();
                    else if ((lookTimer += delta) > LookInterval)
                    {
                        lookTimer = 0;
                        if (Random.value < LookChance) SetState(ZombieState.Looking);
                    }
                    break;
                case ZombieState.Looking:
                    if (target != null) StartChase();
                    else if (stateTime > LookTime) SetState(ZombieState.Idle, .5f);
                    break;
                case ZombieState.Chasing:
                    UpdateChase(delta);
                    break;
                case ZombieState.Attacking:
                    UpdateAttack(delta);
                    break;
                case ZombieState.Staggered:
                    Step(transform.forward * (-Tuning.staggerSpeed * delta));
                    if (stateTime < Tuning.staggerTime) break;
                    if (target != null) StartChase();
                    else SetState(ZombieState.Idle);
                    break;
            }
        }

        /// <summary>Stops the zombie and leaves its movement to code of a mod, until <see cref="GiveBackControl"/> is called.</summary>
        public void TakeControl()
        {
            if (!IsServer || IsControlled) return;
            Halt();
            IsControlled = true;
        }

        public void GiveBackControl()
        {
            if (!IsControlled) return;
            IsControlled = false;
            SetState(ZombieState.Idle);
        }

        void StartChase()
        {
            pathGoal = Vector3.positiveInfinity;
            lostTime = 0;
            SetState(ZombieState.Chasing, .3f);
        }

        void UpdateChase(float delta)
        {
            if (target == null)
            {
                Halt();
                SetState(ZombieState.Idle);
                return;
            }
            agent.isStopped = false;
            agent.speed = traits.Value.speed;
            var direction = agent.desiredVelocity;
            if (direction.sqrMagnitude < .01f) direction = target.transform.position - transform.position;
            TurnTowards(direction, delta);
            if (Vector3.Distance(transform.position, target.transform.position) < Tuning.attackDistance) StartAttack(false);
        }

        void StartAttack(bool onBarrier)
        {
            Halt();
            attackLanded = false;
            attacksBarrier = onBarrier;
            SetState(ZombieState.Attacking);
        }

        void UpdateAttack(float delta)
        {
            if (attacksBarrier) TurnTowards(barrierDirection, delta);
            else if (target != null)
            {
                var offset = target.transform.position - transform.position;
                TurnTowards(offset, delta);
                if (offset.magnitude > Tuning.attackApproachDistance)
                    Step(transform.forward * (traits.Value.speed * .5f * delta));
            }
            if (!attackLanded && stateTime > Tuning.hitWindow.x && stateTime < Tuning.hitWindow.y) TryHit();
            if (stateTime < Tuning.attackTime) return;
            if (target != null) StartChase();
            else SetState(ZombieState.Idle);
        }

        void TryHit()
        {
            var origin = transform.position + Vector3.up * (PlayerMotor.CentreHeight + .3f);
            // Low barriers do not reach the arms, so a second check runs at waist height.
            if (!Strike(origin)) Strike(transform.position + Vector3.up * .6f);
        }

        bool Strike(Vector3 origin)
        {
            if (!Physics.Raycast(origin, transform.forward, out var hit, Tuning.attackReach, GameLayers.ZombieAttackMask, QueryTriggerInteraction.Ignore)) return false;
            var amount = Random.Range(damage.x, damage.y);
            if (hit.collider.TryGetComponent<PlayerAvatar>(out var player))
            {
                attackLanded = true;
                player.TakeDamage(amount, Random.value < Tuning.bleedChance);
                MatchEffects.PlayForAll(EffectNames.BloodSmall, hit.point, Quaternion.LookRotation(hit.normal));
                MatchEffects.SoundForAll(SoundNames.ZombieHitPlayer, hit.point);
                return true;
            }
            var barrier = hit.collider.GetComponentInParent<BreakableBarrier>();
            if (barrier == null) return false;
            attackLanded = true;
            barrier.TakeDamage(amount);
            MatchEffects.PlayForAll(Surface.EffectFor(hit), hit.point, Quaternion.LookRotation(hit.normal));
            MatchEffects.SoundForAll(SoundNames.ZombieHitWood, hit.point);
            return true;
        }

        public void TurnTowards(Vector3 direction, float delta)
        {
            direction.y = 0;
            if (direction.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 10 * delta);
        }

        void Halt()
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
            agent.velocity = Vector3.zero;
        }

        // ---------------------------------------------------------------- senses, only on the server

        void Think(float interval)
        {
            foreach (var ability in abilities) ability.OnThink(interval);
            if (IsControlled) return;
            if (target == null) LookForPlayers(float.PositiveInfinity);
            else if ((switchTimer += interval) > Tuning.switchTargetInterval)
            {
                switchTimer = 0;
                LookForPlayers(Vector3.Distance(target.transform.position, transform.position) / Tuning.switchTargetFactor);
            }
            if (State != ZombieState.Chasing || target == null || !agent.isOnNavMesh) return;

            var goal = target.transform.position;
            if ((goal - pathGoal).sqrMagnitude > RepathDistance * RepathDistance)
            {
                pathGoal = goal;
                agent.SetDestination(goal);
            }

            // Without a way to the player the zombie loses interest after a moment.
            var stuck = !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete && agent.velocity.sqrMagnitude < .1f;
            lostTime = stuck ? lostTime + interval : 0;
            if (lostTime > Tuning.forgetTime)
            {
                target = null;
                return;
            }
            if (IsBarrierAhead()) StartAttack(true);
        }

        bool IsBarrierAhead()
        {
            var direction = agent.desiredVelocity.sqrMagnitude > .01f ? agent.desiredVelocity.normalized : transform.forward;
            var origin = transform.position + Vector3.up * .7f;
            if (!Physics.SphereCast(origin, .25f, direction, out var hit, BarrierCheckDistance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<BreakableBarrier>() == null) return false;
            barrierDirection = hit.point - origin;
            return true;
        }

        /// <summary>Checks one player per call and targets it when it is visible and closer than the limit.</summary>
        void LookForPlayers(float limit)
        {
            var players = PlayerAvatar.All;
            if (players.Count == 0) return;
            sightIndex = (sightIndex + 1) % players.Count;
            var player = players[sightIndex];
            if (player == target || !player.IsAlive) return;
            var distance = Vector3.Distance(player.transform.position, transform.position);
            if (distance >= limit || distance > SightRange(player)) return;
            if (!ZombieDirector.Instance.TakeSightCheck()) return;
            var eyes = transform.position + Vector3.up * EyeHeight;
            var chest = player.transform.position + Vector3.up * PlayerMotor.CentreHeight;
            if (!Physics.Linecast(eyes, chest, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) target = player;
        }

        float SightRange(PlayerAvatar player)
        {
            var inFront = transform.InverseTransformPoint(player.transform.position).z > 0;
            return inFront ? Tuning.frontSight * player.Exposure : Tuning.backSight * player.ExposureBack;
        }

        /// <summary>A noise attracts zombies that are not following anyone.</summary>
        public void Hear(PlayerAvatar player)
        {
            if (State != ZombieState.Rising && target == null) target = player;
        }

        // ---------------------------------------------------------------- damage, only on the server

        public void Stagger()
        {
            if (!IsServer || !IsSpawned || State == ZombieState.Rising || IsControlled) return;
            Halt();
            SetState(ZombieState.Staggered);
        }

        public void TakeDamage(DamageInfo hit)
        {
            if (!IsServer || !IsSpawned || health <= 0) return;
            foreach (var ability in abilities) ability.OnDamage(ref hit);
            var factor = target == null && !hit.ignoresSurprise ? Tuning.unawareDamageFactor : 1;
            health -= hit.amount * factor;
            if (hit.head) headHealth -= hit.amount * factor;
            deathForce += hit.force;
            if (headHealth <= 0) health = 0;
            if (health > 0)
            {
                if (hit.stagger) Stagger();
                // Being hurt reveals the attacker.
                if (target == null && PlayerAvatar.TryGet(hit.attacker, out var player) && player.IsAlive) target = player;
                return;
            }
            Die(hit.attacker);
        }

        void Die(ulong killer)
        {
            var headshot = headHealth <= 0;
            foreach (var ability in abilities) ability.OnDeath();
            GameEvents.RaiseZombieKilled(this, PlayerAvatar.TryGet(killer, out var player) ? player : null);
            DieRpc(headshot ? Vector3.zero : Vector3.ClampMagnitude(deathForce, 300), headshot);
            MatchController.Instance.ZombieKilled(killer);
            if (traits.Value.backpack) LootDirector.Instance.DropBackpackItem(transform.position + Vector3.up * PlayerMotor.CentreHeight);
            NetworkObject.Despawn();
        }

        internal void Tell(ZombieAbility ability, byte message, Vector3 value) => AbilityRpc((byte)abilities.IndexOf(ability), message, value);

        [Rpc(SendTo.ClientsAndHost)]
        void AbilityRpc(byte ability, byte message, Vector3 value)
        {
            if (ability < abilities.Count) abilities[ability].OnMessage(message, value);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void DieRpc(Vector3 force, bool headshot)
        {
            var body = Ragdoll.Spawn(rig, force);
            if (headshot)
            {
                EffectPlayer.Play(EffectNames.BloodHead, body.Rig.Head.position, Quaternion.LookRotation(Vector3.up));
                body.RemoveHead();
                body.BleedFromNeck();
            }
            body.Expire(PlayerAvatar.Tuning.bodyTime);
        }
    }
}
