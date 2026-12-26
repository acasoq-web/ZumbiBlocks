using System;
using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>
    /// Changes numbers of the shared game data while the game runs. Every number remembers its original value: a change
    /// always starts from it, and all of them return when the game closes, so the data files keep their content.
    /// </summary>
    class ContentTweaks
    {
        readonly ModSettings settings;
        readonly List<Action> apply = new(), restore = new();

        public ContentTweaks(ModSettings settings, GameContent content)
        {
            this.settings = settings;
            settings.fieldOfView = content.Player.fieldOfView;
            TrackPlayer(content.Player);
            TrackZombies(content.Zombie);
            TrackMatch(content.Match);
            foreach (var item in content.Items.Items) TrackItem(item);
            settings.TuningChanged += Apply;
        }

        public void Apply()
        {
            foreach (var action in apply) action();
        }

        public void Restore()
        {
            settings.TuningChanged -= Apply;
            foreach (var action in restore) action();
        }

        void Track<T>(T original, Action<T> write, Func<T, T> rule)
        {
            apply.Add(() => write(rule(original)));
            restore.Add(() => write(original));
        }

        void TrackPlayer(PlayerTuning player)
        {
            Track(player.walkSpeed, value => player.walkSpeed = value, value => value * settings.moveSpeed);
            Track(player.sprintSpeed, value => player.sprintSpeed = value, value => value * settings.moveSpeed);
            Track(player.ladderSpeed, value => player.ladderSpeed = value, value => value * settings.moveSpeed);
            Track(player.jumpSpeed, value => player.jumpSpeed = value, value => value * settings.jump);
            Track(player.gravity, value => player.gravity = value, value => value * settings.gravity);
            Track(player.staminaDrain, value => player.staminaDrain = value, value => settings.endlessStamina ? 0 : value);
            Track(player.staminaRegainMoving, value => player.staminaRegainMoving = value, value => settings.endlessStamina ? 1000 : value);
            Track(player.staminaRegain, value => player.staminaRegain = value, value => settings.endlessStamina ? 1000 : value);
            Track(player.fallDamagePerMetre, value => player.fallDamagePerMetre = value, value => settings.noFallDamage ? 0 : value);
            Track(player.fieldOfView, value => player.fieldOfView = value, _ => settings.fieldOfView);
            // Noises reach a shorter distance when more units are needed for each metre.
            Track(player.noisePerMetre, value => player.noisePerMetre = value, value => settings.ignorePlayers ? 1e9f : value);
        }

        void TrackZombies(ZombieTuning zombie)
        {
            Track(zombie.frontSight, value => zombie.frontSight = value, value => settings.ignorePlayers ? 0 : value);
            Track(zombie.backSight, value => zombie.backSight = value, value => settings.ignorePlayers ? 0 : value);
            Track(zombie.speed, value => zombie.speed = value, value => value * settings.zombieSpeed);
            Track(zombie.speedPerWave, value => zombie.speedPerWave = value, value => value * settings.zombieSpeed);
            Track(zombie.speedLimit, value => zombie.speedLimit = value, value => value * settings.zombieSpeed);
            Track(zombie.damage, value => zombie.damage = value, value => value * settings.zombieDamage);
            Track(zombie.damagePerWave, value => zombie.damagePerWave = value, value => value * settings.zombieDamage);
        }

        void TrackMatch(MatchRules match)
        {
            Track(match.longestWave, value => match.longestWave = value, value => settings.pauseWaves ? float.MaxValue : value);
            Track(match.zombiesLeftForNextWave, value => match.zombiesLeftForNextWave = value, value => settings.pauseWaves ? -1 : value);
        }

        void TrackItem(ItemDefinition item)
        {
            switch (item)
            {
                case FirearmDefinition gun:
                    Track(gun.Damage, value => gun.Damage = value, Damage);
                    Track(gun.ShotsPerSecond, value => gun.ShotsPerSecond = value, value => value * settings.fireRate);
                    Track(gun.Automatic, value => gun.Automatic = value, value => value || settings.allAutomatic);
                    Track(gun.Spread, value => gun.Spread = value, value => settings.noSpread ? 0 : value);
                    Track(gun.HipSpread, value => gun.HipSpread = value, value => settings.noSpread ? 0 : value);
                    Track(gun.VerticalRecoil, value => gun.VerticalRecoil = value, value => settings.noRecoil ? 0 : value);
                    Track(gun.HorizontalRecoil, value => gun.HorizontalRecoil = value, value => settings.noRecoil ? 0 : value);
                    break;
                case MeleeDefinition melee:
                    Track(melee.Damage, value => melee.Damage = value, Damage);
                    break;
                case ThrowableDefinition throwable:
                    Track(throwable.Blast, value => throwable.Blast = value, value =>
                    {
                        value.damage *= settings.damage;
                        return value;
                    });
                    break;
            }
        }

        float Damage(float value) => settings.oneHitKill && !settings.immortalZombies ? 1e6f : value * settings.damage;
    }
}
