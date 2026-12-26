using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Editor
{
    /// <summary>Turns the item table (Editor/Content/Items.json) into item assets and the catalog.</summary>
    static class ItemImporter
    {
#pragma warning disable 649
        [Serializable]
        class Table
        {
            public Row[] items;
            public string[] shop;
        }

        [Serializable]
        class Row
        {
            public string key, name, kind, hold;
            public int price, sell;
            public float gripSide;
            public float beamIntensity, beamRange, beamAngle, beamCore;
            public float[] beamOrigin, beamDirection;

            public float damage, push, blastRadius, noise;
            public bool rocket, automatic, lightsUp, canBash, crosshair, hideMagazineWhenEmpty;
            public int pellets, magazineSize, crateRounds, reloadRounds;
            public float speed, shotsPerSecond, spread, hipSpread, verticalRecoil, horizontalRecoil, aimZoom;
            public float[] reload, spareTurn, spareShift;
            public string muzzleEffect, casing, scope, spareMagazine, projectile;
            public string aimClip, fireClip, aimFireClip, removeClip, insertClip, fireMechanism, openMechanism, closeMechanism;
            public float fireClipSpeed, aimFireClipSpeed, fireMechanismSpeed, openMechanismSpeed, closeMechanismSpeed;
            public string shotSound, removeSound, insertSound;

            public float damageVariation, range, swingDuration, hitMoment, attackClipSpeed;
            public bool blunt;
            public string attackClip;

            public float healing, duration;
            public bool stopsBleeding, callsSupplies, armsFollowView;
            public string useClip;

            public float throwSpeed, fuseTime, lightIntensity, lightRange, lifetime;
            public bool explodes, emitsLight;
            public float[] lightColor;
            public string burnEffect;

            public float[] clearanceCentre, clearanceSize;
            public float placementHeight;
        }
#pragma warning restore 649

        public static ItemCatalog Build(CharacterClipSet clips, Dictionary<string, SoundCue> sounds, Func<string, GameObject> placedPrefab)
        {
            var table = JsonUtility.FromJson<Table>(ProjectAssets.Load<TextAsset>("Editor/Content/Items.json").text);
            var catalog = ProjectAssets.Data<ItemCatalog>("ItemCatalog");
            var items = table.items.Select(row => Import(row, clips, sounds, placedPrefab)).ToArray();
            catalog.Set(items, table.shop.Select(key => items.FirstOrDefault(item => item.Key == key) ?? throw new KeyNotFoundException(key)));
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static ItemDefinition Import(Row row, CharacterClipSet clips, Dictionary<string, SoundCue> sounds, Func<string, GameObject> placedPrefab)
        {
            foreach (var clip in new[] { row.hold, row.aimClip, row.fireClip, row.aimFireClip, row.removeClip, row.insertClip, row.attackClip, row.useClip })
                if (!string.IsNullOrEmpty(clip) && !clips.Contains(clip)) Debug.LogError($"{row.key} uses the missing clip {clip}.");
            SoundCue Cue(string name) => string.IsNullOrEmpty(name) ? null : sounds[name];

            ItemDefinition item;
            switch (row.kind)
            {
                case "Firearm":
                    var gun = Asset<FirearmDefinition>(row);
                    gun.Projectile = row.rocket ? ProjectileKind.Rocket : ProjectileKind.Bullet;
                    gun.Damage = row.damage;
                    gun.Pellets = row.pellets;
                    gun.ProjectileSpeed = row.speed;
                    gun.Push = row.push;
                    gun.BlastRadius = row.blastRadius;
                    gun.ProjectileModel = row.rocket ? Projectile(row) : null;
                    gun.ShotsPerSecond = row.shotsPerSecond;
                    gun.Automatic = row.automatic;
                    gun.Spread = row.spread;
                    gun.HipSpread = row.hipSpread;
                    gun.VerticalRecoil = row.verticalRecoil;
                    gun.HorizontalRecoil = row.horizontalRecoil;
                    gun.Noise = row.noise;
                    gun.LightsUp = row.lightsUp;
                    gun.MuzzleEffect = row.muzzleEffect;
                    gun.Casing = ProjectAssets.Model(row.casing);
                    gun.CanBash = row.canBash;
                    gun.AimZoom = row.aimZoom;
                    gun.Crosshair = row.crosshair;
                    gun.Scope = string.IsNullOrEmpty(row.scope) ? null : ProjectAssets.Load<VectorImage>("UI/Icons/Hud/" + row.scope + ".svg");
                    gun.MagazineSize = row.magazineSize;
                    gun.CrateRounds = row.crateRounds;
                    gun.ReloadRounds = row.reloadRounds;
                    gun.Reload = new ReloadTiming
                    {
                        release = row.reload[0], grab = row.reload[1], removeDuration = row.reload[2],
                        insert = row.reload[3], close = row.reload[4], insertDuration = row.reload[5]
                    };
                    gun.HideMagazineWhenEmpty = row.hideMagazineWhenEmpty;
                    SetSpareMagazine(gun, row);
                    gun.AimClip = row.aimClip;
                    gun.FireClip = row.fireClip;
                    gun.FireClipSpeed = row.fireClipSpeed;
                    gun.AimFireClip = row.aimFireClip;
                    gun.AimFireClipSpeed = row.aimFireClipSpeed;
                    gun.RemoveMagazineClip = row.removeClip;
                    gun.InsertMagazineClip = row.insertClip;
                    gun.FireMechanism = Mechanism(row.fireMechanism, row.fireMechanismSpeed);
                    gun.OpenMechanism = Mechanism(row.openMechanism, row.openMechanismSpeed);
                    gun.CloseMechanism = Mechanism(row.closeMechanism, row.closeMechanismSpeed);
                    gun.ShotSound = Cue(row.shotSound);
                    gun.RemoveSound = Cue(row.removeSound);
                    gun.InsertSound = Cue(row.insertSound);
                    item = gun;
                    break;
                case "Melee":
                    var melee = Asset<MeleeDefinition>(row);
                    melee.Damage = row.damage;
                    melee.DamageVariation = row.damageVariation;
                    melee.Range = row.range;
                    melee.Blunt = row.blunt;
                    melee.SwingDuration = row.swingDuration;
                    melee.HitMoment = row.hitMoment;
                    melee.AttackClip = row.attackClip;
                    melee.AttackClipSpeed = row.attackClipSpeed;
                    item = melee;
                    break;
                case "Consumable":
                    var consumable = Asset<ConsumableDefinition>(row);
                    consumable.Healing = row.healing;
                    consumable.StopsBleeding = row.stopsBleeding;
                    consumable.CallsSupplies = row.callsSupplies;
                    consumable.Duration = row.duration;
                    consumable.UseClip = row.useClip;
                    consumable.ArmsFollowView = row.armsFollowView;
                    item = consumable;
                    break;
                case "Throwable":
                    var throwable = Asset<ThrowableDefinition>(row);
                    throwable.ThrowSpeed = row.throwSpeed;
                    throwable.Explodes = row.explodes;
                    throwable.FuseTime = row.fuseTime;
                    throwable.Blast = new BlastSettings { damage = row.damage, radius = row.blastRadius, push = row.push, effect = EffectNames.Explosion };
                    throwable.EmitsLight = row.emitsLight;
                    if (row.emitsLight) throwable.LightColor = new Color(row.lightColor[0], row.lightColor[1], row.lightColor[2]);
                    throwable.LightIntensity = row.lightIntensity;
                    throwable.LightRange = row.lightRange;
                    throwable.GroundLifetime = throwable.BeltLifetime = row.lifetime;
                    throwable.BurnEffect = row.burnEffect;
                    item = throwable;
                    break;
                case "Deployable":
                    var deployable = Asset<DeployableDefinition>(row);
                    deployable.PlacedPrefab = placedPrefab(row.key);
                    deployable.PreviewModel = ProjectAssets.Model("SM_" + row.key);
                    // The preview stands exactly where the placed model will stand.
                    deployable.PreviewOffset = deployable.PlacedPrefab.transform.GetChild(0).localPosition;
                    deployable.Clearance = new Bounds(Vector(row.clearanceCentre), Vector(row.clearanceSize));
                    deployable.PlacementHeight = row.placementHeight;
                    item = deployable;
                    break;
                default:
                    throw new ArgumentException($"{row.key} has the unknown kind '{row.kind}'.");
            }
            item.Key = row.key;
            item.DisplayName = row.name;
            item.Price = row.price;
            item.SellPrice = row.sell;
            item.HoldClip = row.hold;
            item.GripSide = row.gripSide;
            item.Beam = row.beamIntensity <= 0 ? default : new LightBeam
            {
                color = Color.white, intensity = row.beamIntensity, range = row.beamRange, angle = row.beamAngle, core = row.beamCore,
                origin = Vector(row.beamOrigin), direction = Vector(row.beamDirection)
            };
            item.Icon = ProjectAssets.Load<Texture2D>("UI/Icons/Items/Icon_" + row.key + ".png");
            item.Model = HandModel(row);
            EditorUtility.SetDirty(item);
            return item;
        }

        static T Asset<T>(Row row) where T : ItemDefinition => ProjectAssets.Data<T>("Items/" + row.kind + "s/" + row.key);

        static Vector3 Vector(float[] values) => new(values[0], values[1], values[2]);

        static MechanismClip Mechanism(string clip, float speed) => new() { clip = ProjectAssets.Clip(clip), speed = speed };

        /// <summary>Large objects have a folded version for the hand. Weapons with moving parts receive an animator.</summary>
        static GameObject HandModel(Row row)
        {
            if (row.key is "BarbedWire" or "Barricade" or "Sandbags") return ProjectAssets.Model("SM_" + row.key + "Hand");
            var model = ProjectAssets.Model("SM_" + row.key);
            if (string.IsNullOrEmpty(row.fireMechanism) && string.IsNullOrEmpty(row.openMechanism)) return model;
            var instance = ProjectAssets.Place(model, null);
            instance.AddComponent<Animator>().enabled = false;
            return ProjectAssets.SavePrefab(instance, "Items/" + row.key);
        }

        /// <summary>
        /// The left hand carries the magazine of the weapon or of another one, or a model of its own. The table places a
        /// magazine as if the hand held the whole weapon by it.
        /// </summary>
        static void SetSpareMagazine(FirearmDefinition gun, Row row)
        {
            var model = ProjectAssets.Model(string.IsNullOrEmpty(row.spareMagazine) ? "SM_" + row.key : row.spareMagazine);
            var part = model.GetComponentsInChildren<Transform>().FirstOrDefault(child => child.name.EndsWith("_Magazine"));
            gun.SpareMagazine = part != null ? part.gameObject : model;
            gun.SparePosition = Vector3.zero;
            gun.SpareRotation = Quaternion.identity;
            if (part == null) return;
            var turn = new Quaternion(row.spareTurn[0], row.spareTurn[1], row.spareTurn[2], row.spareTurn[3]).normalized;
            gun.SparePosition = Vector(row.spareShift) + turn * part.position;
            gun.SpareRotation = turn * part.rotation;
        }

        /// <summary>A rocket in flight is the loaded part of its launcher or a model of its own.</summary>
        static GameObject Projectile(Row row)
        {
            var source = ProjectAssets.Model(row.projectile);
            if (row.projectile != "SM_" + row.key) return source;
            var instance = new GameObject(row.key + "Rocket");
            var loaded = source.GetComponentsInChildren<Transform>().First(part => part.name.EndsWith("_Magazine"));
            var part = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(instance.transform);
            part.transform.rotation = loaded.rotation;
            part.GetComponent<MeshFilter>().sharedMesh = loaded.GetComponent<MeshFilter>().sharedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = loaded.GetComponent<MeshRenderer>().sharedMaterials;
            var bounds = part.GetComponent<Renderer>().bounds;
            part.transform.position = -bounds.center;
            return ProjectAssets.SavePrefab(instance, "Items/" + row.key + "Rocket");
        }
    }
}
