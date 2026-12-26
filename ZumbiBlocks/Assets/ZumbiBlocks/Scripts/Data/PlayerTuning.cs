using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>Numbers that define how the player moves, looks and survives.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Player Tuning")]
    public class PlayerTuning : ScriptableObject
    {
        [Header("Movement")]
        [Range(0, 50)] public float walkSpeed = 5;
        [Range(0, 50)] public float sprintSpeed = 7;
        public float backwardFactor = .7f;
        public float crouchFactor = .5f;
        public float airFactor = .8f;
        [Tooltip("Applied to both axes when moving diagonally.")]
        public float diagonalFactor = .707f;
        [Range(0, 50)] public float jumpSpeed = 5;
        [Range(.5f, 200)] public float gravity = 14;
        [Range(1, 200)] public float terminalSpeed = 16;
        public float ladderSpeed = 2;
        public float ladderDistance = .65f;
        public float ladderExitTime = 1.5f;

        [Header("Stamina")]
        [Min(1)] public float stamina = 100;
        public float staminaDrain = 10;
        public float staminaRegain = 10;
        public float staminaRegainMoving = 3.3f;
        public float staminaToSprint = 20;

        [Header("Health")]
        [Min(1)] public float health = 100;
        public float safeFall = 4.6f;
        public float fallDamagePerMetre = 10;
        [Range(.1f, 36000)] public float bleedTime = 30;
        [Range(.1f, 36000)] public float downedTime = 20;
        public float bodyTime = 30;
        [Tooltip("Times a player can be downed and still be revived.")]
        public int revives = 3;
        public float spawnDelay = 2;

        [Header("View")]
        [Range(30, 130)] public float fieldOfView = 70;
        [Range(1, 10000)] public float zoomSpeed = 120;
        [Range(1, 89)] public float pitchLimit = 70;
        [Tooltip("Degrees turned per pixel of mouse movement at sensitivity 1.")]
        public float mouseScale = .15f;
        [Tooltip("How far quick mouse movements push the view aside, in metres.")]
        public Vector2 swayLimit = new(.056f, .042f);
        public float leanAngle = 25;
        public float leanWallDistance = .7f;

        [Header("Hands")]
        public float interactRange = 3;
        public float pushRange = 1.5f;
        [Range(.05f, 60)] public float pushTime = .4f;
        public float pushHitMoment = .2f;
        public float placeRange = 5;
        [Range(.01f, 60)] public float switchTime = .22f;
        public float throwChargeMinimum = .2f;
        [Range(.01f, 100)] public float throwChargeSpeed = .8f;

        [Header("Reviving")]
        [Min(1)] public float reviveGoal = 500;
        [Min(.01f)] public float revivePerPress = 45;
        public float reviveDecay = 150;

        [Header("Noise and visibility")]
        public float walkNoise = 30;
        public float sprintNoise = 60;
        public float jumpNoise = 80;
        public float gunNoiseFactor = 2;
        [Tooltip("Noise units per metre of hearing distance.")]
        [Min(.01f)] public float noisePerMetre = 4;
        public float crouchedExposure = .3f;
    }
}
