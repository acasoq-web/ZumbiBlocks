using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Climbable ladder. The climber faces the forward direction of this object.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public class Ladder : MonoBehaviour, IInteractable
    {
        const float FrontReach = 1.5f;

        BoxCollider box;

        public InteractionKind Interaction => InteractionKind.Ladder;
        public float Bottom => box.bounds.min.y;
        public float Top => box.bounds.max.y;

        void Awake() => box = GetComponent<BoxCollider>();

        /// <summary>Place where the climber's body hangs at a given height.</summary>
        public Vector3 HangPoint(float height, float distance)
        {
            var point = box.bounds.center - transform.forward * distance;
            point.y = height;
            return point;
        }

        /// <summary>The ladder can be used from the front, or from the floor above it.</summary>
        public bool CanUse(PlayerAvatar player, float distance)
        {
            var centre = player.transform.position + Vector3.up * PlayerMotor.CentreHeight;
            if (centre.y > Top) return true;
            var inFront = Vector3.Dot(centre - box.bounds.center, transform.forward) < 0;
            return inFront && distance < FrontReach && centre.y > Bottom + .7f;
        }

        public void Interact(PlayerAvatar player) => player.Motor.StartClimbing(this);
    }
}
