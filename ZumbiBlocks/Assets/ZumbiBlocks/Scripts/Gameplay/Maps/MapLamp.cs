using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Lamp whose light changes: it gets brighter as the daylight fades, or it flickers or pulses.</summary>
    [RequireComponent(typeof(Light))]
    public class MapLamp : MonoBehaviour
    {
        const float PulseTime = 2.4f, Darkest = .12f;

        Light lamp;
        float strength, offset;
        bool nightOnly;
        LampEffect effect;

        public void Prepare(MapObject source)
        {
            lamp = GetComponent<Light>();
            (strength, nightOnly, effect) = (source.strength, source.nightOnly, source.effect);
            // Lamps at different places do not change together.
            offset = Mathf.Repeat(source.position.x * 7.3f + source.position.y * 3.1f + source.position.z * 11.7f, 100);
            Update();
        }

        void Update()
        {
            var level = effect switch
            {
                LampEffect.Flicker => Flicker(Time.time),
                LampEffect.Pulse => Mathf.Lerp(Darkest, 1, .5f + .5f * Mathf.Sin((Time.time / PulseTime + offset) * 2 * Mathf.PI)),
                _ => 1
            };
            lamp.intensity = strength * level * (nightOnly ? 1 - DayNightCycle.Daylight : 1);
            lamp.enabled = lamp.intensity > 0;
        }

        /// <summary>A bad contact: the light is steady for a while and then goes out several times in a row.</summary>
        float Flicker(float time)
        {
            const float calm = .5f, cut = .47f;
            if (Mathf.PerlinNoise(time * .6f, offset) < calm) return 1;
            return Mathf.PerlinNoise(offset, time * 9) < cut ? Darkest : .9f;
        }
    }
}
