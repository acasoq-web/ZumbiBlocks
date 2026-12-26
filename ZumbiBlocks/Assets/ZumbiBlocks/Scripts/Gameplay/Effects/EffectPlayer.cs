using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Plays short particle effects and reuses the finished ones. It runs after the bodies took their poses, because some
    /// effects stay on a moving part.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class EffectPlayer : SceneEffects
    {
        static EffectPlayer instance;

        readonly Dictionary<byte, Queue<ParticleSystem>> idle = new();
        readonly List<Running> running = new();

        struct Running
        {
            public byte effect;
            public ParticleSystem system;
            /// <summary>Part that carries the effect, with the place of the effect on it.</summary>
            public Transform carrier;
            public Vector3 position;
            public Quaternion rotation;
            public bool isCarried;
        }

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        public static void Play(string effect, Vector3 position, Quaternion rotation) =>
            Play(GameContent.Active.EffectIndex(effect), position, rotation);

        /// <summary>Plays an effect that moves together with a part of a body or a weapon.</summary>
        public static void PlayOn(Transform carrier, string effect, Vector3 position, Quaternion rotation) =>
            Play(GameContent.Active.EffectIndex(effect), position, rotation, carrier);

        public static void Play(byte effect, Vector3 position, Quaternion rotation, Transform carrier = null)
        {
            if (instance == null || effect >= GameContent.Active.Effects.Length) return;
            var system = instance.Take(effect);
            system.transform.SetPositionAndRotation(position, rotation);
            system.gameObject.SetActive(true);
            system.Play(true);
            var entry = new Running { effect = effect, system = system, carrier = carrier, isCarried = carrier != null };
            if (entry.isCarried)
            {
                entry.position = carrier.InverseTransformPoint(position);
                entry.rotation = Quaternion.Inverse(carrier.rotation) * rotation;
            }
            instance.running.Add(entry);
        }

        ParticleSystem Take(byte effect)
        {
            if (idle.TryGetValue(effect, out var queue))
                while (queue.Count > 0)
                {
                    var reused = queue.Dequeue();
                    if (reused != null) return reused;
                }
            return Instantiate(GameContent.Active.Effects[effect], transform);
        }

        protected override void Clear()
        {
            foreach (var entry in running)
                if (entry.system != null) Destroy(entry.system.gameObject);
            foreach (var queue in idle.Values)
                foreach (var system in queue)
                    if (system != null) Destroy(system.gameObject);
            running.Clear();
            idle.Clear();
        }

        void LateUpdate()
        {
            for (var i = running.Count - 1; i >= 0; i--)
            {
                var entry = running[i];
                var (effect, system) = (entry.effect, entry.system);
                if (system != null && entry.isCarried)
                {
                    if (entry.carrier != null) system.transform.SetPositionAndRotation(entry.carrier.TransformPoint(entry.position), entry.carrier.rotation * entry.rotation);
                    // The weapon was put away.
                    else system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
                if (system != null && system.IsAlive(true)) continue;
                running.RemoveAt(i);
                if (system == null) continue;
                system.gameObject.SetActive(false);
                if (!idle.TryGetValue(effect, out var queue)) idle[effect] = queue = new Queue<ParticleSystem>();
                queue.Enqueue(system);
            }
        }
    }
}
