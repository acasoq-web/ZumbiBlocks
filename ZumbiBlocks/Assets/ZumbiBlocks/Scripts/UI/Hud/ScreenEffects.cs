using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Effects that cover the view: weapon scope, bleeding and blood on the screen.</summary>
    class ScreenEffects : HudPanel
    {
        const int MostSplashes = 5;
        const float SplashScale = 8;
        const float SplashAlpha = .4f;
        const float SplashFade = .1f;

        static readonly string[] splashIcons = { "Blood_A", "Blood_B" };

        readonly VisualElement scope, lens, bleeding, layer;
        readonly List<(VisualElement element, float alpha)> splashes = new();

        public ScreenEffects(VisualElement root)
        {
            scope = root.Q("scope");
            lens = root.Q("scope-lens");
            bleeding = root.Q("bleeding");
            layer = root.Q("splashes");
        }

        public override void Attach(PlayerAvatar player) => player.Wounded += AddSplash;
        public override void Detach(PlayerAvatar player) => player.Wounded -= AddSplash;

        void AddSplash()
        {
            if (splashes.Count >= MostSplashes) return;
            var picture = UiIcons.Load(splashIcons[Random.Range(0, splashIcons.Length)]);
            var splash = new VisualElement { pickingMode = PickingMode.Ignore }.With("splash").AddTo(layer);
            var size = new Vector2(picture.vectorImage.width, picture.vectorImage.height) * SplashScale;
            splash.style.backgroundImage = picture;
            splash.style.width = size.x;
            splash.style.height = size.y;
            splash.style.left = Random.value * layer.layout.width - size.x / 2;
            splash.style.top = Random.value * layer.layout.height - size.y / 2;
            splash.style.opacity = SplashAlpha;
            splashes.Add((splash, SplashAlpha));
        }

        public override void Update(PlayerAvatar player)
        {
            var weapon = player != null && player.Arms.ScopeVisible ? player.Arms.Inventory.CurrentDefinition as FirearmDefinition : null;
            scope.SetVisible(weapon != null);
            if (weapon != null) lens.style.backgroundImage = weapon.ScopePicture != null ? new StyleBackground(weapon.ScopePicture) : new StyleBackground(weapon.Scope);

            var hurt = player != null && player.IsBleeding;
            bleeding.SetVisible(hurt);
            if (hurt) bleeding.style.opacity = Mathf.Abs(Mathf.Cos(Time.time * 2 * Mathf.PI)) * .2f;

            for (var i = splashes.Count - 1; i >= 0; i--)
            {
                var (element, alpha) = splashes[i];
                alpha -= SplashFade * Time.deltaTime;
                if (alpha > 0)
                {
                    element.style.opacity = alpha;
                    splashes[i] = (element, alpha);
                    continue;
                }
                element.RemoveFromHierarchy();
                splashes.RemoveAt(i);
            }
        }
    }
}
