using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Editor
{
    /// <summary>Creates the particle effects.</summary>
    static class EffectLibrary
    {
        const string Block = "M_Fx_Block", Smoke = "M_Fx_Smoke", Fire = "M_Fx_Fire", Spark = "M_Fx_Spark", Glow = "M_Fx_Glow";
        const float Round = -1;

        static readonly Color blood = new(.57f, 0, 0), brightBlood = new(.89f, .05f, .05f);
        static readonly Color yellow = new(.93f, 1, 0), brown = new(.59f, .46f, 0), stone = new(.1f, .1f, .1f), dust = new(.25f, .22f, .16f);
        static readonly Color flame = new(1, .69f, 0);

        // Opacity during the life of a particle: time, opacity.
        static readonly (float time, float alpha)[] solid = { (0, .73f), (.11f, 1), (.63f, 1), (.95f, 0) };
        static readonly (float time, float alpha)[] soft = { (0, .36f), (.11f, 1), (.63f, .53f), (.95f, 0) };
        static readonly (float time, float alpha)[] cut = { (0, 1), (.63f, 1), (.73f, 0) };
        static readonly (float time, float alpha)[] earlyCut = { (0, 1), (.42f, 1), (.73f, 0) };
        static readonly (float time, float alpha)[] vanish = { (0, .77f), (.57f, 0) };
        static readonly (float time, float alpha)[] swell = { (0, 0), (.1f, 1), (.82f, 1), (1, 0) };
        static readonly (float time, float alpha)[] slowSwell = { (0, 0), (.22f, 1), (.76f, 1), (1, 0) };

        /// <summary>Settings of one emitter. Ranges are the smallest and largest random value.</summary>
        struct Emitter
        {
            public string material;
            public Vector2 life, speed, spin;
            /// <summary>Size at the start and at the end of the life of a particle.</summary>
            public Vector2 size;
            public float gravity, rate, duration, cone, radius;
            /// <summary>Each particle takes a colour between these two.</summary>
            public Color from, to;
            /// <summary>Tint at the start and at the end of the life of a particle.</summary>
            public Color young, old;
            public (float time, float alpha)[] opacity;
            public bool loop;
            /// <summary>The particles move together with the object that carries the effect.</summary>
            public bool isCarried;
        }

        public static ParticleSystem[] Build()
        {
            var effects = new List<ParticleSystem>
            {
                Save(EffectNames.BloodSmall, Drops(new(.2f, .4f), new(1.5f, 2), .1f, 500, Round)),
                Save(EffectNames.BloodHit, Drops(new(.3f, .5f), new(2.5f, 3.5f), .1f, 500, 50)),
                Save(EffectNames.BloodBurst, Drops(new(.3f, 1), new(2.5f, 9), .2f, 500, 30)),
                Save(EffectNames.BloodHead, Drops(new(.2f, .4f), new(1.5f, 5), .3f, 2000, Round)),
                Save(EffectNames.BloodNeck, Drops(new(.3f, .5f), new(2.5f, 3.5f), .1f, 500, 30, 5)),
                Save(EffectNames.MuzzleRifle,
                    Flash(new(8, 10), new(.31f, .065f), 600, 1, new(.97f, 1, 0), Color.white, cut),
                    Flash(new(5, 7), new(.41f, .086f), 300, 80, Color.white, flame, earlyCut)),
                Save(EffectNames.MuzzleSmoke, Flash(new(13, 18), new(.41f, .086f), 800, 1, Color.white, flame, cut), MuzzleCloud()),
                Save(EffectNames.HitMetal, Chips(.03f, new(3.5f, 7), .3f, 500, yellow, yellow)),
                Save(EffectNames.HitWood, Chips(.02f, new(2, 5), .9f, 1000, brown, brown)),
                Save(EffectNames.HitDefault, Chips(.03f, new(2, 5), .9f, 1000, stone, dust)),
                Save(EffectNames.Explosion, Debris(new(10, 20), .1f), Cloud(new(.2f, .8f), new(1, 9), new(2.1f, 6)), Flames(new(7, 40), new(2.4f, .09f))),
                Save(EffectNames.ExplosionBig, Debris(new(10, 50), .3f), Cloud(new(.4f, 2), new(1, 18), new(3.5f, 9.8f)), Flames(new(7, 123), new(7.9f, .3f))),
                Save(EffectNames.RocketTrail, Trail(Smoke, 300, new(.5f, 1), new(.4f, 1), .13f), Trail(Fire, 200, new(.4f, .8f), new(.1f, 1), .03f)),
                Save(EffectNames.FlareBurn, FlareSmoke(), FlareSparks()),
                Save(EffectNames.GroundBurst, Dirt()),
                Save("Fx_Bleeding", Bleeding())
            };
            return effects.ToArray();
        }

        static Emitter Drops(Vector2 life, Vector2 speed, float size, float rate, float cone, float duration = .1f) => new()
        {
            material = Block, life = life, speed = speed, size = new(size, 0), gravity = .5f, rate = rate, duration = duration, cone = cone,
            radius = cone == Round ? .05f : .01f, from = blood, to = brightBlood, opacity = solid
        };

        static Emitter Bleeding() => new()
        {
            material = Block, life = new(.3f, .5f), speed = new(.5f, 3), size = new(.1f, 0), gravity = .5f, rate = 100, duration = 1, cone = 30,
            radius = .01f, from = blood, to = brightBlood, opacity = solid, loop = true
        };

        static Emitter Flash(Vector2 speed, Vector2 size, float rate, float cone, Color young, Color old, (float, float)[] opacity) => new()
        {
            material = Spark, life = new(.05f, .07f), speed = speed, size = size, rate = rate, duration = .1f, cone = cone, radius = .01f,
            from = Color.white, to = Color.white, young = young, old = old, opacity = opacity, isCarried = true
        };

        static Emitter MuzzleCloud() => new()
        {
            material = Smoke, life = new(.2f, .25f), speed = new(1, 2), size = new(.32f, 1.4f), gravity = -3, rate = 300, duration = .1f, cone = Round,
            radius = .01f, from = Color.white, to = Color.white, young = Color.white, old = new(.68f, .68f, .68f), opacity = vanish
        };

        static Emitter Chips(float size, Vector2 speed, float gravity, float rate, Color from, Color to) => new()
        {
            material = Block, life = new(.1f, .3f), speed = speed, size = new(size, size * .33f), gravity = gravity, rate = rate, duration = .1f, cone = 50,
            radius = .01f, from = from, to = to, opacity = solid
        };

        static Emitter Debris(Vector2 speed, float size) => new()
        {
            material = Block, life = new(.2f, 1), speed = speed, size = new(size, 0), gravity = .5f, rate = 1000, duration = .1f, cone = Round, radius = .05f,
            from = new(.27f, .25f, .17f), to = Color.black, opacity = solid
        };

        static Emitter Cloud(Vector2 life, Vector2 speed, Vector2 size) => new()
        {
            material = Smoke, life = life, speed = speed, size = size, gravity = .1f, rate = 1000, duration = .1f, cone = Round, radius = .05f,
            from = new(.65f, .64f, .46f), to = new(.48f, .48f, .48f), opacity = soft
        };

        static Emitter Flames(Vector2 speed, Vector2 size) => new()
        {
            material = Fire, life = new(.1f, .2f), speed = speed, size = size, rate = 1000, duration = .1f, cone = Round, radius = .05f,
            from = new(1, 1, 1, .53f), to = new(1, .99f, .6f, .5f), opacity = soft
        };

        static Emitter Trail(string material, float rate, Vector2 life, Vector2 size, float alpha) => new()
        {
            material = material, life = life, speed = new(.5f, .5f), size = size, spin = new(-45, 45), rate = rate, duration = 5, cone = 50, radius = .01f,
            from = new(1, 1, 1, alpha), to = new(1, 1, 1, alpha), opacity = slowSwell, loop = true
        };

        static Emitter FlareSmoke() => new()
        {
            material = Smoke, life = new(2, 2), speed = new(0, .2f), size = new(.21f, .9f), spin = new(80, 80), gravity = -.09f, rate = 20, duration = 5,
            cone = 25, radius = .01f, from = new(1, 1, 1, .35f), to = new(1, 1, 1, .35f), opacity = swell, loop = true
        };

        static Emitter FlareSparks() => new()
        {
            material = Glow, life = new(.2f, .2f), speed = new(.5f, 1), size = new(.03f, .1f), gravity = -.02f, rate = 50, duration = 5, cone = 2,
            radius = .01f, from = new(1, .47f, 0), to = new(1, .47f, 0), opacity = swell, loop = true
        };

        static Emitter Dirt() => new()
        {
            material = Block, life = new(.5f, .9f), speed = new(2, 3), size = new(.25f, .1f), gravity = .5f, rate = 500, duration = 2.7f, cone = 45, radius = .7f,
            from = new(.3f, .18f, 0), to = new(.15f, .09f, 0), opacity = solid
        };

        static ParticleSystem Save(string name, params Emitter[] emitters)
        {
            var root = new GameObject(name);
            for (var i = 0; i < emitters.Length; i++)
            {
                var target = root;
                if (i > 0)
                {
                    target = new GameObject("Layer " + (i + 1));
                    target.transform.SetParent(root.transform, false);
                }
                Configure(target.AddComponent<ParticleSystem>(), emitters[i]);
            }
            return ProjectAssets.SavePrefab(root, "Effects/" + name).GetComponent<ParticleSystem>();
        }

        static void Configure(ParticleSystem system, Emitter settings)
        {
            system.Stop();
            var main = system.main;
            main.playOnAwake = false;
            main.loop = settings.loop;
            main.duration = settings.duration;
            main.startLifetime = Between(settings.life);
            main.startSpeed = Between(settings.speed);
            main.startSize = settings.size.x;
            if (settings.material == Spark) main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI / 4, Mathf.PI / 4);
            main.startColor = new ParticleSystem.MinMaxGradient(settings.from, settings.to);
            main.gravityModifier = settings.gravity;
            main.simulationSpace = settings.isCarried ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(settings.rate * (settings.loop ? settings.life.y : Mathf.Min(settings.duration, settings.life.y))) + 10;

            var emission = system.emission;
            emission.rateOverTime = settings.rate;

            var shape = system.shape;
            shape.shapeType = settings.cone == Round ? ParticleSystemShapeType.Sphere : ParticleSystemShapeType.Cone;
            if (settings.cone != Round) shape.angle = settings.cone;
            shape.radius = settings.radius;

            // Without its own tint a particle keeps the colour it was created with.
            var tinted = settings.young != default;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(tinted ? settings.young : Color.white, 0), new GradientColorKey(tinted ? settings.old : Color.white, 1) },
                settings.opacity.Select(key => new GradientAlphaKey(key.alpha, key.time)).ToArray());
            var colors = system.colorOverLifetime;
            colors.enabled = true;
            colors.color = gradient;

            var sizes = system.sizeOverLifetime;
            sizes.enabled = true;
            sizes.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, settings.size.y / settings.size.x));

            var turning = system.rotationOverLifetime;
            turning.enabled = settings.spin != Vector2.zero;
            if (turning.enabled) turning.z = Between(settings.spin * Mathf.Deg2Rad);

            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = MaterialLibrary.Load(settings.material);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static ParticleSystem.MinMaxCurve Between(Vector2 range) => new(range.x, range.y);
    }
}
