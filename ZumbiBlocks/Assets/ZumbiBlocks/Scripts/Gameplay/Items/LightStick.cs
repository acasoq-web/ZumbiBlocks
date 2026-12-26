using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Adds the light and the sparks of a glowstick or flare to its model.</summary>
    public static class LightStick
    {
        public static void AddLight(Transform holder, ThrowableDefinition item)
        {
            var glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(holder, false);
            glow.type = LightType.Point;
            glow.shadows = LightShadows.None;
            glow.color = item.LightColor;
            glow.intensity = item.LightIntensity;
            glow.range = item.LightRange;
            if (string.IsNullOrEmpty(item.BurnEffect)) return;
            var content = GameContent.Active;
            var burn = Object.Instantiate(content.Effects[content.EffectIndex(item.BurnEffect)], holder);
            burn.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(-90, 0, 0));
            burn.Play(true);
        }
    }
}
