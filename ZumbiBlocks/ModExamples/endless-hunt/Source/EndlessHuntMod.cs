using ZumbiBlocks.Mods;

namespace EndlessHunt
{
    /// <summary>
    /// The rules of this mod need other code in the game itself. The patches in the files beside this one do that, and the game
    /// applies them by itself.
    /// </summary>
    public class EndlessHuntMod : Mod
    {
        public override void OnContent(ModContent content)
        {
            // Zombies never lose interest.
            content.Game.Zombie.forgetTime = float.PositiveInfinity;
            foreach (var kind in content.Game.ZombieKinds) kind.tuning.forgetTime = float.PositiveInfinity;
        }
    }
}
