using ZumbiBlocks.Mods;

namespace GoldenAk47
{
    /// <summary>
    /// Changes the looks of a weapon. The match is the same without it, so "clientSide" is true in "mod.json" and the other
    /// players do not need the mod.
    /// </summary>
    public class GoldenAk47Mod : Mod
    {
        public override void OnContent(ModContent content)
        {
            var weapon = content.Item("AK47");
            weapon.DisplayName = "Golden AK47";
            content.SetSkin(weapon, Files.Picture("golden.png", true));
        }
    }
}
