using System.Linq;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Editor
{
    /// <summary>Collects the character clips and creates the masks that separate arms and legs.</summary>
    static class ClipLibrary
    {
        /// <summary>Clips whose usual speed is not 1.</summary>
        static readonly (string clip, float speed)[] speeds =
        {
            ("A_Upper_Rifle_MagOut", .5f), ("A_Upper_M202_MagOut", .5f), ("A_Upper_M202_MagIn", .7f), ("A_Upper_Sprint", 2.1f),
            ("A_Upper_Unarmed_Idle", .25f), ("A_Upper_Interact", .25f), ("A_Upper_Melee1H_Idle", .25f), ("A_Upper_CPR", 1.6f),
            ("A_Upper_HandsBehindBack", .2f), ("A_Upper_Syringe_Idle", .2f), ("A_Upper_Radio_Idle", .2f), ("A_Upper_Axe_Idle", .2f),
            ("A_Upper_Bat_Idle", .2f), ("A_Upper_Deployable_Idle", .2f), ("A_Upper_Flashlight_Idle", .25f), ("A_Upper_Push", 1.5f),
            ("A_Upper_Ladder_Climb", 2.8f), ("A_Upper_Ladder_Exit", 1.1f), ("A_Upper_Gun_Bash", 2.5f),
            ("A_Lower_Idle", .2f), ("A_Lower_Walk_Forward", 2.25f), ("A_Lower_Walk_Side", 2.25f), ("A_Lower_Walk_Back", 2.45f),
            ("A_Lower_Sprint", 2.1f), ("A_Lower_Crouch_Forward", 1.5f), ("A_Lower_Crouch_Back", .85f), ("A_Lower_Crouch_Left", .85f),
            ("A_Lower_Crouch_Right", .85f), ("A_Lower_Jump", 2), ("A_Lower_CPR", 1.6f), ("A_Lower_Ladder_Climb", 2.8f),
            ("A_Lower_Ladder_Exit", 1.1f), ("A_Zombie_Idle", .2f), ("A_Zombie_LookAround", .2f), ("A_Zombie_Fall", .2f),
            ("A_Zombie_Attack", 1.1f), ("A_Zombie_Rise", .35f), ("A_Zombie_Stagger", .5f)
        };

        public static CharacterClipSet Build()
        {
            var set = ProjectAssets.Data<CharacterClipSet>("Characters/CharacterClips");
            set.Entries = AssetDatabase.LoadAllAssetsAtPath(ProjectAssets.Root + "Art/Characters/A_Humanoid.fbx").OfType<AnimationClip>()
                .Where(clip => clip.name.StartsWith("A_")).OrderBy(clip => clip.name, System.StringComparer.Ordinal)
                .Select(clip => new CharacterClipSet.Entry { clip = clip, speed = SpeedOf(clip.name) }).ToArray();
            set.UpperBody = Mask("UpperBody", true);
            set.LowerBody = Mask("LowerBody", false);
            set.Refresh();
            foreach (var (clip, _) in speeds)
                if (!set.Contains(clip)) Debug.LogError($"The speed table names a clip that does not exist: {clip}");
            EditorUtility.SetDirty(set);
            return set;
        }

        static float SpeedOf(string clip) => speeds.FirstOrDefault(row => row.clip == clip) is { speed: > 0 } found ? found.speed : 1;

        static AvatarMask Mask(string name, bool upper)
        {
            var path = ProjectAssets.Root + "Data/Characters/" + name + ".mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask();
                AssetDatabase.CreateAsset(mask, path);
            }
            var bones = ProjectAssets.Model(CharacterBuilder.Model).transform.GetComponentsInChildren<Transform>(true);
            mask.transformCount = bones.Length;
            for (var i = 0; i < bones.Length; i++)
            {
                var bone = AnimationUtility.CalculateTransformPath(bones[i], bones[i].root);
                mask.SetTransformPath(i, bone);
                mask.SetTransformActive(i, bone.Contains("/Spine") == upper);
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }
    }
}
