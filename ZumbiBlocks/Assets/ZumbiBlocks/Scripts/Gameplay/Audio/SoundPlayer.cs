using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Plays sound cues in the world from a fixed set of reusable sources.</summary>
    public class SoundPlayer : SceneEffects
    {
        const int SourceCount = 32;

        static SoundPlayer instance;

        readonly AudioSource[] sources = new AudioSource[SourceCount];
        readonly Transform[] followed = new Transform[SourceCount];
        int next;

        void Awake()
        {
            instance = this;
            for (var i = 0; i < SourceCount; i++)
            {
                var child = new GameObject("Source " + i);
                child.transform.SetParent(transform);
                sources[i] = child.AddComponent<AudioSource>();
                sources[i].playOnAwake = false;
                sources[i].spatialBlend = 1;
                sources[i].dopplerLevel = 0;
                sources[i].rolloffMode = AudioRolloffMode.Linear;
            }
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        protected override void Clear()
        {
            for (var i = 0; i < SourceCount; i++)
            {
                sources[i].Stop();
                followed[i] = null;
            }
        }

        void LateUpdate()
        {
            for (var i = 0; i < SourceCount; i++)
                if (followed[i] != null && sources[i].isPlaying) sources[i].transform.position = followed[i].position;
        }

        public static void Play(string cue, Vector3 position, Transform follow = null) =>
            Play(GameContent.Active.Sound(cue), position, follow);

        public static void Play(SoundCue cue, Vector3 position, Transform follow = null)
        {
            if (instance == null || cue == null || cue.Clips.Length == 0) return;
            var index = instance.FreeSource();
            var source = instance.sources[index];
            instance.followed[index] = follow;
            source.transform.position = position;
            source.clip = cue.Clips[Random.Range(0, cue.Clips.Length)];
            source.volume = cue.Volume;
            source.pitch = Random.Range(cue.Pitch.x, cue.Pitch.y);
            source.minDistance = cue.MinDistance;
            source.maxDistance = cue.MaxDistance;
            source.Play();
        }

        int FreeSource()
        {
            for (var i = 0; i < SourceCount; i++)
            {
                next = (next + 1) % SourceCount;
                if (!sources[next].isPlaying) return next;
            }
            next = (next + 1) % SourceCount;
            return next;
        }
    }
}
