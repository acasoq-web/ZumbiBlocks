using ZumbiBlocks.Data;
using ZumbiBlocks.Mods;

namespace ContainerPort
{
    /// <summary>
    /// Adds pieces to the map editor. The map in the folder "maps" uses them. Players only need this mod for matches on such a
    /// map, so "clientSide" is true in "mod.json".
    /// </summary>
    public class ContainerPortMod : Mod
    {
        public override void OnContent(ModContent content)
        {
            content.AddPiece("Barrel", Files.Model("pieces/Barrel.glb"), "Barrel").Surface = SurfaceKind.Metal;
            content.AddPiece("Crane", Files.Model("pieces/Crane.glb"), "Cargo crane").Surface = SurfaceKind.Metal;
        }
    }
}
