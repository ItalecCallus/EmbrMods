# Embr Mods

Three BepInEx 5 mods for **Embr** (Steam, Windows), in one Visual Studio solution (`EmbrMods.sln`).

| Mod | Folder | DLL / install folder | Needs |
|---|---|---|---|
| **Embr Mod Menu** | `EmbrModMenu/` | `BepInEx/plugins/EmbrModMenu/EmbrModMenu.dll` | nothing |
| **Embr Custom Rescue Maps** | `EmbrCustomMaps/` | `BepInEx/plugins/EmbrCustomMaps/EmbrCustomMaps.dll` | nothing |
| **L2EmbrSurf** | `L2EmbrSurf/` | `BepInEx/plugins/L2EmbrSurf/L2EmbrSurf.dll` | Embr Custom Rescue Maps (the DLL; its maps are optional) |

- **Embr Mod Menu** (F1 in game): player, world, visual, fun and wacky options, debug and network tools, rainbow fire, no map boundaries, and the Rescue Belt for the loadout's belt slot. Works on its own.
- **Embr Custom Rescue Maps**: loads custom map bundles, fixes their shaders and audio, adds custom districts to the lobby tablet (Holiday District with First Ave: Christmas). Works on its own, with or without maps installed. It is also the map framework the surf mod builds on.
- **L2EmbrSurf**: Counter-Strike style surf movement, surf courses with stages, timer, splits and personal bests, its own districts behind an **L2EmbrSurf** button on the tablet, no fire and no map boundaries on surf maps, and custom music per map.

The mod menu is optional for the other two: when it is installed they add their own tabs (Maps, Surf).

Why L2EmbrSurf needs Custom Rescue Maps: loading map bundles into Embr, fixing their shaders and
sound, and adding districts and tablet buttons is a lot of shared machinery that patches the same game
code. Copying it into the surf mod would make two copies fight whenever both are installed, so the surf
mod uses it from Custom Rescue Maps instead. Installing just `EmbrCustomMaps.dll` (no maps) is enough.

## Install

1. Install [BepInEx 5 (x64)](https://github.com/BepInEx/BepInEx/releases) into the Embr folder and run the game once.
2. Copy each mod's DLL into its folder under `Embr/BepInEx/plugins/` (see the table), or download the zips from this repo's Releases and unzip them into the Embr folder.
3. Maps (AssetBundles) go in the mod's `maps` folder; surf music goes in `BepInEx/plugins/L2EmbrSurf/music` (see `L2EmbrSurf/music/README.md`).

Map bundles and music are not in this repo: bundles are built from your own copy of the game (they
contain Embr's assets) and the songs are copyrighted. Build the maps with the Unity editor tools:
`EmbrCustomMaps/UnityEditor/` (Holiday maps) and `L2EmbrSurf/UnityEditor/SurfMapTools.cs`
(**Embr > Surf > Make Surf Maps**). See `EmbrCustomMaps/README.md` for the Unity project setup.

## Build

Open `EmbrMods.sln` in Visual Studio (or `msbuild EmbrMods.sln /p:Configuration=Release`). The
projects reference the game's DLLs from `C:\Program Files (x86)\Steam\steamapps\common\Embr`; change
`EmbrDir` in a `.csproj` or pass `/p:EmbrDir=...` if Embr is elsewhere. Each build copies its DLL
straight into the game's plugin folder.

`EmbrCustomMaps/PROJECT.md` is the full development log (how the game works inside, decisions, notes).
