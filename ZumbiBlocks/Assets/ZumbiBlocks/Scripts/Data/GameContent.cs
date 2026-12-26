using System;
using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.Data
{
    /// <summary>Entry point to all shared content of the game.</summary>
    [CreateAssetMenu(menuName = "ZumbiBlocks/Game Content")]
    public class GameContent : ScriptableObject
    {
        const string ResourceName = "GameContent";

        static GameContent original, active;

        [field: Tooltip("Persistent object created when the game starts.")]
        [field: SerializeField] public GameObject AppPrefab { get; set; }
        [field: SerializeField] public TextAsset Texts { get; set; }

        [field: Header("Data")]
        [field: SerializeField] public ItemCatalog Items { get; set; }
        [field: SerializeField] public CharacterClipSet Clips { get; set; }
        [field: SerializeField] public AppearancePalette Appearance { get; set; }
        [field: SerializeField] public PlayerTuning Player { get; set; }
        [field: SerializeField] public ZombieTuning Zombie { get; set; }
        [field: SerializeField] public MatchRules Match { get; set; }
        [field: SerializeField] public MapPieceCatalog Pieces { get; set; }
        [field: Tooltip("The city in the format of maps. New maps can start from it.")]
        [field: SerializeField] public TextAsset CityMap { get; set; }

        [field: Header("Network prefabs")]
        [field: SerializeField] public GameObject PlayerAvatar { get; set; }
        [field: SerializeField] public GameObject ZombiePrefab { get; set; }
        [field: SerializeField] public GameObject GroundItem { get; set; }
        [field: SerializeField] public GameObject AmmoCrate { get; set; }
        [field: SerializeField] public GameObject SupplyDrop { get; set; }
        [field: SerializeField] public GameObject ThrownItem { get; set; }

        [field: Header("Local prefabs")]
        [field: SerializeField] public GameObject Ragdoll { get; set; }

        [field: Header("Effects and sounds")]
        [SerializeField] ParticleSystem[] effects = Array.Empty<ParticleSystem>();
        [SerializeField] SoundCue[] sounds = Array.Empty<SoundCue>();
        [field: SerializeField] public Material PlacementValid { get; set; }
        [field: SerializeField] public Material PlacementBlocked { get; set; }
        [Tooltip("Every shared material of the game. Mods replace their textures by name.")]
        [SerializeField] Material[] materials = Array.Empty<Material>();

        readonly Dictionary<string, byte> effectIndices = new(), soundIndices = new();
        ZombieKind usual;

        /// <summary>Texts added or replaced by mods, in the order they are applied.</summary>
        [field: NonSerialized] public List<TextPatch> TextPatches { get; } = new();

        /// <summary>Content of the game without mods.</summary>
        public static GameContent Original
        {
            get
            {
                if (original == null) original = Resources.Load<GameContent>(ResourceName);
                return original;
            }
        }

        /// <summary>Content in use: the original one, or a copy of it that was changed by mods.</summary>
        public static GameContent Active => active != null ? active : Original;

        /// <summary>The content in use was replaced. Never happens during a match.</summary>
        public static event Action Changed;

        /// <summary>Effects that code plays by the name of their object.</summary>
        public ParticleSystem[] Effects
        {
            get => effects;
            set => effects = value;
        }

        /// <summary>Sounds that code plays by the name of their asset.</summary>
        public SoundCue[] Sounds
        {
            get => sounds;
            set => sounds = value;
        }

        /// <summary>Materials shared by the models of the game.</summary>
        public Material[] Materials
        {
            get => materials;
            set => materials = value;
        }

        /// <summary>Kinds of zombies added by mods, besides the usual one.</summary>
        [field: NonSerialized] public List<ZombieKind> ZombieKinds { get; } = new();

        void OnEnable() => Refresh();

        /// <summary>Numbers the effects and sounds. Everyone in a match has the same numbers because all of them use the same mods.</summary>
        public void Refresh()
        {
            effectIndices.Clear();
            soundIndices.Clear();
            for (var i = 0; i < effects.Length; i++)
                if (effects[i] != null) effectIndices[effects[i].name] = (byte)i;
            for (var i = 0; i < sounds.Length; i++)
            {
                if (sounds[i] == null) continue;
                sounds[i].Id = (byte)i;
                soundIndices[sounds[i].name] = (byte)i;
            }
        }

        public bool HasEffect(string effectName) => effectIndices.ContainsKey(effectName);
        public byte EffectIndex(string effectName) => effectIndices[effectName];
        public SoundCue Sound(string cueName) => sounds[soundIndices[cueName]];
        public SoundCue Sound(byte index) => index < sounds.Length ? sounds[index] : null;

        /// <summary>Kind of zombie by its number on the network. Zero is the usual one.</summary>
        public ZombieKind ZombieKindOf(int number) => number > 0 && number <= ZombieKinds.Count ? ZombieKinds[number - 1] : usual ??= new ZombieKind { tuning = Zombie };

        /// <summary>Picks the kind of the next zombie of a wave using a value from 0 to 1.</summary>
        public int PickZombieKind(int wave, float random)
        {
            for (var i = 0; i < ZombieKinds.Count; i++)
                if (wave >= ZombieKinds[i].firstWave && (random -= ZombieKinds[i].share) < 0) return i + 1;
            return 0;
        }

        /// <summary>Puts other content in use. Null returns to the original.</summary>
        public static void Use(GameContent content)
        {
            active = content;
            LoadTexts();
            Changed?.Invoke();
        }

        static void LoadTexts()
        {
            if (Active == null || Active.Texts == null) return;
            ZumbiBlocks.Core.Texts.Load(Active.Texts.text, ProfileStore.Current.settings.language, Active.TextPatches);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            active = null;
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Launch()
        {
            var content = Active;
            if (content == null || content.AppPrefab == null) return;
            LoadTexts();
            DontDestroyOnLoad(Instantiate(content.AppPrefab));
        }
    }

    /// <summary>Names of the effects started by code.</summary>
    public static class EffectNames
    {
        public const string BloodSmall = "Fx_Blood_Small";
        public const string BloodHit = "Fx_Blood_Hit";
        public const string BloodBurst = "Fx_Blood_Burst";
        public const string BloodHead = "Fx_Blood_Head";
        public const string BloodNeck = "Fx_Blood_Neck";
        public const string MuzzleRifle = "Fx_Muzzle_Rifle";
        public const string MuzzleSmoke = "Fx_Muzzle_Smoke";
        public const string HitMetal = "Fx_Hit_Metal";
        public const string HitWood = "Fx_Hit_Wood";
        public const string HitDefault = "Fx_Hit_Default";
        public const string Explosion = "Fx_Explosion";
        public const string ExplosionBig = "Fx_Explosion_Big";
        public const string RocketTrail = "Fx_Rocket_Trail";
        public const string FlareBurn = "Fx_Flare_Burn";
        public const string GroundBurst = "Fx_Ground_Burst";
    }

    /// <summary>Names of the sounds started by code.</summary>
    public static class SoundNames
    {
        public const string Footstep = "Cue_Footstep";
        public const string ItemGrab = "Cue_Item_Grab";
        public const string MeleeBlunt = "Cue_Melee_Blunt";
        public const string MeleeFlesh = "Cue_Melee_Flesh";
        public const string MeleeWall = "Cue_Melee_Wall";
        public const string MeleeMetal = "Cue_Melee_Metal";
        public const string ZombieHitPlayer = "Cue_Zombie_HitPlayer";
        public const string ZombieHitWood = "Cue_Zombie_HitWood";
        public const string BreakWood = "Cue_Break_Wood";
        public const string Explosion = "Cue_Explosion";
        public const string ExplosionBig = "Cue_Explosion_Big";
    }
}
