using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Builds the pages and connects their controls to the mods.</summary>
    static class ModPages
    {
        static readonly (string model, string name)[] places =
        {
            ("SM_PoliceStation", "place.police"), ("SM_Supermarket", "place.market"), ("SM_Office", "place.office"),
            ("SM_MilitaryBarrack", "place.barrack"), ("SM_Watchtower", "place.tower"), ("SM_House_TwoStorey", "place.twostorey"),
            ("SM_House_Garage", "place.garage"), ("SM_SmallHouse_Flat", "place.small"), ("SM_ShippingContainer", "place.container")
        };

        static bool Playing => PlayerMods.IsHost && PlayerMods.Alive != null;

        public static List<ModPage> Create(ModMenuRoot mods) => new()
        {
            Player(mods), Weapons(mods), Zombies(mods), Match(mods), World(mods), View(mods), Effects(), Help(mods)
        };

        /// <summary>Changes a setting that belongs to the numbers of the game.</summary>
        static Action<T> Tune<T>(ModSettings settings, Action<T> write) => value =>
        {
            write(value);
            settings.ApplyTuning();
        };

        static ModPage Player(ModMenuRoot mods)
        {
            var s = mods.Settings;
            var page = new ModPage("page.player");
            page.Section("player.life")
                .Toggle("player.god", () => s.godMode, value => s.godMode = value, "F2")
                .Toggle("player.keepplaying", () => s.keepPlaying, value => s.keepPlaying = value)
                .Toggle("player.nofall", () => s.noFallDamage, Tune<bool>(s, value => s.noFallDamage = value))
                .Text(() => PlayerAvatar.Local is { } player
                    ? ModTexts.Get("player.health", player.Health, ModTexts.Get(player.Life switch
                    {
                        LifeState.Alive => "player.standing", LifeState.Downed => "player.downed", _ => "player.dead"
                    })) + (player.IsBleeding ? "  ·  " + ModTexts.Get("player.bleeding") : "")
                    : ModTexts.Get("player.nobody"))
                .Buttons(("player.heal", mods.Player.Heal), ("player.hurtlittle", () => mods.Player.Hurt(10, false)), ("player.hurtmuch", () => mods.Player.Hurt(50, false)),
                    ("player.bleed", () => mods.Player.Hurt(1, true)), ("player.fall", mods.Player.FallDown), ("player.die", mods.Player.Die), ("player.revive", mods.Player.Revive));
            page.Section("player.movement")
                .Toggle("player.stamina", () => s.endlessStamina, Tune<bool>(s, value => s.endlessStamina = value))
                .Toggle("player.fly", () => s.fly, value => s.fly = value, "F4")
                .Slider("player.flyspeed", 2, 60, 12, "0", () => s.flySpeed, value => s.flySpeed = value)
                .Slider("player.speed", .25f, 5, 1, "0.0x", () => s.moveSpeed, Tune<float>(s, value => s.moveSpeed = value))
                .Slider("player.jump", .5f, 5, 1, "0.0x", () => s.jump, Tune<float>(s, value => s.jump = value))
                .Slider("player.gravity", .1f, 3, 1, "0.0x", () => s.gravity, Tune<float>(s, value => s.gravity = value));
            page.Section("player.goto", () => PlayerMods.Alive != null)
                .Buttons(("player.aim", mods.Player.TeleportToAim), ("player.saveplace", mods.Player.SavePlace), ("player.returnplace", mods.Player.ReturnToPlace));
            AddPlaces(page, "place.entrance", false);
            AddPlaces(page, "place.roof", true);
            return page;
        }

        static void AddPlaces(ModPage page, string title, bool roof)
        {
            page.Text(() => ModTexts.Get(title));
            page.Buttons(places.Select(place => (place.name, (Action)(() => Visit(place.model, roof)))).ToArray());
        }

        /// <summary>Goes to a building of this kind. Repeating it goes through all of them.</summary>
        static void Visit(string model, bool roof)
        {
            var found = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>())
                .Where(part => part.name == model || part.name.StartsWith(model + " ")).ToArray();
            if (found.Length == 0) return;
            visits.TryGetValue(model, out var index);
            visits[model] = index + 1;
            PlayerMods.Visit(found[index % found.Length], roof);
        }

        static readonly Dictionary<string, int> visits = new();

        static ModPage Weapons(ModMenuRoot mods)
        {
            var s = mods.Settings;
            var page = new ModPage("page.weapons");
            page.Section("weapon.shooting")
                .Toggle("weapon.endlessmagazine", () => s.endlessMagazine, value => { s.endlessMagazine = value; mods.Weapons.Refill(); }, "F3")
                .Toggle("weapon.endlessreserve", () => s.endlessReserve, value => { s.endlessReserve = value; mods.Weapons.Refill(); })
                .Toggle("weapon.endlessitems", () => s.endlessItems, value => { s.endlessItems = value; mods.Weapons.Refill(); })
                .Toggle("weapon.norecoil", () => s.noRecoil, Tune<bool>(s, value => s.noRecoil = value))
                .Toggle("weapon.nospread", () => s.noSpread, Tune<bool>(s, value => s.noSpread = value))
                .Toggle("weapon.onehit", () => s.oneHitKill, Tune<bool>(s, value => s.oneHitKill = value))
                .Toggle("weapon.automatic", () => s.allAutomatic, Tune<bool>(s, value => s.allAutomatic = value))
                .Slider("weapon.damage", .1f, 20, 1, "0.0x", () => s.damage, Tune<float>(s, value => s.damage = value))
                .Slider("weapon.firerate", .1f, 5, 1, "0.0x", () => s.fireRate, Tune<float>(s, value => s.fireRate = value));
            page.Section("weapon.items", () => PlayerMods.Alive != null)
                .Text(mods.Weapons.Describe)
                .Choice(() => s.itemsToGround, value => s.itemsToGround = value, ("weapon.tohand", false), ("weapon.toground", true))
                .Buttons(("weapon.fill", mods.Weapons.FillOnce), ("weapon.clear", mods.Weapons.Clear), ("weapon.dropall", WeaponMods.DropAll))
                .Add(new ItemGrid(GameContent.Active.Items.Items, item =>
                {
                    if (s.itemsToGround) WeaponMods.Drop(item);
                    else mods.Weapons.Give(item);
                    page.Refresh();
                }));
            return page;
        }

        static ModPage Zombies(ModMenuRoot mods)
        {
            var s = mods.Settings;
            var page = new ModPage("page.zombies");
            page.Section("zombie.behaviour")
                .Toggle("zombie.ignore", () => s.ignorePlayers, Tune<bool>(s, value => s.ignorePlayers = value))
                .Toggle("zombie.freeze", () => s.freezeZombies, value => s.freezeZombies = value)
                .Toggle("zombie.immortal", () => s.immortalZombies, Tune<bool>(s, value => s.immortalZombies = value))
                .Slider("zombie.speed", .1f, 4, 1, "0.0x", () => s.zombieSpeed, Tune<float>(s, value => s.zombieSpeed = value))
                .Slider("zombie.damage", 0, 10, 1, "0.0x", () => s.zombieDamage, Tune<float>(s, value => s.zombieDamage = value));
            page.Section("zombie.create", () => Playing)
                .Text(() => ModTexts.Get("zombie.count", Count()))
                .Slider("zombie.wave", 1, 60, 1, "0", () => s.spawnWave, value => s.spawnWave = Mathf.RoundToInt(value))
                .Toggle("zombie.standing", () => s.skipRising, value => s.skipRising = value)
                // Mods can add kinds of zombies.
                .Choice(() => s.spawnKind, value => s.spawnKind = value, GameContent.Active.ZombieKinds.Select(kind => (kind.key, kind)).Prepend(("zombie.usual", null)).ToArray())
                .Buttons(("zombie.ataim", mods.Zombies.SpawnAtAim), ("zombie.one", () => mods.Zombies.SpawnAround(1, 6)), ("zombie.five", () => mods.Zombies.SpawnAround(5, 8)),
                    ("zombie.twenty", () => mods.Zombies.SpawnAround(20, 12)), ("zombie.row", mods.Zombies.SpawnRange), ("zombie.city", () => mods.Zombies.SpawnNormally(10)),
                    ("zombie.fill", () => mods.Zombies.SpawnNormally(64)));
            page.Section("zombie.everyone", () => PlayerMods.IsHost)
                .Buttons(("zombie.kill", mods.Zombies.KillAll), ("zombie.remove", mods.Zombies.RemoveAll), ("zombie.stagger", mods.Zombies.StaggerAll), ("zombie.gather", mods.Zombies.GatherAll));
            return page;
        }

        static int Count() => ZombieDirector.Instance != null ? ZombieDirector.Instance.Zombies.Count : 0;

        static ModPage Match(ModMenuRoot mods)
        {
            var s = mods.Settings;
            var page = new ModPage("page.match");
            page.Section("match.state")
                .Text(() => MatchController.Instance is { IsSpawned: true } match
                    ? ModTexts.Get("match.numbers", match.HasStarted ? ModTexts.Get("match.wave", match.Wave) : ModTexts.Get("match.notstarted"),
                        match.ZombiesKilled, match.Seconds / 60, match.Seconds % 60, PlayerSession.Local != null ? PlayerSession.Local.Money : 0)
                    : ModTexts.Get("match.inmenu", ProfileStore.Current.money))
                .Buttons(("match.restart", () =>
                {
                    // The player only appears while the time runs.
                    mods.Pause(false);
                    mods.StartCoroutine(MatchMods.Restart());
                }), ("match.leave", () => GameSession.Instance.Leave()));
            page.Section("match.waves", () => PlayerMods.IsHost)
                .Buttons(("match.begin", MatchMods.Begin), ("match.next", () => MatchMods.StartWave(MatchController.Instance.Wave + 1)))
                .Slider("match.chosen", 1, 60, 1, "0", () => s.chosenWave, value => s.chosenWave = Mathf.RoundToInt(value))
                .Buttons(("match.gotowave", () => MatchMods.StartWave(s.chosenWave)))
                .Toggle("match.pausewaves", () => s.pauseWaves, Tune<bool>(s, value => s.pauseWaves = value));
            page.Section("match.money")
                .NamedButtons(new[] { 100, 1000, 100000 }.Select(money => ("+" + money.ToString("N0", ModTexts.Culture), (Action)(() => MatchMods.AddMoney(money)))))
                .Buttons(("match.nomoney", () => MatchMods.AddMoney(-int.MaxValue)));
            return page;
        }

        static ModPage World(ModMenuRoot mods)
        {
            var s = mods.Settings;
            var page = new ModPage("page.world");
            page.Section("world.day", () => PlayerMods.IsHost)
                .Slider("world.hour", 0, 23.99f, 12, "0.0 h", () => mods.Match.TimeOfDay * 24, value => mods.Match.TimeOfDay = value / 24)
                .Buttons(("world.night", () => mods.Match.TimeOfDay = 0), ("world.dawn", () => mods.Match.TimeOfDay = .25f), ("world.noon", () => mods.Match.TimeOfDay = .5f), ("world.dusk", () => mods.Match.TimeOfDay = .75f))
                .Toggle("world.stopclock", () => s.freezeTime, mods.Match.FreezeTime);
            page.Section("world.gamespeed", () => !ModMenuRoot.IsGuest)
                .Slider("world.time", .05f, 3, 1, "0.00x", () => s.timeScale, mods.SetTimeScale)
                .Toggle("world.stoptime", () => s.pausedTime, mods.Pause, "F10")
                .Buttons(("world.frame", mods.StepFrame), ("world.slow", () => mods.SetTimeScale(.2f)), ("world.normal", () => mods.SetTimeScale(1)));
            page.Section("world.place", () => PlayerMods.IsHost)
                .Buttons(("world.supplies", () => MatchMods.DropSupplies(true)), ("world.suppliesfar", () => MatchMods.DropSupplies(false)), ("world.crate", MatchMods.PlaceCrate),
                    ("world.explosion", () => ZombieMods.Explode(false)), ("world.bigexplosion", () => ZombieMods.Explode(true)))
                .NamedButtons(GameContent.Active.Items.Items.OfType<DeployableDefinition>().Select(item => (item.DisplayName, (Action)(() => MatchMods.PlaceObject(item)))))
                .Buttons(("world.clean", MatchMods.CleanUp));
            return page;
        }

        static ModPage View(ModMenuRoot mods)
        {
            var s = mods.Settings;
            var page = new ModPage("page.view");
            page.Section("view.camera")
                .Choice(() => s.camera, value => s.camera = value, ("view.first", CameraMode.FirstPerson), ("view.third", CameraMode.ThirdPerson),
                    ("view.front", CameraMode.Front), ("view.free", CameraMode.Free))
                .Slider("view.field", 30, 120, 70, "0", () => s.fieldOfView, value =>
                {
                    s.fieldOfView = value;
                    s.ApplyTuning();
                    mods.View.ApplyFieldOfView();
                })
                .Toggle("view.hide", () => s.hideHud, value => s.hideHud = value, "F9")
                .Buttons(("view.picture", mods.TakePicture));
            page.Section("view.show")
                .Toggle("view.info", () => s.showInfo, value => s.showInfo = value, "F12")
                .Toggle("view.sights", () => s.sightCheck, value => s.sightCheck = value)
                .Toggle("view.labels", () => s.zombieLabels, value => s.zombieLabels = value)
                .Toggle("view.damage", () => s.damageNumbers, value => s.damageNumbers = value)
                .Toggle("view.areas", () => s.hitboxes, value => s.hitboxes = value)
                .Toggle("view.paths", () => s.paths, value => s.paths = value);
            return page;
        }

        static ModPage Effects()
        {
            var content = GameContent.Active;
            var page = new ModPage("page.effects");
            page.Section("effects.effects")
                .NamedButtons(content.Effects.Where(effect => effect != null).Select(effect => (effect.name.Replace("Fx_", "").Replace('_', ' '), (Action)(() =>
                {
                    if (PlayerMods.TryAim(out var point)) EffectPlayer.Play(effect.name, point, Quaternion.LookRotation(Vector3.up));
                }))));
            var sounds = new List<SoundCue>();
            for (byte i = 0; content.Sound(i) is { } cue; i++) sounds.Add(cue);
            page.Section("effects.sounds")
                .NamedButtons(sounds.Select(cue => (cue.name.Replace("Cue_", "").Replace('_', ' '), (Action)(() =>
                {
                    if (GameCamera.Current != null) SoundPlayer.Play(cue, GameCamera.Current.transform.position + GameCamera.Current.transform.forward);
                }))));
            return page;
        }

        static ModPage Help(ModMenuRoot mods)
        {
            var page = new ModPage("page.keys");
            page.Section("keys.title")
                .Text(() => string.Join("\n", mods.Shortcuts.Select(shortcut => $"{shortcut.key}  ·  {ModTexts.Get(shortcut.name)}")));
            page.Section("keys.flight")
                .Text(() => ModTexts.Get("keys.flying"));
            return page;
        }
    }
}
