using UnityEngine;
using ZumbiBlocks.Mods;

namespace HordeNight
{
    /// <summary>Changes the rules of the match and the strength of the zombies.</summary>
    public class HordeNightMod : Mod
    {
        public override void OnContent(ModContent content)
        {
            var rules = content.Game.Match;
            rules.firstWaveZombies = 30;
            rules.zombiesPerWave = 4;
            rules.zombieLimit = 64;
            rules.killReward = 14;
            rules.startTime = 0;
            rules.daylight = AnimationCurve.Constant(0, 1, .06f);

            // Nothing else lies on the ground but ammunition and lights.
            rules.mapItems.entries.Clear();
            rules.mapItems.ammoCrateWeight = 40;
            content.SetMapWeight(content.Item("Glowstick"), 30);
            content.SetMapWeight(content.Item("RoadFlare"), 30);

            var zombie = content.Game.Zombie;
            zombie.health = 120;
            zombie.damage = new Vector2(8, 14);
            zombie.speed = 4;
            zombie.frontSight = 70;

            content.SetText("en", "wave.title", "Horde {0}");
            content.SetText("pt", "wave.title", "Horda {0}");
            content.SetText("es", "wave.title", "Horda {0}");
        }
    }
}
