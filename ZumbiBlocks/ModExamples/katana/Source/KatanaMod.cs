using ZumbiBlocks.Data;
using ZumbiBlocks.Mods;

namespace Katana
{
    /// <summary>Adds a weapon that starts as a copy of the machete and gets its own model and numbers.</summary>
    public class KatanaMod : Mod
    {
        public override void OnContent(ModContent content)
        {
            var katana = content.AddItem<MeleeDefinition>("Katana", "Machete");
            katana.DisplayName = "Katana";
            katana.Price = 450;
            katana.SellPrice = 225;
            katana.Damage = 85;
            katana.Range = 2.1f;
            katana.SwingDuration = .55f;
            content.SetModel(katana, Files.Model("katana.glb"));

            // How often it appears on the ground and in supply boxes, compared to the other items.
            content.SetMapWeight(katana, 4);
            content.SetSupplyWeight(katana, 20);
        }
    }
}
