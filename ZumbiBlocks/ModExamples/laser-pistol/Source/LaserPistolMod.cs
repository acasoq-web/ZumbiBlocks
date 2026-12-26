using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Mods;

namespace LaserPistol
{
    /// <summary>Adds a pistol with another picture on the model of the Glock and its own shot sound.</summary>
    public class LaserPistolMod : Mod
    {
        public override void OnContent(ModContent content)
        {
            var laser = content.AddItem<FirearmDefinition>("LaserPistol", "Glock");
            laser.DisplayName = "Laser Pistol";
            laser.Price = 900;
            laser.SellPrice = 450;
            laser.Damage = 55;
            laser.ProjectileSpeed = 1500;
            laser.Spread = 0;
            laser.HipSpread = 1;
            laser.VerticalRecoil = .4f;
            laser.HorizontalRecoil = 0;
            laser.Noise = 10;
            laser.MagazineSize = laser.ReloadRounds = 30;
            laser.ShotsPerSecond = 8;
            content.SetSkin(laser, Files.Picture("colors.png", true));

            var shot = content.AddSound("Shot", laser.ShotSound, "laser.wav");
            shot.Volume = .7f;
            shot.Pitch = new Vector2(.95f, 1.05f);
            laser.ShotSound = shot;

            content.SetMapWeight(laser, 3);
            content.SetSupplyWeight(laser, 15);
        }
    }
}
