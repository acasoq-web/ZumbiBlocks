using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Other places for the camera. It runs after the game has put the camera in the head of the player.</summary>
    class CameraMods
    {
        const float Distance = 3.2f, FreeSpeed = 10;

        readonly ModSettings settings;
        PlayerAvatar detached;
        Vector3 position;
        float yaw, pitch;
        bool flying;

        public CameraMods(ModSettings settings) => this.settings = settings;

        public void LateUpdate()
        {
            var view = GameCamera.Instance;
            var player = PlayerMods.Alive;
            var free = settings.camera == CameraMode.Free && view != null;
            if (detached is not null && (!free || player != detached)) Attach();
            if (view == null)
            {
                flying = false;
                return;
            }
            if (free && !flying) Detach(view, player);
            flying = free;
            if (free) Fly(view);
            else if (player != null && settings.camera != CameraMode.FirstPerson) Orbit(view, player);
        }

        void Orbit(GameCamera view, PlayerAvatar player)
        {
            player.Rig.SetHeadVisible(true);
            var front = settings.camera == CameraMode.Front;
            var turn = player.transform.eulerAngles.y + (front ? 180 : 0);
            var rotation = Quaternion.Euler(front ? 8 : -player.Look.Pitch, turn, 0);
            var pivot = player.Centre + Vector3.up * .6f + (front ? Vector3.zero : rotation * Vector3.right * .5f);
            var back = rotation * Vector3.back;
            var room = Physics.SphereCast(pivot, .15f, back, out var wall, Distance, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) ? wall.distance : Distance;
            view.transform.SetPositionAndRotation(pivot + back * room, rotation);
        }

        /// <summary>The body stays where it is and stops listening to the keys.</summary>
        void Detach(GameCamera view, PlayerAvatar player)
        {
            // A little behind the player, so that the view does not begin inside the head.
            position = view.transform.position - view.transform.forward * 2 + Vector3.up * .5f;
            yaw = view.transform.eulerAngles.y;
            pitch = -Mathf.DeltaAngle(0, view.transform.eulerAngles.x);
            detached = player;
            if (player == null) return;
            player.Motor.enabled = player.Look.enabled = player.Arms.enabled = player.Interactor.enabled = false;
            player.Rig.SetHeadVisible(true);
        }

        void Fly(GameCamera view)
        {
            var mouse = GameInput.Look * (PlayerAvatar.Tuning.mouseScale * ProfileStore.Current.settings.mouseSensitivity);
            yaw += mouse.x;
            pitch = Mathf.Clamp(pitch + mouse.y, -89, 89);
            var rotation = Quaternion.Euler(-pitch, yaw, 0);
            position += PlayerMods.Steering(rotation * Vector3.forward, rotation * Vector3.right) * (FreeSpeed * PlayerMods.FrameTime);
            view.transform.SetPositionAndRotation(position, rotation);
        }

        void Attach()
        {
            if (detached != null && detached.IsAlive)
            {
                detached.Look.enabled = detached.Arms.enabled = detached.Interactor.enabled = true;
                detached.Motor.enabled = !settings.fly;
            }
            detached = null;
        }

        /// <summary>Shows the new view at once, also while the time is stopped.</summary>
        public void ApplyFieldOfView()
        {
            if (GameCamera.Instance != null) GameCamera.Instance.ResetZoom(settings.fieldOfView);
        }
    }
}
