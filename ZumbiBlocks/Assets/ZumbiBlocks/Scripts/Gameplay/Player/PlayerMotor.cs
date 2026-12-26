using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Moves the local player: walking, sprinting, jumping, crouching and climbing ladders.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMotor : MonoBehaviour
    {
        enum Mode { Ground, Sprint, Air, Ladder, LadderExit, Kneeling }

        /// <summary>Height of the middle of the body above the feet.</summary>
        public const float CentreHeight = 1.22f;
        const float GroundProbe = .15f;
        const float StandUpDelay = .3f;
        const float SlipSpeed = 3;

        CharacterController controller;
        PlayerAvatar avatar;
        PlayerTuning tuning;
        AxisSmoother side = new(10, 3), forward = new(10, 3), sprint = new(8, 3);
        Mode mode;
        Ladder ladder;
        float verticalSpeed, apex, modeTime, standUpTimer;
        bool ladderReady, crouching, jumpBlocked;
        /// <summary>Zombie that the body fell on, until it reaches the ground.</summary>
        Collider slipsFrom;
        bool touchedHead;
        string legsClip;

        public Vector3 Velocity { get; private set; }
        public float Stamina { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsCrouching => crouching;
        /// <summary>True until the body is fully upright again after crouching.</summary>
        public bool IsLow { get; private set; }
        public bool IsSprinting => mode == Mode.Sprint;
        /// <summary>The body turns with the mouse.</summary>
        public bool CanTurn => mode is not (Mode.Ladder or Mode.LadderExit or Mode.Kneeling);
        public bool HandsBusy => mode is Mode.Ladder or Mode.LadderExit or Mode.Kneeling;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            // The body keeps the position it had when it was enabled, so it waits until the player stands in the right place.
            controller.enabled = false;
            avatar = GetComponent<PlayerAvatar>();
            tuning = PlayerAvatar.Tuning;
        }

        public void Begin()
        {
            Stamina = tuning.stamina;
            mode = Mode.Air;
            apex = transform.position.y;
            PlayLegs(ClipNames.LegsFall, 0);
        }

        /// <summary>Only the owner uses the controller. Other machines move a simple collider.</summary>
        public void SetLocalControl(bool local) => controller.enabled = local;

        public void Teleport(Vector3 position)
        {
            if (Physics.Raycast(position + Vector3.up, Vector3.down, out var hit, 4, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) position = hit.point;
            transform.position = position + Vector3.up * .05f;
            verticalSpeed = 0;
            Velocity = Vector3.zero;
            side.Reset();
            forward.Reset();
            sprint.Reset();
            legsClip = null;
            crouching = IsLow = false;
            Stop();
            Physics.SyncTransforms();
        }

        void Update()
        {
            var delta = Time.deltaTime;
            var input = GameInput.Move;
            side.Update(input.x, delta);
            forward.Update(input.y, delta);
            sprint.Update(GameInput.Sprint ? 1 : 0, delta);
            modeTime += delta;
            if (!GameInput.Jump) jumpBlocked = false;
            UpdateCrouch(delta);

            switch (mode)
            {
                case Mode.Ground: UpdateGround(delta); break;
                case Mode.Sprint: UpdateSprint(delta); break;
                case Mode.Air: UpdateAir(delta); break;
                case Mode.Ladder: UpdateLadder(delta); break;
                case Mode.LadderExit: UpdateLadderExit(delta); break;
                case Mode.Kneeling:
                    avatar.SetNoise(0);
                    Move(Vector3.zero, delta);
                    break;
            }
        }

        void UpdateCrouch(float delta)
        {
            crouching = GameInput.Crouch && mode is Mode.Ground;
            if (crouching)
            {
                IsLow = true;
                standUpTimer = 0;
            }
            else if (IsLow && (standUpTimer += delta) > StandUpDelay) IsLow = false;
        }

        void UpdateGround(float delta)
        {
            var x = side.Value * tuning.walkSpeed;
            var z = forward.Value * tuning.walkSpeed;
            if (z < 0)
            {
                x *= tuning.backwardFactor;
                z *= tuning.backwardFactor;
            }
            if (crouching)
            {
                x *= tuning.crouchFactor;
                z *= tuning.crouchFactor;
            }
            var moving = x != 0 || z != 0;
            Regain(moving ? tuning.staminaRegainMoving : tuning.staminaRegain, delta);
            avatar.SetNoise(moving && !crouching ? tuning.walkNoise : 0);
            ChooseWalkClip(side.Value, forward.Value);
            Walk(x, z, delta);

            if (sprint.Value > 0 && Stamina >= tuning.staminaToSprint && !crouching && avatar.Arms.CanSprint)
            {
                SetMode(Mode.Sprint);
                PlayLegs(ClipNames.LegsSprint, .3f);
                avatar.Arms.StartSprint();
            }
            TryLeaveGround();
        }

        void UpdateSprint(float delta)
        {
            Stamina = Mathf.Max(0, Stamina - sprint.Value * tuning.staminaDrain * delta);
            avatar.SetNoise(tuning.sprintNoise);
            Walk(side.Value * tuning.walkSpeed, sprint.Value * tuning.sprintSpeed, delta);
            if (sprint.Value <= 0 || Stamina <= 0)
            {
                Stop();
                avatar.Arms.Recover();
            }
            TryLeaveGround();
        }

        void TryLeaveGround()
        {
            if (mode is not (Mode.Ground or Mode.Sprint)) return;
            if (GameInput.Jump && !jumpBlocked)
            {
                avatar.SetNoise(tuning.jumpNoise);
                Leap(tuning.jumpSpeed, ClipNames.LegsJump, .3f);
            }
            else if (!IsGrounded) Leap(0, ClipNames.LegsFall, .5f);
        }

        void Leap(float speed, string clip, float fade)
        {
            if (mode == Mode.Sprint) avatar.Arms.Ready();
            SetMode(Mode.Air);
            verticalSpeed = speed;
            apex = transform.position.y;
            IsGrounded = false;
            PlayLegs(clip, fade, restart: true);
        }

        void UpdateAir(float delta)
        {
            avatar.SetNoise(0);
            float x = side.Value * tuning.walkSpeed, z;
            if (sprint.Value > 0 && Stamina >= tuning.staminaToSprint)
            {
                z = sprint.Value * tuning.sprintSpeed;
                Stamina = Mathf.Max(0, Stamina - sprint.Value * tuning.staminaDrain * delta);
            }
            else z = forward.Value * tuning.walkSpeed;

            var rising = verticalSpeed >= 0;
            verticalSpeed = Mathf.Max(-tuning.terminalSpeed, verticalSpeed - tuning.gravity * delta);
            if (rising && verticalSpeed < 0)
            {
                apex = transform.position.y;
                PlayLegs(ClipNames.LegsFall, .2f);
            }
            Walk(x * tuning.airFactor, z * tuning.airFactor, delta);
            if ((controller.collisionFlags & CollisionFlags.Above) != 0 && verticalSpeed > 0)
            {
                // Hitting the head ends the jump. The key must be released before the next one.
                verticalSpeed = -.01f;
                jumpBlocked = true;
            }
            if (!IsGrounded || verticalSpeed >= 0) return;

            var fall = apex - transform.position.y;
            if (fall > tuning.safeFall) avatar.FallRpc((fall - tuning.safeFall) * tuning.fallDamagePerMetre);
            avatar.ShareSound(SoundNames.Footstep, transform.position);
            Stop();
        }

        void Walk(float x, float z, float delta)
        {
            if (x != 0 && z != 0)
            {
                x *= tuning.diagonalFactor;
                z *= tuning.diagonalFactor;
            }
            Move(transform.TransformDirection(new Vector3(x, 0, z)), delta);
        }

        void Move(Vector3 velocity, float delta)
        {
            var airborne = mode == Mode.Air;
            // A constant pull keeps the body on the floor when walking down steps.
            velocity.y = airborne ? verticalSpeed : -4;
            if (!airborne) slipsFrom = null;
            // Zombies block the way, but nobody stands on them. One that already overlaps the body is ignored, or it would push the
            // player through a wall.
            controller.excludeLayers = slipsFrom != null || OverlapsZombie() ? GameLayers.ZombieMask : 0;
            touchedHead = false;
            controller.Move((velocity + SlipVelocity()) * delta);
            IsGrounded = controller.isGrounded && !touchedHead || (!airborne || verticalSpeed <= 0) && ProbeGround(airborne ? .05f : GroundProbe + controller.stepOffset);
            Velocity = airborne ? velocity : new Vector3(velocity.x, 0, velocity.z);
        }

        /// <summary>Moves the body off the head it fell on.</summary>
        Vector3 SlipVelocity()
        {
            if (slipsFrom == null) return Vector3.zero;
            var away = transform.position - slipsFrom.transform.position;
            away.y = 0;
            return (away.sqrMagnitude > .001f ? away.normalized : transform.forward) * SlipSpeed;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.gameObject.layer != GameLayers.Zombie || hit.normal.y <= .1f) return;
            touchedHead = true;
            slipsFrom = hit.collider;
        }

        bool OverlapsZombie()
        {
            var centre = transform.position + controller.center;
            var half = Vector3.up * (controller.height / 2 - controller.radius);
            return Physics.CheckCapsule(centre - half, centre + half, controller.radius * .8f, GameLayers.ZombieMask, QueryTriggerInteraction.Ignore);
        }

        bool ProbeGround(float distance)
        {
            var radius = controller.radius * .9f;
            return Physics.SphereCast(transform.position + Vector3.up * (radius + .1f), radius, Vector3.down, out _, distance + .1f,
                GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        void Regain(float amount, float delta) => Stamina = Mathf.Min(tuning.stamina, Stamina + amount * delta);

        void SetMode(Mode next)
        {
            mode = next;
            modeTime = 0;
        }

        void Stop()
        {
            verticalSpeed = 0;
            SetMode(Mode.Ground);
            PlayLegs(ClipNames.LegsIdle, .2f);
        }

        // ---------------------------------------------------------------- ladders

        public void StartClimbing(Ladder target)
        {
            ladder = target;
            ladderReady = transform.position.y + CentreHeight <= target.Top;
            SetMode(Mode.Ladder);
            PlayBody(ClipNames.LegsLadderIdle, ClipNames.ArmsLadderIdle, .3f);
            avatar.Arms.Occupy();
            avatar.ArmsFollowView = false;
        }

        void UpdateLadder(float delta)
        {
            avatar.SetNoise(0);
            Regain(tuning.staminaRegain, delta);
            var position = transform.position;
            var centre = position.y + CentreHeight;
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.LookRotation(ladder.transform.forward), 10 * delta);
            var target = Vector3.Lerp(position, ladder.HangPoint(position.y, tuning.ladderDistance), 10 * delta);

            // Someone coming from the floor above first slides below the edge.
            if (!ladderReady && centre > ladder.Top - .8f) target.y -= 4 * delta;
            else ladderReady = true;

            var climb = ladderReady ? forward.Value : 0;
            PlayBody(climb != 0 ? ClipNames.LegsLadderClimb : ClipNames.LegsLadderIdle,
                climb != 0 ? ClipNames.ArmsLadderClimb : ClipNames.ArmsLadderIdle, .2f);
            target.y += climb * tuning.ladderSpeed * delta;
            transform.position = target;
            Velocity = Vector3.up * (climb * tuning.ladderSpeed);

            if (GameInput.JumpPressed)
            {
                LeaveLadder();
                Leap(tuning.jumpSpeed, ClipNames.LegsJump, .3f);
            }
            else if (climb > 0 && centre > ladder.Top - .8f)
            {
                SetMode(Mode.LadderExit);
                PlayBody(ClipNames.LegsLadderExit, ClipNames.ArmsLadderExit, .2f);
            }
            else if (climb < 0 && (centre < ladder.Bottom || Physics.Raycast(target + Vector3.up * .5f, Vector3.down, .6f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)))
            {
                LeaveLadder();
                Stop();
            }
        }

        void UpdateLadderExit(float delta)
        {
            avatar.SetNoise(0);
            Regain(tuning.staminaRegain, delta);
            transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.LookRotation(ladder.transform.forward), 10 * delta);
            var centre = transform.position.y + CentreHeight;
            if (centre > ladder.Top + .5f) transform.position += transform.forward * (tuning.ladderSpeed * delta);
            if (centre < ladder.Top + .7f) transform.position += Vector3.up * (tuning.ladderSpeed * delta);
            if (modeTime < tuning.ladderExitTime) return;
            LeaveLadder();
            Stop();
        }

        void LeaveLadder()
        {
            ladder = null;
            // The controller did not take part in the climb, so it has to learn where the body is now.
            Physics.SyncTransforms();
            avatar.ArmsFollowView = true;
            transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            avatar.Arms.Recover();
        }

        // ---------------------------------------------------------------- reviving

        public void StartKneeling()
        {
            SetMode(Mode.Kneeling);
            PlayLegs(ClipNames.LegsRevive, .3f);
        }

        public void StopKneeling()
        {
            if (mode == Mode.Kneeling) Stop();
        }

        // ---------------------------------------------------------------- animation

        void ChooseWalkClip(float x, float z)
        {
            if (crouching)
            {
                if (z > 0) PlayLegs(ClipNames.LegsCrouchForward, .3f);
                else if (z < 0) PlayLegs(ClipNames.LegsCrouchBack, .3f);
                else if (x < 0) PlayLegs(ClipNames.LegsCrouchLeft, .3f);
                else if (x > 0) PlayLegs(ClipNames.LegsCrouchRight, .3f);
                else PlayLegs(ClipNames.LegsCrouchIdle, .3f);
            }
            else if (z > 0) PlayLegs(ClipNames.LegsForward, .3f);
            else if (z < 0) PlayLegs(ClipNames.LegsBack, .3f);
            else if (x != 0) PlayLegs(ClipNames.LegsSide, .3f);
            else PlayLegs(ClipNames.LegsIdle, .2f);
        }

        void PlayLegs(string clip, float fade, bool restart = false)
        {
            if (legsClip == clip && !restart) return;
            legsClip = clip;
            avatar.Play(BodyLayer.Legs, clip, fade, 0, restart);
        }

        void PlayBody(string legs, string arms, float fade)
        {
            if (legsClip == legs) return;
            PlayLegs(legs, fade);
            avatar.Play(BodyLayer.Arms, arms, fade);
        }
    }
}
