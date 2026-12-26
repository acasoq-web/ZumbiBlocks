using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Turns positions received at intervals into continuous movement.</summary>
    public struct MotionSmoother
    {
        const float LongestInterval = .4f;
        const float TeleportDistance = 6;

        Vector3 fromPosition, toPosition;
        float fromYaw, toYaw, progress, interval, lastTime;
        bool started;

        public Vector3 Position { get; private set; }
        public float Yaw { get; private set; }

        /// <summary>Average speed between the last two received positions.</summary>
        public Vector3 Velocity => interval > 0 ? (toPosition - fromPosition) / interval : Vector3.zero;

        public void Snap(Vector3 position, float yaw)
        {
            Position = fromPosition = toPosition = position;
            Yaw = fromYaw = toYaw = yaw;
            progress = 1;
            started = true;
        }

        public void Receive(Vector3 position, float yaw, float time)
        {
            if (!started || (position - Position).sqrMagnitude > TeleportDistance * TeleportDistance) Snap(position, yaw);
            var measured = Mathf.Clamp(time - lastTime, .01f, LongestInterval);
            interval = interval <= 0 ? measured : Mathf.Lerp(interval, measured, .25f);
            lastTime = time;
            fromPosition = Position;
            fromYaw = Yaw;
            toPosition = position;
            toYaw = yaw;
            progress = 0;
        }

        public void Update(float deltaTime)
        {
            if (!started) return;
            // Movement may continue slightly past the last known position to cover late packets.
            progress = Mathf.Min(1.25f, progress + (interval > 0 ? deltaTime / interval : 1));
            Position = Vector3.LerpUnclamped(fromPosition, toPosition, progress);
            Yaw = Mathf.LerpAngle(fromYaw, toYaw, progress);
        }
    }
}
