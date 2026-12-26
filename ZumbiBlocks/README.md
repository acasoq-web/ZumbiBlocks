# ZumbiBlocks

Cooperative first-person survival game against waves of zombies. Unity 6000.7.1f1, URP, Netcode for GameObjects.

## Running
Open `Assets/ZumbiBlocks/Scenes/Menu.unity` and press Play. Playing `City.unity` directly starts a solo match.

Several copies on one machine need their own save file: `ZumbiBlocks.exe -profile second.json`.

## Structure (`Assets/ZumbiBlocks`)
| Folder | Content |
| --- | --- |
| `Scripts/Core` | Input, layers, save file, texts |
| `Scripts/Data` | Definitions of items, tuning, sounds and effects |
| `Scripts/Maps` | Maps: format, files and sending |
| `Scripts/Mods` | Mods of the players: finding, loading and turning them on and off |
| `Scripts/Gameplay` | Session, match, players, zombies, items and world |
| `Scripts/UI` | Menu and in-game interface (UI Toolkit) |
| `Scripts/Online` | Optional matches over the internet, compiled only when their package is installed |
| `Scripts/Editor` | Import rules and builders of the generated content |
| `Editor/Content` | Source tables read by the builders |
| `Plugins` | Libraries of others, with their licences |
| `Data` | Assets with every value that changes the balance of the game |
| `Tests` | Edit mode and play mode tests |
| `ModMenu` | Test menu, only in the editor |

Assemblies depend on each other in one direction only: Core, Data, Maps, Mods, Gameplay, UI.

## Generated content
The `ZumbiBlocks/Build` menu recreates materials, data, prefabs and scenes from the source tables and models.
Changes made by hand to generated prefabs or scenes are lost when they are built again.
Building the data also resets values changed in the `Data` folder.

Each shape is stored once. Objects that only change colour share a mesh and use one of the `M_Palette` materials, which
shift the palette texture by one row. Clips of moving parts are cut from the file of their model with the ranges in
`Editor/Content/PartClips.json`.

## Multiplayer
The server decides health, damage, zombies, items and waves. Each player moves their own character.
Matches are found on the local network, or joined by address (UDP port 50557 by default).
Without the online service, internet play needs that port open on the host's router.

### Servers on the internet (optional)
**ZumbiBlocks > Online Servers** turns on a server list for the internet, without opening ports. It uses Unity Relay and Lobby with
the Unity account of who builds the game. Step by step: [English](Docs/OnlineServers.md), [Português](Docs/OnlineServers.pt-BR.md).

## Mods
Players put mods in a folder that the game opens from its **Mods** page. A mod is a library in C# with the same access as the game: it
adds content, listens to events and changes any method with Harmony. Mods are not checked or limited, and the game says so to the player.
How to make one: [English](Docs/Modding.md), [Português](Docs/Modding.pt-BR.md). Finished examples with their code are in `ModExamples`.

**ZumbiBlocks > Mod Kit** creates mods in `Assets/Mods`, builds, installs and packs them. Mods in that folder are active in the editor and
never become part of a build. The window also exports the content of the game for creators who do not have this project.

- Mods change a copy of `GameContent`. The original assets stay as they are, so code reads everything from `GameContent.Active`.
- Code that mods may want to use or change should be public, and moments that matter to them belong in `GameEvents`.
- Players of a match have the same mods, compared by a fingerprint of the files. Mods marked as `clientSide` do not count.
- The game never downloads mods and never runs one that the player keeps off.
- Another place to get mods from, such as a workshop, is a class with the interface `IModSource` added to `ModLibrary.Sources`.
- Builds use Mono without stripping. Mods do not work with IL2CPP, and with stripping they miss parts of the engine.

## Maps
A map is a list of objects in a JSON file: pieces, plain blocks, lamps and areas. Players make them with the editor inside the game
(**Mods > Map editor** in the menu, code in `Scripts/UI/MapEditor`). The host sends its map to the players who join.

- `Data/Maps/City.json` is the city. **ZumbiBlocks > Build > City Scene** builds the scene from it, with navigation and batches made in
  advance. The file can be opened in the map editor as well: edit a copy and put it in the place of this file.
- Other maps are built by `MapStage` in the scene `Map` when the match starts. A received map is read by `MapParcel` with the same limits
  as a file.
- `Data/Maps/MapPieces.asset` lists the pieces. To add one, put its model in `Art/Props` or `Art/Buildings`, add a line to
  `PieceBuilder`, a text `piece.Name` to `Data/Texts.json`, and run **ZumbiBlocks > Build > Map Pieces**.

## Test menu
Press F1 while playing in the editor. The menu gives items, changes health, zombies, waves and time, and shows information
on the screen. Its page "Shortcuts" lists the other keys. It uses its own save file, `profile_modmenu.json`.
The menu follows the language of the game. Its texts are in `ModMenu/ModTexts.json`.

The menu is never part of a build: its assembly has the define constraint `UNITY_EDITOR`, and a test checks it. Keep its files
out of `Resources` folders. The game does not depend on it, so the folder `ModMenu` can be deleted.

## Tests
Window > General > Test Runner.
