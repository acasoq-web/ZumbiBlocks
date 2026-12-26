# Making mods

*Versão em português: [Modding.pt-BR.md](Modding.pt-BR.md)*

A mod is a program in C#. It uses the same classes as the game, can change every value and every method, and can bring its own
models, sounds, scenes and network objects. There is no list of things that mods may do: whatever the game can do, a mod can do.

- [Installing a mod](#installing-a-mod)
- [Mods and servers](#mods-and-servers)
- [Your first mod](#your-first-mod)
- [Folder of a mod](#folder-of-a-mod)
- [The class of a mod](#the-class-of-a-mod)
- [Items, sounds, texts and rules](#items-sounds-texts-and-rules)
- [Changing the code of the game](#changing-the-code-of-the-game)
- [Events and own components](#events-and-own-components)
- [Zombies and bosses](#zombies-and-bosses)
- [Network](#network)
- [Assets made with Unity](#assets-made-with-unity)
- [Page of options](#page-of-options)
- [Maps](#maps)
- [Models in Blender](#models-in-blender)
- [Finding mistakes](#finding-mistakes)
- [Examples](#examples)

## Installing a mod

> **Mods are programs.** They can do anything on your computer, like any other program that you download. The game does not check
> them. Only install mods from people you trust.

1. In the game, open **Mods > Open folder**.
2. Put the mod there, as a folder or as a `.zip` file. There is no need to extract it.
3. Go back to the game. The mod is in the list, turned on.

On Linux the file of the game is `ZumbiBlocks.x86_64` instead of `ZumbiBlocks.exe`. Everything else in this guide is the same.

A folder `Mods` beside `ZumbiBlocks.exe` works as well. That is how a version of the game can come with mods inside.

Each mod in the list can be turned on and off. The code of a mod that is off never runs. When something is wrong, the reason is
shown in red. Items of a mod that is off stay in your inventory, marked with `?`, and come back together with the mod.

If the game does not open because of a mod, open it again: it notices the failed start and leaves all mods out once. You can also
start it with `ZumbiBlocks.exe -nomods`.

## Mods and servers

| Kind of mod | Who needs it |
| --- | --- |
| Changes the match: items, damage, zombies, waves, code | Everyone in the match |
| Marked with `"clientSide": true`: looks, sounds, texts, interface | Only who wants it |
| A map made of pieces of the game | Nobody. The map is sent to whoever joins |
| A map with pieces of a mod | Everyone in a match on this map |

- The server list shows how many mods each match uses. The number is green when you already have all of them.
- While you are a guest, the mods that the server does not use are off. They come back when you leave.
- If some are missing, the game shows their names and versions. Install them or turn them on, and click **Try again**.
- The copies have to be equal. If someone changed a file of the mod, the game takes it as another version.

The game never downloads mods and never turns on one that you keep off. It is always you who decides what runs on your computer.

## Your first mod

### With the Unity project

This is the easiest way. The editor completes the names of the game while you type and shows mistakes at once.

1. Open **ZumbiBlocks > Mod Kit**, choose a name and click **Create in Assets/Mods**.
2. Open the file `.cs` in the folder `Source` of the new mod, change the price or the damage of the weapon, and save.
3. Press **Play**. Mods of the folder `Assets/Mods` are active in the editor without any other step.
4. Click **Build and install** to try it in the finished game, or **Build a .zip to share** to give it to others.

**Copy to the project** in the same window brings one of the examples, ready to be changed.

Mods in the project never become part of the game when you build it.

### Without Unity

You need the game and the free [.NET SDK](https://dotnet.microsoft.com/download).

1. In the game, open **Mods > New mod**, choose a name and click **Create and open**.
2. Change the file `.cs` in the folder `Source` with any editor.
3. Run `dotnet build` in this folder. The project uses the libraries of the game that created it, and puts the finished file in the
   folder of the mod.
4. Go back to the page of mods. The game notices the new file and loads it.

Network objects of your own (`NetworkBehaviour`) and assets made with Unity need the Unity project. Everything else works both ways.

## Folder of a mod

```
my-mod/
  mod.json          description, required
  MyMod.dll         the compiled code
  preview.png       square picture for the list of mods
  maps/             maps, one .json for each
  Source/           the code. The game does not need it
```

Everything else, like pictures, sounds and models, can be anywhere in the folder. The code finds it by its path.

```json
{
  "id": "my-mod",
  "name": "My Mod",
  "version": "1.0",
  "author": "Your name",
  "description": "What it does.",
  "requires": ["other-mod"],
  "clientSide": false
}
```

- `id` names the mod forever: do not change it after publishing. Only small letters, digits, `-` and `_`.
- `requires` lists the mods that are loaded before this one. Your code can use their classes. It can be left out.
- `clientSide` tells that others do not need the mod. Only use it when the match stays the same without the mod.

## The class of a mod

The game creates every class that derives from `Mod`:

```csharp
using UnityEngine;
using ZumbiBlocks.Mods;

public class LifeOfAMod : Mod
{
    /// The mod was turned on, or the game starts with it.
    public override void OnLoad() => Debug.Log($"{Manifest.Name} is in the folder {Files.Folder}");

    /// Items, sounds, texts and rules are put together. Runs again whenever the list of active mods changes.
    public override void OnContent(ModContent content) { }

    /// The mod was turned off. Stop here what was started in OnLoad.
    public override void OnUnload() { }
}
```

`Files` gives access to the folder of the mod: `Files.Picture`, `Files.LoadSound`, `Files.Model`, `Files.Text`, `Files.Bytes`,
`Files.PathOf` and `Files.Asset`. What they load is freed by itself when the mod is turned off.

## Items, sounds, texts and rules

`OnContent` receives a copy of everything the game is made of. Change it as you like: the original comes back when the mod is
turned off.

```csharp
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Mods;

public class ManyChanges : Mod
{
    public override void OnContent(ModContent content)
    {
        // A new weapon that starts as a copy of another one. Its key is "my-mod.Cannon".
        var cannon = content.AddItem<FirearmDefinition>("Cannon", "M16");
        cannon.DisplayName = "Cannon";
        cannon.Damage = 300;
        cannon.ShotsPerSecond = 1;
        content.SetSupplyWeight(cannon, 20);

        // An item of the game.
        content.Item<MeleeDefinition>("Machete").Range = 4;
        content.SetForSale(content.Item("Glock"), false);

        // Rules of the match, the player and the usual zombie.
        content.Game.Match.zombiesPerWave = 10;
        content.Game.Player.walkSpeed = 6;
        content.Game.Zombie.health = 40;

        content.Sound(SoundNames.Footstep).Volume = .2f;
        content.SetText("en", "menu.start", "Fight");
    }
}
```

| Method | What it does |
| --- | --- |
| `Item`, `AddItem`, `SetForSale`, `SetMapWeight`, `SetSupplyWeight` | Finds and adds items, and decides where they are found |
| `SetModel`, `SetSkin`, `RedrawIcon` | Looks of an item. The icon is drawn from the model |
| `Sound`, `AddSound`, `SetClips` | Sounds from `.wav`, `.ogg` or `.mp3`. With several files, one is picked each time |
| `AddEffect`, `AddClip` | Particles and animations of the characters, which code then plays by name |
| `ReplaceTexture` | Shows another picture in place of one of the game |
| `SetText`, `LoadTexts` | Changes texts. A new language code adds a language |
| `AddZombie` | A new kind of zombie |
| `AddPiece` | A model for the map editor |
| `Game` | Everything else: all values of the game |

The names of items, sounds, effects, textures and clips are in the file `Names.md` of the exported content (see
[Models in Blender](#models-in-blender)). When a name does not exist, the message in the list of mods shows the closest one.

## Changing the code of the game

With [Harmony](https://harmony.pardeike.net/articles/intro.html), which comes with the game, a mod runs its own code before, after
or in place of any method, even private ones. The game applies all classes with the attribute `HarmonyPatch` when the mod is turned
on and removes them when it is turned off.

```csharp
using HarmonyLib;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

/// Runs before the method. Parameters have the same name as in the game, and "ref" lets the patch change them.
[HarmonyPatch(typeof(PlayerAvatar), nameof(PlayerAvatar.TakeDamage))]
static class ToughPlayers
{
    static void Prefix(ref float amount) => amount /= 2;
}

/// Runs after the method and changes its result.
[HarmonyPatch(typeof(ZombieTuning), nameof(ZombieTuning.HealthAt))]
static class MoreHealth
{
    static void Postfix(ref float __result) => __result *= 1.5f;
}
```

- A `Prefix` that returns `false` keeps the method of the game from running. The mod `endless-hunt` does this.
- `__instance` is the object, and `___name` with three underscores is a private field of it.
- Very small methods, with one or two simple lines, can be built into the code that calls them. A patch on such a method may have no
  effect. Patch the method that calls it.

The code of the game is open: read it to find the method that you need. Without the project, tools such as ILSpy show the code of the
files `ZumbiBlocks.*.dll` in `ZumbiBlocks_Data/Managed`.

## Events and own components

```csharp
using UnityEngine;
using UnityEngine.InputSystem;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

public class HighJump : Mod
{
    public override void OnLoad()
    {
        AddComponent<Booster>();
        GameEvents.ZombieKilled += OnKill;
    }

    public override void OnUnload() => GameEvents.ZombieKilled -= OnKill;

    void OnKill(ZombieAgent zombie, PlayerAvatar killer) => Debug.Log($"{zombie.name} is gone");
}

/// Stays in every scene until the mod is turned off.
public class Booster : MonoBehaviour
{
    void Update()
    {
        var player = PlayerAvatar.Local;
        if (player != null && player.IsAlive && Keyboard.current.jKey.wasPressedThisFrame) player.Motor.Teleport(player.transform.position + Vector3.up * 5);
    }
}
```

`GameEvents` has `MatchLoaded`, `MatchStarted`, `WaveStarted`, `MatchLeft`, `ZombieSpawned`, `ZombieKilled`, `PlayerSpawned` and
`PlayerLifeChanged`. `HudController.Created` gives a layer of the screen for your own interface.

## Zombies and bosses

A kind of zombie has its own strength, size, colours and abilities. An ability is a component with the code that makes it special:

```csharp
using UnityEngine;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

public class Leapers : Mod
{
    public override void OnContent(ModContent content)
    {
        var leaper = content.AddZombie("Leaper");
        leaper.share = .2f;     // One in five zombies,
        leaper.firstWave = 3;   // from the third wave on.
        leaper.size = .8f;
        leaper.tuning.health = 60;
        leaper.tuning.speed = 6;
        leaper.abilities.Add(typeof(PoisonDeath));
    }
}

public class PoisonDeath : ZombieAbility
{
    public override void OnDeath()
    {
        foreach (var player in PlayerAvatar.All)
            if (Vector3.Distance(player.transform.position, transform.position) < 4) player.TakeDamage(15, false);
        Tell(1);
    }

    /// Runs on every computer after Tell.
    public override void OnMessage(byte message, Vector3 value) => EffectPlayer.Play(EffectNames.GroundBurst, transform.position, Quaternion.LookRotation(Vector3.up));
}
```

- With `share` at 0, the kind only appears when code calls `ZombieDirector.Instance.Spawn(wave, kind, point)`.
- `Zombie.TakeControl()` stops the usual behaviour, so that the ability can move the zombie with `Step` and `TurnTowards` and show
  animations with `Show`. `GiveBackControl()` ends it.

The mod `brute` is a complete boss: three attacks, a health bar, a roar, loot and a page of options.

## Network

The server decides health, damage, zombies, items and waves. Each player moves their own character. So check
`NetworkManager.Singleton.IsServer` before you create or hurt something.

- `ZombieAbility.Tell` sends a small message about a zombie to all computers.
- For more, make a prefab with your own `NetworkBehaviour`, with `NetworkVariable` and `Rpc` as in any game with Netcode for
  GameObjects. Call `SpawnablePrefabs.Add(prefab)` in `OnLoad`, and spawn copies of it on the server. This needs the Unity project,
  which completes the code of network classes while it compiles them.
- A mod with network objects cannot be `clientSide`.

## Assets made with Unity

Put prefabs, materials, shaders, animations, particles or scenes in a folder called `Bundle` inside your mod in `Assets/Mods`. The Mod
Kit packs them, and the code gets them with `Files.Asset<GameObject>("Name")`. Components of your mod on these prefabs work.
A packed `Bundle` only works on the system chosen in **File > Build Profiles**, Windows or Linux.

For models, pictures and sounds this is not necessary: common files are enough.

## Page of options

```csharp
using UnityEngine.UIElements;
using ZumbiBlocks.Mods;
using ZumbiBlocks.UI;

public class WithOptions : Mod
{
    [System.Serializable]
    public class Options
    {
        public int lives = 3;
    }

    Options options;

    public override void OnLoad() => options = LoadOptions<Options>();

    /// The button "Options" appears beside the mod in the list.
    public override void OnOptions(VisualElement page) => page.Add(UiKit.Picker(() => $"{options.lives} lives", step =>
    {
        options.lives = UnityEngine.Mathf.Clamp(options.lives + step, 1, 9);
        SaveOptions(options);
    }));
}
```

The page is a common element of UI Toolkit, so anything can be put there.

## Maps

Maps need no code. The game has an editor: **Mods > Map editor > New map**. **Edit a copy** starts from the city or from any other map.

1. Choose something in the panel at the left and click where it goes. Blocks and areas can also be drawn by dragging.
2. Click an object to select it. Pull it to move it, or pull its arrows, rings (**2**) and cubes (**3**).
3. Put at least one area for the **players** and one for the **zombies**. Areas for items and supplies fill the map with loot.
4. Press **F5** to try the map in a match. Leaving the match brings you back to the editor.
5. **Ctrl+S** saves it.

**F1** lists the keys. Three buttons at the top help to find mistakes: where zombies can walk, how it looks at night, and the check of
the map.

When you play a map with others, the game sends it to them by itself. Nobody has to install anything. To give a map to someone, send
its file from the folder `Maps`, which is beside the folder `Mods`. A mod can also bring maps in its own folder `maps`.

A map is a text file with one object on each line, so it can also be changed by hand:

```json
{
  "format": 1,
  "name": "My map",
  "description": "Shown when the map is chosen.",
  "hour": 18.5,
  "hourStays": true,
  "objects": [
    { "block": "Box", "at": [0, -0.5, 0], "size": [60, 1, 60], "color": "#4a5e2e" },
    { "piece": "House_Garage", "at": [10, -0.15, 5], "turn": 90, "paint": 2 },
    { "light": "#ffd696", "at": [4, 3, 0], "range": 10, "strength": 1.5, "nightOnly": true },
    { "light": "#ffffff", "at": [8, 6, 0], "turn": [60, 90, 0], "cone": 45, "softness": 0.4, "range": 20, "strength": 3, "effect": "Flicker" },
    { "area": "Players", "at": [0, 0, 0], "size": [6, 1, 6] },
    { "area": "Zombies", "at": [-20, 0, 20], "size": [8, 1, 8] }
  ]
}
```

| Object | Kinds | Other values |
| --- | --- | --- |
| `piece` | A model of the game or of a mod, like `container-port.Barrel` | `turn`, `size` (1 is the original), `paint` from 0 to 5 |
| `block` | `Box`, `Ramp`, `Stairs`, `Cylinder` | `turn`, `size` in metres, `color`, `surface`: `Default`, `Metal` or `Wood` |
| `light` | Its colour | `range` in metres, `strength`, `nightOnly`, `effect`: `Steady`, `Flicker` or `Pulse`. With `cone`, its width in degrees, it shines only in the direction of `turn`. `softness` from 0 to 1 fades the edge |
| `area` | `Players`, `Zombies`, `Items`, `Supplies`, `Ladder` | `turn`, `size` in metres |

- `at` is sideways, up and forward, in metres. The centre of a block is in its middle, that of a piece at its foot.
- `turn` is in degrees. A list of three numbers turns around every axis.
- `hour` goes from 0 to 24. Without it, matches start at the same time as in the city.
- A map reaches 300 m to each side of its centre and holds 5000 objects. The city has fewer than 400.

## Models in Blender

**ZumbiBlocks > Mod Kit > Export the content of the game** writes all models, icons, pictures, sounds, texts and names of the game to a
folder. It is made to be given to creators who do not have the project.

1. Open a model of the game with **File > Import > glTF 2.0** to see the right size and position.
2. Make yours in the same place. The origin of the scene is the hand that holds it.
3. Export with **File > Export > glTF 2.0**, format **glTF Binary (.glb)**, without compression.
4. Load it with `Files.Model("katana.glb")`.

- Firearms point to **+X**. Melee weapons point up, with their edge to **+X**.
- Plain colours and pictures of materials work. For animations and skeletons, use [assets made with Unity](#assets-made-with-unity).
- A material with the name of one of the game, like `M_Palette`, uses the one of the game. Give yours another name.

In firearms, these empty objects (**Add > Empty**) tell where things are. Their names have to end like this:

| End of the name | Place |
| --- | --- |
| `_Muzzle` | End of the barrel |
| `_SightAnchor` | Rear sight, near the eye |
| `_SightFront` | Front sight, at the tip |
| `_ShellEject` | Where casings leave the weapon |
| `_Magazine` | The magazine. This one is an object with a mesh and leaves the weapon during a reload |

With the two points of the sights, the game lines them up with the eye by itself.

The weapons of the game take their colours from one picture, `T_Palette.png`. Copy it, paint its squares and use it with `SetSkin`. The
example `golden-ak47` does this with an AK47.

## Finding mistakes

- The list of mods shows the reason when a mod could not start.
- Everything that `Debug.Log` writes, and every error, is in the file `Player.log`, beside the folder `Mods`.
- The game reads the folder again each time you come back to it. A new `.dll` replaces the old code without closing the game.
- `ZumbiBlocks.exe -mods "C:\my folder"` uses another folder of mods. `-nomods` starts without any.
- Mods do not change during a match.
- To test with two players on one computer, start a second copy with `ZumbiBlocks.exe -profile second.json`.

## Examples

Each one is finished and comes with its code, in the folder `ModExamples`.

| Mod | Shows |
| --- | --- |
| `brute` | A boss with its own attacks, sounds, health bar, loot and options |
| `endless-hunt` | Patches: waves that come little by little, zombies that always find the players |
| `horde-night` | Rules of the match, zombies and daylight |
| `katana` | New weapon with a model from Blender |
| `laser-pistol` | New weapon with its own sound and colours |
| `golden-ak47` | New colours for a weapon. Only looks |
| `container-port` | Pieces for the map editor and a map that uses them |
| `francais` | New language |
