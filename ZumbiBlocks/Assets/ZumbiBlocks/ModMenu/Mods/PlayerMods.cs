using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Health, flight and position of the local player.</summary>
    class PlayerMods
    {
        const float AimRange = 400;

        readonly ModSettings settings;
        PlayerAvatar player;
        NetworkVariable<float> health;
        NetworkVariable<LifeState> life;
        bool wounding, flying;

        public PlayerMods(ModSettings settings) => this.settings = settings;

        /// <summary>Real time of this frame. Flights keep their speed in slow motion and while the time is stopped.</summary>
        public static float FrameTime => Time.timeScale > 0 ? Time.deltaTime / Time.timeScale : Time.unscaledDeltaTime;

        /// <summary>This machine runs the match, so it may change health, zombies and waves.</summary>
        public static bool IsHost => MatchController.Instance != null && MatchController.Instance.IsSpawned && MatchController.Instance.IsServer;

        public static PlayerAvatar Alive => PlayerAvatar.Local != null && PlayerAvatar.Local.IsAlive ? PlayerAvatar.Local : null;

        public Vector3? SavedPlace { get; private set; }

        public void Update()
        {
            Follow(PlayerAvatar.Local);
            UpdateFlight();
            if (!IsHost) return;
            if (player != null && settings.godMode && player.bleeding.Value > 0) player.bleeding.Value = 0;
            var session = PlayerSession.Local;
            if (settings.keepPlaying && player == null && session != null && session.IsDead) WaitForBody(session, true);
        }

        /// <summary>Listens to the body the player has at the moment.</summary>
        void Follow(PlayerAvatar current)
        {
            if (ReferenceEquals(current, player)) return;
            StopWatching();
            player = current;
            flying = false;
            if (player == null || !IsHost) return;
            health = player.health;
            life = player.life;
            health.OnValueChanged += OnHealthChanged;
            life.OnValueChanged += OnLifeChanged;
        }

        public void StopWatching()
        {
            if (health == null) return;
            health.OnValueChanged -= OnHealthChanged;
            life.OnValueChanged -= OnLifeChanged;
            health = null;
            life = null;
        }

        /// <summary>Runs before the game looks at the new health, so a deadly hit has no consequence.</summary>
        void OnHealthChanged(float old, float value)
        {
            if (settings.godMode && !wounding && value < old && life.Value == LifeState.Alive) health.Value = PlayerAvatar.Tuning.health;
        }

        void OnLifeChanged(LifeState old, LifeState state)
        {
            var session = PlayerSession.Local;
            if (session == null || !settings.keepPlaying) return;
            // A place in the queue keeps the match running while nobody stands.
            if (state == LifeState.Alive) session.MarkSpawned();
            else WaitForBody(session, false);
        }

        /// <summary>Makes the match wait for a new body of this player. A delay without end only keeps the place.</summary>
        static void WaitForBody(PlayerSession session, bool now)
        {
            session.spawnState = PlayerSession.SpawnState.Waiting;
            session.spawnTimer = now ? PlayerAvatar.Tuning.spawnDelay : float.MinValue;
            if (now) session.dead.Value = false;
        }

        // ---------------------------------------------------------------- health

        public void Heal()
        {
            if (!IsHost || Alive == null) return;
            Alive.health.Value = PlayerAvatar.Tuning.health;
            Alive.bleeding.Value = 0;
        }

        public void Hurt(float amount, bool bleed) => Alive?.TakeDamage(amount, bleed);

        public void FallDown() => Wound(Alive, target => target.GoDown());

        public void Die() => Wound(PlayerAvatar.Local, target => target.Die());

        void Wound(PlayerAvatar target, System.Action<PlayerAvatar> action)
        {
            if (!IsHost || target == null || target.Life == LifeState.Dead) return;
            wounding = true;
            action(target);
            wounding = false;
        }

        /// <summary>Gets up again, or receives a new body when the old one is gone.</summary>
        public void Revive()
        {
            if (!IsHost) return;
            if (player != null && player.Life == LifeState.Downed)
            {
                player.health.Value = PlayerAvatar.Tuning.health;
                player.life.Value = LifeState.Alive;
            }
            else if (player == null && PlayerSession.Local != null) WaitForBody(PlayerSession.Local, true);
        }

        // ---------------------------------------------------------------- flight

        void UpdateFlight()
        {
            var wanted = settings.fly && Alive != null;
            if (wanted != flying)
            {
                flying = wanted;
                if (Alive != null)
                {
                    Alive.Motor.enabled = !flying;
                    Alive.Motor.SetLocalControl(!flying);
                    if (flying) Alive.Play(BodyLayer.Legs, ClipNames.LegsIdle, .3f);
                    else Land();
                }
            }
            if (!flying || settings.camera == CameraMode.Free) return;
            player.transform.position += Steering(player.Look.View.direction, player.transform.right) * (settings.flySpeed * FrameTime);
        }

        /// <summary>Direction chosen with the movement keys. Jump goes up, crouch goes down and sprint is faster.</summary>
        public static Vector3 Steering(Vector3 forward, Vector3 right)
        {
            var move = GameInput.Move;
            var height = (GameInput.Jump ? 1 : 0) - (GameInput.Crouch ? 1 : 0);
            return Vector3.ClampMagnitude(forward * move.y + right * move.x + Vector3.up * height, 1) * (GameInput.Sprint ? 3 : 1);
        }

        /// <summary>Puts the player on the ground below, so that the end of a flight is not a fall.</summary>
        void Land()
        {
            var from = player.transform.position + Vector3.up;
            player.Motor.Teleport(Physics.Raycast(from, Vector3.down, out var ground, AimRange, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                ? ground.point
                : player.transform.position);
        }

        // ---------------------------------------------------------------- position

        /// <summary>Point of the world in the middle of the screen.</summary>
        public static bool TryAim(out Vector3 point)
        {
            point = default;
            var camera = GameCamera.Current;
            if (camera == null) return false;
            var hit = Physics.Raycast(camera.transform.position, camera.transform.forward, out var target, AimRange, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            // A little distance keeps the body out of walls.
            if (hit) point = target.point + target.normal * (target.normal.y > .5f ? .05f : .6f);
            return hit;
        }

        public static void Teleport(Vector3 place)
        {
            if (Alive != null) Alive.Motor.Teleport(place);
        }

        public void TeleportToAim()
        {
            if (TryAim(out var place)) Teleport(place);
        }

        public void SavePlace()
        {
            if (Alive != null) SavedPlace = Alive.transform.position;
        }

        public void ReturnToPlace()
        {
            if (SavedPlace is { } place) Teleport(place);
        }

        /// <summary>Goes to the entrance level or to the roof of a building.</summary>
        public static void Visit(Transform building, bool roof)
        {
            var bounds = new Bounds(building.position, Vector3.zero);
            foreach (var part in building.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(part.bounds);
            if (roof)
            {
                var above = new Vector3(bounds.center.x, bounds.max.y + 5, bounds.center.z);
                if (Physics.Raycast(above, Vector3.down, out var top, 100, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) Teleport(top.point);
                return;
            }
            var front = new Vector3(bounds.center.x, .2f, bounds.center.z) + building.forward * (bounds.extents.z + 2);
            if (NavMesh.SamplePosition(front, out var ground, 25, NavMesh.AllAreas)) Teleport(ground.position);
        }
    }
}
