using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Turns the local player with the mouse and places the first person camera.</summary>
    public class PlayerLook : MonoBehaviour
    {
        const float StunInterval = .03f;
        const float AimSpeed = 10;
        const float FallBlend = .2f;
        // Time in which one mouse movement pushes the view aside. It does not depend on the frame rate.
        const float SwayTime = 1 / 60f;
        // Shots at something closer than this in front of the muzzle fly parallel to the view.
        const float ClosestTarget = .5f;
        const float AimRange = 200;

        PlayerAvatar avatar;
        PlayerTuning tuning;
        Ragdoll body;
        Vector2 sway;
        SightAlignment sight = SightAlignment.None;
        float aim;
        float stun, stunTimer, fallTime;
        Pose lastView;

        public float Pitch { get; private set; }
        public float Lean { get; private set; }

        /// <summary>Direction the player is looking at.</summary>
        public Ray View { get; private set; }

        void Awake()
        {
            avatar = GetComponent<PlayerAvatar>();
            tuning = PlayerAvatar.Tuning;
        }

        public void Begin()
        {
            if (GameCamera.Instance != null) GameCamera.Instance.ResetZoom(tuning.fieldOfView);
            View = new Ray(transform.position + Vector3.up * 2, transform.forward);
        }

        /// <summary>Attaches the camera to a fallen body, or back to the living one when it is null.</summary>
        public void FollowBody(Ragdoll fallen)
        {
            body = fallen;
            fallTime = 0;
            Lean = 0;
            stun = 0;
            if (GameCamera.Instance != null) GameCamera.Instance.ZoomTo(tuning.fieldOfView, tuning.zoomSpeed);
        }

        public void Stun(float strength) => stun = Mathf.Max(stun, strength);

        /// <summary>Kick of a shot in degrees.</summary>
        public void Recoil(float up, float sideways)
        {
            Pitch = Mathf.Clamp(Pitch + up, -tuning.pitchLimit, tuning.pitchLimit);
            transform.Rotate(0, sideways, 0);
        }

        /// <summary>Direction of an aimed shot: from the muzzle to whatever is in the middle of the view.</summary>
        public Vector3 DirectionToTarget(Vector3 muzzle)
        {
            var closest = Vector3.Dot(muzzle - View.origin, View.direction) + ClosestTarget;
            var distance = AimRange;
            if (Physics.Raycast(View, out var hit, AimRange, GameLayers.ShotMask, QueryTriggerInteraction.Ignore)) distance = hit.distance;
            return distance < closest ? View.direction : (View.GetPoint(distance) - muzzle).normalized;
        }

        void Update()
        {
            if (body != null) return;
            var delta = Time.deltaTime;
            var mouse = GameInput.Look * (tuning.mouseScale * ProfileStore.Current.settings.mouseSensitivity);
            Pitch += mouse.y;
            if (avatar.Motor.CanTurn) transform.Rotate(0, mouse.x, 0);
            UpdateStun(delta);
            Pitch = Mathf.Clamp(Pitch, -tuning.pitchLimit, tuning.pitchLimit);
            UpdateLean(delta);
            UpdateSway(mouse, delta);
        }

        void UpdateStun(float delta)
        {
            stun = Mathf.Lerp(stun, 0, 5 * delta);
            if (stun < .05f) stun = 0;
            stunTimer += delta;
            if (stun <= 0 || stunTimer < StunInterval) return;
            stunTimer = 0;
            Pitch += Random.Range(-stun, stun);
            transform.Rotate(0, Random.Range(-stun, stun), 0);
        }

        void UpdateLean(float delta)
        {
            var target = 0f;
            if (avatar.Arms.AllowsLean)
            {
                if (GameInput.LeanLeft && IsFree(-transform.right)) target = tuning.leanAngle;
                else if (GameInput.LeanRight && IsFree(transform.right)) target = -tuning.leanAngle;
            }
            Lean = Mathf.Lerp(Lean, target, (target != 0 ? 3 : 4) * delta);
            if (target == 0 && Mathf.Abs(Lean) < .05f) Lean = 0;
        }

        bool IsFree(Vector3 direction) => !Physics.Raycast(transform.position + Vector3.up * (PlayerMotor.CentreHeight + .5f), direction,
            tuning.leanWallDistance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);

        /// <summary>The camera trails slightly behind quick mouse movements.</summary>
        void UpdateSway(Vector2 mouse, float delta)
        {
            var limit = tuning.swayLimit;
            var weight = (avatar.Arms.IsAiming ? .4f : 1) * SwayTime;
            sway.x = Mathf.Clamp(sway.x + mouse.x * limit.x * weight, -limit.x, limit.x);
            sway.y = Mathf.Clamp(sway.y + mouse.y * limit.y * 2 * weight, -limit.y, limit.y);
            sway.x = Mathf.MoveTowards(sway.x, 0, limit.x * delta);
            sway.y = Mathf.MoveTowards(sway.y, 0, limit.y * delta);
        }

        void LateUpdate()
        {
            var view = GameCamera.Instance;
            if (view == null) return;
            if (body != null)
            {
                // The view moves quickly from where the player was looking to the face of the body, and stays there.
                fallTime += Time.deltaTime;
                var blend = Mathf.SmoothStep(0, 1, fallTime / FallBlend);
                view.Place(Vector3.Lerp(lastView.position, body.Rig.EyePosition, blend), Quaternion.Slerp(lastView.rotation, body.Rig.FaceRotation, blend));
                return;
            }
            var rig = avatar.Rig;
            if (avatar.Arms.IsAiming) sight = avatar.Arms.Sight;
            aim = Mathf.Lerp(aim, avatar.Arms.IsAiming ? 1 : 0, 1 - Mathf.Exp(-AimSpeed * Time.deltaTime));
            rig.ApplyView(transform, Pitch, Lean, avatar.ArmsFollowView, Quaternion.Slerp(Quaternion.identity, sight.armTurn, aim));
            rig.SetHeadVisible(false);

            // The camera belongs to the head, so breathing and leaning move the view and the weapon together.
            var rotation = rig.FaceRotation;
            var eyes = rig.EyePosition;
            var position = eyes + rotation * (sight.eyeShift * aim + sway);
            view.Place(position, rotation);
            View = new Ray(position, rotation * Vector3.forward);
            lastView = new Pose(position, rotation);
        }
    }
}
