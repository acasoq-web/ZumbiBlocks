using ZumbiBlocks.Mods;

namespace Francais
{
    /// <summary>Adds a language. The text "language.fr" is its name in the options.</summary>
    public class FrancaisMod : Mod
    {
        public override void OnContent(ModContent content) => content.LoadTexts("fr", "texts/fr.json");
    }
}
