using System;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.ModMenu
{
    enum CameraMode { FirstPerson, ThirdPerson, Front, Free }

    /// <summary>Everything that can be switched in the menu. The values last until the game is closed.</summary>
    class ModSettings
    {
        // Player
        public bool godMode, endlessStamina, fly, noFallDamage, keepPlaying;
        public float moveSpeed = 1, jump = 1, gravity = 1, flySpeed = 12;

        // Weapons
        public bool endlessMagazine, endlessReserve, endlessItems, noRecoil, noSpread, oneHitKill, allAutomatic, itemsToGround;
        public float damage = 1, fireRate = 1;

        // Zombies
        public bool ignorePlayers, freezeZombies, immortalZombies, skipRising = true;
        public float zombieSpeed = 1, zombieDamage = 1;
        public int spawnWave = 1;
        /// <summary>Kind of the zombies that are created, or null for the usual one.</summary>
        public ZombieKind spawnKind;

        // Match
        public bool pauseWaves, freezeTime;
        /// <summary>Time of day at which the clock was stopped, from 0 to 1.</summary>
        public float stoppedTime;
        public int chosenWave = 1;

        // View
        public CameraMode camera;
        public bool hideHud, showInfo, zombieLabels, hitboxes, paths, damageNumbers, sightCheck;
        public float fieldOfView = 70, timeScale = 1;
        public bool pausedTime;

        /// <summary>Raised after a change that alters the numbers of the game.</summary>
        public event Action TuningChanged;

        public void ApplyTuning() => TuningChanged?.Invoke();
    }
}
