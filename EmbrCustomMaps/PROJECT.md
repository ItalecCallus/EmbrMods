# PROJECT.md: Embr Custom Maps

> **Claude: read this first in every session, and update it when a milestone is reached or a
> decision is made.** Keep it short; it is the project's memory between sessions.

## Purpose
Add a custom, playable map to **Embr** (Steam, by Muse Games). The game has no official mod
support, so this uses unofficial Unity modding: a BepInEx plugin that loads a Unity scene from an
AssetBundle in place of a stock mission scene, plus Unity editor tools to build that scene.

## Quick overview (refresher)
- Embr is a **Mono** Unity **2019.4.41f1** game. Internal name `FireProject`; game code lives in
  `FireProject_Data\Managed\Scripts.dll` (main) and `Assembly-CSharp.dll`.
- `EmbrGameManager.DoLoadScene` loads levels by **scene name** with `SceneManager.LoadSceneAsync`.
  Solo (`GameManager.StartSoloGame`) and co-op (`LevelLoader.ChangeScene`) both go through
  `GameManager.LoadScene`. The plugin Harmony-prefixes `EmbrGameManager.LoadScene` and swaps the
  name, after loading map bundles at startup so Unity can find the custom scene.
- Any scene not named Title / DummyMenu3 / Lobby counts as a game level
  (`LevelLoadCallbackManager.IsGameScene`).
- A playable level needs: `FireGameplayManager` (with `mission` and `FireGrid` set),
  `FireGridManager`, and a `Mission` subclass (use `RescueMission`) with `playerStartPosition`,
  `fireStartPoints`, `fireStarters`, victims and `winZones`.
- Fire cells are `FireObject` children of `FireGridManager`, **baked in the editor** by
  `FireGridManager.SetupSimulation()`, which floods out from `Mission.fireStartPoints`. `FireObject`
  supports edit mode and serializes its walls and neighbours.
- `FireGridStartDataStorage` holds precalculated fire states for the stock layout. If it is
  absent, the game starts fires from `Mission.fireStarters` and simulates a few frames instead.
- Mission type and difficulty come from the menu (`UIDataMgr`), so the replaced stock level should
  be a rescue level if the custom map uses `RescueMission`.

## Paths
| What | Where |
|---|---|
| Game install | `C:\Program Files (x86)\Steam\steamapps\common\Embr` |
| Plugin install | `Embr\BepInEx\plugins\EmbrCustomMaps\` (DLL + `maps\` folder for bundles) |
| Plugin config | `Embr\BepInEx\config\com.embrmods.custommaps.cfg` |
| Log | `Embr\BepInEx\LogOutput.log` |
| Decompiled game code (dnSpy export) | `Documents\EmbrDecompiled\Scripts\` |
| This project | `Documents\EmbrDecompiled\EmbrCustomMaps\` |
| Unity project (AssetRipper export) | `Documents\EmbrUnity\ExportedProject` |

## Files in this project
| File | Purpose |
|---|---|
| `PROJECT.md` | This file: purpose, overview, milestones, decisions. |
| `README.md` | Step-by-step instructions: build plugin, make a map, play it. |
| `Plugin.cs` | BepInEx 5 plugin. Loads every bundle in `maps\`, Harmony-prefixes `EmbrGameManager.LoadScene` to swap stock scene for custom (config `Maps.Replace`, default `RescueUniform=MyFirstMap`), warns on stock-name clashes, and optionally fixes placeholder shaders after load (config `Maps.FixShaders`). |
| `EmbrCustomMaps.csproj` | Classic (non-SDK) .NET Framework 4.7.2 project for Visual Studio 2019. References BepInEx, Harmony, Scripts.dll and Unity modules from the game folder; copies the DLL to `BepInEx\plugins\EmbrCustomMaps` after build. |
| `District.cs` | Custom districts on the lobby tablet: the main set (Holiday District, under Play) and the L2EmbrSurf set (Surf Valley, Surf Summit) behind a new L2EmbrSurf button on the tablet's main menu; level metadata and on-screen text for custom maps. |
| `Holiday.cs` | Holiday outfits for clients in scenes listed in `[Holiday] Scenes`: ugly-sweater textures painted at runtime into the shirt slot `_Albedo2` (shape = union of the game's shirt texture alphas), and Santa/elf hats, bobble beanies and scarves (MeshKit meshes on the `head_JNT1` / `head1_neck` bones). Choice is seeded from synced appearance values, so co-op players see the same outfit. |
| `MeshKit.cs` | Procedural meshes (cone, frustum, cylinder, torus, sphere, box, star, combine) and colour textures. Used by the plugin and, as a copy in `Assets/Editor/`, by the holiday editor tool. |
| `UnityEditor/HolidayMapTools.cs` | Goes in `Assets/Editor/` with `MeshKit.cs`. **Embr → Holiday → Make First Ave Christmas**: copies RescueKilo to `Assets/FirstAveChristmas.unity`, warms the lighting and fog, snows/frosts outdoor materials (new textures and materials in `Assets/Holiday/`), adds falling snow (`SnowAbovePlayer`, particles die on roofs), Christmas trees with gift boxes beside couches, string lights on gutters and roof eaves, wreaths above doors, snowmen outside. Then saves, Check Map, builds `firstavechristmas` and copies it to the game. Writes `Builds/FirstAveChristmas_report.txt`. Re-running starts from a fresh copy. |
| `UnityEditor/HolidayPropHarvest.cs` | **Prop harvest** (trigger `Builds/run_harvest.txt`): cuts single props back out of the static-batched "Combined Mesh" assets of 15 Rescue scenes and saves them as prefabs in `Assets/Holiday/Props/` (Unity project only, never committed), with contact sheets in `Builds/Survey/props/`. **Facing survey** (`run_facing.txt`) writes `facing.json`: which side is each prop's back. |
| `UnityEditor/HolidayLodgeProps.cs` | Furnishes every lodge room from the harvested prop library (wall, free, on-surface, hanging and corner placement, with keep-clear checks and fallback spots). Used when the library exists; otherwise the home-made furniture in `HolidayLodge.cs` is used. |
| `UnityEditor/EmbrMapTools.cs` | Goes in the Unity project's `Assets/Editor/`. Menu items: **Embr → Bake Fire Grid**, **Embr → Check Map** (validates setup), **Embr → Build Map Bundles** (outputs to `Builds/Maps`). |
| `CustomMapsApi.cs` | Public API of Custom Rescue Maps for other mods (load a maps folder, add a district set with its own tablet button), and the Maps tab it adds to the mod menu. |
| `EmbrModMenu/` | **Embr Mod Menu** mod (`EmbrModMenu.csproj`, GUID com.embrmods.modmenu): `ModMenuPlugin.cs` (entry, config migration, Belt text), `MenuApi.cs` (tabs/HUD/toasts for other mods), `MapBounds.cs` (no map boundaries), `MeshKit.cs` (internal copy). |
| `L2EmbrSurf/` | **L2EmbrSurf** mod (`L2EmbrSurf.csproj`, GUID com.embrmods.l2embrsurf, needs Custom Rescue Maps): `SurfPlugin.cs` (entry, district set, HUD, no boundaries on surf maps, Surf tab), `Surf.cs`, `SurfMusic.cs` (custom music per map). |
| `EmbrModMenu/ModMenu.cs` | In-game mod menu (F1): IMGUI drawing, the first batch of options, overlays and the Harmony patches for movement, damage and passives. |
| `EmbrModMenu/ModMenuExtras.cs` | The second batch of 37 menu options (Player, World, Visual, Debug, Network, Maps). |
| `EmbrModMenu/RainbowFire.cs` | Rainbow colours for every flame: own pool of the rainbow floor-flame prefab, tinted wall and ceiling flames, redrawn volumetric gradient. |
| `EmbrModMenu/ModMenuFun.cs` | Third batch of menu options: the Fun tab (10 gadgets and trackers) and the Wacky tab (30 silly options). |
| `L2EmbrSurf/Surf.cs` | Surf movement (Source-style air acceleration, frictionless ramps steeper than 45 degrees) and the surf course rules: stage teleports, fall resets, timer, splits, personal best, launch pad. |
| `L2EmbrSurf/UnityEditor/SurfMapTools.cs` | **Embr → Surf → Make Surf Maps** (trigger `Builds/run_surf.txt`): builds the three L2EmbrSurf maps (SurfFirstAve over RescueKilo, SurfCanyon over RescueOscar, SurfSummit over RescueUniform), each with its course 150 m up and the stock level's fire removed, builds their bundles and copies them to the game. Report: `Builds/SurfMaps_report.txt`. |
| `EmbrModMenu/Belt.cs` | Finishes the unused belt gear slot and adds the Rescue Belt item. |

## Decisions
- **Unofficial modding** via BepInEx 5 (x64), because Embr has no mod support.
- **Replace an existing scene by name** rather than adding a new menu entry, to keep the first
  version simple. Adding a `LevelData` entry to `UIDataMgr.LevelBtnData` is a later option.
- **Start from a copy of a small stock rescue level** (RescueUniform) instead of building from
  scratch.
- **Delete `FireGridStartDataStorage`** in custom maps; rely on fire starters.
- **Scripts must compile into an assembly named `Scripts`** in the Unity project, or the game
  can't match the map's components.
- **Classic csproj**, because VS 2019 couldn't open the SDK-style project (no .NET SDK installed).
- **Third-party libraries that won't decompile cleanly are swapped for the game's original DLLs**
  (from `FireProject_Data\Managed`) rather than fixed by hand. Embr's own code (`Scripts`) stays as
  source so the editor tools can use it.
- **Disabling a source library without deleting it:** rename its asmdef (`<name>.Disabled`) and add
  `"defineConstraints": ["EMBR_NEVER_COMPILE"]`, then put the game's DLL in `Assets/Plugins/GameDlls/`.
  Claude can do this alone (no file deletion needed). Used for the AWS set.
- **Map bundles are built one scene at a time with an explicit `AssetBundleBuild` list.** The AssetRipper
  export keeps the game's own Addressables bundle names, so the plain `BuildAssetBundles(outDir, ...)`
  rebuilt ~16 game bundles (one 356 MB) and could have left shared assets out of the map bundle.
  `Build Map Bundles` now only builds scenes in the root of `Assets/` and copies them to the plugin.
- **Claude can run the Embr menu items** in Unity through computer use (background menu commands).
- **Claude can trigger recompiles** via the Unity menu Assets → Refresh (computer use, background).
  The Unity window itself can't be screenshotted in the background.
- **Compile errors are read from `Editor.log`**, which holds every Console message; no export needed.
- **Unity logs:** `%LOCALAPPDATA%\Unity\Editor\Editor.log` (Claude has read access to that folder).
- **Solo testing first**; co-op needs every player to have the same plugin and bundle.

## Milestones
- [x] 2026-12-09: Confirmed Embr is Mono, Unity 2019.4.41f1; listed its 37 scenes.
- [x] 2026-12-09: User installed BepInEx 5 and Unity 2019.4.41f1.
- [x] 2026-12-09: Decompiled Scripts.dll with dnSpy; mapped level loading, Mission and fire grid.
- [x] 2026-12-09: Wrote plugin + editor tools; switched csproj to classic format.
- [x] 2026-12-09: Plugin built in VS 2019 and loaded in game ("Embr Custom Maps loaded", `maps\` created, no errors).
- [x] 2026-12-09: Exported Embr with AssetRipper to `Documents\EmbrUnity\ExportedProject`; added to Unity Hub with 2019.4.41f1.
- [x] 2026-12-09: Opened the project in Unity, after a licensing block (editor exited with "No valid
      Unity Editor license found"; Hub was the Microsoft Store version). Resolved by the user.
- [x] 2026-12-09: **Project compiles with 0 errors** (Scripts.dll, Assembly-CSharp, firstpass, Editor).
- [x] Fix compile errors in the exported project. First pass (2026-12-09): ~400 unique errors, all
      in third-party libraries, none in `Scripts`:
      - Replaced with the game's original DLLs in `Assets/Plugins/GameDlls/`: Newtonsoft.Json,
        Rewired_Core (obfuscated, can't be decompiled cleanly), Rewired_Windows,
        System.Runtime.CompilerServices.Unsafe. **User must delete the matching source folders**
        under `Assets/Scripts/`.
      - Hand-fixed: `CinemachineBrain.DeepCamBFromBlend` (pattern variable used in loop),
        `PlayFabUnityHttp` (qualified `Ionic.Zlib.CompressionLevel`), Poly2Tri
        `PointGenerator`/`PolygonGenerator` (`System.Random`).
      - 2026-12-09: user deleted the four source folders (with Unity closed; deleting from inside
        the running editor didn't take). Second pass left 1 error: removed `[IsReadOnly]` from
        `Microsoft.Bcl.AsyncInterfaces` `ManualResetValueTaskSourceCore.RunContinuationsAsynchronously`.
      - Later passes: removed more `[IsReadOnly]` (AWSSDK.Core `JsonUnmarshallerContext`), fixed
        `catch (object)` / `?? throw obj` in AWSSDK.Core `PaginatedResponse` and
        `PaginatedResultKeyResponse`, removed `[DebuggerHidden]` on lambdas in three AWSSDK.S3 retry
        policies. Then `AWSSDK.CognitoIdentity` was never compiled by Unity, and the game's
        CognitoIdentity DLL needs the *signed* AWSSDK.Core, so the whole AWS set was switched to DLLs:
        AWSSDK.Core, .S3, .DynamoDBv2, .SecurityToken, .CognitoIdentity, Microsoft.Bcl.AsyncInterfaces,
        System.Threading.Tasks.Extensions (now in `Assets/Plugins/GameDlls/`).
      - Don't use File → Build in this project; it only produces "Error building Player" noise.
- [x] 2026-12-09: `EmbrMapTools.cs` added to `Assets/Editor/` (Embr menu works). RescueUniform saved as
      `Assets/MyFirstMap.unity`; **Check Map: no problems** (only the expected FireGridStartDataStorage warning).
- [x] 2026-12-09: First test bundle built by Claude via **Embr → Quick Test - Build MyFirstMap**: tall
      collider-less pillar `EmbrTestMarker` 6 m beside the player start, bundle `myfirstmap` (165 MB,
      `Dependencies: []`) copied to the plugin's `maps\` folder.
- [x] 2026-12-09: **Custom map loads in game** (Utica Ave → MyFirstMap, pillar visible). Visual problems:
      white sky, white ground, red/pink smoke. Cause: every custom `.shader` in the export is an AssetRipper
      placeholder (~1 KB). Plugin v0.1 only fixed shaders on scene renderers at load time, so it missed the
      skybox, effects spawned later (fire/smoke), and shaders the game hadn't loaded.
- [x] 2026-12-09: Plugin v0.2 tested: sky, ground, interiors and fire now correct (472 shaders swapped).
      Still wrong: smoke (red blobs; its real `Particles/Cloud` shader IS swapped in, so it's a **texture**
      issue, `_Mask`), wires plain white (`Embr/ElectricityWire` never loaded by the game; the placeholder
      returns white), electrified surfaces solid bright yellow, broken doors/windows grey and walk-through.
      Missing at 30 s: Decalicious/Unlit Decal, Embr/ElectricityWire, Embr/HologramSimple, Embr/WaterPool,
      GoldTool2, Particles/ExplosionNormalDissolve, Projector/Light.
- [x] 2026-12-09: Plugin v0.3 F9 dumps compared (RescueKilo vs MyFirstMap, in
      `BepInEx\EmbrMaterialDumps\`). Findings:
      - After playing RescueKilo first, **every** map material used a real game shader (wire shader included);
        only `Hidden/InternalErrorShader` was missing. So missing shaders = "game hasn't loaded them yet".
      - **Root cause of smoke/glow/glass/steam:** assigning `material.shader` resets the render queue to the
        shader's default. 16 materials lost their own queue, e.g. `FX_Smoke` 3000 → 2000 (transparent drawn as
        solid). Same texture (`FX_Smoke_3`) and keywords as the game, so textures are fine.
        Map textures are BC7 vs game DXT1/5 (import default); not a visual problem.
- [x] 2026-12-09: Plugin v0.4 tested: smoke, glow, glass etc. look right. `rawRenderQueue` does NOT exist in
      this Unity build; the fallback (keep the queue when it differs from the placeholder's) kept 32 and works.
      Electrified wires now black with yellow glowing segments (likely Embr's normal look). A yellow line also
      runs outside the house: probably the power line to the street; compare with stock Utica Ave to confirm
      (set `Replace =` empty in the plugin config to play the stock level).
- [x] Found: **no sound effects, menu music keeps playing** on the custom map. `AudioManager.LevelLoaded` does
      `levelSounds.FirstOrDefault(x => x.levelName.Contains(scene.name))` and dereferences it without a null
      check, so for "MyFirstMap" it throws before switching the mixer to the mission snapshot.
- [x] 2026-12-09: Plugin v0.5 tested: **sounds, ambience and music work** on the custom map.
- [x] Visual issues came back when going straight to Utica Ave (no stock level first): 7 shaders missing again
      (white wires, yellow electrified areas = `Embr/ElectricityWire`; red cloud over roof = `longSmoke`,
      `Particles/ExplosionNormalDissolve`).
- [x] Searched the game's Addressables bundles (`FireProject_Data\StreamingAssets\aa\StandaloneWindows64\`) with
      UnityPy: `maingame_assets_all.bundle` has ElectricityWire, HologramSimple, WaterPool, Projector/Light
      (HologramSimple also in `patch_assets_all.bundle`). **Not in any bundle:** Particles/ExplosionNormalDissolve,
      Decalicious/Unlit Decal, GoldTool2 (only in level .assets files).
- [x] 2026-12-09: Plugin v0.6 tested: no more flat-colour shapes, but wires and long smoke were **hidden** instead of
      fixed. Log: "Shaders from game bundles: +0". Cause: shaders in Addressables bundles are unnamed dependencies,
      so `LoadAllAssets<Shader>()` returns none.
- [x] 2026-12-09: **Plugin v0.7 works** (first build failed: `LanguageManager` is in namespace `Muse.Platforms`; fixed):
      - Loads one named prefab per missing shader from `maingame_assets_all.bundle` (found with UnityPy via the
        bundle's preload table): Cart.prefab → ElectricityWire, Power Outlet.prefab → Projector/Light,
        River.prefab → WaterPool, BoxCampaignDeliveryBox.prefab → HologramSimple. Loading a prefab asset doesn't
        instantiate it. Then harvests with `FindObjectsOfTypeAll<Shader>`.
      - Fallback for `Particles/ExplosionNormalDissolve` (long smoke; not in any bundle): Legacy
        "Particles/Alpha Blended" with `_Mask` → `_MainTex` (mask = grey shading in RGB, cloud shape in alpha),
        queue 3000. Decalicious decal and GoldTool2 stay hidden.
      - **Holiday District** (new `District.cs`): config section `[District]` Enabled/Id/Name/Maps/MapNames, up to 7
        maps (`MaxMaps`). Prefix on `UITabletMap.Awake` appends a `DistrictData`: copies the art of the district that
        holds the first map's stock level, removes its pins/locked pins, adds one pin per map at the template's pin
        positions. `LevelMetadata` per map = copy of the stock level's, renamed, unlocked, releaseReady.
        Patches: `LevelMetadata.FindByLevelName`, `LanguageManager.get_Item` (district name, map names, descriptions
        borrowed from the stock level). Audio uses the stock level via `CustomToStock`.
      - `Maps.Replace` default is now empty. **User's cfg edited by Claude: `Replace =` (empty), so Utica Ave is back
        to stock** and custom maps only appear in the Holiday District.
- [x] Decision (user, 2026-12-09): custom maps live in a new **Holiday District** with 7 map slots; focus on
      MyFirstMap first. Stock levels are not replaced unless `Replace` is set.
- [x] 2026-12-09 test results: Holiday District tab with "My First Map" pin starts MyFirstMap directly; job list
      shows Utica Ave's job types (Rescue, Salvage unlocked). Wires render (black, yellow when live), smoke is grey
      via the fallback, audio fine, Utica Ave is stock again. Bundle shaders +4. Only Decalicious decal and GoldTool2
      remain hidden. Existing progress (2/6, best $50) is from earlier runs under the replacement: stats were saved
      under the loaded scene "MyFirstMap".
- [x] Decision (user, 2026-12-09): first Holiday District map = **First Ave (RescueKilo, district 1) with a warm,
      cozy Christmas-day look**, shown as **"First Ave: Christmas"**; clients in ugly Christmas sweaters, scarves, hats.
      Scene `FirstAveChristmas`, bundle `firstavechristmas`. Replaces MyFirstMap in slot 1 (MyFirstMap bundle stays
      in `maps\` but is no longer on the tablet; the test pillar is gone because the new map is not based on it).
- [x] Plugin v0.8.0 (Holiday.cs, MeshKit.cs; config `[Holiday] Scenes/Sweaters/HatsAndScarves`; district defaults
      `FirstAveChristmas=RescueKilo`, `FirstAveChristmas=First Ave: Christmas`). User's cfg updated by Claude.
      Compile-checked with mcs against the game DLLs (and the editor scripts against UnityEditor stubs).
- [x] Approach: only add objects and swap materials, never move walls/floors/FireObjects, so RescueKilo's baked
      FireGridStartDataStorage stays valid (no rebake). Trees/snowmen get small capsule colliders, placed by raycasts
      away from doors/windows, win zones and the player start. Holiday assets live in `Assets/Holiday/`.
      Key facts: client head joint `head_JNT1` ~2.2 m, head top ~2.55 m, radius ~0.29 m, neck ~1.88 m (rest pose,
      RescueVictim4 scale 42); shirts `Top_1..9` are alpha-masked overlays in UV space; "Standard",
      "QuesoToonColor" and "Legacy Shaders/Particles/Alpha Blended" exist in the game.
- [x] 2026-12-09 test of First Ave: Christmas: map, snow, lights, sweaters and hats good. Bundle 424 MB. Report showed
      3 trees, 0 wreaths (above-door spot hits the ceiling), 1 snowman. Issues: scarf around the chin; trees not
      Embr-like and blocking (one in the kitchen doorway, one between chairs); yellow "rectangles" = live wire
      `PowerSetup (6)/PowerLine` (LineRenderer, Embr/ElectricityWire, width 0.1 x ~0.75) in the attic storage room.
- [x] Fixes (not yet rebuilt/tested): scarf at 1.80 m, R 0.152, flattened, tail on chest (body measured: neck
      1.80-1.88 m, half-width 0.12, chin juts forward from 1.9 m). Plugin `[Maps] WireWidthScale` (default 0.35) thins
      ElectricityWire lines on custom maps. Trees: low-poly faceted two-tone star-edged tiers, red pot, ornaments on
      tips, chunky star (MeshKit.Faceted/AddPineTier/AddFacetedFrustum/LowPolyBall/ChunkyStar); placed only in corners
      or against walls, >= 1.9 m from doorways (incl. hidden `*DoorCol` and `PortalOcclusion/Portals/Portal`),
      windows, Mission/Path* points and RandomRescuePlacement points, and away from rigidbody props. Wreaths now on
      the wall beside each door. Snowmen: wider search, allowed under tall trees, extra anchor in front of the house.
- [x] House addition built 2026-12-09 18:40 (bundle 424 MB, copied to the game), not yet play-tested: 2-storey wing with balcony(s), windows/doors, +3 clients, +2 bonus
      cash, 2-3 fire starters. Needs the layout first: run **Embr → Holiday → Survey First Ave** (HolidaySurvey.cs)
      which writes `Builds/Survey/slice_y*.png`, `top_heights.png`, `survey.json`; Claude reads them via the PC link.
      How the game does it (decompiled): clients = `RandomRescuePlacement` in RescueMission private lists
      `RandomVicPlacementA/B/C/D` (First Ave: A,B,C used); spawns the first `victimsToSpawn[players-1]` of a random
      list (First Ave [5,7,9,10], min to win [3,4,6,7], Easy x0.8). Plan: put 3 new points at the front of A/B/C and
      add 3 to victimsToSpawn, +1 to minRescueToWin. Upper-floor clients `isStatic`+`noNavMesh` (no navmesh there).
      Bonus cash = any PhysicsDestructible with bonusCash (copy `PileOfMoney`; NetworkedObject ids are assigned by
      the host at runtime, so scene copies are co-op safe). Fire: `Mission.fireStarters` (startAllFires = 1) +
      `fireStartPoints` (seed of the fire-grid flood fill through connected air). Walls burn via Terrain-layer
      colliders + `MaterialProperties.flammableMaterial`. Adding rooms means deleting FireGridStartDataStorage and
      re-running Bake Fire Grid (cells are FirePrefab children of FireGridManager; limit 25000, now ~19000).
      House shell meshes are statically batched (no per-piece bounds offline). Materials to reuse: Wallpaper_D_0x,
      Drywall_D_01, Hardwood Floor_D_02, Carpet_D_04, Wood_D_07 (ceiling), Roof_D_01 (snowy copy), Brick_D_01,
      7x5x1_DestructibleWall, Wood Door, Window_2.
      Survey result: house x 8..52, z -14..30, floors ~1/4/7/10/13, side wing x 8..14 (roof 10.5), porch x 29..52
      z -14..-26 (roof 6.6-7.6). Flat back yard at y 1 south of the house; house south wall z ~ -13.4 has basement
      windows Window_1 (6)/(7) at x 26/17, y 3.5. Exits: WinZone (1) (-4,-33) by the truck, WinZone (74,-28).
      `UnityEditor/HolidayWing.cs` (partial class of HolidayMapTools, step "House addition" right after lighting):
      wing x 15..28, z -13.45..-22, ground floor y 1 (den: copied couch/table/lamp, tree, stairs along the east wall
      as visual steps + invisible ramp), upper floor y 4.6 (slab with stairwell hole), partition x 21.6 with a door,
      ceiling slab y 8-8.2, snowy shed roof 10 -> 8.45 ("Wing Roof" gets string lights), south balcony x 22-27.4 and
      west balcony z -16..-19.9 (railings with blocking colliders, top rails named "... Gutter" for lights, posts).
      Walls/slabs: BoxPiece meshes with inside/outside materials, BoxCollider, Terrain layer (10 = SimulationCell
      .terrainLayerMask 1024) and a copy of the most common house-cube MaterialProperties. Doors (Wood Door) and
      windows (Group_Window/Window_1) are copies fitted into openings, with wood casings. Ground walls carry
      NavMeshObstacles (carve). Clients: 3 RandomRescuePlacement (static; upstairs ones noNavMesh) inserted first in
      lists A/B/C; victimsToSpawn +3 (-> 8,10,12,13), minRescueToWin +1 (-> 4,5,7,8). Cash: 2 copies of PileOfMoney.
      Fire: 2 FireStarters added to Mission.fireStarters; new cells flood-filled from 3 seeds inside the wing with the
      house's existing cells pre-loaded into fireObjectPositions (so the flood stops at them), capped at 5000, then
      ReconnectPass links them both ways; FireGridStartDataStorage removed (game lights all fire starters at load).
      No full re-bake (the editor physics shows few house walls, so a full flood could leak).
      First build leaked (>5000 cells): copied doors/windows are not solid to the cell raycasts. Fix: temporary
      Terrain-layer "FirePlug" boxes in every fitted opening during the flood (removed after). Result: +1008 wing
      cells, house keeps 18991. Note: plugged openings act as solid walls for the fire grid, so fire does not cross
      the wing's own doors/windows; it can still spread to the house through the house's basement windows.
      Lesson: the first attempt failed because only HolidayWing.cs was copied (CS0260 missing partial) and Unity
      silently ran the old compiled tool; always copy HolidayMapTools.cs + HolidayWing.cs together.
- [x] Attached wing REPLACED by a separate Christmas cottage + enclosed bridge (built 2026-12-09 19:41, bundle
      425 MB, copied to the game, not yet play-tested). User feedback on the wing: overlaps, poor placement, cash not
      hidden, clients in door sightlines; wanted a separate building reached by an enclosed bridge from a breakable
      3rd-storey back window into the new building's 2nd floor. Same file `UnityEditor/HolidayWing.cs`, step
      "Christmas cottage"; every Make starts from a fresh RescueKilo copy and deletes `Holiday_Wing_*`/`Holiday_Annex_*`
      meshes first.
      KEY LESSON - Embr scale is big: Wood Door 2 x 4 m, Bed 4 x 4 m, fridge 3.4 m, Window_1 1.3 x 3.2 m. Rooms need
      ~4.6 m clear height and furniture needs space; the first cottage (3.4 m storeys) dropped 9 pieces.
      Layout: cottage x 57.5..74.5, z 2..20 in the east yard (clear of mattresses x 57-67 z -3..-12), stone foundation,
      ground floor y 4.2, upper y 9.0, ceiling 13.8, gable roof ridge 17.4 along z, red board-and-batten siding
      (generated PNG on a toon material), white trim, chimney + fireplace (stockings, wreath, glow light).
      Ground: living room (tree, sofa, rug), kitchen, pantry with a shelf wall (client 1 behind it), long hall, stairs
      along the east wall rising south z 18.5 -> 9.5, closet under the landing (cash 1), front door to a porch with
      steps west, back door + stoop north. Upper: corridor z 6.6..9.4 from the bridge archway (west wall z 8),
      gift-wrapping room with a nook (client 3), bedroom + bathroom with a shower wall (client 2), study + closet
      (cash 2), craft room, 12 m south balcony over the porch (doors from gift room and study).
      Bridge: house window Zoe_Group/Group_Window/Window_1 (2) (x 50.5, z 8, sill 11.0, stays a normal breakable
      window) -> landing x 51.05..52.5 at y 11 -> 10 steps down to x 57.6 at y 9; sloped floor/ceiling/roof, convex
      MeshCollider side walls (siding out, wood in), fake windows, "Bridge Gutter" rails for lights, 4 posts.
      Furniture: copies placed against walls, tried at 100/85/70% size, rejected if inside a cottage wall or a
      keep-clear box (doorways 1.7 m each side, windows above the sill, clients, cash, fireplace, tree, other pieces).
      Last build: 19 of 24 placed (both desks hit the copied door colliders; lamp/study chair/bookshelf skipped).
      Fire: the game's wall test only sees a wall within +-0.4 m of a cell centre (FireObject.CheckAndSetWall rays
      span cell +-0.4), so walls between cell centres leak. Fix: after every DoGenerateStep, new cells outside the
      cottage/bridge volume are destroyed, their key stays in fireObjectPositions (null) so they are not re-made, and
      neighbouring cells get wallDirections on that side. Result: +2832 cells (908 dropped, 934 sides walled), house
      keeps 18991; linked to the house through the bridge window. 2 FireStarters (kitchen, craft room).
      Clients 8,10,12,13 / min 4,5,7,8 (unchanged rule). Wreaths fixed: hung on both faces of each door leaf
      (parented to it), size check widened for 4 m doors: 48 wreaths on 24 doors.
      Unity only runs the trigger when it reloads scripts while the editor is ticking; when it sits idle in the
      background the user has to click into the Unity window once.
- [x] Play-test feedback on the cottage (2026-12-09 19:52): bridge needed a crouch, a client spawned next to a fire
      starter, cottage looked small next to the other buildings, interior "only doors and windows"; scarves, wires
      and tree placement good (trees could be bigger). Fixes built 2026-12-09 20:23 (bundle 435 MB, not yet
      play-tested):
      - Bridge window: PhysicsProps/Nightstand + Vase under Window_1 (2) removed (standing on the nightstand, top
        11.41, left only 2.5 m of opening up to the frame at 13.92); a 0.5 m step added inside the house.
      - Fire starters: FireStarter.StartFire ignites every cell within 3 m; starters now in the games room and the
        attic playroom, >= 20 m from every client (the report warns if any starter is < 12 m from a client).
      - Replaced the cottage with a three-storey modern house: x 57.5..79.5, z 2..20 (lot fence at x 87.2, ground
        too high north of z 20), floors y 4.2 / 9.0 / 13.8, ceiling 18.6, gable roof ridge along x at 22.8, corner
        and band boards, round gable windows. U-shaped stair core x 66..70.6, z 9.3..16.3 (12-step flights,
        half landings at z 13.6..16.15, newel wall x 68.3). Upper floors have a corridor z 6.8..9.3 lined up with
        the bridge. Ground: open-plan living/kitchen/dining, walk-in pantry, office + closet, games room, laundry,
        porch (steps east), back door. 2nd: bedroom, bathroom (tub), kids room, master + ensuite (frosted shower
        wall) + walk-in, craft room, 20 m balcony. 3rd: gift-wrapping room + nook, bathroom, study + closet, guest
        room + storage, attic playroom.
      - Closet doors: prefab "Closet Door_2" (4 x 4 m, Destructible like Wood Door but no hinge: breakable, not
        openable) for the pantry, office/study closets and walk-in (0.85 scale). Prefabs load from
        Assets/Prefabs/Networked Resources/Props/{Static,Physics}/ (Couch_12/15, Kitchen Island_3, Kitchen Bench,
        Piano_1, Bookshelf_2/4, Wardrobe_2, TV Cabinet, TV_2, Medium/Small Plant_1).
      - Clients: walk-in pantry (behind closet doors), ensuite (behind the shower wall), 3rd-floor gift-room nook.
        Cash: office closet, study closet. Fire cells +5622 (house total 24613, under the 25000 limit).
      - Trees in the original house now 2.2-3.0 m (were 1.7-2.1); 60 wreaths.
      Furniture: 35 of 48 placed; left out: coffee table, kitchen island, piano, games sofa, bed-2 dresser, master
      wardrobe, ensuite toilet + sink, bath-3 toilet + sink, two boxes, attic fan (keep-clear zones too wide in the
      small bathrooms; to fix next round).
- [x] Interior polish after the 20:32 play-test screenshots (bridge, fire starters, size and closet doors confirmed
      working). Built 2026-12-09 20:40: ceilings + landing undersides use `Holiday_Ceiling` (Standard shader, soft
      emission) because Embr's toon shader leaves down-facing faces black without baked light; physics LargeBoxes
      replaced by static procedural crates (one had spawned on a wall, another tipped over); shower = tiled lower
      wall + frosted glass in a chrome frame to the ceiling, tray, shower head; porcelain made toon (was blown out);
      walk-in closet gets clothes rails, shelves and gift boxes; RenderBounds ignores effect meshes and renderers
      > 6.5 m.
      Found: First Ave's toilets/sinks (OtherModels/Toilet*, Sink*) are statically batched ("Combined Mesh"), so a
      copy reports the merged block's size and lands wrong; Embr has no toilet/sink prefab. Next build (queued):
      procedural Toilet() and Vanity() (basin, tap, mirror) in all three bathrooms; FindSrc skips batched sources;
      Coffee Table_3 and Dresser_2 prefabs; piano, games sofa, TV cabinet, bedroom dresser, master wardrobe moved.
      Built 2026-12-09 20:55 (436 MB): all three bathrooms now have toilets + vanities; 27 of 33 pieces placed.
      Still open: fridge and kitchen cabinets are batched too (now skipped, kitchen has only the island and
      table); piano, games sofa and TV cabinet don't fit the games room - needs prefab/procedural kitchen units
      and a games-room re-layout.
      Follow-up (2026-12-10): procedural kitchen (KitchenUnits/CounterRun: steel fridge, sage base cabinets with
      worktop, sink under the north window, stove + hood on the core wall, wall cupboards); games room re-laid
      (sofa on the west wall facing a TV cabinet on the east wall, rug, fire starter moved to (74.6, 5.0, 13.6));
      the piano moved to the 2nd-floor craft room (now a music/craft room) against its east wall.
- [x] GitHub-ready (2026-12-09): `.gitignore` (bin/obj/.vs and anything exported from the game), README for
      contributors, example config in `config/`, `EmbrDir` overridable with /p:EmbrDir=... Never commit the
      AssetRipper export, decompiled Scripts, scenes/prefabs/materials/textures or built bundles (game assets).
- [x] Builds can now be started from outside Unity: `Assets/Editor/HolidayAutoRun.cs` runs Make First Ave Christmas
      once when `Builds/run_make.txt` exists at script reload (Claude writes the trigger + scripts via the PC link,
      Unity auto-recompiles). Unity menus can be listed but not pressed through computer use.
- [ ] Play-test the cottage: bridge window, stairs, clients, cash, fire spread, wire thickness, scarf, trees.
- [ ] Remaining 6 Holiday District slots.
- [ ] Real layout changes: delete FireGridStartDataStorage, Bake Fire Grid, Check Map.
- [ ] Build bundle, drop in `maps\`, load it in game via RescueUniform (solo).
- [ ] Build an original layout.
- [ ] Later: own menu entry, co-op testing.

## Custom district (investigated 2026-12-09, not built yet)
Goal: a new district on the lobby tablet's map holding custom maps, instead of replacing stock levels.

How the game does it (decompiled code):
- Level select = `UITabletMap` (prefab grp_MapNew). Private serialized `DistrictData[] districtData`; each has
  `districtMap` (GameObject with the map art and pins), `mapContainerPosition`, `districtName`,
  `levels` (`UITabletMap.LevelData` = `LevelMetadata metadata` + `UIMapLevelMarker levelMarker`), `lockedPins`.
  `Awake` wires every marker; `Activate` fills the district tab bar (`UISelectionBar`) with districts that have a
  `releaseReady` level. `LevelBtnDescription` is obsolete (kept only for save upgrades).
- `LevelMetadata` (ScriptableObject): sceneName, levelPortrait, missionTypes, unlock rules (beatenLevelsRequired,
  levelsToBeat, starsToUnlock...), releaseReady. Looked up with `Resources.Load<LevelMetadata>(name)` in
  `LevelMetadata.FindByLevelName`.
- Starting a job: `UITabletMapMissionDetail.StartMission` sets `UIDataMgr.SceneName = level.sceneName`, then solo
  `StartSoloGame(sceneName)` / lobby `PromptChooseLoadoutFromLobby` → `LoadScene(sceneName)`. So a custom scene
  name goes straight to our bundle; no replacement needed.
- Text: `LanguageManager[key]` with keys `s_DistrictData_<district>`, `s_LevelData_LevelName_<scene>`,
  `s_LevelData_Description_<scene>`.

Plan (all in the plugin, no game files changed):
1. Create `LevelMetadata` per custom map at runtime (`ScriptableObject.CreateInstance`), name = sceneName = map,
   missionTypes = Rescue, releaseReady = true, no unlock requirements, portrait sprite.
2. Harmony: `LevelMetadata.FindByLevelName` returns ours; `LanguageManager.get_Item` returns our texts.
3. Harmony prefix on `UITabletMap.Awake`: append a `DistrictData` (clone an existing district's map object and
   one marker as placeholder art, move pins, new name/position) so `Awake` wires it like the others.
4. Audio: per-map "sounds like" stock level (generalise `CustomToStock` from config).
Risks: progress for custom maps is saved under their scene name in the player's save (back up the save first);
other code may look levels up by name (results screen, Steam stats/achievements); co-op needs everyone to have
the plugin and bundle.

## Open questions / risks
- Whether the shader fix finds the game's shaders at load time (untested).
- How cleanly AssetRipper's decompiled scripts compile.
- Networked objects in custom scenes under co-op.

## Round: Log lodge remake (2026-12-10)

The old First Ave house is gone. The map is now a warm, modern log lodge with a Christmas theme. Everything is built by `UnityEditor/HolidayLodge.cs` (`BuildLodge`), which runs as the "Log lodge" step of Make First Ave Christmas. `HolidayWing.cs` is now an empty stub and can be deleted. AddTrees and AddSnowmen are no longer Make steps: the lodge places its own tree and snowmen, so nothing spawns against windows or doors.

**Survey (`HolidayLodgeSurvey.cs`, trigger `Builds/run_survey.txt`).** Writes roots, colliders, the mission setup, ground heights and difficulty data for the stock maps to `Builds/Survey/lodge/`. Key finding: the old house's collision lives in `//Bake Originals//Level_Standard` (shell) and `Level_Toon` (furnishings). Yard and town live in Yard_Toon, BG_Toon and BG_Standard, which are kept.

**Removal (`RemoveOldHouse`).** Deletes the house groups and the house parts of `//Bake Originals//`, OtherModels except Fences, and Sealer except `Sealer (1)`. Also removes LevelRandomizer and the gas/power/safe/tutorial objects, the old Random AI, FireStarters, the FireGrid data and every FireObject, and clears occlusion data. `ClearFootprints` removes yard dressing (trees, fences, lights and so on) that overlaps the new buildings. `PatchGround` adds collider-only ground patches where the house used to be.

**Lodge (x 10..46, z −4..22).**
- **Floors:** 5.0 (main), 9.8 (second), 14.6 (third), 19.4 (loft); ridge at 28.4.
- **Main floor:** foyer, two-storey great room with a glass wall and a stone fireplace, a 6 m tree, kitchen and pantry, library, powder room, games room and coat closet.
- **Second floor:** gallery over the great room, primary suite with walk-in closet and ensuite, bedroom 2, kids' room, bath 2 and linen closet.
- **Third floor:** three guest rooms, office, media room, gift nook, bath and storage.
- **Loft:** lounge and loft closet.
- **Stairs:** a grand stair from the main floor to the second, plus a U-shaped core stair that reaches every floor.

**Yard.**
- **West porch:** woodpile and sled.
- **South deck:** 40 m long, with a hot tub and pergola, and stairs down to the fire pit with log benches.
- **Garage/workshop** (x 56..70, z 10..24): snowmobile and workbench, plus one cash pile.
- **Frozen pond** at (30, 37): dock, hockey goal and pines.
- **Snowmen:** three.

**Difficulty (stock First Ave was victims 5/7/9/10, win 3/4/6/7).**
- Victims to spawn: 6/8/10/12 by player count; minimum to rescue: 4/5/7/8.
- 18 hiding spots in lists A, B and C (12 each).
- 3 fire starters, all 8 m or more from any client spot.
- 4 cash piles.

**First build.**
- Took 395 s; the bundle is 397 MB.
- 16008 fire cells from 261 seeds.
- 33 of 38 furniture pieces placed. Left out: armchair 2, dining table, games sofa, office shelf and media TV.

## Round: Lodge fixes, forest and mountains (2026-12-10, later)

**Loading-screen hang.** RescueKilo's LevelRandomizer survived in the custom scene. EmbrGameManager.DoLoadScene calls LoadRoomRandomization with no try/catch, so the exception stopped the load coroutine. Two fixes:
- The plugin has a Harmony Finalizer on `EmbrGameManager.LoadRoomRandomization` that swallows the exception for custom scenes.
- RemoveOldHouse strips every LevelRandomizer component.

**Plugin build.** Always compile against the game's own `mscorlib.dll`, `System.dll` and `System.Core.dll` (`-nostdlib`). A build against a newer mscorlib bound `string.Split(char)` to `Split(char, StringSplitOptions)`, which Embr's runtime lacks, and the plugin crashed on load. As a result, the Holiday District never appeared. The code now uses `Split(new[] { ',' })`.

**New file `UnityEditor/HolidayLodgeYard.cs`:**
- **PatchGround:** finds holes left by the old house's ground and sealers with a 1 m raycast grid, checking for a rendered surface near the surveyed slope. Covers them with one snowy mesh that has a MeshCollider. First run: 759 m2 of holes.
- **ReplaceBackdrop:** in `//Bake Originals//` BG_* and Yard_*, it deletes the following:
  - every tree, hedge and flower bed (their spots are kept);
  - cars and street lights;
  - anything named like a building, at any size;
  - anything taller than 1.2 m outside the play area (x −22..90, z −56..50).
  The big town houses are 50–70 m meshes, so they need the name rule.
- **PlantForest:**
  - in-yard evergreens on the old spots, avoiding footprints, the spawn, vehicles, zones and the lodge; one in four gets bulbs and a star;
  - a spaced forest outside: an 11 m jittered grid out to 90 m, at least 7 m apart, merged into a few meshes with no colliders;
  - 23 faceted mountains 260–370 m out with snow caps.
- **FloatCheck:** reports our props hanging more than 0.3 m in the air. It removes foreign leftovers only inside the old house area, and skips zone markers and arrows.

**Doors and windows.**
- Interior doors (doorSrc, not exterior) are now open doorways with trim (`Doorway`). Closets keep Closet Door_2.
- Windows use the frameless `Props/Static/Windows/BreakGlass (1)` prefab, with no casing or mullions, so a broken window is a clear gap.

**Other.** Asphalt frost is now 0.6. The walk-in closet shelf has a collider.

**Build 6:35.** 367 s; 352 forest pines in 4 meshes; 13 yard evergreens; 16008 fire cells. Only 1 false floating report, a stacked present. Still left out: 5 furniture pieces (armchair 2, dining table, games sofa, office shelf, media TV).

## Round: Detail pass (2026-12-10)

**New file `UnityEditor/HolidayLodgeDetails.cs`.** `DetailPass()` runs after FurnishLodge. All items are decoration with no collider, except the nightstands. They are merged per material into a few "Details" meshes, and their bulbs are flushed separately.
- **Stair core, on every landing:** wall handrails on brass brackets, a garland with bulbs, stringer boards, two pictures, and a sconce with a point light (range 6).
- **Wall pieces** (pictures, antlers, dartboard, clock, towel rails, coat hooks) go through `WallSpot`. It casts at the wall and requires a plain stretch of a tall, thin lodge wall with nothing in front, so pieces never land on doors, windows, shelves or cupboards. Pieces that fail are skipped.
- **Bedrooms:** the head wall is the nearest wall to the bed centre. Each bed gets nightstands (with lamp and books) where the space is free, a picture above the headboard, and a blanket over the foot. The mattress top is found by raycast.
- **Elsewhere:**
  - kitchen props, pantry shelves with jars, and a mantel garland with candles plus a log basket;
  - a sill and electric candle in every lodge window (sill only for garage windows);
  - runner rugs, doormats, and office, gift-room, kids', media and loft props.

## Round: Prop library, video review fixes (2026-12-10)

- **Prop library.** The harvester got 923 props out of the stock levels' combined meshes. It moves the vertices back to local space and makes meshes readable in memory. The facing survey tells placement which way each prop's back points.
  - `HolidayLodgeProps.cs` furnishes the kitchen (corner kitchen, fridge, stove, counter clutter), the dining area, bathrooms, bedrooms, the dorm, the office, the media room, the loft and the garage. In the 10:22 build it placed 180 props and skipped 9.
  - Props that miss their spot can try other spots (`PutFreeAny`), and dining chairs try four offsets.
- **Closets.** Closets use pairs of the white louvered bifold leaves (`Closet Door_1_01`/`_04`) instead of the stretched `Closet Door_2`. The linen and storage closets are 1.8 m wide and centred at x 44.3, so 0.75 m of wall separates the stair casing from the closet frame.
- **Stair core.** Each floor now has a cased opening, 3.9 m high, out of the core at z 12, with a header wall above it.
- **Door casings** are an upside-down U: two jambs from the floor plus a head, with nothing on the floor.
- **Z-fighting.** Interior partitions now stop 2 cm under the floor above, inside the slab (`InsetTop`). Their top faces used to sit exactly level with the floor above and flicker.
- **Fire leaks.** Fire-cell centres moved to x .8, z .75, at least 10 cm from any wall face. At .1 they landed on wall faces, the game's wall raycasts missed, and fire crossed walls.
- **Known:** one gift box in the gift room floats 0.5 m above the floor.

## Round: Secret room and mod menu (2026-12-11)

- **Secret room (HolidayLodgeSecret.cs).** The second-floor strip east of the stairs is now three rooms: the linen closet (z 12–15), a secret room behind a breakable `Destructible Wall_2_1` panel (z 15–18.5), and a vault behind a `PowerDoor` (z 18.5–21.5) that holds one bonus-cash pile.
  - A `LightSwitch` in the secret room, on at the start, powers a live `Power Outlet` in the upstairs hall. Its wire runs through small holes above the closet door and above the panel; that wire is the clue.
  - The same switch feeds a `Wire Break Source` hanging from the secret room ceiling. The `Wire Break Reciever` is 2.2 m away along z, one fire-cell column further, and it gates the power door. Spraying water on the gap opens the vault for as long as the cells stay wet.
  - `Prefab()` now also searches `Props/Static/BreakableWalls`.
  - Fire-start markers are never placed in the secret area.
- **Windows.** Wall pieces use world-space UVs, so logs line up around openings. Window openings are lined with flush timber boards.
- **Wire survey (HolidayWireSurvey.cs, trigger `Builds/run_wires.txt`).** Dumps every switch, source, receiver, line, power door and breakable wall in the Rescue scenes to `Builds/Survey/wires/wires.txt`.
- **Mod menu (ModMenu.cs, plugin 0.9.0).** Opens with F1. It is drawn with IMGUI in the tablet's colours and has five tabs. Settings are under `[ModMenu]` in `com.embrmods.custommaps.cfg`.
  - **Player:** air control, move speed, jump height and carry speed, via a postfix on `HeldEquipmentController.GetPassiveModMultiplier` for the local player. Jump fatigue on/off plus build-up and recovery scaling, via a patch on `RigidbodyFirstPersonController.HandleJumpStall`. Infinite water, no damage (`_debugInvincible` plus health top-up), fly/noclip (a `FixedUpdate` prefix) and double jump (`HasPassiveMod`).
  - **World:** start fire at crosshair, put out all fires, clear smoke, fire spread (`baseFireMultiplier`), freeze fire (skips `FireGridManager.UpdateHeat`), rainbow fire, sun hour, snowfall, and lamp brightness.
  - **Maps:** the district maps and their status, plus buttons to open the maps folder, the config and the log. Switching maps from the menu is not supported.
  - **Debug:** FPS and position readouts, fire-cell and wiring overlays drawn with GL lines, teleport (spawn plus the lodge rooms), and a readout of the nearest cell.
  - **Network:** a peer table with ping, direct or relay, and KB/s (from `GameManager.serverData.peers` / `clientData.peer`), the direct-connection time (`forcePhotonThreshold`, default 3 s), and a cross-play note. Cross-play is built into the game (`PlatformCrossPlayUtil`, the CrossPlay setting).
  - Host-only (solo counts as host): infinite water, no damage, fly, teleport, and the World fire actions and spread.
- **Jump fatigue, from the game code.** `jumpStallTimer` grows by 1 per second in the air (times 2 − the REDUCEJUMPSLOWDOWN multiplier) and shrinks by 1.5 per second on the ground, clamped to 0–3. Above 0.8, a landing cuts horizontal speed to 40%, and walk speed and jump force are divided by max(1, timer × 1.5). The LowGravity and MicroGravity mutators disable it.
- **The ??? gear slot.** It is `ItemMetadata.ItemType.Other`. `InventoryContainer` has no field for it, `Equip` and `GetItemByItemType` refuse it, the shop has no category for it, and no item uses it. It was never finished; the character shader's `_ShoesTex` suggests footwear.
- **Belt slot and Rescue Belt (Belt.cs, plugin 0.10.0).**
  - **The slot.** The loadout's caution-tape gear slot is `btn_Loadout_Belt` (ItemType.Other) in DummyMenu3. The plugin finishes it:
    - Equip, Unequip and GetItemByItemType handle Other. Which loadouts wear the belt is stored in `[Belt] OffInLoadouts`.
    - Other is mapped to the Gear category in the equip list, and the list's title is "Belt".
    - The caution-tape child `Image` is hidden.
  - **The item.** The Rescue Belt is created at runtime and added to `ProgressionData.items`. It is removed around `SaveAllData`, so the save file never contains it. It is owned by default and worn in every loadout by default.
  - **What it does.** Picking up a client (`EmbrPlayer.PickupRescueObject`) or bonus cash, gold or diamonds (`HandlePhysicsPickup`) drops the item after 0.35 s and moves it:
    - a client goes into its `rescueBoxes`; `RescueVictim.LateUpdate` then rescues it;
    - bonus cash goes into the `RescueZone` trigger, which calls `RegisterRescuedObject`;
    - on a map without a rescue zone, either goes back to where you started.
  - Host only, because rescues are decided by the server.

## Round: Rainbow fire everywhere, 37 more menu options (2026-12-11, plugin 0.11.0)

- **Why rainbow fire only half worked.** `FireGridManager.SetFireType` swaps only `fireParticleSystem` (a prefab that burning cells no longer use) and the volumetric `incandescence` gradient. It never redraws the gradient texture (`UpdateIncandescenceRampTexture`). Burning cells take flames from `ObjectPoolManager`'s floor, wall and ceiling pools (`FireObject.GetFireFXFromPool` picks one from the cell's wall directions). The rainbow pool (`rainbowFireParticleSystemPool`) is declared but never filled, and `GetRainBowFireFX` is never called.
- **RainbowFire.cs.** With Rainbow fire on:
  - floor flames come from the mod's own pool of the game's `rainbowParticleSystem` prefab (postfix on `GetFireFXFromPool`, prefix on `ReturnFireFXToPool`, pool type 77 marks ours);
  - wall and ceiling pool flames keep their shapes but get a random rainbow start colour (orange tint taken out of colour-over-lifetime);
  - every `VolumetricFlameEffect` gets `rainbowIncandescence` and its ramp textures are redrawn.
  - Flames already burning are swapped when the setting changes; turning it off restores everything.
- **Menu.** Content now scrolls (orange scrollbar on a copied skin). New **Visual** tab, so six tabs.
  - **Player (+11):** sprint speed (`RunMultiplier`), ladder climb (LADDERCLIMBSPEED), heavy-object carry (PHYSICSCARRYSPEED, also forces `HasPassiveMod`), personal gravity (extra force), health regen, infinite air jumps (`DoubleJumpUsed` reset), hold clients when falling (HOLDCLIENTSFALL), separate damage sliders for fire, falls, electricity, gas, explosions and flying objects (multipliers on the matching REDUCEDAMAGE* passives, the INITIAL ones included), an All damage slider on top (prefix on the `EmbrPlayer.Health` setter scaling any drop), and tips (INCREASETIPS).
  - **World (+8):** explosion at crosshair (`FireGridManager.Explode`, radius 5), soak everything (wetness to each material's `waterCapacity`), cut / restore power (`Switch.Flip`, master switches skipped so no achievement fires), heat decay (`temperatureDecayRate`), smoke (`fireSmokeGeneration`), world gravity (`Physics.gravity`), game speed (solo only, `timeScale` and `fixedDeltaTime`), random fires every 30 s.
  - **Visual (+8):** custom field of view (on/off + slider), hide HUD (screen-space canvases), fullbright (flat ambient), no fog, crosshair, speedometer, screenshot to `Embr/Screenshots`.
  - **Debug (+6):** clients and bonus cash through walls (GL boxes plus distance labels), bring all waiting clients to you, rescue everything (uses the Belt's targets), heal clients, copy position.
  - **Network (+3):** ping on screen, network tick (LiteNetLib `UpdateTime`, default 15 ms), drop players after (`DisconnectTimeout`, default 5 s). LiteNetLib's latency and packet-loss simulation is compiled out of this build, so it was not offered.
  - **Maps (+1):** this map's clients, bonus cash, burning cells and switches.
  - Host only (solo counts): regen, infinite jumps, damage and tips, all World options, client and cash options. Game speed is solo only.
- Passive call sites checked in the IL: SECONDCHANCE, INCREASEDHEAL, INTEGRATEDAC, FLAMERUNNING, PASSIVEHEALPERCENT and THROWSTRENGTH are never read by the game, so they were not used.

## Round: Fun and Wacky tabs (2026-12-11, plugin 0.12.0)

- **Fun tab (10).** Jetpack (hold Space in the air, fuel bar), grappling hook (G), telekinesis (T grabs a loose rigidbody from 30 m, T throws), flamethrower (hold V, ignites fuelled cells where you look), bullet time (hold B, 30% speed for 4 s, solo only, multiplied with the Game speed slider), the floor is lava, speedrun timer with a split per rescue, live stats panel, breadcrumb trail (GL lines, length slider), waypoint (F5 save, F6 return). Keys are config entries.
- **Wacky tab (30).** Client head size (scales `head_JNT1`), your size, googly eyes / clown noses / party hats (MeshKit parts on the head bone with the client's own toon material, built while the client stands upright), disco lights, rainbow trail (TrailRenderer), rescue confetti and fireworks (procedural particle bursts), client chatter bubbles, announcer, honk on jump / boing on landing / firework pops (AudioClips synthesised at runtime), bouncy boots, rainbow hose, night vision, flame size (scales pooled flame roots, scaling mode Hierarchy), upside-down and wobbly camera and barrel roll (applied in `Camera.onPreCull`, undone in `onPostRender`, so game code never sees the rotation), zero-g objects, rubber world and ice rink (one shared PhysicMaterial swapped onto colliders, originals restored), junk magnet, force push (Y), earthquake, sideways gravity (35 degrees, combined with World gravity), spinning, helium and duckling clients.
- Host only: everything that moves objects, clients or you (gadgets, physics chaos, clients, your size, lava). Looks and sounds are local and work anywhere.

## Round: First Ave: Surf (2026-12-11, plugin 0.13.0)

- **What surf is.** A Counter-Strike community mode: long triangular ramps whose faces are too steep to stand on (Source treats a surface with normal.y below 0.7 as not ground), so players slide on them with no friction while gravity pulls them along. High `sv_airaccelerate` (150 on most surf servers, 800 for easy) lets players steer and gain speed in the air by holding A or D while turning the mouse the same way. Courses are split into stages with start and end zones, a timer and teleports back to the stage start when you fall.
- **Surf movement (Surf.cs).** In surf maps, or anywhere with the menu switch, the plugin skips `RigidbodyFirstPersonController.FixedUpdate` (same prefix as fly) whenever you are in the air or on a slope steeper than 45 degrees, and runs Source's air move instead:
  - wish direction from WASD and the camera's yaw;
  - `AirAccelerate`: adds speed along the wish direction only up to a cap of 0.96 m/s (Source: 30 of 250 u/s, scaled to an 8 m/s wish speed), at `airaccel x 8 x dt` per tick;
  - on a ramp face, the velocity component into the face is removed, so gravity slides you along it; the capsule gets a frictionless material while surfing;
  - speed limit (default 60 m/s). On flat ground Embr's own movement runs. No fall damage on surf maps.
  - Settings `[Surf]`: SurfMovementEverywhere, AirAccelerate (150), MaxVelocity (0 = no limit; was MaxSpeed 60 before 1.0.2), RestartCourseKey (F7), RestartStageKey (F8), PersonalBests. In the menu: Fun tab, Surf section.
- **The course (SurfMapTools.cs).** First Ave with the house, clients, fire and rescue zone untouched; five Tier 1 stages side by side 150 m up (Warm-up, Zigzag, Curve, Long drop, Finale), each its own colour. Ramps are 18 m wide and 14 m tall (faces 57 degrees), built as triangular prisms swept along straight lines and arcs, with frictionless mesh colliders on the terrain layer. Start platforms 12 x 12 m; end platforms 28 x 30 m in gold with an arch.
- **Rules (Surf.cs).** Three seconds after you spawn you are sent to stage 1. The clock starts when you leave the start platform. Each end zone records a split and moves you to the next stage; falling below a stage's floor puts you back at its start. Finishing shows your time and personal best and drops you back at the spawn to do the rescue job; a glowing launch pad in front of the spawn starts another run. HUD: stage, time, PB, splits, speed in u/s and m/s.
- **District.** `SurfFirstAve=RescueKilo` ("First Ave: Surf") is in the default map list; existing configs get it added automatically once the bundle is in the maps folder.

## Round: L2EmbrSurf districts (2026-12-11, plugin 0.14.0)

- **L2EmbrSurf button.** A postfix on `UITabletMainMenu.Awake` copies the Play button, labels it L2EmbrSurf (`LocalizedTextComponent.textKey` = `s_L2EmbrSurf_Button`), adds it to `allButtons` for pad navigation, and places it after Play (under the lowest button of that column when the menu has no layout group). Play now sets `District.SurfMode = false` before `EnterMenuMap`, the new button sets it to true.
- **Separate district sets.** `District.cs` holds any number of districts (`District.Def`), each flagged main or surf. All are added to `UITabletMap.districtData` before Awake so their pins are wired; a prefix on `UITabletMap.Activate` swaps the array to just the requested set (and hides the other set's map art), so the tab bar only shows that set. Config `[L2EmbrSurf]`: Enabled, ButtonLabel, Districts (`Id|Name|Scene=Stock,...;...`), MapNames. Surf maps only get a pin once their bundle is installed.
  - Surf Valley: Skyline (SurfFirstAve, Tier 1), Canyon Run (SurfCanyon, Tier 2). Surf Summit: Summit (SurfSummit, Tier 3).
- **No fire on surf maps.** The editor removes fire starters, fire start points and the precalculated fire start; the plugin also skips `FireGridManager.UpdateHeat` and douses every cell once a second while a surf course is loaded.
- **Finishing wins the job.** Four seconds after the host finishes, `Mission.Instance.CheatVictory = true`; `FireGameplayManager.MissionUpdate` then runs the game's normal victory (tablet, summary). Setting `[Surf] EndJobOnFinish`.
- **Controller support.** Surf steering reads the game's own Rewired move axes (`MovementX`, `MovementY` on `RigidbodyFirstPersonController.controller`), so keyboard and controller bindings both work.
- **Surf gravity** slider (`[Surf] SurfGravity`, percent while surfing). Surf movement is never active in the lobby.
- **Review fixes.** Surf state resets on scene load; "SPEEDY BOI!" no longer fires while surfing; the Maps tab shows each map's district; surf maps get their own tablet descriptions.

## Round: three mods, no map boundaries (2026-12-11)

- **Split.** One solution, three BepInEx plugins, each in its own folder under `BepInEx/plugins`:
  - **Embr Mod Menu** (`EmbrModMenu/`, `EmbrModMenu.dll`): the F1 menu, rainbow fire, Rescue Belt, no map boundaries. Works alone. Public `MenuApi`: `AddTab`, `AddHud`, `Notify`, `IsHost`, `MenuOpen`, `Close`, UI helpers, `MapName`, `Surfing`.
  - **Embr Custom Rescue Maps** (repo root, `EmbrCustomMaps.dll`, same GUID as before so its config and maps folder stay): bundle loading, scene swaps, shader fixes, districts and tablet, holiday outfits. Soft-depends on the mod menu (adds the Maps tab). Public `CustomMapsApi`: `LoadBundlesFrom`, `AddDistrictSet`, `IsInstalled`, `MapName`. District sets are generic now (`District.AddSet`, one tablet button per set).
  - **L2EmbrSurf** (`L2EmbrSurf/`, `L2EmbrSurf.dll`): surf movement, courses, its district set and button, its own HUD and toasts. Hard-depends on Custom Rescue Maps, soft on the mod menu (adds a Surf tab). Surf bundles go to `BepInEx/plugins/L2EmbrSurf/maps` (the editor deletes old copies from the Custom Maps folder; both folders are loaded).
  - Each mod patches what it needs on its own (surf has its own `RigidbodyFirstPersonController.FixedUpdate` prefix and stands aside while flying, i.e. when gravity is off; Belt has its own text patch).
  - Config: `com.embrmods.modmenu.cfg` ([ModMenu], [Belt]) and `com.embrmods.l2embrsurf.cfg` ([Surf], [L2EmbrSurf]) are created from the old `com.embrmods.custommaps.cfg` sections the first time.
- **Map boundaries (from the stock scenes).** "Level Bounds"/"LevelBounds" hold invisible mesh-collider walls and `OutOfBoundsTeleport` triggers (TeleportRespawn*, SpawnReset*) that send you to `Mission.GetSpawnPoint`; RescueKilo also has an "Invisible Wall" box; `KillPit` triggers hurt and respawn. Removal turns off the wall colliders (found by name) and skips both triggers' `OnTriggerEnter`.
  - Always on in surf maps (L2EmbrSurf); a "No map boundaries" switch in the mod menu's World tab for any map (host), with a safety net 300 m below the spawn.
- The three surf maps were built (Builds/SurfMaps_report.txt): Skyline 413 MB, Canyon Run 170 MB, Summit 165 MB.

## Round: custom music on surf maps (2026-12-11)

- **SurfMusic.cs (L2EmbrSurf).** Tracks are Ogg Vorbis files in `BepInEx/plugins/L2EmbrSurf/music`, assigned in `[Music] Tracks` (`Scene=file.ogg|Title`). Default: Skyline (SurfFirstAve) plays `song1.ogg` ("Low Rider"), Canyon Run (SurfCanyon) plays `song2.ogg` ("Song 2"). The user's mp3/m4a were converted with ffmpeg to Ogg Vorbis (q5, 44.1 kHz, loudness-normalised to -16 LUFS) because Unity's runtime loader (`UnityWebRequestMultimedia.GetAudioClip`, `AudioType.OGGVORBIS`) reads Ogg on every platform. Tracks are loaded once in the background when the plugin starts.
- **Same rules as Embr's music.** Embr plays music through `AudioManager.instance.musicManager` (MusicManager: intro/loop/outro faders whose AudioSources come from the private `musicPrefab`, routed to the music group of the master mixer; the Music slider sets the mixer's music volume). The track's AudioSource uses `musicPrefab.outputAudioMixerGroup`, so the Music slider, mute and the mixer snapshots (menu, mission, win, death) apply to it. On a map with a track, prefixes skip `MusicManager.LeadIn` and `AdvanceToMainLoop`, `StopAll(1)` clears anything already playing, and the track starts once the local player has loaded; `LeadOut` (end of the job) fades it out so the game's win/lose stingers still play; leaving the map fades it out. `[Music] Volume` (100%) sits on top of the slider; `[Music] Enabled`.
- **Indicator.** A map with a track gets "CUSTOM MUSIC: title" as the first line of its tablet description (shown when its pin is selected), and the mod menu's Surf tab shows the current map's music.
- The music files are not in the repo (copyrighted); they only live in the game folder.
- **Standalone.** A district's pins now always wait for their bundle, so Custom Rescue Maps works with an empty maps folder (as the framework L2EmbrSurf needs).

## Round: boundary fix for Summit, repo check (2026-12-11, Mod Menu 1.0.1, L2EmbrSurf 1.0.1)

- RescueUniform (Summit's base) names its wall group "Level Boundary" (walls are plain "Cube" box colliders), which the name match ("Bounds") missed, so Summit kept its invisible walls. Walls are now found by name ("Bound", "Invisible Wall") and also as the siblings of every `OutOfBoundsTeleport` trigger (its parent group, when that group holds at most 24 colliders, so a whole level root is never touched). Checked against RescueKilo ("Level Bounds": collider walls + TeleportRespawn*), RescueOscar ("LevelBounds": Cube mesh walls + SpawnReset*) and RescueUniform ("Level Boundary": Cube box walls + OutofBoundsSpawnReset*).
- The repo moved to ItalecCallus/EmbrMods (three projects); releases are published by `.github/workflows/release.yml` from `dist/`.

## Round: empty surf maps, abstract skies (2026-12-11)

- **SurfSky.cs (`L2EmbrSurf/UnityEditor`), SurfStrip.** After the course is built, every root object of the copied stock level is deleted unless it holds something the job needs (Mission/RescueMission, FireGridManager, RescueZone, LevelLightSettings, SceneAutoLoader) or has nothing to see or touch (script-only objects). Kept roots get their meshes, LOD groups and solid colliders switched off. Objects the Mission references (player start, vehicle spawns, rescue boxes...) are moved to "Surf Mission Anchors" before the delete; directional lights to "Surf Lighting". Bonus cash and the old client spots are cleared.
  - Players start on stage 1 (`Mission.playerStartPosition`). Clients: 8 `RandomRescuePlacement` spots on a 26 x 26 m "Client lounge" island 40 m beside stage 1, lists A-C, 2/3/4/4 clients by player count with the same number to win (equal, so the job can't fail for lack of clients; finishing the course still wins it). Vehicle spawn points move onto the lounge.
  - `StaticOcclusionCulling.Clear()` and `Lightmapping.lightingDataAsset = null` (the old level's occlusion and baked lighting describe objects that are gone; the asset is only unassigned, never deleted, because the copy shares it with the stock scene).
- **SurfSky.** A 2048 x 1024 latitude-longitude panorama painted in code from the direction on the unit sphere (3D Perlin fbm, domain-warped), so it has no seam at the wrap or the poles; the lower half is painted too, so falling past the kill barrier shows only colour. Saved as `Assets/Holiday/Surf/Sky_<scene>.png` (no mipmaps, U repeat, V clamp, BC7) on a `Skybox/Panoramic` material (lat-long). Matching sun colour and angle, trilight ambient and linear haze (300-1400 m) in the horizon colour.
  - Skyline "Dusk drift" (indigo to peach, lavender swirls, warm horizon glow); Canyon Run "Lagoon" (teal to mint, aurora ribbons, caustics below); Summit "Nebula" (midnight violet, magenta and blue clouds, faint stars).

## Round: lighting fix, no speed cap (2026-12-13, L2EmbrSurf 1.0.2)

- **Over-exposure.** SurfSky turned every directional light under "Surf Lighting" into the sun (colour, 1.1 intensity, same angle), and the stock levels have several (key + fills): Skyline ended up with 6 suns, Summit 4, so ramps got 4-6x the light. Runtime fix in `Surf.FixLighting()` on any scene with a SurfCourse: keep `RenderSettings.sun` (or the first directional light), switch the others off, cap its intensity at 1, and scale the trilight ambient so its equator colour is at most 0.6. Works on the existing bundles, no rebuild needed. SurfSky now also deletes the extra directional lights (component only), uses intensity 1 and the same calmer ambient, so a rebuild matches.
- **No speed cap.** `[Surf] MaxVelocity` (new key, default 0 = no limit, like sv_maxvelocity off); the old `MaxSpeed` key is left unused in existing configs. Menu slider "Speed limit" 0-120, 0 shows "None". The Source air-accel wish cap (30 of 250 u/s) stays: it is what makes strafing gain speed. While surfing the rigidbody uses ContinuousDynamic collision (restored on release) so high speeds can't tunnel through ramps.

## Round: CS:S movement port (2026-12-13, L2EmbrSurf 1.1.0)

Surf movement is now a port of Source's `CGameMovement` (Source SDK 2013 `game/shared/gamemovement.cpp`), worked in Hammer units and converted at the edges. Scale: 1 unit = the standing capsule height (`DefaultCapsuleHeight` x scale) / 72, the CS:S standing hull, so Embr's player is a CS player's size; the HUD's u/s readout uses the same scale.
- **Ticks.** Each Unity physics step runs floor(accumulated time x Tickrate) Source ticks (max 8), with the view yaw interpolated across them. Air strafing gains per tick (checked offline: 1 s of optimal strafing from 300 u/s ends at 367 / 387 / 424 u/s at 50 / 66 / 100 tick), so this matters as much as sv_airaccelerate.
- **CategorizePosition.** On ground only if moving up slower than 140 u/s (NON_JUMP_VELOCITY) and within 2 units of a plane with normal.y >= 0.7 (sphere cast; the gap is measured from where the capsule would rest on that plane). Steeper planes are always air: a surf ramp is air.
- **AirMove / AirAccelerate.** fmove/smove 450 scaled down to sv_maxspeed 250 (CheckParameters); add speed capped at 30 u/s along the wish direction; accel = sv_airaccelerate x wishspeed x tick.
- **TryPlayerMove clipping.** ClipVelocity with overbounce 1 (sv_bounce 0) including the second "still moving through the plane" pass, on every touched plane; two planes = move along the crease (cross product); three = stop, as in Source.
- **Rampbug guard.** If last tick we slid a ramp and the physics step then took more than 15% (min 1 m/s) off the velocity we set, while we are still on a ramp within ~14 degrees of the same normal and a sphere cast along the old velocity finds nothing but that ramp, the old velocity (clipped to the ramp) is restored. Unity's mesh-collider seams are the equivalent of Source's rampbug.
- **Gravity.** `[Surf] Gravity` = sv_gravity (800 u/s2), applied by us; Unity's gravity is cancelled (AddForce(-Physics.gravity)) on every tick we run. Range invariant: the distance a ramp can throw you depends on height, not on g, so the course layouts still work.
- **Ground (surf maps, `SourceGroundMovement`).** Source's ground movement replaces Embr's: Friction (sv_friction 4, sv_stopspeed 75), Accelerate (sv_accelerate 5), velocity clipped to the ground plane plus a StayOnGround snap, and the CS:S jump sqrt(2 x 800 x 57) = 302 u/s. `AutoBunnyhop` (default on): holding jump re-jumps on the landing tick with no friction, and there is no 1.1x maxspeed clamp (sv_enablebunnyhopping, as surf servers run). Off it needs a fresh press. Grounded/Jumping are set on the controller and the third-person Jump/Fall/Land animations are triggered. Off surf maps ("Surf movement everywhere") flat ground stays Embr's; an Embr jump into the air gets the CS jump speed so its height is right under CS gravity.
- **No cap.** `MaxVelocity` 0 = none (sv_maxvelocity off). ContinuousDynamic collision while our movement runs.
- Settings `[Surf]`: AirAccelerate 150, Gravity 800, Tickrate 66, AutoBunnyhop true, SourceGroundMovement true, MaxVelocity 0. The old SurfGravity (percent) key is no longer read. Menu: Surf tab gets Gravity (sv_gravity), Tickrate, Auto bunnyhop, CS ground movement.
- Not ported: ducking (CS 0.34 speed), step-up (Unity's capsule and Embr's own ground off surf maps), water, ladders (Embr's ladder code still runs), base velocity / trigger_push.

## Round: ramp speed loss (2026-12-13, L2EmbrSurf 1.1.1)

- Report: holding strafe into the ramp still lost a lot of speed. Nothing else touched the velocity (checked the config and every mod-menu velocity write), so the loss was PhysX's contact solver on the ramp mesh colliders (triangle seams and bends, plus ContinuousDynamic sweeps at grazing contact), which the 15% rampbug guard never caught because it bled a little every step.
- Fix, as Source and Unity surf ports do it: PhysX collision between the player's colliders and the surf ramps (MeshColliders with the "SurfRamp" physic material under SurfCourse) is switched off with `Physics.IgnoreCollision` while our movement runs (restored on release). `SlideRamps` is Source's TryPlayerMove against the ramps: depenetrate (`Physics.ComputePenetration`), then up to 4 bumps of `Physics.CapsuleCastAll` along the velocity, stop 0.01 m short of the first ramp hit, clip against all planes hit (crease rule), continue with the time left. Hit normals are replaced with the triangle's face normal (a short `Collider.Raycast` at the hit point), so touching an edge between triangles doesn't clip speed. Grazing hits (moving along or away from the face) are skipped.
- Our own velocity is carried between steps (`ourVel`); the rigidbody gets the displacement for the step (`off / dt`, gravity cancelled) so PhysX integrates exactly the move we computed. If the rigidbody's velocity no longer matches what we wrote (teleport, platform, explosion), that one is adopted. The rampbug guard is gone. The HUD speed reads our velocity.
- Log line on surf maps: "Surf: N ramps use Source collision."
