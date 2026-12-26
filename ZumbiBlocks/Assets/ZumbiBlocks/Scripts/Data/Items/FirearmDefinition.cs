using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace ZumbiBlocks.Data
{
    public enum ProjectileKind { Bullet, Rocket }

    /// <summary>Animation of a moving weapon part and the speed it plays at.</summary>
    [Serializable]
    public struct MechanismClip
    {
        public AnimationClip clip;
        public float speed;
    }

    /// <summary>Moments of the reload in seconds. The first group counts from the start, the second from the insert step.</summary>
    [Serializable]
    public struct ReloadTiming
    {
        [Tooltip("The old magazine leaves the weapon.")] public float release;
        [Tooltip("The new magazine appears in the left hand.")] public float grab;
        [Tooltip("Length of the removal step.")] public float removeDuration;
        [Tooltip("The new magazine enters the weapon.")] public float insert;
        [Tooltip("The mechanism closes.")] public float close;
        [Tooltip("Length of the insert step.")] public float insertDuration;
    }

    [CreateAssetMenu(menuName = "ZumbiBlocks/Items/Firearm")]
    public class FirearmDefinition : ItemDefinition
    {
        [field: Header("Ballistics")]
        [field: SerializeField] public ProjectileKind Projectile { get; set; }
        [field: SerializeField, Min(0)] public float Damage { get; set; }
        [field: SerializeField, Range(1, 50)] public int Pellets { get; set; } = 1;
        [field: SerializeField, Range(1, 2000)] public float ProjectileSpeed { get; set; } = 500;
        [field: SerializeField] public float Push { get; set; }
        [field: SerializeField, Range(0, 100)] public float BlastRadius { get; set; }
        [field: Tooltip("Model of the projectile in flight.")]
        [field: SerializeField] public GameObject ProjectileModel { get; set; }

        [field: Header("Firing")]
        [field: SerializeField, Range(.05f, 50)] public float ShotsPerSecond { get; set; }
        [field: SerializeField] public bool Automatic { get; set; }
        [field: SerializeField, Range(0, 90)] public float Spread { get; set; }
        [field: Tooltip("Spread added while not aiming.")]
        [field: SerializeField, Range(0, 90)] public float HipSpread { get; set; }
        [field: SerializeField] public float VerticalRecoil { get; set; }
        [field: SerializeField] public float HorizontalRecoil { get; set; }
        [field: SerializeField, Min(0)] public float Noise { get; set; }
        [field: SerializeField] public bool LightsUp { get; set; }
        [field: SerializeField] public string MuzzleEffect { get; set; }
        [field: SerializeField] public GameObject Casing { get; set; }
        [field: SerializeField] public bool CanBash { get; set; }

        [field: Header("Aiming")]
        [field: SerializeField, Range(0, 65)] public float AimZoom { get; set; }
        [field: Tooltip("Lines up the sights with the eyes while the aiming clip plays.")]
        [field: SerializeField] public SightAlignment AimSight { get; set; }
        [field: Tooltip("Lines up the sights with the eyes while the clip of an aimed shot plays.")]
        [field: SerializeField] public SightAlignment AimFireSight { get; set; }
        [field: SerializeField] public bool Crosshair { get; set; } = true;
        [field: Tooltip("Full screen scope image. The weapon is hidden while it is shown.")]
        [field: SerializeField] public VectorImage Scope { get; set; }
        [field: Tooltip("Picture used in place of the scope drawing.")]
        [field: SerializeField] public Texture2D ScopePicture { get; set; }

        [field: Header("Magazine")]
        [field: SerializeField, Range(1, 9999)] public int MagazineSize { get; set; }
        [field: Tooltip("Average rounds found in an ammo crate.")]
        [field: SerializeField, Range(0, 9999)] public int CrateRounds { get; set; }
        [field: Tooltip("Rounds moved by one reload.")]
        [field: SerializeField, Range(1, 9999)] public int ReloadRounds { get; set; }
        [field: SerializeField] public ReloadTiming Reload { get; set; }
        [field: Tooltip("The loaded round is visible on the weapon and disappears when it is empty.")]
        [field: SerializeField] public bool HideMagazineWhenEmpty { get; set; }
        [field: Tooltip("Model carried by the left hand while reloading.")]
        [field: SerializeField] public GameObject SpareMagazine { get; set; }
        [field: Tooltip("Place of the spare magazine in the left hand.")]
        [field: SerializeField] public Vector3 SparePosition { get; set; }
        [field: SerializeField] public Quaternion SpareRotation { get; set; } = Quaternion.identity;

        [field: Header("Character clips")]
        [field: SerializeField] public string AimClip { get; set; }
        [field: SerializeField] public string FireClip { get; set; }
        [field: SerializeField, Range(.01f, 50)] public float FireClipSpeed { get; set; } = 1;
        [field: SerializeField] public string AimFireClip { get; set; }
        [field: SerializeField, Range(.01f, 50)] public float AimFireClipSpeed { get; set; } = 1;
        [field: SerializeField] public string RemoveMagazineClip { get; set; }
        [field: SerializeField] public string InsertMagazineClip { get; set; }

        [field: Header("Weapon parts")]
        [field: SerializeField] public MechanismClip FireMechanism { get; set; }
        [field: SerializeField] public MechanismClip OpenMechanism { get; set; }
        [field: SerializeField] public MechanismClip CloseMechanism { get; set; }

        [field: Header("Sounds")]
        [field: SerializeField] public SoundCue ShotSound { get; set; }
        [field: SerializeField] public SoundCue RemoveSound { get; set; }
        [field: SerializeField] public SoundCue InsertSound { get; set; }

        public override ItemKind Kind => ItemKind.Firearm;
        public override bool Stackable => false;
        /// <summary>The aiming view is covered by a scope.</summary>
        public bool HasScope => Scope != null || ScopePicture != null;
        /// <summary>The line of sight has to be measured on the model, because the stored alignment belongs to another one.</summary>
        [field: NonSerialized] public bool NeedsSights { get; set; }
        public float ShotInterval => 1 / ShotsPerSecond;
        public override ItemStack CreateStack() => new(Id, MagazineSize, MagazineSize);
    }
}
