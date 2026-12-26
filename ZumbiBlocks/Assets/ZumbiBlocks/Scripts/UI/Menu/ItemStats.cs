using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    /// <summary>Bars that compare the strength of the items in the shop.</summary>
    static class ItemStats
    {
        const int MostBlocks = 25;
        const float StrongDamage = 250;

        public static void Build(VisualElement parent, ItemDefinition item)
        {
            switch (item)
            {
                case FirearmDefinition gun:
                    AddBar(parent, "DMG", gun.Damage * gun.Pellets / 10, gun.Damage > StrongDamage);
                    AddBar(parent, "RAT", gun.ShotsPerSecond / 5);
                    if (gun.Projectile == ProjectileKind.Rocket) AddBar(parent, "RNG", gun.BlastRadius / 3);
                    else AddBar(parent, "ACC", (3 - gun.Spread) * 5);
                    AddBar(parent, "MAG", gun.MagazineSize / 10f);
                    break;
                case MeleeDefinition melee:
                    AddBar(parent, "DMG", melee.Damage / 10);
                    AddBar(parent, "RAT", 10 - melee.SwingDuration * 5);
                    AddBar(parent, "RNG", melee.Range / .2f);
                    parent.Add(UiKit.Text(Texts.Get(melee.Blunt ? "shop.blunt" : "shop.sharp"), "stat-name"));
                    break;
                case ThrowableDefinition { Explodes: true } grenade:
                    AddBar(parent, "DMG", grenade.Blast.damage / 35);
                    AddBar(parent, "RNG", grenade.Blast.radius / 4);
                    break;
            }
        }

        static void AddBar(VisualElement parent, string name, float blocks, bool strong = false)
        {
            var row = new VisualElement().With("stat").AddTo(parent);
            row.Add(UiKit.Text(name, "stat-name"));
            for (var i = 0; i < MostBlocks && i < blocks; i++)
            {
                var block = new VisualElement().With("stat-block").AddTo(row);
                block.EnableInClassList("stat-block--strong", strong);
                // The last block shows the fraction that is left.
                if (blocks - i < 1) block.style.width = Mathf.Max(1, 5 * (blocks - i));
            }
        }
    }
}
