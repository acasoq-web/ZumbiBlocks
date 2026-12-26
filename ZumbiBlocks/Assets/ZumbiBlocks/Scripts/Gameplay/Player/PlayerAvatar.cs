using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    public enum LifeState : byte { Alive, Downed, Dead }

    /// <summary>Clip played by one body layer, shared with the other players.</summary>
    public struct LayerPose : INetworkSerializeByMemcpy, IEquatable<LayerPose>
    {
        public byte clip, sequence;
        public float speed;

        public bool Equals(LayerPose other) => clip == other.clip && sequence == other.sequence && speed.Equals(other.speed);
    }

    /// <summary>Position and view of a player, sent many times per second.</summary>
    public struct PlayerPose : INetworkSerializeByMemcpy
    {
        public Vector3 position;
        public short yaw;
        public sbyte pitch, lean;
        public byte exposure, exposureBack;
    }

    /// <summary>
    /// The body of a player in the match. The owner moves it and decides its actions, the server owns health,
    /// damage and everything that changes the world.
    /// </summary>
    public class PlayerAvatar : NetworkBehaviour
    {
        const float PoseRate = 20;
        const float NoiseInterval = 1;
        const float DespawnDelay = 1.5f;

        static readonly List<PlayerAvatar> all = new();

        [SerializeField] internal Light bodyLight;
        [SerializeField] internal ParticleSystem bleedEffect;
        [SerializeField] internal CapsuleCollider remoteBody;

        internal readonly NetworkVariable<float> health = new(100);
        internal readonly NetworkVariable<LifeState> life = new();
        internal readonly NetworkVariable<byte> bleeding = new();
        readonly NetworkVariable<bool> beingRevived = new();
        readonly NetworkVariable<ushort> heldItem = new(ItemStack.None, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<ushort> beltItem = new(ItemStack.None, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<bool> armsFollowView = new(true, writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<LayerPose> legs = new(writePerm: NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<LayerPose> arms = new(writePerm: NetworkVariableWritePermission.Owner);

        readonly AttackValidator validator = new();
        MotionSmoother smoother;
        CharacterAnimator animator;
        Ragdoll body;
        ulong reviver;
        float bleedTimer, downedTimer, poseTimer, noiseTimer, lastNoise, stepCounter;
        float remotePitch, remoteLean, shownPitch, shownLean;
        int downs;

        public static ReadOnlyItems<PlayerAvatar> All => all;
        public static PlayerAvatar Local { get; private set; }

        public CharacterRig Rig { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerLook Look { get; private set; }
        public PlayerArms Arms { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public HeldItemView Held { get; private set; }

        public static PlayerTuning Tuning => GameContent.Active.Player;
        public PlayerSession Session => PlayerSession.Find(OwnerClientId);
        /// <summary>Only the server can change it.</summary>
        public float Health
        {
            get => health.Value;
            set => health.Value = value;
        }

        public Vector3 Centre => transform.position + Vector3.up * PlayerMotor.CentreHeight;
        public LifeState Life => life.Value;
        public bool IsAlive => IsSpawned && life.Value == LifeState.Alive;
        public bool IsBleeding => bleeding.Value > 0;
        public bool IsBeingRevived => beingRevived.Value;
        public bool ArmsFollowView { get => armsFollowView.Value; set => armsFollowView.Value = value; }
        public ushort HeldItem { set => heldItem.Value = value; }
        public bool HasBeltLight => beltItem.Value != ItemStack.None;
        /// <summary>Seconds left before a downed player dies. Known by the server and the owner.</summary>
        public float DownedTimeLeft => Mathf.Max(0, Tuning.downedTime - downedTimer);

        /// <summary>How visible the player is from the front and from behind, from 0 to 1.</summary>
        public float Exposure { get; private set; } = 1;
        public float ExposureBack { get; private set; } = 1;
        public float Noise { get; private set; }

        /// <summary>Short text shown to the local player, for example the name of a collected item.</summary>
        public event Action<string, Color> Message;
        public event Action HitConfirmed;
        public event Action Wounded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            all.Clear();
            Local = null;
        }

        public static bool TryGet(ulong clientId, out PlayerAvatar avatar)
        {
            avatar = all.Find(player => player.OwnerClientId == clientId);
            return avatar != null;
        }

        void Awake()
        {
            Rig = GetComponentInChildren<CharacterRig>();
            animator = Rig.GetComponent<CharacterAnimator>();
            Motor = GetComponent<PlayerMotor>();
            Look = GetComponent<PlayerLook>();
            Arms = GetComponent<PlayerArms>();
            Interactor = GetComponent<PlayerInteractor>();
            Held = GetComponent<HeldItemView>();
        }

        public override void OnNetworkSpawn()
        {
            all.Add(this);
            animator.Initialise(GameContent.Active.Clips, true);
            smoother.Snap(transform.position, transform.eulerAngles.y);
            Held.Initialise(this);
            life.OnValueChanged += OnLifeChanged;
            life.OnValueChanged += (_, current) => GameEvents.RaisePlayerLifeChanged(this, current);
            health.OnValueChanged += OnHealthChanged;
            beltItem.OnValueChanged += OnBeltChanged;
            bleeding.OnValueChanged += OnBleedingChanged;
            if (IsOwner)
            {
                Local = this;
                bodyLight.enabled = true;
                Motor.Begin();
                Look.Begin();
                Arms.Begin(Session != null ? Session.TakeLoadout() : Array.Empty<string>());
            }
            else
            {
                Motor.enabled = Look.enabled = Arms.enabled = Interactor.enabled = false;
                bodyLight.enabled = false;
                heldItem.OnValueChanged += OnHeldItemChanged;
                legs.OnValueChanged += OnLegsChanged;
                arms.OnValueChanged += OnArmsChanged;
                PlayRemote(BodyLayer.Legs, legs.Value, 0);
                PlayRemote(BodyLayer.Arms, arms.Value, 0);
                Held.Show(heldItem.Value);
            }
            Held.ShowBelt(beltItem.Value);
            Motor.SetLocalControl(IsOwner);
            remoteBody.enabled = !IsOwner;
            OnBleedingChanged(0, bleeding.Value);
            RefreshAppearance();
            if (life.Value != LifeState.Alive) OnLifeChanged(LifeState.Alive, life.Value);
            GameEvents.RaisePlayerSpawned(this);
        }

        public override void OnNetworkDespawn()
        {
            all.Remove(this);
            if (Local == this) Local = null;
            if (body != null) body.Expire(life.Value == LifeState.Dead ? Tuning.bodyTime : 0);
        }

        public void RefreshAppearance()
        {
            if (Session != null) Rig.SetAppearance(Session.Appearance, GameContent.Active.Appearance);
        }

        void Update()
        {
            if (!IsSpawned) return;
            if (IsServer) UpdateServer();
            if (IsOwner) UpdateOwner();
            else UpdateRemote();
            if (IsAlive) UpdateFootsteps();
        }

        // ---------------------------------------------------------------- owner

        void UpdateOwner()
        {
            if (life.Value == LifeState.Downed && !IsServer && !beingRevived.Value) downedTimer += Time.deltaTime;
            if (!IsAlive) return;
            var night = DayNightCycle.Visibility;
            Exposure = HasBeltLight ? 1 : (Motor.IsLow ? Tuning.crouchedExposure : 1) * night;
            ExposureBack = HasBeltLight ? 1 : (Motor.IsLow ? 0 : 1) * night;
            bodyLight.enabled = !HasBeltLight;
            bodyLight.intensity = .4f + .2f * DayNightCycle.Daylight;
            bodyLight.range = 30 + 250 * DayNightCycle.Daylight;

            poseTimer += Time.deltaTime;
            if (poseTimer < 1 / PoseRate) return;
            poseTimer = 0;
            SendPoseRpc(new PlayerPose
            {
                position = transform.position,
                yaw = (short)(Mathf.DeltaAngle(0, transform.eulerAngles.y) * 180),
                pitch = (sbyte)Look.Pitch,
                lean = (sbyte)Look.Lean,
                exposure = (byte)(Exposure * 255),
                exposureBack = (byte)(ExposureBack * 255)
            });
        }

        /// <summary>Plays a clip on the owner and tells the other players about it.</summary>
        public void Play(BodyLayer layer, string clip, float fade, float speed = 0, bool restart = false)
        {
            var clips = GameContent.Active.Clips;
            var index = clips.IndexOf(clip);
            if (speed == 0) speed = clips.SpeedOf(index);
            animator.Play(layer, index, fade, speed, restart);
            var variable = layer == BodyLayer.Legs ? legs : arms;
            var pose = variable.Value;
            variable.Value = new LayerPose
            {
                clip = index,
                speed = speed,
                sequence = (byte)(restart ? pose.sequence + 1 : pose.sequence)
            };
        }

        /// <summary>Plays a clip only on this machine. Used for shots, which are announced on their own.</summary>
        public void PlayLocal(BodyLayer layer, string clip, float fade, float speed) =>
            animator.Play(layer, clip, fade, speed, true);

        public byte CurrentClip(BodyLayer layer) => animator.CurrentClip(layer);

        public void ShowMessage(string text, Color color) => Message?.Invoke(text, color);

        /// <summary>Makes a noise that nearby zombies can hear. Steady noises are repeated once per second.</summary>
        public void SetNoise(float level)
        {
            noiseTimer += Time.deltaTime;
            if (level > lastNoise || (level > 0 && noiseTimer > NoiseInterval))
            {
                noiseTimer = 0;
                NoiseRpc(level / Tuning.noisePerMetre);
            }
            lastNoise = level;
            Noise = level > Noise ? level : Mathf.Lerp(Noise, level, 4 * Time.deltaTime);
        }

        public void SetBelt(ushort item) => beltItem.Value = item;

        // ---------------------------------------------------------------- remote copies

        void UpdateRemote()
        {
            smoother.Update(Time.deltaTime);
            transform.SetPositionAndRotation(smoother.Position, Quaternion.Euler(0, smoother.Yaw, 0));
            shownPitch = Mathf.Lerp(shownPitch, remotePitch, 12 * Time.deltaTime);
            shownLean = Mathf.Lerp(shownLean, remoteLean, 12 * Time.deltaTime);
        }

        void LateUpdate()
        {
            if (!IsSpawned || IsOwner || !IsAlive) return;
            Rig.ApplyView(transform, shownPitch, shownLean, armsFollowView.Value, Quaternion.identity);
        }

        void OnLegsChanged(LayerPose _, LayerPose pose) => PlayRemote(BodyLayer.Legs, pose, .3f);
        void OnArmsChanged(LayerPose old, LayerPose pose) => PlayRemote(BodyLayer.Arms, pose, .2f, old.sequence != pose.sequence);
        void OnHeldItemChanged(ushort _, ushort item) => Held.Show(item);
        void OnBeltChanged(ushort _, ushort item) => Held.ShowBelt(item);

        void PlayRemote(BodyLayer layer, LayerPose pose, float fade, bool restart = false)
        {
            if (pose.speed == 0) pose = new LayerPose { clip = GameContent.Active.Clips.IndexOf(layer == BodyLayer.Legs ? ClipNames.LegsIdle : ClipNames.ArmsIdle), speed = .2f };
            animator.Play(layer, pose.clip, fade, pose.speed, restart);
        }

        void UpdateFootsteps()
        {
            var rate = GameContent.Active.Clips.NameOf(animator.CurrentClip(BodyLayer.Legs)) switch
            {
                ClipNames.LegsForward or ClipNames.LegsSide => 225,
                ClipNames.LegsCrouchForward or ClipNames.LegsCrouchLeft or ClipNames.LegsCrouchRight => 112,
                ClipNames.LegsBack => 245,
                ClipNames.LegsCrouchBack => 122,
                ClipNames.LegsSprint => 210,
                _ => 0
            };
            if (rate == 0)
            {
                stepCounter = 0;
                return;
            }
            stepCounter += rate * Time.deltaTime;
            if (stepCounter < 100) return;
            stepCounter -= 100;
            SoundPlayer.Play(SoundNames.Footstep, transform.position);
        }

        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable)]
        void SendPoseRpc(PlayerPose pose)
        {
            smoother.Receive(pose.position, pose.yaw / 180f, Time.unscaledTime);
            remotePitch = pose.pitch;
            remoteLean = pose.lean;
            Exposure = pose.exposure / 255f;
            ExposureBack = pose.exposureBack / 255f;
        }

        // ---------------------------------------------------------------- shooting

        /// <summary>Fires the held weapon on this machine and shows the shot to the others.</summary>
        public void Fire(FirearmDefinition weapon, float spread, bool aiming)
        {
            var seed = (ushort)UnityEngine.Random.Range(0, ushort.MaxValue);
            var origin = Held.Muzzle.position;
            var direction = aiming ? Look.DirectionToTarget(origin) : Held.MuzzleDirection;
            Launch(weapon, origin, direction, spread, seed, true);
            FireRpc(weapon.Id, origin, direction, spread, seed, aiming);
        }

        [Rpc(SendTo.NotMe)]
        void FireRpc(ushort item, Vector3 origin, Vector3 direction, float spread, ushort seed, bool aiming)
        {
            if (GameContent.Active.Items.Get(item) is not FirearmDefinition weapon) return;
            if (IsServer && weapon.Projectile == ProjectileKind.Rocket && !AcceptRocket(weapon)) return;
            var clip = aiming ? weapon.AimFireClip : weapon.FireClip;
            if (IsAlive) PlayLocal(BodyLayer.Arms, clip, 0, aiming ? weapon.AimFireClipSpeed : weapon.FireClipSpeed);
            Launch(weapon, origin, direction, spread, seed, false);
        }

        bool AcceptRocket(FirearmDefinition weapon)
        {
            validator.WeaponChanged(heldItem.Value, Time.time);
            return validator.Accept(weapon.Id, weapon, Time.time);
        }

        void Launch(FirearmDefinition weapon, Vector3 origin, Vector3 direction, float spread, ushort seed, bool mine)
        {
            Held.ShowShot(weapon, origin, direction);
            for (var i = 0; i < weapon.Pellets; i++)
            {
                var path = ShotPattern.Direction(direction, spread, seed, i);
                if (weapon.Projectile == ProjectileKind.Rocket) Rocket.Launch(weapon, origin, path, OwnerClientId, IsServer);
                else BulletSystem.Fire(origin, path, weapon.ProjectileSpeed, mine ? hit => BulletHit(weapon, path, hit) : null);
            }
        }

        void BulletHit(FirearmDefinition weapon, Vector3 direction, RaycastHit hit)
        {
            if (!IsSpawned) return;
            if (hit.collider.TryGetComponent<Hitbox>(out var box))
            {
                if (box.Owner.IsRising) return;
                HitConfirmed?.Invoke();
                HitZombieRpc(box.Owner, weapon.Id, box.IsHead, direction);
            }
            else if (HitBarrier(weapon, hit)) HitConfirmed?.Invoke();
        }

        /// <summary>Reports a hit on a barricade or on sandbags. False when the object cannot break.</summary>
        public bool HitBarrier(ItemDefinition weapon, RaycastHit hit)
        {
            if (!hit.collider.TryGetComponent<BreakableBarrier>(out var barrier) || !barrier.IsSpawned) return false;
            HitBarrierRpc(barrier, weapon.Id);
            return true;
        }

        /// <summary>Reports a hit seen by the owner. The server decides whether it counts and how much it hurts.</summary>
        [Rpc(SendTo.Server)]
        public void HitZombieRpc(NetworkBehaviourReference target, ushort item, bool head, Vector3 direction)
        {
            if (!target.TryGet(out ZombieAgent zombie) || !AcceptHit(item, zombie.transform.position, out var definition, out var amount)) return;
            var melee = definition as MeleeDefinition;
            zombie.TakeDamage(new DamageInfo
            {
                attacker = OwnerClientId, head = head, amount = amount, stagger = melee != null && melee.Blunt,
                force = direction.normalized * (definition is FirearmDefinition firearm ? firearm.Push : 40)
            });
        }

        [Rpc(SendTo.Server)]
        void HitBarrierRpc(NetworkBehaviourReference target, ushort item)
        {
            if (target.TryGet(out BreakableBarrier barrier) && AcceptHit(item, barrier.transform.position, out _, out var amount)) barrier.TakeDamage(amount);
        }

        /// <summary>Checks a reported hit on the server and finds how much it hurts.</summary>
        bool AcceptHit(ushort item, Vector3 place, out ItemDefinition definition, out float amount)
        {
            const float tolerance = 2;
            amount = 0;
            definition = GameContent.Active.Items.Get(item);
            validator.WeaponChanged(heldItem.Value, Time.time);
            if (definition == null || !validator.Accept(item, definition, Time.time)) return false;
            switch (definition)
            {
                case FirearmDefinition firearm:
                    amount = firearm.Damage;
                    return true;
                case MeleeDefinition melee:
                    amount = melee.Damage + UnityEngine.Random.Range(0, melee.DamageVariation);
                    return Vector3.Distance(place, transform.position) <= melee.Range + tolerance;
                default:
                    return false;
            }
        }

        [Rpc(SendTo.Server)]
        public void PushZombieRpc(NetworkBehaviourReference target)
        {
            if (target.TryGet(out ZombieAgent zombie) && Vector3.Distance(zombie.transform.position, transform.position) < Tuning.pushRange + 2)
                zombie.Stagger();
        }

        [Rpc(SendTo.Owner)]
        public void HitMarkerRpc() => HitConfirmed?.Invoke();

        // ---------------------------------------------------------------- actions seen by others

        [Rpc(SendTo.NotMe)]
        public void ReloadRpc(ushort item)
        {
            if (GameContent.Active.Items.Get(item) is FirearmDefinition weapon) Held.PlayReload(weapon);
        }

        /// <summary>Plays a sound here and on every other machine.</summary>
        public void ShareSound(string cue, Vector3 position)
        {
            SoundPlayer.Play(cue, position);
            SoundRpc(GameContent.Active.Sound(cue).Id, position);
        }

        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable)]
        void SoundRpc(byte cue, Vector3 position) => SoundPlayer.Play(GameContent.Active.Sound(cue), position);

        /// <summary>Plays an effect here and on every other machine.</summary>
        public void ShareEffect(string effect, Vector3 position, Quaternion rotation)
        {
            EffectPlayer.Play(effect, position, rotation);
            EffectRpc(GameContent.Active.EffectIndex(effect), position, rotation);
        }

        [Rpc(SendTo.NotMe, Delivery = RpcDelivery.Unreliable)]
        void EffectRpc(byte effect, Vector3 position, Quaternion rotation) => EffectPlayer.Play(effect, position, rotation);

        // ---------------------------------------------------------------- requests to the server

        [Rpc(SendTo.Server)]
        void NoiseRpc(float distance)
        {
            if (ZombieDirector.Instance != null) ZombieDirector.Instance.HearNoise(this, distance);
        }

        [Rpc(SendTo.Server)]
        public void ConsumeRpc(ushort item)
        {
            if (!IsAlive || GameContent.Active.Items.Get(item) is not ConsumableDefinition consumable) return;
            if (consumable.StopsBleeding) bleeding.Value = 0;
            health.Value = Mathf.Min(Tuning.health, health.Value + consumable.Healing);
            if (consumable.CallsSupplies) LootDirector.Instance.DropSupplies();
        }

        [Rpc(SendTo.Server)]
        public void ThrowRpc(ushort item, Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            if (GameContent.Active.Items.Get(item) is ThrowableDefinition throwable)
                ThrownItem.Spawn(throwable, position, rotation, Vector3.ClampMagnitude(velocity, throwable.ThrowSpeed), OwnerClientId);
        }

        [Rpc(SendTo.Server)]
        public void PlaceRpc(ushort item, Vector3 position, float yaw)
        {
            if (GameContent.Active.Items.Get(item) is not DeployableDefinition deployable) return;
            if (Vector3.Distance(position, transform.position) > Tuning.placeRange + 4) return;
            var placed = Instantiate(deployable.PlacedPrefab, position, Quaternion.Euler(0, yaw, 0));
            placed.GetComponent<Deployable>().Owner = OwnerClientId;
            placed.GetComponent<NetworkObject>().Spawn(true);
        }

        [Rpc(SendTo.Server)]
        public void DropRpc(ItemStack stack, Vector3 position, float yaw)
        {
            if (GameContent.Active.Items.Get(stack.item) != null)
                LootDirector.Instance.SpawnItem(stack, position, yaw, GameContent.Active.Match.droppedItemLifetime);
        }

        [Rpc(SendTo.Server)]
        void DropAllRpc(ItemStack[] stacks)
        {
            foreach (var stack in stacks)
            {
                var offset = new Vector3(UnityEngine.Random.Range(-1f, 1), UnityEngine.Random.Range(.7f, 1.7f), UnityEngine.Random.Range(-1f, 1));
                if (GameContent.Active.Items.Get(stack.item) != null)
                    LootDirector.Instance.SpawnItem(stack, transform.position + offset, UnityEngine.Random.Range(0, 360f), GameContent.Active.Match.droppedItemLifetime);
            }
        }

        [Rpc(SendTo.Server)]
        public void FallRpc(float damage) => TakeDamage(damage, false);

        [Rpc(SendTo.Owner)]
        public void ReceiveItemRpc(ItemStack stack)
        {
            if (Arms.Inventory.TryAdd(stack))
            {
                ShowMessage(GameContent.Active.Items.Get(stack.item).DisplayName, Color.yellow);
                Arms.RefreshHeldItem();
            }
            else DropRpc(stack, transform.position + Vector3.up * PlayerMotor.CentreHeight, transform.eulerAngles.y);
        }

        [Rpc(SendTo.Owner)]
        public void ReceiveAmmoRpc(float factor)
        {
            var slot = Arms.Inventory.AmmoSlot();
            if (slot < 0) return;
            var weapon = (FirearmDefinition)Arms.Inventory.DefinitionAt(slot);
            Arms.Inventory.AddRounds(slot, Mathf.Max(1, (int)(weapon.CrateRounds * factor)));
            ShowMessage(Texts.Get("message.ammo"), Color.yellow);
        }

        [Rpc(SendTo.Owner)]
        public void StunRpc(float strength) => Look.Stun(strength);

        // ---------------------------------------------------------------- health, only on the server

        public void TakeDamage(float amount, bool causesBleeding)
        {
            if (!IsServer || !IsAlive || amount <= 0) return;
            var protectedNow = MatchController.Instance != null && !MatchController.Instance.HasStarted;
            health.Value = Mathf.Max(protectedNow ? 1 : 0, health.Value - amount);
            if (causesBleeding)
            {
                bleeding.Value = (byte)Mathf.Min(byte.MaxValue, bleeding.Value + 1);
                bleedTimer = Tuning.bleedTime;
            }
            if (health.Value <= 0) GoDown();
        }

        /// <summary>Knocks the player down, who can then be revived. Only on the server.</summary>
        public void GoDown()
        {
            health.Value = 0;
            bleeding.Value = 0;
            beingRevived.Value = false;
            downedTimer = 0;
            downs++;
            if (Session != null) MatchChat.Announce("chat.dying", Session.DisplayName, ChatColor.Red);
            if (downs > Tuning.revives) Die();
            else life.Value = LifeState.Downed;
        }

        /// <summary>Only on the server.</summary>
        public void Die()
        {
            life.Value = LifeState.Dead;
            if (Session != null) Session.MarkDead();
            Invoke(nameof(Remove), DespawnDelay);
        }

        void Remove()
        {
            if (IsSpawned) NetworkObject.Despawn();
        }

        void UpdateServer()
        {
            if (life.Value == LifeState.Alive && bleeding.Value > 0)
            {
                bleedTimer -= Time.deltaTime;
                TakeDamage(bleeding.Value * Time.deltaTime, false);
                if (bleedTimer <= 0) bleeding.Value = 0;
            }
            if (life.Value != LifeState.Downed) return;
            if (beingRevived.Value)
            {
                if (!TryGet(reviver, out var helper) || !helper.IsAlive) beingRevived.Value = false;
                return;
            }
            downedTimer += Time.deltaTime;
            if (downedTimer >= Tuning.downedTime) Die();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BeginReviveRpc(RpcParams request = default)
        {
            if (life.Value != LifeState.Downed || beingRevived.Value) return;
            reviver = request.Receive.SenderClientId;
            beingRevived.Value = true;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void EndReviveRpc(bool success, RpcParams request = default)
        {
            if (!beingRevived.Value || request.Receive.SenderClientId != reviver) return;
            beingRevived.Value = false;
            if (!success || life.Value != LifeState.Downed) return;
            health.Value = Tuning.health;
            life.Value = LifeState.Alive;
            var session = PlayerSession.Find(reviver);
            if (session != null) session.AddMoney(GameContent.Active.Match.reviveReward);
        }

        // ---------------------------------------------------------------- life changes on every machine

        void OnHealthChanged(float old, float current)
        {
            // Bleeding drains health in tiny steps, which must not flash the screen.
            if (IsOwner && old - current > 1) Wounded?.Invoke();
        }

        void OnBleedingChanged(byte _, byte count)
        {
            if (count > 0) bleedEffect.Play();
            else bleedEffect.Stop();
        }

        void OnLifeChanged(LifeState old, LifeState current)
        {
            var alive = current == LifeState.Alive;
            if (!alive && body == null)
            {
                body = Ragdoll.SpawnStiff(Rig);
                body.Rig.SetAppearance(Session != null ? Session.Appearance : default, GameContent.Active.Appearance);
                body.gameObject.AddComponent<DownedBody>().Initialise(this, body);
                EffectPlayer.Play(EffectNames.BloodBurst, body.Core.position, Quaternion.LookRotation(Vector3.up));
            }
            Rig.gameObject.SetActive(alive);
            remoteBody.enabled = alive && !IsOwner;
            if (alive && body != null)
            {
                var ground = body.Core.position;
                Destroy(body.gameObject);
                body = null;
                downedTimer = 0;
                animator.Play(BodyLayer.Legs, ClipNames.LegsIdle, 0, .2f);
                if (IsOwner) Motor.Teleport(ground);
            }
            if (!IsOwner) return;
            // The light stays on while waiting for help.
            bodyLight.enabled = current != LifeState.Dead && !HasBeltLight;
            Motor.enabled = Arms.enabled = Interactor.enabled = alive;
            Motor.SetLocalControl(alive);
            Look.FollowBody(alive ? null : body);
            if (alive) Arms.Restart();
            else Arms.Interrupt();
            if (current == LifeState.Dead) DropAllRpc(Arms.Inventory.TakeAll());
        }
    }
}
