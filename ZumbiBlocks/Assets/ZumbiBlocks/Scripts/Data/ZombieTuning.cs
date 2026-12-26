using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>Numbers that define zombies and how they grow with each wave.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Zombie Tuning")]
    public class ZombieTuning : ScriptableObject
    {
        [Header("Strength")]
        [Min(1)] public float health = 100;
        public float healthPerWave = 10;
        [Min(1)] public float headHealth = 40;
        public float headHealthPerWave = 4;
        public Vector2 damage = new(5, 10);
        public float damagePerWave = .5f;
        [Tooltip("Damage taken by a zombie that has not noticed anyone.")]
        public float unawareDamageFactor = 3;

        [Header("Movement")]
        [Range(0, 30)] public float speed = 3.5f;
        public float speedPerWave = .06f;
        [Range(0, 30)] public float speedLimit = 6;
        public float turnSpeed = 600;
        public float staggerSpeed = 2;
        public float staggerTime = 1;
        [Range(.1f, 60)] public float riseTime = 3.5f;

        [Header("Senses")]
        public float frontSight = 50;
        public float backSight = 20;
        [Tooltip("A closer player becomes the target when the current one is this many times farther away.")]
        public float switchTargetFactor = 1.5f;
        [Range(.05f, 60)] public float switchTargetInterval = 1;
        public float forgetTime = 4;

        [Header("Attack")]
        public float attackDistance = 1.7f;
        public float attackReach = 1.5f;
        [Range(.1f, 30)] public float attackTime = 1;
        public Vector2 hitWindow = new(.4f, .75f);
        public float attackApproachDistance = 1.1f;
        [Range(0, 1)] public float bleedChance = .05f;

        [Header("Simulation cost")]
        [Tooltip("Decisions per second of each zombie.")]
        [Range(1, 60)] public float thinkRate = 8;
        [Tooltip("Position updates per second sent to clients.")]
        [Range(1, 60)] public float sendRate = 12;
        [Tooltip("Line of sight checks allowed per frame for all zombies together.")]
        [Range(1, 256)] public int sightChecksPerFrame = 12;

        public float HealthAt(int wave) => health + healthPerWave * (wave - 1);
        public float HeadHealthAt(int wave) => headHealth + headHealthPerWave * (wave - 1);
        public float SpeedAt(int wave) => Mathf.Min(speedLimit, speed + speedPerWave * (wave - 1));
        public Vector2 DamageAt(int wave) => damage + Vector2.one * (damagePerWave * (wave - 1));
    }
}
