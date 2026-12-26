using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>The camera of the match. It is attached to the local player or follows another one after death.</summary>
    [RequireComponent(typeof(Camera))]
    public class GameCamera : MonoBehaviour
    {
        const float SpectateDistance = 4;

        Vector3 home, focus;
        Quaternion homeRotation;
        float distance = SpectateDistance, targetView, zoomSpeed;
        int spectated;

        public static GameCamera Instance { get; private set; }
        public static Camera Current => Instance != null ? Instance.Camera : null;

        public Camera Camera { get; private set; }

        /// <summary>Player currently watched, or null while the camera belongs to the local player.</summary>
        public PlayerAvatar Spectated { get; private set; }

        void Awake()
        {
            Instance = this;
            Camera = GetComponent<Camera>();
            home = transform.position;
            homeRotation = transform.rotation;
            targetView = Camera.fieldOfView;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Changes the field of view gradually.</summary>
        public void ZoomTo(float fieldOfView, float speed)
        {
            targetView = fieldOfView;
            zoomSpeed = speed;
        }

        public void ResetZoom(float fieldOfView) => Camera.fieldOfView = targetView = fieldOfView;

        public void Place(Vector3 position, Quaternion rotation)
        {
            Spectated = null;
            transform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>Orbits a living player with the mouse. Without one, the camera returns to its starting place.</summary>
        public void Spectate(float yaw, float pitch, bool next)
        {
            var players = PlayerAvatar.All;
            var alive = 0;
            foreach (var player in players)
                if (player.IsAlive) alive++;
            if (alive == 0)
            {
                Spectated = null;
                transform.SetPositionAndRotation(home, homeRotation);
                return;
            }
            if (next) spectated++;
            var index = spectated % alive;
            foreach (var player in players)
            {
                if (!player.IsAlive || index-- > 0) continue;
                Spectated = player;
                break;
            }
            focus = Vector3.Lerp(focus, Spectated.transform.position + Vector3.up * PlayerMotor.CentreHeight, 5 * Time.deltaTime);
            var rotation = Quaternion.Euler(-pitch, yaw, 0);
            var limit = Physics.Raycast(focus, rotation * Vector3.back, out var hit, SpectateDistance, Core.GameLayers.WorldMask)
                ? hit.distance * .95f
                : SpectateDistance * .92f;
            distance = Mathf.Lerp(distance, limit, 15 * Time.deltaTime);
            transform.SetPositionAndRotation(focus + rotation * Vector3.back * distance, rotation);
        }

        void LateUpdate()
        {
            if (Camera.fieldOfView != targetView)
                Camera.fieldOfView = Mathf.MoveTowards(Camera.fieldOfView, targetView, zoomSpeed * Time.deltaTime);
        }
    }
}
