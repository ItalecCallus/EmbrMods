# Embr Custom Maps

A BepInEx plugin and Unity editor tools for adding custom maps to **Embr** (Steam). It adds a
**Holiday District** to the lobby tablet. Its first map is **First Ave: Christmas**, a snowy, cozy
remake of First Ave with these additions:

- Clients in ugly sweaters, Santa and elf hats, and scarves.
- Christmas trees, wreaths, string lights and snowmen.
- A three-storey Christmas house next door, reached by breaking the old house's top-floor back
  window and crossing an enclosed bridge.

This repo holds **only our own code and docs**. It contains none of Embr's assets or code. Each person
makes their own export from their own copy of the game (steps below), and nobody commits those files.

`PROJECT.md` is the full development log: how the game works internally, the decisions made, the
problems hit, and what's next. Read it before changing anything big.

## What's in here

| Path | What it is |
|---|---|
| `Plugin.cs`, `District.cs`, `Holiday.cs`, `MeshKit.cs`, `CustomMapsApi.cs` | The BepInEx plugin: loads map bundles, adds districts and tablet buttons, dresses clients, fixes shaders, thins wires; `CustomMapsApi` lets other mods (L2EmbrSurf) use it |
| `EmbrCustomMaps.csproj` | Visual Studio project for the plugin (solution: `../EmbrMods.sln`, with the other two mods) |
| `UnityEditor/` | Editor scripts for the Unity project (map tools, the First Ave: Christmas builder, survey tool) |
| `config/com.embrmods.custommaps.cfg` | Example plugin config with the Holiday District set up |
| `PROJECT.md` | Development log and technical notes |

## Requirements

- Embr on Steam (Windows)
- [BepInEx 5](https://github.com/BepInEx/BepInEx/releases), the x64 Mono build, installed into the Embr folder
- Visual Studio 2019 or later, or MSBuild, with the .NET Framework 4.7.2 targeting pack
- [AssetRipper](https://github.com/AssetRipper/AssetRipper) and Unity **2019.4.41f1** (only needed for making maps)

## 1. Build and install the plugin

1. Clone this repo anywhere.
2. If Embr isn't installed at `C:\Program Files (x86)\Steam\steamapps\common\Embr`, edit `EmbrDir` in
   `EmbrCustomMaps.csproj`, or build with `msbuild EmbrCustomMaps.csproj /p:Configuration=Release /p:EmbrDir="D:\path\to\Embr"`.
3. Build **Release**. The DLL is copied to `Embr\BepInEx\plugins\EmbrCustomMaps\` automatically.
4. Start Embr once. This creates `BepInEx\plugins\EmbrCustomMaps\maps\` and the config file.
5. Optional: copy `config/com.embrmods.custommaps.cfg` to `Embr\BepInEx\config\`.

## 2. Set up the Unity project (to build maps)

1. Run AssetRipper on your own Embr install. Under Settings, set **Script export** to **Decompiled** and
   keep the exported assembly definitions, so the game's code compiles into an assembly named `Scripts`.
   Export the project.
2. Open the exported project in Unity **2019.4.41f1**. The exact version matters: bundles from other
   versions won't load in the game.
3. Copy every file from `UnityEditor/` into the project's `Assets/Editor/` folder.
4. Also copy `MeshKit.cs` from the repo root into `Assets/Editor/`, because the holiday builder uses it.
5. Wait for Unity to compile. An **Embr** menu appears.

## 3. Build First Ave: Christmas

1. Choose **Embr → Holiday → Make First Ave Christmas**. It copies First Ave (RescueKilo) to
   `Assets/FirstAveChristmas.unity` and applies everything:
   - warm lighting and snow
   - trees, lights, wreaths and snowmen
   - the Christmas house and bridge, with clients, bonus cash and fire
2. It then builds the `firstavechristmas` bundle and copies it into the game's `maps` folder.
3. A step-by-step report goes to `Builds/FirstAveChristmas_report.txt`.
4. In game, open the lobby tablet, pick the **Holiday District**, then **First Ave: Christmas**.

Each run starts again from a fresh copy of First Ave, so you can change the scripts and rebuild freely.

Shortcut: if a file `Builds/run_make.txt` exists when Unity reloads its scripts,
`HolidayAutoRun.cs` runs the build by itself. Unity only reloads while its window is active, so
click into Unity after creating the file.

## 4. Make your own map

1. Open a stock rescue scene and use **Save As** to make a new scene.
2. Edit the scene. Keep `FireGameplayManager`, `FireGridManager` and the `RescueMission`.
3. Delete `FireGridStartDataStorage`.
4. Run **Embr → Bake Fire Grid**, then **Embr → Check Map**.
5. Set the scene's AssetBundle name, then run **Embr → Build Map Bundles**.
6. Copy the bundle from `Builds/Maps/` into `BepInEx\plugins\EmbrCustomMaps\maps\`.
7. Add the scene to the `[District] Maps` and `MapNames` lines in the config. That gives up to 7 maps,
   each written as `YourScene=StockLevel`. The stock level supplies the tablet portrait, jobs and music.

`HolidayMapTools.cs` and `HolidayWing.cs` are a worked example of building a map from code: lights,
decorations, new rooms, doors and windows, furniture placement, clients, bonus cash and fire cells.
Copy the patterns from them.

## Things to know (details in PROJECT.md)

- **Scale.** Embr is built big: doors are 2 × 4 m and beds are 4 × 4 m. Plan rooms with about 4.6 m of clear height.
- **Fire cells.** Fire only reaches places that have fire cells, and the map limit is 25,000. New rooms need
  cells; `AddWingFireCells` in `HolidayWing.cs` shows how to add them without re-baking the whole map.
- **Fire starters.** Each one ignites everything within 3 m. Keep them well away from clients.
- **Batched props.** Some props are statically batched: their mesh name starts with "Combined Mesh". Don't copy
  those, because their size and position come out wrong. Use prefabs from
  `Assets/Prefabs/Networked Resources/Props/` instead.
- **Ceilings.** Downward-facing faces render black under Embr's toon shader without baked lighting. The
  builder uses a softly self-lit ceiling material for them.
- **Co-op.** Every player needs the same plugin and the same bundle files.

## Contributing

Use one branch per map or feature. Don't commit anything exported from the game: no scenes, prefabs,
materials, textures, bundles or decompiled code. `.gitignore` already blocks the usual ones. Add a dated
entry to `PROJECT.md` describing what you changed and why.
