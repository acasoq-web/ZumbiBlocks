using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZumbiBlocks.Data
{
    /// <summary>All character animation clips, addressed by name in code and by index on the network.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Character Clip Set")]
    public class CharacterClipSet : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public AnimationClip clip;
            [Tooltip("Speed used when the caller does not choose one.")]
            public float speed;
        }

        [SerializeField] Entry[] entries = Array.Empty<Entry>();
        [field: SerializeField] public AvatarMask LowerBody { get; set; }
        [field: SerializeField] public AvatarMask UpperBody { get; set; }

        readonly Dictionary<string, byte> indices = new();
        string[] names = Array.Empty<string>();

        public int Count => entries.Length;
        public IReadOnlyCollection<string> Names => indices.Keys;

        void OnEnable() => Refresh();

        /// <summary>Clips and their speeds. Call <see cref="Refresh"/> after changing them.</summary>
        public Entry[] Entries
        {
            get => entries;
            set => entries = value;
        }

        /// <summary>Adds a clip, or replaces the one with the same name.</summary>
        public void Add(AnimationClip clip, float speed)
        {
            var index = Array.FindIndex(entries, entry => entry.clip != null && entry.clip.name == clip.name);
            // The list belongs to this set alone, copies of the set do not share it.
            var next = new Entry[index < 0 ? entries.Length + 1 : entries.Length];
            entries.CopyTo(next, 0);
            next[index < 0 ? entries.Length : index] = new Entry { clip = clip, speed = speed };
            entries = next;
            Refresh();
        }

        public void Refresh()
        {
            indices.Clear();
            names = new string[entries.Length];
            for (var i = 0; i < entries.Length; i++)
            {
                if (entries[i].clip == null) continue;
                names[i] = entries[i].clip.name;
                indices[names[i]] = (byte)i;
            }
        }

        public AnimationClip Get(byte index) => entries[index].clip;

        /// <summary>Name of a clip. It is stored because asking the clip creates a new text every time.</summary>
        public string NameOf(byte index) => names[index];

        public float SpeedOf(byte index) => entries[index].speed;

        public byte IndexOf(string clipName) => indices.TryGetValue(clipName, out var index)
            ? index
            : throw new ArgumentException($"There is no character clip named '{clipName}'.");

        public bool Contains(string clipName) => indices.ContainsKey(clipName);
    }

    /// <summary>Names of the clips chosen by code. Clips that depend on an item are named in the item's data.</summary>
    public static class ClipNames
    {
        public const string ArmsIdle = "A_Upper_Unarmed_Idle";
        public const string ArmsBlocked = "A_Upper_HandsBehindBack";
        public const string ArmsInteract = "A_Upper_Interact";
        public const string ArmsSwitch = "A_Upper_Item_Switch";
        public const string ArmsPush = "A_Upper_Push";
        public const string ArmsBash = "A_Upper_Gun_Bash";
        public const string ArmsSprint = "A_Upper_Sprint";
        public const string ArmsRevive = "A_Upper_CPR";
        public const string ArmsThrowHold = "A_Upper_Throw_Idle";
        public const string ArmsThrow = "A_Upper_Throw_Release";
        public const string ArmsLadderIdle = "A_Upper_Ladder_Idle";
        public const string ArmsLadderClimb = "A_Upper_Ladder_Climb";
        public const string ArmsLadderExit = "A_Upper_Ladder_Exit";
        public const string ArmsCrossed = "A_Upper_ArmsCrossed";

        public const string LegsIdle = "A_Lower_Idle";
        public const string LegsForward = "A_Lower_Walk_Forward";
        public const string LegsBack = "A_Lower_Walk_Back";
        public const string LegsSide = "A_Lower_Walk_Side";
        public const string LegsSprint = "A_Lower_Sprint";
        public const string LegsCrouchIdle = "A_Lower_Crouch_Idle";
        public const string LegsCrouchForward = "A_Lower_Crouch_Forward";
        public const string LegsCrouchBack = "A_Lower_Crouch_Back";
        public const string LegsCrouchLeft = "A_Lower_Crouch_Left";
        public const string LegsCrouchRight = "A_Lower_Crouch_Right";
        public const string LegsJump = "A_Lower_Jump";
        public const string LegsFall = "A_Lower_Fall";
        public const string LegsRevive = "A_Lower_CPR";
        public const string LegsLadderIdle = "A_Lower_Ladder_Idle";
        public const string LegsLadderClimb = "A_Lower_Ladder_Climb";
        public const string LegsLadderExit = "A_Lower_Ladder_Exit";

        public const string ZombieIdle = "A_Zombie_Idle";
        public const string ZombieLook = "A_Zombie_LookAround";
        public const string ZombieRun = "A_Zombie_Run";
        public const string ZombieAttack = "A_Zombie_Attack";
        public const string ZombieStagger = "A_Zombie_Stagger";
        public const string ZombieRise = "A_Zombie_Rise";
    }
}
