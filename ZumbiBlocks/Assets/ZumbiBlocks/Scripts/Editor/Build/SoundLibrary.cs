using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Editor
{
    /// <summary>Creates the sound cues with their volume, pitch and hearing distance.</summary>
    static class SoundLibrary
    {
        // Cue, clip, volume, lowest and highest pitch, full volume distance, hearing distance.
        static readonly (string cue, string clip, float volume, float low, float high, float near, float far)[] table =
        {
            ("Shot_Glock", "Shot_AK47", 1, 1.2f, 1.2f, 1, 50),
            ("Shot_MAC10", "Shot_SMG", 1, 1.5f, 1.5f, 1, 60),
            ("Shot_MP5", "Shot_SMG", 1, 1.2f, 1.2f, 1, 70),
            ("Shot_DoubleBarrel", "Shot_Shotgun", 1, 1.4f, 1.4f, 1, 100),
            ("Shot_DesertEagle", "Shot_HeavyPistol", .7f, 1.3f, 1.3f, 1, 100),
            ("Shot_SG550", "Shot_Rifle", 1, 1, 1, 1, 110),
            ("Shot_XM8", "Shot_XM8", .8f, 1, 1, 1, 70),
            ("Shot_AK47", "Shot_AK47", 1, 1, 1, 1, 100),
            ("Shot_M16", "Shot_Rifle", 1, 1.1f, 1.1f, 1, 90),
            ("Shot_M4A1", "Shot_Rifle", 1, 1.2f, 1.2f, 1, 80),
            ("Shot_G36", "Shot_G36", 1, 1.1f, 1.1f, 1, 80),
            ("Shot_EnfieldSniper", "Shot_Sniper", 1, 1.4f, 1.4f, 1, 90),
            ("Shot_RPG7", "Shot_Rocket", .502f, 1.4f, 1.4f, 1, 150),
            ("Shot_M202", "Shot_Rocket", .502f, 1.4f, 1.4f, 1, 150),
            ("Shot_TommyGun", "Shot_SMG", 1, 1.5f, 1.5f, 1, 75),
            ("Shot_AA12", "Shot_Shotgun", 1, 1.2f, 1.2f, 1, 70),
            ("Shot_SCAR", "Shot_SCAR", .538f, 1, 1, 1, 80),
            ("Shot_USP45", "Shot_Suppressed", .301f, 1.2f, 1.2f, 1, 20),
            ("Magazine_In", "Magazine_In", .197f, 1, 1, 1, 16),
            ("Magazine_Out", "Magazine_Out", 1, 1, 1, 1, 14),
            ("Shell_Insert", "Shell_Insert", .6f, 1, 1, 1, 16),
            ("Footstep", "Footstep", 1, .95f, 1.05f, 1, 8),
            ("Item_Grab", "Item_Grab", 1, 1, 1, 1, 8),
            ("Melee_Blunt", "Push", 1, 1, 1, 1, 8),
            ("Melee_Flesh", "Melee_HitFlesh", 1, 1, 1, 1, 8),
            ("Melee_Wall", "Melee_HitBody", 1, 1, 1, 1, 8),
            ("Melee_Metal", "Melee_HitMetal", 1, 1, 1, 1, 8),
            ("Zombie_HitPlayer", "Zombie_Hurt", 1, .9f, 1.1f, 1, 14),
            ("Zombie_HitWood", "Zombie_Hit", 1, .9f, 1.1f, 1, 14),
            ("Break_Wood", "Break_Wood", 1, 1, 1, 1, 100),
            ("Explosion", "Explosion", 1, 1, 1, 2.1f, 130),
            ("Explosion_Big", "Explosion", 1, 1, 1, 2.1f, 200)
        };

        public static Dictionary<string, SoundCue> Build()
        {
            var cues = new Dictionary<string, SoundCue>();
            foreach (var row in table)
            {
                var name = "Cue_" + row.cue;
                var cue = ProjectAssets.Data<SoundCue>("Sounds/" + name);
                cue.Clips = new[] { ProjectAssets.Load<AudioClip>("Audio/SFX_" + row.clip + ".wav") };
                cue.Volume = row.volume;
                cue.Pitch = new Vector2(row.low, row.high);
                cue.MinDistance = row.near;
                cue.MaxDistance = row.far;
                EditorUtility.SetDirty(cue);
                cues[name] = cue;
            }
            return cues;
        }
    }
}
