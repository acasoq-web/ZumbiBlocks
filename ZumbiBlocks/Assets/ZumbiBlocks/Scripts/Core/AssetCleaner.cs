using UnityEngine;

namespace ZumbiBlocks.Core
{
    /// <summary>Destroys objects that were created while the game or the editor was running.</summary>
    public static class AssetCleaner
    {
        public static void Remove(Object asset)
        {
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }
    }
}
