using System.Linq;
using UnityEditor;
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Editor
{
    /// <summary>Stores the alignment of the sights in every firearm, so that the game does not have to measure it.</summary>
    static class SightLibrary
    {
        public static void Measure(GameContent content)
        {
            foreach (var gun in content.Items.Items.OfType<FirearmDefinition>())
            {
                if (!WeaponSights.Measure(content, gun)) Debug.LogError($"{gun.Key} has no line of sight.");
                EditorUtility.SetDirty(gun);
            }
        }
    }
}
