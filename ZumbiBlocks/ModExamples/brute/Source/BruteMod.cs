using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;
using ZumbiBlocks.UI;

namespace Brute
{
    /// <summary>Adds a large kind of zombie and lets one appear in every few waves.</summary>
    public class BruteMod : Mod
    {
        /// <summary>What the player can change on the page of the mod. Only the options of the host matter.</summary>
        [System.Serializable]
        public class Options
        {
            public int waves = 5;
        }

        const int MostWaves = 20;

        /// <summary>Name of the roar, which <see cref="BruteAbility"/> plays.</summary>
        internal static string RoarSound { get; private set; }

        Options options;
        ZombieKind kind;

        public override void OnLoad()
        {
            options = LoadOptions<Options>();
            GameEvents.WaveStarted += OnWave;
            HudController.Created += HealthBars.Show;
        }

        public override void OnUnload()
        {
            GameEvents.WaveStarted -= OnWave;
            HudController.Created -= HealthBars.Show;
        }

        public override void OnContent(ModContent content)
        {
            kind = content.AddZombie("Brute");
            kind.size = 1.8f;
            kind.skins = new[] { new Color(.32f, .16f, .13f) };
            kind.shirts = new[] { new Color(.09f, .08f, .08f) };
            kind.abilities.Add(typeof(BruteAbility));

            var tuning = kind.tuning;
            tuning.health = 1600;
            tuning.healthPerWave = 160;
            tuning.headHealth = 1000;
            tuning.headHealthPerWave = 100;
            tuning.unawareDamageFactor = 1;
            tuning.damage = new Vector2(20, 30);
            tuning.bleedChance = .25f;
            tuning.speed = 3;
            tuning.speedLimit = 4.5f;
            tuning.frontSight = tuning.backSight = 500;
            tuning.forgetTime = float.PositiveInfinity;
            tuning.attackDistance = 2.6f;
            tuning.attackReach = 2.8f;
            tuning.attackApproachDistance = 1.8f;

            var roar = content.AddSound("Roar", content.Sound(SoundNames.Explosion), "roar.wav");
            roar.Volume = 1;
            roar.Pitch = new Vector2(.92f, 1.05f);
            RoarSound = roar.name;

            content.SetText("en", "brute.name", "Brute");
            content.SetText("pt", "brute.name", "Brutamontes");
            content.SetText("es", "brute.name", "Bruto");
            content.SetText("en", "brute.arrives", "A Brute is coming!");
            content.SetText("pt", "brute.arrives", "Um Brutamontes está vindo!");
            content.SetText("es", "brute.arrives", "¡Viene un Bruto!");
            content.SetText("en", "brute.waves", "Appears every {0} waves");
            content.SetText("pt", "brute.waves", "Aparece a cada {0} ondas");
            content.SetText("es", "brute.waves", "Aparece cada {0} oleadas");
        }

        public override void OnOptions(VisualElement page) => page.Add(UiKit.Picker(() => Texts.Get("brute.waves", options.waves), step =>
        {
            options.waves = Mathf.Clamp(options.waves + step, 1, MostWaves);
            SaveOptions(options);
        }));

        void OnWave(int wave)
        {
            // The event runs on all computers, but only the server creates zombies.
            if (!NetworkManager.Singleton.IsServer || wave % options.waves != 0) return;
            if (!SpawnArea.TryPick(SpawnKind.Zombie, out var area) || ZombieDirector.Instance.Spawn(wave, kind, area.RandomPoint()) == null) return;
            MatchChat.Announce("brute.arrives", "", ChatColor.Red);
        }
    }
}
