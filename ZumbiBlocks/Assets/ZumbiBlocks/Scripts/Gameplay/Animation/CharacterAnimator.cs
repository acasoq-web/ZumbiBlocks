using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    public enum BodyLayer { Legs, Arms }

    /// <summary>
    /// Plays character clips with cross fades. Legs and arms are independent layers separated by avatar masks,
    /// so any arm action can be combined with any movement.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        sealed class Layer
        {
            const int Slots = 4;

            readonly PlayableGraph graph;
            readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Slots];
            readonly byte[] indices = new byte[Slots];
            readonly float[] weights = new float[Slots];
            int active = -1;
            float fadeSpeed;

            public AnimationMixerPlayable Mixer { get; }
            public byte Clip => active < 0 ? byte.MaxValue : indices[active];
            public float Speed => active < 0 ? 0 : (float)clips[active].GetSpeed();

            public Layer(PlayableGraph graph)
            {
                this.graph = graph;
                Mixer = AnimationMixerPlayable.Create(graph, Slots);
            }

            public void Play(CharacterClipSet set, byte index, float fade, float speed, bool restart)
            {
                var slot = FindSlot(index);
                if (!clips[slot].IsValid() || indices[slot] != index)
                {
                    if (clips[slot].IsValid())
                    {
                        graph.Disconnect(Mixer, slot);
                        clips[slot].Destroy();
                    }
                    clips[slot] = AnimationClipPlayable.Create(graph, set.Get(index));
                    clips[slot].SetApplyFootIK(false);
                    graph.Connect(clips[slot], 0, Mixer, slot);
                    indices[slot] = index;
                    weights[slot] = 0;
                    restart = true;
                }
                if (restart || (slot != active && weights[slot] <= 0)) clips[slot].SetTime(0);
                clips[slot].SetSpeed(speed);
                active = slot;
                fadeSpeed = fade <= 0 ? float.PositiveInfinity : 1 / fade;
            }

            int FindSlot(byte index)
            {
                var weakest = 0;
                for (var i = 0; i < Slots; i++)
                {
                    if (clips[i].IsValid() && indices[i] == index) return i;
                    if (!clips[i].IsValid()) weights[i] = -1;
                    if (i != active && (weakest == active || weights[i] < weights[weakest])) weakest = i;
                }
                return weakest;
            }

            public void Update(float deltaTime)
            {
                if (active < 0) return;
                var total = 0f;
                for (var i = 0; i < Slots; i++)
                {
                    var target = i == active ? 1 : 0;
                    weights[i] = float.IsInfinity(fadeSpeed)
                        ? target
                        : Mathf.MoveTowards(Mathf.Max(0, weights[i]), target, fadeSpeed * deltaTime);
                    total += weights[i];
                }
                if (total <= 0) weights[active] = total = .0001f;
                for (var i = 0; i < Slots; i++)
                    if (clips[i].IsValid()) Mixer.SetInputWeight(i, weights[i] / total);
            }
        }

        PlayableGraph graph;
        CharacterClipSet clipSet;
        Layer legs, arms;

        public Animator Animator { get; private set; }

        /// <summary>Prepares the layers. A character without arm layer plays full body clips on the leg layer.</summary>
        public void Initialise(CharacterClipSet clips, bool separateArms)
        {
            if (graph.IsValid()) return;
            clipSet = clips;
            Animator = GetComponent<Animator>();
            Animator.applyRootMotion = false;
            graph = PlayableGraph.Create(name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var output = AnimationPlayableOutput.Create(graph, "Body", Animator);
            legs = new Layer(graph);
            if (separateArms)
            {
                arms = new Layer(graph);
                var mixer = AnimationLayerMixerPlayable.Create(graph, 2);
                graph.Connect(legs.Mixer, 0, mixer, 0);
                graph.Connect(arms.Mixer, 0, mixer, 1);
                mixer.SetLayerMaskFromAvatarMask(1, clips.UpperBody);
                mixer.SetInputWeight(0, 1);
                mixer.SetInputWeight(1, 1);
                output.SetSourcePlayable(mixer);
            }
            else output.SetSourcePlayable(legs.Mixer);
            graph.Play();
        }

        public void Play(BodyLayer layer, byte clip, float fade, float speed, bool restart = false) =>
            (layer == BodyLayer.Legs ? legs : arms).Play(clipSet, clip, fade, speed, restart);

        public void Play(BodyLayer layer, string clip, float fade, float speed, bool restart = false) =>
            Play(layer, clipSet.IndexOf(clip), fade, speed, restart);

        public byte CurrentClip(BodyLayer layer) => (layer == BodyLayer.Legs ? legs : arms).Clip;

        void Update()
        {
            legs?.Update(Time.deltaTime);
            arms?.Update(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
