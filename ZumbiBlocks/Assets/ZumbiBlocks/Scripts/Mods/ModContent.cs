using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Mods
{
    /// <summary>
    /// The content of the game while mods change it. Everything here is a copy: the original content comes back when the mods are
    /// turned off. Names of new things start with the identifier of the mod, for example "my-mod.Katana".
    /// </summary>
    public sealed class ModContent
    {
        readonly ModPackage mod;
        readonly ModComposition result;

        internal ModContent(ModPackage mod, ModComposition result) => (this.mod, this.result) = (mod, result);

        /// <summary>Everything the game is made of: items, rules, sounds, colours, prefabs. All values can be changed.</summary>
        public GameContent Game => result.Content;

        /// <summary>Full name of something that this mod adds.</summary>
        public string KeyOf(string name) => $"{mod.Manifest.Id}.{name}";

        // ---------------------------------------------------------------- items

        /// <summary>Finds an item by its key. Items of this mod can be named without its identifier.</summary>
        public ItemDefinition Item(string key) =>
            Game.Items.Find(key) ?? Game.Items.Find(KeyOf(key)) ?? throw Unknown("mods.error.item", key, Game.Items.Items.Select(item => item.Key));

        public T Item<T>(string key) where T : ItemDefinition => Item(key) as T ?? throw new ContentException("mods.error.kind", key, typeof(T).Name);

        /// <summary>Adds an item that starts as a copy of another one. The shop sells it.</summary>
        public T AddItem<T>(string name, string from) where T : ItemDefinition
        {
            if (Game.Items.Find(KeyOf(name)) != null) throw new ContentException("mods.error.twice", KeyOf(name));
            var item = result.Copy(Item<T>(from));
            item.name = item.Key = KeyOf(name);
            item.DisplayName = name;
            Game.Items.Add(item);
            SetForSale(item, true);
            return item;
        }

        /// <summary>Puts an item in the shop or takes it out.</summary>
        public void SetForSale(ItemDefinition item, bool sold) => Game.Items.SetForSale(item, sold);

        /// <summary>Chance of finding an item on the map, compared to the other items. Zero takes it out.</summary>
        public void SetMapWeight(ItemDefinition item, int weight) => Game.Match.mapItems.SetWeight(item, weight);

        /// <summary>Chance of finding an item in a supply drop, compared to the other items. Zero takes it out.</summary>
        public void SetSupplyWeight(ItemDefinition item, int weight) => Game.Match.supplyLoot.SetWeight(item, weight);

        /// <summary>
        /// Gives another model to an item. The icon is drawn again, the line of sight of a weapon is measured again, and a part
        /// whose name ends with "_Magazine" is held by the left hand while reloading.
        /// </summary>
        public void SetModel(ItemDefinition item, GameObject model)
        {
            item.Model = model;
            RedrawIcon(item);
            if (item is not FirearmDefinition gun) return;
            gun.NeedsSights = true;
            if (gun.SpareMagazine != null) TakeMagazine(gun);
        }

        /// <summary>
        /// Puts the magazine of a loaded model in the left hand, at the place where the hand held the magazine of the weapon
        /// that the item started from.
        /// </summary>
        void TakeMagazine(FirearmDefinition gun)
        {
            const string magazine = "_Magazine";
            var old = gun.SpareMagazine;
            var part = Array.Find(gun.Model.GetComponentsInChildren<Transform>(true), child => child.name.EndsWith(magazine));
            if (part == null || !old.name.EndsWith(magazine)) return;
            var turn = gun.SpareRotation * Quaternion.Inverse(old.transform.rotation);
            var shift = gun.SparePosition - turn * old.transform.position;
            gun.SpareMagazine = mod.Files.Part(gun.Model, part.name);
            gun.SparePosition = shift + turn * gun.Model.transform.InverseTransformPoint(part.position);
            gun.SpareRotation = turn;
        }

        /// <summary>Shows another picture on the model of an item. The icon is drawn again.</summary>
        public void SetSkin(ItemDefinition item, Texture2D picture)
        {
            item.Model = mod.Files.Paint(item.Model, picture);
            if (item is FirearmDefinition gun)
            {
                gun.SpareMagazine = mod.Files.Paint(gun.SpareMagazine, picture);
                gun.ProjectileModel = mod.Files.Paint(gun.ProjectileModel, picture);
            }
            RedrawIcon(item);
        }

        /// <summary>Draws the icon of an item from its model.</summary>
        public void RedrawIcon(ItemDefinition item)
        {
            item.Icon = mod.Files.Canvas("Icon_" + item.Key, IconPainter.Width, IconPainter.Height);
            if (!result.WithoutIcon.Contains(item)) result.WithoutIcon.Add(item);
        }

        // ---------------------------------------------------------------- sounds, effects and pictures

        /// <summary>Finds a sound of the game by its name, for example "Cue_Explosion".</summary>
        public SoundCue Sound(string name) => Array.Find(Game.Sounds, cue => cue.name == name || cue.name == KeyOf(name)) ??
            throw Unknown("mods.error.sound", name, Game.Sounds.Select(cue => cue.name));

        /// <summary>Adds a sound. One of the files is picked every time it is played.</summary>
        /// <param name="like">Existing sound whose volume, pitch and distance are used.</param>
        public SoundCue AddSound(string name, SoundCue like, params string[] files)
        {
            var cue = result.Copy(like);
            cue.name = KeyOf(name);
            Game.Sounds = Game.Sounds.Append(cue).ToArray();
            SetClips(cue, files);
            return cue;
        }

        /// <summary>Replaces the recordings of a sound. They join it as soon as they are loaded.</summary>
        public void SetClips(SoundCue cue, params string[] files)
        {
            cue.Clips = Array.Empty<AudioClip>();
            foreach (var file in files)
                mod.Files.LoadSound(file, clip =>
                {
                    if (cue != null) cue.Clips = cue.Clips.Append(clip).ToArray();
                });
        }

        /// <summary>Adds an effect, which code then plays by its name.</summary>
        public void AddEffect(string name, ParticleSystem effect)
        {
            effect.name = KeyOf(name);
            Game.Effects = Game.Effects.Append(effect).ToArray();
        }

        /// <summary>Adds an animation of the characters, which code then plays by the name of the clip.</summary>
        public void AddClip(AnimationClip clip, float speed = 1) => Game.Clips.Add(clip, speed);

        /// <summary>Shows another picture everywhere in place of one of the game, for example "T_Palette".</summary>
        public void ReplaceTexture(string name, Texture2D picture)
        {
            var known = GameContent.Original.Materials.SelectMany(material => MaterialPaint.TexturesOf(material).Select(entry => entry.texture.name)).Distinct().ToArray();
            if (!known.Contains(name)) throw Unknown("mods.error.texture", name, known);
            result.Pictures[name] = picture;
        }

        // ---------------------------------------------------------------- maps, zombies and texts

        /// <summary>Adds a model to the map editor. A map that uses it needs this mod.</summary>
        public MapPiece AddPiece(string name, GameObject model, string displayName)
        {
            if (Game.Pieces.Find(KeyOf(name)) != null) throw new ContentException("mods.error.twice", KeyOf(name));
            var piece = new MapPiece
            {
                Key = KeyOf(name),
                Group = PieceGroup.Mods,
                Prefab = model,
                IsBare = model.GetComponentInChildren<Collider>(true) == null,
                CanPaint = model.GetComponentsInChildren<Renderer>(true).Any(part => part.sharedMaterials.Contains(Game.Pieces.Paints[0])),
                DisplayName = displayName
            };
            Game.Pieces.Add(piece);
            return piece;
        }

        /// <summary>
        /// Adds a kind of zombie that starts with the strength and speed of the usual one. Its values decide how many of the
        /// zombies of a wave are of this kind.
        /// </summary>
        public ZombieKind AddZombie(string name)
        {
            if (Game.ZombieKinds.Exists(other => other.key == KeyOf(name))) throw new ContentException("mods.error.twice", KeyOf(name));
            var kind = new ZombieKind { key = KeyOf(name), tuning = result.Copy(Game.Zombie) };
            Game.ZombieKinds.Add(kind);
            return kind;
        }

        /// <summary>Adds a text or replaces one of the game. A new language code adds a language.</summary>
        public void SetText(string language, string key, string text) => SetTexts(language, new Dictionary<string, string> { [key] = text });

        /// <summary>Reads texts from a JSON file with one text for each key.</summary>
        public void LoadTexts(string language, string file) =>
            SetTexts(language, JsonValues.ReadFile(mod.Files.PathOf(file), file).Properties().ToDictionary(entry => entry.Name, entry => JsonValues.Text(entry.Value, entry.Name, file)));

        void SetTexts(string language, Dictionary<string, string> texts)
        {
            foreach (var (key, text) in texts) CheckFormat(key, text);
            Game.TextPatches.Add(new TextPatch { language = language.ToLowerInvariant(), texts = texts });
        }

        /// <summary>Texts receive up to three values, like "{0}". Anything else in braces would stop the game when it is shown.</summary>
        static void CheckFormat(string key, string text)
        {
            try
            {
                _ = string.Format(text, "", "", "");
            }
            catch (FormatException)
            {
                throw new ContentException("mods.error.braces", key);
            }
        }

        static ContentException Unknown(string text, string name, IEnumerable<string> names)
        {
            var closest = JsonValues.Closest(name, names);
            return closest.Length > 0 ? new ContentException("file.error.similar", name, closest) : new ContentException(text, name);
        }

        /// <summary>Copy of an asset that is freed together with the rest of the changed content.</summary>
        public T Copy<T>(T asset) where T : Object => result.Copy(asset);
    }
}
