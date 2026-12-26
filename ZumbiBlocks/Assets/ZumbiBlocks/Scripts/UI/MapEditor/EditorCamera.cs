using UnityEngine;
using UnityEngine.InputSystem;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Camera that flies freely over the map.</summary>
    sealed class EditorCamera
    {
        const float LookSpeed = .15f, FastFactor = 4, SlowestSpeed = 1, FastestSpeed = 60, SpeedStep = 1.25f;
        const float ZoomShare = .15f, ShortestZoom = .5f, PanSpeed = .0016f, SteepestPitch = 89, Border = 60;

        readonly Camera camera;
        float yaw, pitch, speed = 12;

        public Camera Camera => camera;
        public bool IsLooking { get; private set; }

        public Pose Pose
        {
            get => new(camera.transform.position, camera.transform.rotation);
            set
            {
                var angles = value.rotation.eulerAngles;
                (yaw, pitch) = (angles.y, Mathf.DeltaAngle(0, angles.x));
                Place(value.position);
            }
        }

        public EditorCamera(Camera camera) => this.camera = camera;

        /// <summary>Starts or stops turning the view with the mouse.</summary>
        public void Look(bool active) => GameInput.CaptureLook = IsLooking = active;

        /// <param name="canMove">The movement keys are not needed for something else.</param>
        /// <param name="panning">The mouse drags the view sideways.</param>
        public void Update(bool canMove, bool panning)
        {
            var mouse = Mouse.current?.delta.ReadValue() ?? Vector2.zero;
            if (IsLooking)
            {
                yaw += mouse.x * LookSpeed;
                pitch = Mathf.Clamp(pitch - mouse.y * LookSpeed, -SteepestPitch, SteepestPitch);
                Place(camera.transform.position);
            }
            else if (panning)
            {
                var reach = DistanceToGround() * PanSpeed;
                Place(camera.transform.position - camera.transform.rotation * new Vector3(mouse.x, mouse.y) * reach);
            }
            if (canMove) Move();
        }

        void Move()
        {
            var keys = Keyboard.current;
            if (keys == null || keys.ctrlKey.isPressed) return;
            static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
            var side = Axis(keys.dKey.isPressed, keys.aKey.isPressed);
            var ahead = Axis(keys.wKey.isPressed, keys.sKey.isPressed);
            var rise = Axis(keys.eKey.isPressed, keys.qKey.isPressed);
            if (side == 0 && ahead == 0 && rise == 0) return;
            var direction = camera.transform.rotation * new Vector3(side, 0, ahead) + Vector3.up * rise;
            var fast = keys.shiftKey.isPressed ? FastFactor : 1;
            Place(camera.transform.position + Vector3.ClampMagnitude(direction, 1) * (speed * fast * Time.unscaledDeltaTime));
        }

        /// <summary>Moves towards the point under the mouse. While looking around, it changes the speed instead.</summary>
        public void Wheel(float steps, Ray ray)
        {
            if (IsLooking)
            {
                speed = Mathf.Clamp(speed * Mathf.Pow(SpeedStep, steps), SlowestSpeed, FastestSpeed);
                return;
            }
            var distance = MapView.TryFindSurface(ray, out var point, out _) ? Vector3.Distance(ray.origin, point) : DistanceToGround();
            Place(ray.origin + ray.direction * (Mathf.Max(ShortestZoom, distance * ZoomShare) * steps));
        }

        /// <summary>Moves back until the whole box can be seen.</summary>
        public void Focus(Bounds box)
        {
            var radius = Mathf.Max(1, box.extents.magnitude);
            var distance = radius / Mathf.Sin(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            Place(box.center - camera.transform.forward * distance);
        }

        float DistanceToGround()
        {
            var ray = new Ray(camera.transform.position, camera.transform.forward);
            return MapView.TryFindSurface(ray, out var point, out _) ? Mathf.Clamp(Vector3.Distance(ray.origin, point), 2, 200) : 30;
        }

        void Place(Vector3 position)
        {
            const float side = MapData.Reach + Border;
            position = new Vector3(Mathf.Clamp(position.x, -side, side), Mathf.Clamp(position.y, MapData.Lowest - Border, MapData.Highest + Border), Mathf.Clamp(position.z, -side, side));
            camera.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0));
        }
    }
}
