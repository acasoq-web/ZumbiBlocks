using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Lets a dead player watch the others. The mouse turns the view and the fire button changes the player.</summary>
    [RequireComponent(typeof(GameCamera))]
    public class Spectator : MonoBehaviour
    {
        const float LowestPitch = -80, HighestPitch = 80;

        GameCamera view;
        float yaw, pitch;

        void Awake() => view = GetComponent<GameCamera>();

        void LateUpdate()
        {
            var session = PlayerSession.Local;
            if (session == null || !session.IsDead || PlayerAvatar.Local != null) return;
            var mouse = GameInput.Look * (PlayerAvatar.Tuning.mouseScale * ProfileStore.Current.settings.mouseSensitivity);
            yaw += mouse.x;
            pitch = Mathf.Clamp(pitch + mouse.y, LowestPitch, HighestPitch);
            view.Spectate(yaw, pitch, GameInput.FirePressed);
        }
    }
}
