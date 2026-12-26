using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// A copy of the content of the game that mods can change. The original assets are never touched, so turning a mod off
    /// brings everything back.
    /// </summary>
    sealed class ModComposition
    {
        readonly List<Object> owned = new();

        public GameContent Content { get; }
        /// <summary>Pictures that replace those of the shared materials, by the name of the original.</summary>
        public Dictionary<string, Texture2D> Pictures { get; } = new();
        /// <summary>Items whose icon has to be drawn from their model.</summary>
        public List<ItemDefinition> WithoutIcon { get; } = new();

        public ModComposition(GameContent original)
        {
            Content = Copy(original);
            Content.Player = Copy(original.Player);
            Content.Zombie = Copy(original.Zombie);
            Content.Match = Copy(original.Match);
            Content.Appearance = Copy(original.Appearance);
            Content.Pieces = Copy(original.Pieces);
            Content.Clips = Copy(original.Clips);
            Content.Items = Copy(original.Items);

            var cues = original.Sounds.ToDictionary(cue => cue, Copy);
            Content.Sounds = original.Sounds.Select(cue => cues[cue]).ToArray();
            SoundCue Cue(SoundCue cue) => cue != null && cues.TryGetValue(cue, out var copy) ? copy : cue;

            var copies = original.Items.Items.ToDictionary(item => item, Copy);
            foreach (var gun in copies.Values.OfType<FirearmDefinition>())
                (gun.ShotSound, gun.RemoveSound, gun.InsertSound) = (Cue(gun.ShotSound), Cue(gun.RemoveSound), Cue(gun.InsertSound));
            Content.Items.Set(original.Items.Items.Select(item => copies[item]), original.Items.Shop.Select(item => copies[item]));
            foreach (var table in new[] { Content.Match.mapItems, Content.Match.supplyLoot })
                for (var i = 0; i < table.entries.Count; i++)
                    table.entries[i] = new LootTable.Entry { item = copies[table.entries[i].item], weight = table.entries[i].weight };
        }

        public T Own<T>(T asset) where T : Object
        {
            asset.hideFlags = HideFlags.DontSave;
            owned.Add(asset);
            return asset;
        }

        public T Copy<T>(T asset) where T : Object
        {
            var copy = Own(Object.Instantiate(asset));
            copy.name = asset.name;
            return copy;
        }

        public void Release()
        {
            foreach (var asset in owned) AssetCleaner.Remove(asset);
            owned.Clear();
        }
    }
}
