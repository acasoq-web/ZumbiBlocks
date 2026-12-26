using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Life, stamina, posture, noise and how visible the player is.</summary>
    class StatusPanel : HudPanel
    {
        const float LoudestNoise = 120;
        const float SmallestBar = 10;

        readonly VisualElement body, life, stamina, stance, noise, sight;
        readonly Label lifeText;
        bool? crouching;
        int shownLife = -1;

        public StatusPanel(VisualElement root)
        {
            body = root.Q("body");
            life = root.Q("life-bar");
            lifeText = root.Q<Label>("life-text");
            stamina = root.Q("stamina-bar");
            stance = root.Q("stance");
            noise = root.Q("noise-bar");
            sight = root.Q("sight-bar");
            root.Q("noise-icon").style.backgroundImage = UiIcons.Load("Noise");
            root.Q("sight-icon").style.backgroundImage = UiIcons.Load("Visibility");
        }

        public override void Update(PlayerAvatar player)
        {
            var visible = player != null && player.Life == LifeState.Alive;
            body.SetVisible(visible);
            if (!visible) return;
            // A living player never sees zero.
            var health = Mathf.CeilToInt(player.Health);
            if (health != shownLife)
            {
                shownLife = health;
                lifeText.text = health + "%";
                life.style.width = SmallestBar + health * 2;
                lifeText.style.left = SmallestBar + 5 + health * 2;
            }
            stamina.style.width = SmallestBar + player.Motor.Stamina / PlayerAvatar.Tuning.stamina * 200;
            stamina.style.opacity = player.Motor.Stamina < PlayerAvatar.Tuning.staminaToSprint ? .2f : 1;
            noise.style.width = SmallestBar + 75 * Mathf.Clamp01(player.Noise / LoudestNoise);
            sight.style.width = SmallestBar + 75 * Mathf.Clamp01((player.Exposure + player.ExposureBack) / 2);
            if (crouching == player.Motor.IsLow) return;
            crouching = player.Motor.IsLow;
            stance.style.backgroundImage = UiIcons.Load(player.Motor.IsLow ? "Crouch" : "Stand");
        }
    }
}
