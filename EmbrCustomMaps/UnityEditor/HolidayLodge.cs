// First Ave: Christmas, remade as a modern log lodge. Built by Embr > Holiday > Make First Ave
// Christmas (step "Log lodge"), from a fresh copy of RescueKilo every run.
//
// 1. The old house is removed: its shell (//Bake Originals//Level_Standard, Level_Toon and the
//    inactive -Bake Level_* meshes), props, puzzles, gas, water, sealer, money, tutorial pop-ups,
//    its client spots, wander paths, fire starters, fire grid and precalculated fire start; the
//    baked occlusion data is cleared. Yard trees, shrubs and fences inside the new footprints go too.
// 2. The lodge (x 10..46, z -4..22) stands on a stone foundation: main floor y 5.0, second 9.8,
//    third 14.6, loft 19.4 (ceiling 23.8); log walls, metal gable roof (ridge along x, z 9, y 28.4).
//      Main: front porch + foyer (west, facing the spawn), library, coat closet, powder room,
//            double-height great room (two-storey stone fireplace, 6 m tree, glass wall to the deck,
//            grand stair to the gallery), dining + kitchen + pantry, games room, mudroom + back door.
//      Second: gallery over the great room, primary suite (walk-in, ensuite), bedroom, kids' room,
//              bathroom, linen closet.     Third: three guest rooms, gift-wrapping room (nook),
//              office, bathroom, media room, storage.     Loft: games loft, storage closet.
//    A U-shaped stair core (x 38..42.6, z 12..19) links all floors.
// 3. Yard: south deck with hot tub, pergola and stairs; fire pit with log benches; woodpiles;
//    garage/workshop (x 56..70, z 10..24); frozen pond with pines (north); snowmen.
// 4. Gameplay: clients 6/8/10/12 by player count (4/5/7/8 to win) from three lists of 12 spots;
//    4 bonus cash; 3 fire starters; fire cells flood-filled inside the lodge.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmbrCustomMaps;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class HolidayMapTools
{
    // ---- layout (world metres) ----
    const float X0 = 10f, X1 = 46f, Z0 = -4f, Z1 = 22f;           // lodge outer faces
    const float WALL = 0.5f, PART = 0.2f;                         // log walls / partitions
    const float F0 = 5.0f, F1 = 9.8f, F2 = 14.6f, F3 = 19.4f;     // floors
    const float LOFTTOP = 23.8f, EAVE = 20.4f, RIDGE = 28.4f, RIDGEZ = 9f;
    const float LZ0 = 2f, LZ1 = 16f;                              // loft band (walls)
    const float VX0 = 18f, VX1 = 38f, VZ1 = 8f;                   // great-room void (z from the south wall)
    const float CX0 = 38f, CX1 = 42.6f, CZ0 = 12f, CZN = 19f;
    const float CLOSETX = 44.3f;                                  // linen/storage closet centre: 0.75 m of wall after the stair casing
    const float COREOPEN = 3.9f;                                  // height of the cased opening out of the stair core     // stair core walls
    const float WX0 = 38.15f, WX1 = 42.45f, WZ1 = 18.85f, LANDZ = 16.3f;
    static float iW { get { return X0 + WALL; } }
    static float iE { get { return X1 - WALL; } }
    static float iS { get { return Z0 + WALL; } }
    static float iN { get { return Z1 - WALL; } }

    static int terrainLayer = 10;
    static MaterialProperties wallProps;
    static Transform wing;
    static readonly Dictionary<string, Material> sceneMats = new Dictionary<string, Material>();
    static readonly List<KeyValuePair<GameObject, Vector3>> plugsFor = new List<KeyValuePair<GameObject, Vector3>>();
    static readonly List<Bounds> blocked = new List<Bounds>();
    static Material ceiling, trimWhite, stone, wood, woodDark, roofMat, carpet, hardwood, tile, drywall, porcelain;
    static Material logExt, logInt, planks, snowMat, iceMat, blackMetal;
    static int pieceId;
    static Transform doorSrc, closetSrc, winSrc, moneySrc;

    class Opening
    {
        public float along, width, bottom, top;
        public Opening(float along, float width, float bottom, float top) { this.along = along; this.width = width; this.bottom = bottom; this.top = top; }
    }

    // client spots: position, facing yaw
    static readonly Vector3[] Spots =
    {
        new Vector3(37.3f, F0, 21.0f),   //  0 pantry (closet doors)
        new Vector3(17.3f, F0, 16.6f),   //  1 powder room, on the door wall
        new Vector3(17.3f, F0, 1.4f),    //  2 library, on the door wall
        new Vector3(38.8f, F0, -2.9f),   //  3 games room, far end of the archway wall
        new Vector3(11.1f, F0, 15.4f),   //  4 coat closet (closet doors)
        new Vector3(37.3f, F1, 12.7f),   //  5 walk-in closet (closet doors)
        new Vector3(30.7f, F1, 16.7f),   //  6 ensuite, on the door wall beside the tub
        new Vector3(17.3f, F1, 7.3f),    //  7 bedroom 2, on the door wall
        new Vector3(38.7f, F1, 7.3f),    //  8 kids' room, on the door wall
        new Vector3(17.3f, F1, 12.7f),   //  9 bathroom (2nd), on the door wall
        new Vector3(44.9f, F1, 14.2f),   // 10 linen closet, against the secret panel (closet doors)
        new Vector3(22.6f, F2, -2.9f),   // 11 gift room nook
        new Vector3(21.3f, F2, 7.3f),    // 12 guest A, on the door wall
        new Vector3(44.9f, F2, 7.3f),    // 13 guest B, on the door wall
        new Vector3(19.3f, F2, 12.7f),   // 14 guest C, on the door wall
        new Vector3(26.7f, F2, 12.7f),   // 15 media room, on the door wall
        new Vector3(44.9f, F2, 20.8f),   // 16 storage (closet doors)
        new Vector3(11.1f, F3, 2.7f),    // 17 loft storage closet (closet doors)
    };
    static readonly int[] ListA = { 0, 7, 11, 3, 15, 8, 5, 14, 2, 10, 17, 12 };
    static readonly int[] ListB = { 6, 2, 13, 4, 9, 11, 1, 15, 8, 16, 7, 14 };
    static readonly int[] ListC = { 5, 1, 12, 8, 14, 17, 0, 3, 9, 13, 10, 4 };
    static readonly Vector3[] CashSpots = { new Vector3(17.4f, F0 + 0.45f, 15.4f), new Vector3(43.2f, F1 + 0.45f, 20.9f), new Vector3(13.9f, F3 + 0.45f, 2.7f), new Vector3(68.6f, 0f, 22.6f) };
    static readonly Vector3[] StarterSpots = { new Vector3(26f, F0 + 0.8f, 3.6f), new Vector3(34.5f, F2 + 0.8f, -1.6f), new Vector3(32f, F3 + 0.8f, 6f) };

    static Transform Prefab(string file)
    {
        foreach (var folder in new[] { "Props/Static", "Props/Static/Windows", "Props/Static/BreakableWalls", "Props/Physics", "Props/Physics/Unimplemented", "Interactables", "Hazards" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Networked Resources/" + folder + "/" + file + ".prefab");
            if (go != null) return go.transform;
        }
        Warn("Prefab '" + file + "' not found.");
        return null;
    }

    // ================================================================== orchestration

    static void BuildLodge(Scene scene, Transform parent)
    {
        Physics.SyncTransforms();
        var mission = Object.FindObjectOfType<Mission>();
        var rescue = mission as RescueMission;
        var grid = Object.FindObjectOfType<FireGridManager>();
        if (rescue == null || grid == null) { Warn("No RescueMission or FireGridManager; skipping the lodge."); return; }

        int removedMeshes = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { Root + "/Meshes" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string file = System.IO.Path.GetFileName(path);
            if (file.StartsWith("Holiday_Wing") || file.StartsWith("Holiday_Annex") || file.StartsWith("Holiday_Lodge")) { AssetDatabase.DeleteAsset(path); removedMeshes++; }
        }
        if (removedMeshes > 0) Log("Removed " + removedMeshes + " meshes from earlier builds.");

        int L = LayerMask.NameToLayer("Terrain");
        terrainLayer = L >= 0 ? L : 10;
        CollectSceneMaterials(scene);
        wallProps = FindWallProperties(scene);
        plugsFor.Clear();
        blocked.Clear();
        pieceId = 0;

        wing = new GameObject("LogLodge").transform;
        wing.SetParent(parent, false);

        // templates from the old house, kept (inactive) until the end
        var templates = new GameObject("LodgeTemplates");
        templates.SetActive(false);
        System.Func<Transform, Transform> keep = t =>
        {
            if (t == null) return null;
            var c = Object.Instantiate(t.gameObject, templates.transform);
            c.name = t.name;
            c.transform.position = t.position; c.transform.rotation = t.rotation; c.transform.localScale = t.lossyScale;
            return c.transform;
        };
        doorSrc = keep(AllInScene<Transform>(scene).FirstOrDefault(t => t.name == "Wood Door" && t.parent != null && t.parent.name.StartsWith("Group_Wood Door") && t.gameObject.activeInHierarchy)) ?? Prefab("Wood Door");
        // plain breakable glass, no frame: once broken, the window is a clear gap to climb through
        winSrc = Prefab("BreakGlass (1)") ?? keep(AllInScene<Transform>(scene).FirstOrDefault(t => t.name == "Window_1" && t.parent != null && t.parent.name == "Group_Window"));
        moneySrc = keep(AllInScene<Transform>(scene).FirstOrDefault(t => t.name == "PileOfMoney" && t.parent == null)) ?? Prefab("PileOfMoney");
        closetSrc = Prefab("Closet Door_1_01") ?? doorSrc;
        Log("Lodge sources: door " + (doorSrc != null ? doorSrc.name : "-") + ", window " + (winSrc != null ? winSrc.name : "-") + ", closet " + (closetSrc != null ? closetSrc.name : "-") + ", cash " + (moneySrc != null ? moneySrc.name : "-"));

        RemoveOldHouse(scene, mission, rescue, grid);
        ClearFootprints(scene);
        ReplaceBackdrop(scene);
        Physics.SyncTransforms();

        MakeLodgeMaterials();
        PatchGround();
        Physics.SyncTransforms();
        foreach (var c in Spots) blocked.Add(new Bounds(c + Vector3.up * 1f, new Vector3(1.4f, 2f, 1.4f)));
        foreach (var c in CashSpots) if (c.y > 0f) blocked.Add(new Bounds(c, Vector3.one));
        foreach (var c in StarterSpots) blocked.Add(new Bounds(c, new Vector3(0.8f, 1.6f, 0.8f)));

        BuildShell();
        BuildInteriorWalls();
        BuildStairs();
        BuildSecretRoom();
        BuildRoofAndChimney();
        BuildLogCorners();
        BuildPorchDeckYard();
        BuildGarage();
        BuildPond();
        Physics.SyncTransforms();
        PlantForest(scene);
        LodgeLights();
        FurnishLodge();
        // decoration only: if it ever fails, the map must still get its clients and fire cells
        try { DetailPass(); } catch (System.Exception e) { Warn("Details failed (map still built without them): " + e); deco.Clear(); }
        LodgeGameplay(scene, mission, rescue);
        Physics.SyncTransforms();
        LodgeFireCells(grid, mission);
        Object.DestroyImmediate(templates);
        FloatCheck(scene);
    }

    // ================================================================== removal

    static readonly string[] HouseRoots =
    {
        "Zoe_Group", "StaticDestructibles", "PhysicsProps", "Refrigerator", "PortalOcclusion",
        "-Bake Level_Toon", "-Bake LevelStandard", "BasementGasPuzzle", "BasementFinishedSetup", "BasementBedroomSetup",
        "DiningRoom sprinkler", "PowerSetups", "Group_Water", "LevelTheme_Gas", "GasGroup (2)", "Safe", "MasterSwitch",
        "PileOfMoney", "PileOfMoney (1)", "PileOfMoney (2)", "SimpleOutlet", "Electric Fan", "Air Conditioner", "Cube",
        "Particle Smoke", "LevelRandomizer", "FirstTImeKiloFlintTutorial", "Group_WorldspacePopup", "FireGridStartData",
    };

    static void RemoveOldHouse(Scene scene, Mission mission, RescueMission rescue, FireGridManager grid)
    {
        int roots = 0, objs = 0;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (HouseRoots.Contains(r.name)) { objs += r.GetComponentsInChildren<Transform>(true).Length; Object.DestroyImmediate(r); roots++; continue; }
            if (r.name == "//Bake Originals//")
                foreach (var n in new[] { "Level_Standard", "Level_Toon" })
                {
                    var t = r.transform.Find(n);
                    if (t != null) { objs += t.GetComponentsInChildren<Transform>(true).Length; Object.DestroyImmediate(t.gameObject); roots++; }
                }
            if (r.name == "OtherModels")
                foreach (Transform c in r.transform.Cast<Transform>().ToList())
                    if (c.name != "Fences") { objs++; Object.DestroyImmediate(c.gameObject); }
            if (r.name == "Sealer")
                foreach (Transform c in r.transform.Cast<Transform>().ToList())
                    if (c.name != "Sealer (1)") { objs++; Object.DestroyImmediate(c.gameObject); }
        }
        foreach (var s in Object.FindObjectsOfType<FireGridStartDataStorage>()) Object.DestroyImmediate(s);
        // the game runs room randomization on load and throws on removed variants: no randomizer at all
        int lr = 0;
        foreach (var r in scene.GetRootGameObjects())
            foreach (var c in r.GetComponentsInChildren<LevelRandomizer>(true)) { Object.DestroyImmediate(c); lr++; }
        if (lr > 0) Log("Removed " + lr + " leftover LevelRandomizer component(s).");
        // mission: old client spots, wander paths, fire starters, grid start
        int spots = 0;
        foreach (Transform c in mission.transform.Cast<Transform>().ToList())
        {
            if (c.name == "Random AI" || c.name.StartsWith("Path") || c.name.StartsWith("FireStarter") || c.name == "FireGridStart")
            { spots += c.GetComponentsInChildren<RandomRescuePlacement>(true).Length; Object.DestroyImmediate(c.gameObject); }
        }
        mission.fireStarters.Clear();
        mission.fireStartPoints.Clear();
        var so = new SerializedObject(rescue);
        foreach (var l in new[] { "RandomVicPlacementA", "RandomVicPlacementsB", "RandomVicPlacementsC", "RandomVicPlacementsD" })
        {
            var p = so.FindProperty(l);
            if (p != null) p.ClearArray();
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        // fire grid
        var cells = grid.GetComponentsInChildren<FireObject>(true);
        foreach (var f in cells) Object.DestroyImmediate(f.gameObject);
        grid.fireObjectPositions.Clear();
        if (grid.fireObjects != null) grid.fireObjects.Clear();
        grid.fireCells.Clear();
        StaticOcclusionCulling.Clear();
        EditorUtility.SetDirty(mission);
        Log("Old house removed: " + roots + " groups (" + objs + " objects), " + spots + " client spots, " + cells.Length + " fire cells; occlusion data cleared.");
    }

    // Yard dressing (trees, shrubs, fences, street furniture) inside anything new goes.
    static readonly Bounds[] Footprints =
    {
        new Bounds(new Vector3(26.5f, 10f, 3f), new Vector3(46f, 40f, 42f)),    // lodge, porch, deck, deck stairs
        new Bounds(new Vector3(63f, 10f, 17f), new Vector3(20f, 40f, 19f)),     // garage + apron
        new Bounds(new Vector3(30f, 10f, 37f), new Vector3(30f, 40f, 17f)),     // pond
        new Bounds(new Vector3(28f, 10f, -21f), new Vector3(14f, 40f, 11f)),    // fire pit
    };

    static void ClearFootprints(Scene scene)
    {
        int gone = 0;
        var groups = new List<Transform>();
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == "//Bake Originals//")
                foreach (Transform c in r.transform) if (c.name.StartsWith("Yard") || c.name.StartsWith("BG")) groups.Add(c);
            if (r.name == "OtherModels") { var f = r.transform.Find("Fences"); if (f != null) groups.Add(f); }
        }
        foreach (var g in groups)
        {
            var stack = new Stack<Transform>();
            foreach (Transform c in g) stack.Push(c);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                if (t == null) continue;
                var rs = t.GetComponentsInChildren<Renderer>(true).Select(x => x.bounds).Concat(t.GetComponentsInChildren<Collider>(true).Select(x => x.bounds)).ToList();
                if (rs.Count == 0) continue;
                Bounds b = rs[0]; foreach (var x in rs) b.Encapsulate(x);
                if (!Footprints.Any(f => f.Intersects(b))) continue;
                string nm = t.name.ToLowerInvariant();
                bool dressing = new[] { "tree", "shrub", "flower", "fence", "bush", "hedge", "light", "garbage", "mailbox", "cone", "plant", "bench", "rock" }.Any(w => nm.Contains(w));
                if (dressing && b.size.x < 16f && b.size.z < 16f) { Object.DestroyImmediate(t.gameObject); gone++; }
                else foreach (Transform c in t) stack.Push(c);
            }
        }
        Log("Yard: cleared " + gone + " trees/shrubs/fences/lights inside the new lodge, deck, garage, pond and fire-pit areas.");
    }

    // Snow-covered ground pieces where the old house stood, just under the terrain's level, so
    // nothing can fall through if the terrain has a hole there.
    static float SlopeY(float x, float z)
    {
        float[] zs = { -14, -10, -6, -2, 2, 6, 10, 14, 18, 22, 26, 30 };
        float[] west = { 1.0f, 1.5f, 2.1f, 3.0f, 3.8f, 4.0f, 4.0f, 4.0f, 4.0f, 4.0f, 5.2f, 5.5f };
        float[] east = { 1.0f, 1.0f, 1.0f, 1.0f, 1.1f, 1.7f, 2.4f, 3.2f, 3.9f, 4.6f, 5.2f, 5.5f };
        float w = Interp(zs, west, z), e = Interp(zs, east, z);
        return Mathf.Lerp(w, e, Mathf.InverseLerp(4f, 52f, x));
    }

    static float Interp(float[] xs, float[] ys, float x)
    {
        if (x <= xs[0]) return ys[0];
        for (int i = 1; i < xs.Length; i++) if (x <= xs[i]) return Mathf.Lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / (xs[i] - xs[i - 1]));
        return ys[ys.Length - 1];
    }

    static readonly HashSet<string> oddRenderers = new HashSet<string>();
    enum Fit2 { TallBack, LongAlong, Keep }

    static List<Opening>[] Openings() { return new[] { new List<Opening>(), new List<Opening>(), new List<Opening>(), new List<Opening>() }; }

    static void FloorFinish(Vector3 a, Vector3 b, Material m)
    {
        BoxPiece("FloorFinish", new Vector3((a.x + b.x) / 2f, a.y + 0.006f, (a.z + b.z) / 2f), Quaternion.identity, new Vector3(Mathf.Abs(b.x - a.x), 0.01f, Mathf.Abs(b.z - a.z)), n => 0, new[] { m }, false, 0, false);
    }

    // One straight flight from (zs, ys) to (ze, ye) between x0..x1: treads with a runner, a sloped
    // underside, and an invisible ramp to walk on.
    static void Flight(string name, float x0, float x1, float zs, float ze, float ys, float ye, int steps)
    {
        float dir = Mathf.Sign(ze - zs), run = Mathf.Abs(ze - zs) / steps, rise = (ye - ys) / steps, w = x1 - x0, xc = (x0 + x1) / 2f;
        var treads = new List<KeyValuePair<Mesh, Matrix4x4>>();
        var runner = new List<KeyValuePair<Mesh, Matrix4x4>>();
        for (int i = 0; i < steps; i++)
        {
            float top = ys + rise * (i + 1), zc = zs + dir * run * (i + 0.5f);
            float under = ys + rise * i - 0.35f;
            treads.Add(new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Box(new Vector3(w, top - under, run + 0.02f)), Matrix4x4.Translate(new Vector3(xc, (top + under) / 2f, zc))));
            runner.Add(new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Box(new Vector3(w * 0.6f, 0.012f, run + 0.02f)), Matrix4x4.Translate(new Vector3(xc, top + 0.006f, zc))));
        }
        MeshObject(name, wing, SaveMesh(MeshKit.Combine(name, treads), "Holiday_Lodge_" + Safe(name) + "_" + (++pieceId)), wood);
        MeshObject(name + " Runner", wing, SaveMesh(MeshKit.Combine(name + "R", runner), "Holiday_Lodge_" + Safe(name) + "_R_" + (++pieceId)), carpet, false);
        Ramp(name + " Collision", new Vector3(xc, ys, zs), new Vector3(xc, ye, ze), w);
    }

    // Shower enclosure: tiled lower wall, frosted glass panel in a chrome frame up to the ceiling
    // (it hides the client behind it), tray and a shower head.
    static void ShowerWall(Vector3 westEnd, float eastX)
    {
        float len = eastX - westEnd.x, xc = (westEnd.x + eastX) / 2f, y = westEnd.y, h = 4.6f;
        var chrome = Mat("Chrome", new Color(0.78f, 0.8f, 0.83f), Look.Toon);
        BoxPiece("Shower Lower Wall", new Vector3(xc, y + 0.6f, westEnd.z), Quaternion.identity, new Vector3(len, 1.2f, 0.16f), nn => 0, new[] { tile }, true, terrainLayer);
        BoxPiece("Shower Glass", new Vector3(xc, y + 1.2f + (h - 1.2f) / 2f, westEnd.z), Quaternion.identity, new Vector3(len, h - 1.2f, 0.06f),
                 nn => 0, new[] { Mat("FrostedGlass", new Color(0.78f, 0.88f, 0.93f), Look.Toon) }, true, terrainLayer);
        BoxPiece("Shower Frame", new Vector3(eastX - 0.04f, y + h / 2f, westEnd.z), Quaternion.identity, new Vector3(0.08f, h, 0.12f), nn => 0, new[] { chrome }, false, 0, false);
        BoxPiece("Shower Frame", new Vector3(xc, y + 1.22f, westEnd.z), Quaternion.identity, new Vector3(len, 0.06f, 0.12f), nn => 0, new[] { chrome }, false, 0, false);
        for (int i = 1; i < 3; i++)
            BoxPiece("Shower Frame", new Vector3(westEnd.x + len * i / 3f, y + 1.2f + (h - 1.2f) / 2f, westEnd.z), Quaternion.identity, new Vector3(0.05f, h - 1.2f, 0.1f), nn => 0, new[] { chrome }, false, 0, false);
        BoxPiece("Shower Tray", new Vector3(xc, y + 0.04f, westEnd.z + 1.0f), Quaternion.identity, new Vector3(len, 0.08f, 1.8f), nn => 0, new[] { tile }, false, 0, false);
        BoxPiece("Shower Pipe", new Vector3(westEnd.x + 0.08f, y + 2.6f, westEnd.z + 1.0f), Quaternion.identity, new Vector3(0.06f, 1.4f, 0.06f), nn => 0, new[] { chrome }, false, 0, false);
        BoxPiece("Shower Head", new Vector3(westEnd.x + 0.3f, y + 3.3f, westEnd.z + 1.0f), Quaternion.identity, new Vector3(0.4f, 0.06f, 0.3f), nn => 0, new[] { chrome }, false, 0, false);
    }

    // A wooden storage crate (static, so it can't end up stuck on a wall or tipped over).
    static void Crate(Vector3 floor, float size, float yaw)
    {
        var rot = Quaternion.Euler(0f, yaw, 0f);
        var lid = Mat("CrateDark", new Color(0.45f, 0.3f, 0.18f), Look.Toon);
        BoxPiece("Crate", floor + Vector3.up * size / 2f, rot, Vector3.one * size, nn => 0, new[] { wood }, false, 0);
        foreach (float sy in new[] { 0.06f, size - 0.06f })
            BoxPiece("CrateBand", floor + Vector3.up * sy, rot, new Vector3(size + 0.03f, 0.1f, size + 0.03f), nn => 0, new[] { lid }, false, 0, false);
        blocked.Add(new Bounds(floor + Vector3.up * size / 2f, Vector3.one * size * 1.45f));
    }

    // Clothes rail with hanging clothes along a wall (walk-in closets).
    static void ClothesRail(Vector3 a, Vector3 b, Vector3 outFromWall)
    {
        var chrome = Mat("Chrome", new Color(0.78f, 0.8f, 0.83f), Look.Toon);
        Vector3 d = b - a; float len = d.magnitude; Vector3 dir = d / len;
        var rot = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 off = outFromWall * 0.45f;
        BoxPiece("Clothes Rail", (a + b) / 2f + off + Vector3.up * 2.6f, rot, new Vector3(0.05f, 0.05f, len), nn => 0, new[] { chrome }, false, 0, false);
        BoxPiece("Closet Shelf", (a + b) / 2f + off * 0.9f + Vector3.up * 3.0f, rot, new Vector3(0.9f, 0.06f, len), nn => 0, new[] { trimWhite }, false, 0);
        Color[] cols = { new Color(0.7f, 0.12f, 0.12f), new Color(0.15f, 0.4f, 0.25f), new Color(0.9f, 0.88f, 0.8f), new Color(0.2f, 0.3f, 0.55f), new Color(0.35f, 0.3f, 0.28f) };
        int n = Mathf.FloorToInt(len / 0.28f);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = a + dir * (0.2f + i * 0.28f) + off + Vector3.up * (1.95f + (i % 3) * 0.08f);
            float hgt = 1.2f - (i % 3) * 0.15f;
            BoxPiece("Garment", p, rot, new Vector3(0.75f, hgt, 0.1f), nn => 0, new[] { Mat("Cloth_" + (i % cols.Length), cols[(i * 7) % cols.Length], Look.Toon) }, false, 0, false);
        }
        for (int i = 0; i < Mathf.FloorToInt(len / 0.9f); i++)
            Present(a + dir * (0.5f + i * 0.9f) + off * 0.9f + Vector3.up * 3.03f, new Vector3(0.55f, 0.35f, 0.45f), cols[i % cols.Length], new Color(0.95f, 0.85f, 0.3f), 0f);
    }

    // Base cabinets with a worktop from a to b along a wall (inward = into the room), optional sink
    // at `sinkAt` and a gap for the stove at `stoveAt` (positions along the run; -1 = none).
    static void CounterRun(Vector3 a, Vector3 b, Vector3 inward, Material cab, Material top, Material handle, float sinkAt, float stoveAt, bool alongZ)
    {
        Vector3 dir = (b - a).normalized; float len = (b - a).magnitude;
        Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
        Vector3 mid = (a + b) / 2f + inward * 0.45f;
        BoxPiece("Counter", mid + Vector3.up * 0.5f, rot, new Vector3(0.9f, 1.0f, len), nn => 0, new[] { cab }, false, 0);
        BoxPiece("Worktop", mid + Vector3.up * 1.03f + inward * 0.03f, rot, new Vector3(0.98f, 0.06f, len + 0.02f), nn => 0, new[] { top }, false, 0, false);
        blocked.Add(new Bounds(mid + Vector3.up * 0.6f, new Vector3(Mathf.Abs(dir.x) * len + Mathf.Abs(inward.x) * 1.0f + 0.05f, 1.2f, Mathf.Abs(dir.z) * len + Mathf.Abs(inward.z) * 1.0f + 0.05f)));
        float step = 0.9f;
        for (float t = 0.45f; t < len - 0.2f; t += step)
        {
            Vector3 p = a + dir * t + inward * 0.92f;
            float along = alongZ ? p.z : p.x;
            if (stoveAt > 0f && Mathf.Abs(along - stoveAt) < 0.5f) continue;
            BoxPiece("Cabinet Handle", p + Vector3.up * 0.9f, rot, new Vector3(0.03f, 0.04f, 0.3f), nn => 0, new[] { handle }, false, 0, false);
            BoxPiece("Cabinet Line", p + Vector3.up * 0.55f + dir * (step / 2f), rot, new Vector3(0.02f, 1.0f, 0.02f), nn => 0, new[] { Mat("Hob", new Color(0.08f, 0.08f, 0.09f), Look.Toon) }, false, 0, false);
        }
        if (sinkAt > 0f)
        {
            Vector3 sp = alongZ ? new Vector3(a.x, a.y, sinkAt) : new Vector3(sinkAt, a.y, a.z);
            BoxPiece("Kitchen Sink", sp + inward * 0.5f + Vector3.up * 1.065f, rot, new Vector3(0.55f, 0.03f, 0.8f), nn => 0, new[] { Mat("Steel", new Color(0.72f, 0.74f, 0.76f), Look.Toon) }, false, 0, false);
            BoxPiece("Kitchen Tap", sp + inward * 0.15f + Vector3.up * 1.25f, rot, new Vector3(0.06f, 0.4f, 0.06f), nn => 0, new[] { Mat("Steel", new Color(0.72f, 0.74f, 0.76f), Look.Toon) }, false, 0, false);
        }
        // wall cupboards above (not over the window at the sink, not over the stove's hood)
        for (float t = 0.5f; t < len - 0.4f; t += 1.0f)
        {
            Vector3 p = a + dir * t;
            float along = alongZ ? p.z : p.x;
            if (sinkAt > 0f && Mathf.Abs(along - sinkAt) < 1.1f) continue;
            if (stoveAt > 0f && Mathf.Abs(along - stoveAt) < 0.9f) continue;
            BoxPiece("Wall Cupboard", p + inward * 0.25f + Vector3.up * 2.8f, rot, new Vector3(0.5f, 1.1f, 0.95f), nn => 0, new[] { cab }, false, 0, false);
            BoxPiece("Cupboard Handle", p + inward * 0.51f + Vector3.up * 2.4f, rot, new Vector3(0.03f, 0.25f, 0.04f), nn => 0, new[] { handle }, false, 0, false);
        }
    }

    // Washer and dryer (visual + collider): white cubes with round dark doors.
    static void Appliance(Vector3 floor, string name, Color door)
    {
        BoxPiece(name, floor + Vector3.up * 0.8f, Quaternion.identity, new Vector3(1.4f, 1.6f, 1.3f), nn => 0, new[] { porcelain }, false, 0);
        var ring = MeshObject(name + " Door", wing, SaveMesh(MeshKit.Cylinder(0.42f, 0.06f, 20), "Holiday_Lodge_ApplianceDoor_" + (++pieceId)), Mat("ApplianceDoor_" + ColorUtility.ToHtmlStringRGB(door), door, Look.Shiny), false);
        ring.transform.position = floor + new Vector3(0f, 0.75f, -0.66f);
        ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        BoxPiece(name + " Panel", floor + new Vector3(0f, 1.5f, -0.62f), Quaternion.identity, new Vector3(1.3f, 0.12f, 0.06f), nn => 0, new[] { Mat("PanelGrey", new Color(0.5f, 0.52f, 0.55f), Look.Toon) }, false, 0, false);
        blocked.Add(new Bounds(floor + Vector3.up * 0.8f, new Vector3(1.5f, 1.6f, 1.4f)));
    }

    // Bathtub against a wall (white shell, water-blue inside).
    static void Bathtub(Vector3 centreFloor, bool alongX)
    {
        Vector3 size = alongX ? new Vector3(3.2f, 1.0f, 1.6f) : new Vector3(1.6f, 1.0f, 3.2f);
        BoxPiece("Bathtub", centreFloor + Vector3.up * 0.5f, Quaternion.identity, size, nn => 0, new[] { porcelain }, false, 0);
        BoxPiece("BathWater", centreFloor + Vector3.up * 0.98f, Quaternion.identity, size - new Vector3(0.3f, 0f, 0.3f) + new Vector3(0f, -0.95f, 0f), nn => 0, new[] { Mat("BathWater", new Color(0.55f, 0.75f, 0.85f), Look.Shiny) }, false, 0, false);
        blocked.Add(new Bounds(centreFloor + Vector3.up * 0.5f, size + new Vector3(0.1f, 0f, 0.1f)));
    }

    static void CollectSceneMaterials(Scene scene)
    {
        sceneMats.Clear();
        foreach (var r in AllInScene<Renderer>(scene))
            foreach (var m in r.sharedMaterials)
                if (m != null && !sceneMats.ContainsKey(m.name)) sceneMats[m.name] = m;
    }

    static Material SceneMat(string name, Color fallback)
    {
        Material m;
        if (sceneMats.TryGetValue(name, out m)) return m;
        var guid = AssetDatabase.FindAssets(name + " t:Material").FirstOrDefault(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == name);
        if (guid != null) return AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
        Warn("Material '" + name + "' not found; using a plain colour.");
        return Mat("Annex_" + name, fallback, Look.Toon);
    }

    // The MaterialProperties most used by the house's Terrain/Cube walls.
    static MaterialProperties FindWallProperties(Scene scene)
    {
        var props = AllInScene<MaterialProperties>(scene)
            .Where(p => p.flammableMaterial != null && p.gameObject.layer == terrainLayer && p.name.StartsWith("Cube"))
            .ToList();
        if (props.Count == 0) props = AllInScene<MaterialProperties>(scene).Where(p => p.flammableMaterial != null).ToList();
        return props.GroupBy(p => p.flammableMaterial).OrderByDescending(g => g.Count()).Select(g => g.First()).FirstOrDefault();
    }

    // A box with per-face materials (submeshOf(world normal) picks the slot) and world-scaled UVs.
    static GameObject BoxPiece(string name, Vector3 centre, Quaternion rot, Vector3 size, System.Func<Vector3, int> submeshOf,
                               Material[] mats, bool terrainCollider, int layer, bool collider = true)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
        var subs = new List<int>[mats.Length];
        for (int i = 0; i < subs.Length; i++) subs[i] = new List<int>();
        Vector3 h = size * 0.5f;
        // UVs are planar in world space (offset by the piece's centre), so the logs and boards of the
        // pieces a wall is cut into around a window or door continue across the cuts
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (var nn in normals)
        {
            Vector3 u = Mathf.Abs(nn.y) > 0.5f ? Vector3.right : Vector3.up;
            Vector3 w = Vector3.Cross(nn, u);
            Vector3 c = Vector3.Scale(nn, h), du = Vector3.Scale(u, h), dw = Vector3.Scale(w, h);
            int b = v.Count;
            foreach (var p in new[] { c - du - dw, c + du - dw, c + du + dw, c - du + dw })
            {
                v.Add(p); n.Add(nn);
                float su = (Vector3.Dot(p, u) + Vector3.Dot(centre, rot * u)) / 2.5f, sv = (Vector3.Dot(p, w) + Vector3.Dot(centre, rot * w)) / 2.5f;
                uv.Add(Mathf.Abs(nn.y) > 0.5f ? new Vector2(su, sv) : new Vector2(sv, su));
            }
            int s = Mathf.Clamp(submeshOf(rot * nn), 0, mats.Length - 1);
            subs[s].AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
        mesh.subMeshCount = mats.Length;
        for (int i = 0; i < mats.Length; i++) mesh.SetTriangles(subs[i], i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        SaveMesh(mesh, "Holiday_Lodge_" + Safe(name) + "_" + (++pieceId));

        var go = new GameObject(name);
        go.transform.SetParent(wing, false);
        go.transform.position = centre;
        go.transform.rotation = rot;
        go.layer = layer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterials = mats;
        if (collider) go.AddComponent<BoxCollider>().size = size;
        if (terrainCollider && wallProps != null)
            EditorUtility.CopySerialized(wallProps, go.AddComponent<MaterialProperties>());
        return go;
    }

    // A solid from a triangle list (world space), two materials split by facing.
    static GameObject Solid(string name, List<Vector3> tris, System.Func<Vector3, int> submeshOf, Material[] mats, bool terrain)
    {
        Vector3 c = Vector3.zero;
        foreach (var p in tris) c += p;
        c /= tris.Count;
        var lists = new List<Vector3>[mats.Length];
        for (int i = 0; i < lists.Length; i++) lists[i] = new List<Vector3>();
        for (int i = 0; i + 2 < tris.Count; i += 3)
        {
            Vector3 a = tris[i] - c, b = tris[i + 1] - c, d = tris[i + 2] - c;
            Vector3 nrm = Vector3.Cross(b - a, d - a);
            if (Vector3.Dot(nrm, (a + b + d) / 3f) < 0f) { var t = b; b = d; d = t; nrm = -nrm; }
            int s = Mathf.Clamp(submeshOf(nrm.normalized), 0, mats.Length - 1);
            lists[s].Add(a); lists[s].Add(b); lists[s].Add(d);
        }
        // combine the per-material faceted meshes as submeshes
        var parts = new CombineInstance[mats.Length];
        for (int i = 0; i < mats.Length; i++)
            parts[i] = new CombineInstance { mesh = MeshKit.Faceted(name + i, lists[i]), transform = Matrix4x4.identity };
        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(parts, false, false);
        mesh.RecalculateBounds();
        SaveMesh(mesh, "Holiday_Lodge_" + Safe(name) + "_" + (++pieceId));
        var go = new GameObject(name);
        go.transform.SetParent(wing, false);
        go.transform.position = c;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;
        mc.convex = true;
        if (terrain)
        {
            go.layer = terrainLayer;
            if (wallProps != null) EditorUtility.CopySerialized(wallProps, go.AddComponent<MaterialProperties>());
        }
        return go;
    }

    static void WallX(string name, float z, float x0, float x1, float y0, float y1, List<Opening> openings, Vector3 inward,
                      Material inside, Material outside, float thick = WALL)
    {
        if (thick <= PART + 0.001f) y1 = InsetTop(y1);
        foreach (var r in WallRects(Mathf.Min(x0, x1), Mathf.Max(x0, x1), y0, y1, openings))
            BoxPiece(name, new Vector3((r.x + r.xMax) / 2f, (r.y + r.yMax) / 2f, z), Quaternion.identity,
                     new Vector3(r.width, r.height, thick), nn => Vector3.Dot(nn, inward) > 0.5f ? 0 : 1, new[] { inside, outside }, true, terrainLayer);
    }

    static void WallZ(string name, float x, float z0, float z1, float y0, float y1, List<Opening> openings, Vector3 inward,
                      Material inside, Material outside, float thick = WALL)
    {
        if (thick <= PART + 0.001f) y1 = InsetTop(y1);
        foreach (var r in WallRects(Mathf.Min(z0, z1), Mathf.Max(z0, z1), y0, y1, openings))
            BoxPiece(name, new Vector3(x, (r.y + r.yMax) / 2f, (r.x + r.xMax) / 2f), Quaternion.identity,
                     new Vector3(thick, r.height, r.width), nn => Vector3.Dot(nn, inward) > 0.5f ? 0 : 1, new[] { inside, outside }, true, terrainLayer);
    }

    // a partition that reaches a floor level stops 2 cm under it, inside the 20 cm slab, so its top
    // face never shares a plane with the floor above (that was the flickering black lines)
    static float InsetTop(float y1)
    {
        foreach (var f in new[] { F1, F2, F3, LOFTTOP })
            if (Mathf.Abs(y1 - f) < 0.001f) return y1 - 0.02f;
        return y1;
    }

    static List<Rect> WallRects(float a0, float a1, float y0, float y1, List<Opening> openings)
    {
        var rects = new List<Rect>();
        float cursor = a0;
        foreach (var o in openings.OrderBy(o => o.along))
        {
            float l = Mathf.Max(a0, o.along - o.width / 2f), r = Mathf.Min(a1, o.along + o.width / 2f);
            if (r <= l) continue;
            if (l - cursor > 0.01f) rects.Add(Rect.MinMaxRect(cursor, y0, l, y1));
            if (o.bottom - y0 > 0.01f) rects.Add(Rect.MinMaxRect(l, y0, r, Mathf.Min(o.bottom, y1)));
            if (y1 - o.top > 0.01f) rects.Add(Rect.MinMaxRect(l, Mathf.Max(o.top, y0), r, y1));
            cursor = Mathf.Max(cursor, r);
        }
        if (a1 - cursor > 0.01f) rects.Add(Rect.MinMaxRect(cursor, y0, a1, y1));
        return rects;
    }

    static void Slab(string name, Vector3 a, Vector3 b, Material top, Material bottom)
    {
        Vector3 min = Vector3.Min(a, b), max = Vector3.Max(a, b);
        BoxPiece(name, (min + max) / 2f, Quaternion.identity, max - min, nn => nn.y > 0.5f ? 0 : 1, new[] { top, bottom }, true, terrainLayer);
    }

    // Bounds of what you actually see: mesh renderers only, ignoring effect meshes (water, fire,
    // smoke, sparks) and any renderer far bigger than the rest (some props carry a huge hidden one).
    static Bounds RenderBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>()
            .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer))
            .Where(r => !new[] { "particle", "fire", "water", "smoke", "spark", "splash", "steam", "drip" }.Any(w => r.name.ToLowerInvariant().Contains(w)))
            .ToList();
        var sane = rs.Where(r => r.bounds.size.x < 6.5f && r.bounds.size.y < 6.5f && r.bounds.size.z < 6.5f).ToList();
        if (sane.Count > 0 && sane.Count < rs.Count)
            foreach (var r in rs.Except(sane))
                if (oddRenderers.Add(go.name.Split(' ')[0] + "/" + r.name)) Log("  ignoring oversized renderer " + r.name + " " + r.bounds.size.ToString("0.0") + " on " + go.name);
        if (sane.Count > 0) rs = sane;
        if (rs.Count == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Copies the house's door, turns it to sit in the wall (thin side along wallNormal), stands it
    // on `at.y` centred on `at`, adds white casing on both faces and records the opening.
    static void Door(Transform source, string name, bool exterior, Vector3 at, Vector3 wallNormal, List<Opening> openings, float scale = 1f, float thick = -1f)
    {
        if (!exterior && source == doorSrc)
        {
            // rooms off a hall or another room get an open doorway; only closets keep doors
            Doorway(name, at, wallNormal, openings, thick < 0f ? PART : thick);
            return;
        }
        if (source == null) { Warn("No door to copy for " + name); return; }
        var copy = Object.Instantiate(source.gameObject, wing);
        copy.name = source.name + " (Lodge " + name + ")";
        copy.SetActive(true);
        copy.transform.position = source.position;
        copy.transform.rotation = source.rotation;
        copy.transform.localScale = source.lossyScale * scale;
        if (thick < 0f) thick = exterior ? WALL : PART;
        bool wantThinX = Mathf.Abs(wallNormal.x) > 0.5f;
        Bounds b = RenderBounds(copy);
        if ((b.size.x < b.size.z) != wantThinX)
        {
            copy.transform.RotateAround(b.center, Vector3.up, 90f);
            b = RenderBounds(copy);
        }
        copy.transform.position += new Vector3(at.x, at.y + b.size.y / 2f + 0.005f, at.z) - b.center;
        b = RenderBounds(copy);
        if (exterior) plugsFor.Add(new KeyValuePair<GameObject, Vector3>(copy, wallNormal));
        bool alongX = !wantThinX;
        float width = (alongX ? b.size.x : b.size.z) + 0.03f;
        openings.Add(new Opening(alongX ? b.center.x : b.center.z, width, at.y - 0.02f, b.max.y + 0.015f));
        Casing(at, alongX, width, at.y, b.max.y, thick, false);
        blocked.Add(new Bounds(new Vector3(alongX ? b.center.x : at.x, at.y + 2f, alongX ? at.z : b.center.z), alongX ? new Vector3(width + 0.3f, 4f, 3.4f) : new Vector3(3.4f, 4f, width + 0.3f)));
    }

    // A closet: a pair of the white louvered bifold leaves (Closet Door_1_01 + _04, 1 x 4 m each),
    // squeezed sideways only when the opening is narrower than 2 m, in a white casing shaped like an
    // upside-down U (two jambs and a head, nothing on the floor).
    static void ClosetDoor(string name, Vector3 at, Vector3 wallNormal, List<Opening> openings, float width = 2f)
    {
        bool alongX = Mathf.Abs(wallNormal.x) < 0.5f;
        Vector3 axis = alongX ? Vector3.right : Vector3.forward;
        float leaf = width / 2f, top = at.y + 4f;
        string[] names = { "Closet Door_1_01", "Closet Door_1_04" };
        for (int i = 0; i < 2; i++)
        {
            var src = Prefab(names[i]) ?? Prefab("Closet Door_1_02");
            if (src == null) { Warn("No closet leaf for " + name); break; }
            var holder = new GameObject("Closet (Lodge " + name + (i == 0 ? ")" : " 2)"));
            holder.transform.SetParent(wing, false);
            var copy = Object.Instantiate(src.gameObject, holder.transform);
            copy.name = src.name;
            copy.SetActive(true);
            copy.transform.rotation = src.rotation;
            copy.transform.localScale = src.lossyScale;
            Bounds b = RenderBounds(copy);
            if ((b.size.x < b.size.z) == alongX) { copy.transform.RotateAround(b.center, Vector3.up, 90f); b = RenderBounds(copy); }
            copy.transform.position += holder.transform.position - b.center;     // leaf centred on the holder
            float s = leaf / Mathf.Max(0.05f, alongX ? b.size.x : b.size.z);
            holder.transform.localScale = alongX ? new Vector3(s, 1f, 1f) : new Vector3(1f, 1f, s);
            holder.transform.position = new Vector3(at.x, at.y + b.size.y / 2f + 0.005f, at.z) + axis * ((i - 0.5f) * leaf);
            top = at.y + b.size.y + 0.005f;
        }
        float w = width + 0.03f;
        openings.Add(new Opening(alongX ? at.x : at.z, w, at.y - 0.02f, top + 0.015f));
        Casing(at, alongX, w, at.y, top + 0.015f, PART, false);
        blocked.Add(new Bounds(new Vector3(at.x, at.y + 2f, at.z), alongX ? new Vector3(w + 0.3f, 4f, 3.4f) : new Vector3(3.4f, 4f, w + 0.3f)));
    }

    // A window: a copy of the house's breakable window glass scaled to 1.2 x 1.4 m, sill 0.95 m
    // above the floor, with white casing, a cross mullion and a sill.
    static void Window(Transform source, string name, Vector3 at, Vector3 wallNormal, List<Opening> openings, float W = 1.6f, float H = 2.8f, float SILL = 1.0f, bool mullion = true, float thick = WALL)
    {
        bool alongX = Mathf.Abs(wallNormal.x) < 0.5f;
        float bottom = at.y + SILL, top = bottom + H;
        Vector3 centre = new Vector3(at.x, (bottom + top) / 2f, at.z);
        if (source != null)
        {
            var holder = new GameObject("Window (Lodge " + name + ")");
            holder.transform.SetParent(wing, false);
            var copy = Object.Instantiate(source.gameObject, holder.transform);
            copy.name = source.name;
            copy.SetActive(true);
            copy.transform.position = source.position;
            copy.transform.rotation = source.rotation;
            copy.transform.localScale = source.lossyScale;
            Bounds b = RenderBounds(copy);
            if ((b.size.x < b.size.z) != !alongX)
            {
                copy.transform.RotateAround(b.center, Vector3.up, 90f);
                b = RenderBounds(copy);
            }
            holder.transform.position = b.center;
            copy.transform.SetParent(null, true);
            holder.transform.position = b.center;
            copy.transform.SetParent(holder.transform, true);
            float sw = W / Mathf.Max(0.05f, alongX ? b.size.x : b.size.z), sh = H / Mathf.Max(0.05f, b.size.y);
            float st = Mathf.Min(1f, (WALL * 0.8f) / Mathf.Max(0.02f, alongX ? b.size.z : b.size.x));
            holder.transform.localScale = alongX ? new Vector3(sw, sh, st) : new Vector3(st, sh, sw);
            holder.transform.position = centre;
            plugsFor.Add(new KeyValuePair<GameObject, Vector3>(holder, wallNormal));
        }
        openings.Add(new Opening(alongX ? at.x : at.z, W + 0.02f, bottom - 0.01f, top + 0.01f));
        blocked.Add(new Bounds(new Vector3(at.x, (bottom + top) / 2f, at.z), alongX ? new Vector3(W + 0.2f, H, 1.4f) : new Vector3(1.4f, H, W + 0.2f)));
        // frameless: no casing or mullions, so a broken window is an open gap. The cut faces of the
        // wall are lined with flush timber boards (no collider) so the opening reads as a clean hole
        // instead of chopped-off logs.
        Vector3 axis = alongX ? Vector3.right : Vector3.forward, line = new Vector3(at.x, 0f, at.z);
        float d = thick - 0.02f, t = 0.04f;
        Vector3 across = alongX ? new Vector3(W + 0.02f, t, d) : new Vector3(d, t, W + 0.02f);
        Vector3 upright = alongX ? new Vector3(t, H + 0.02f, d) : new Vector3(d, H + 0.02f, t);
        BoxPiece("Window Lining", line + Vector3.up * (top + 0.01f - t / 2f), Quaternion.identity, across, nn => 0, new[] { trimWhite }, false, 0, false);
        BoxPiece("Window Lining", line + Vector3.up * (bottom - 0.01f + t / 2f), Quaternion.identity, across, nn => 0, new[] { trimWhite }, false, 0, false);
        foreach (float sd in new[] { -1f, 1f })
            BoxPiece("Window Lining", line + axis * sd * ((W + 0.02f) / 2f - t / 2f) + Vector3.up * centre.y, Quaternion.identity, upright, nn => 0, new[] { trimWhite }, false, 0, false);
    }

    static void Casing(Vector3 at, bool alongX, float width, float bottom, float top, float wallThick, bool sill)
    {
        Vector3 axis = alongX ? Vector3.right : Vector3.forward;
        Vector3 line = new Vector3(at.x, 0f, at.z);
        float depth = wallThick + 0.08f;
        float half = width / 2f + 0.05f;
        float h = top - bottom;
        Vector3 sizeSide = alongX ? new Vector3(0.1f, h + 0.1f, depth) : new Vector3(depth, h + 0.1f, 0.1f);
        float mid = bottom + (h + 0.1f) / 2f;                // jambs run from the floor to the top of the head
        Vector3 sizeTop = alongX ? new Vector3(width + 0.2f, 0.1f, depth) : new Vector3(depth, 0.1f, width + 0.2f);
        BoxPiece("Casing", line + axis * half + Vector3.up * mid, Quaternion.identity, sizeSide, nn => 0, new[] { trimWhite }, false, 0, false);
        BoxPiece("Casing", line - axis * half + Vector3.up * mid, Quaternion.identity, sizeSide, nn => 0, new[] { trimWhite }, false, 0, false);
        BoxPiece("Casing", line + Vector3.up * (top + 0.05f), Quaternion.identity, sizeTop, nn => 0, new[] { trimWhite }, false, 0, false);
        if (sill)
            BoxPiece("Sill", line + Vector3.up * (bottom - 0.05f), Quaternion.identity, sizeTop + (alongX ? new Vector3(0, 0, 0.1f) : new Vector3(0.1f, 0, 0)), nn => 0, new[] { trimWhite }, false, 0, false);
    }

    static void Ramp(string name, Vector3 bottom, Vector3 top, float width)
    {
        Vector3 dir = top - bottom;
        var ramp = new GameObject(name);
        ramp.transform.SetParent(wing, false);
        ramp.transform.position = (bottom + top) / 2f - Vector3.up * 0.06f;
        ramp.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        ramp.AddComponent<BoxCollider>().size = new Vector3(width, 0.12f, dir.magnitude + 0.3f);
    }

    // Railing from a to b (floor level), 1 m high, with an invisible blocking wall. Rails named
    // "... Gutter" get string lights from the string-lights step.
    static void BuildRail(string name, Vector3 a, Vector3 b, Material mat, bool lights)
    {
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.05f) return;
        Vector3 dir = d / len;
        var rot = Quaternion.LookRotation(dir, Vector3.up);
        int posts = Mathf.Max(2, Mathf.CeilToInt(len / 1.2f) + 1);
        for (int i = 0; i < posts; i++)
            BoxPiece(name + "Post", a + dir * (len * i / (posts - 1)) + Vector3.up * 0.5f, rot, new Vector3(0.09f, 1.0f, 0.09f), nn => 0, new[] { mat }, false, 0, false);
        BoxPiece(name + (lights ? " Gutter" : "Top"), (a + b) / 2f + Vector3.up * 1.0f, rot, new Vector3(0.11f, 0.06f, len + 0.08f), nn => 0, new[] { mat }, false, 0, false);
        BoxPiece(name + "Low", (a + b) / 2f + Vector3.up * 0.12f, rot, new Vector3(0.07f, 0.05f, len), nn => 0, new[] { mat }, false, 0, false);
        int bal = Mathf.CeilToInt(len / 0.15f);
        var spindle = MeshKit.Box(new Vector3(0.04f, 0.83f, 0.04f));
        var parts = new List<KeyValuePair<Mesh, Matrix4x4>>();
        for (int i = 1; i < bal; i++)
            parts.Add(new KeyValuePair<Mesh, Matrix4x4>(spindle, Matrix4x4.Translate(a + dir * (len * i / bal) + Vector3.up * 0.56f)));
        if (parts.Count > 0)
            MeshObject(name + "Spindles", wing, SaveMesh(MeshKit.Combine("Spindles", parts), "Holiday_Lodge_" + Safe(name) + "_Spindles_" + (++pieceId)), mat, false);
        var block = new GameObject(name + "Block");
        block.transform.SetParent(wing, false);
        block.transform.position = (a + b) / 2f + Vector3.up * 0.6f;
        block.transform.rotation = rot;
        block.AddComponent<BoxCollider>().size = new Vector3(0.12f, 1.2f, len);
    }

    static void RoomLight(Vector3 pos, float range)
    {
        var go = new GameObject("CottageLight");
        go.transform.SetParent(wing, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.48f); l.range = range; l.intensity = 1.15f; l.shadows = LightShadows.None;
    }



    // A box of the given width (z) and thickness laid along the slope from a to b (both at zc).
    static void SlopedBox(string name, Vector3 a, Vector3 b, float width, float thick, System.Func<Vector3, int> sub, Material[] mats, bool terrain)
    {
        Vector3 d = b - a;
        Vector3 up = Vector3.Cross(Vector3.forward, d.normalized);
        if (up.y < 0f) up = -up;
        BoxPiece(name, (a + b) / 2f, Quaternion.LookRotation(Vector3.forward, up), new Vector3(d.magnitude + 0.1f, thick, width), sub, mats, terrain, terrain ? terrainLayer : 0);
    }



    static bool IsBatched(Transform t)
    {
        return t.GetComponentsInChildren<MeshFilter>().Any(mf => mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Combined Mesh"));
    }

    // A scene object to copy, by path suffix; statically batched ones (sharing one merged mesh, so
    // their size and placement come out wrong) are skipped.
    static Transform FindSrc(Scene scene, params string[] suffixes)
    {
        foreach (var s in suffixes)
        {
            var t = AllInScene<Transform>(scene).FirstOrDefault(x => x.gameObject.activeInHierarchy && !IsBakeOriginal(x) && PathOf(x).EndsWith(s) && !IsBatched(x));
            if (t != null) return t;
        }
        return null;
    }

    // Toilet (visual + collider) against a wall: tank at the wall, bowl and seat toward the room.
    static void Toilet(Vector3 wallPoint, Vector3 inward)
    {
        var rot = Quaternion.LookRotation(inward, Vector3.up);
        Vector3 f = wallPoint;
        BoxPiece("Toilet Tank", f + rot * new Vector3(0f, 1.15f, 0.25f), rot, new Vector3(1.0f, 0.75f, 0.4f), nn => 0, new[] { porcelain }, false, 0);
        BoxPiece("Toilet Lid", f + rot * new Vector3(0f, 1.55f, 0.25f), rot, new Vector3(1.05f, 0.06f, 0.45f), nn => 0, new[] { porcelain }, false, 0, false);
        var bowl = MeshObject("Toilet Bowl", wing, SaveMesh(MeshKit.Frustum(0.36f, 0.48f, 0.75f, 16), "Holiday_Lodge_ToiletBowl_" + (++pieceId)), porcelain);
        bowl.transform.position = f + rot * new Vector3(0f, 0f, 0.85f);
        bowl.transform.localScale = new Vector3(1f, 1f, 1.25f);
        bowl.transform.rotation = rot;
        BoxPiece("Toilet Seat", f + rot * new Vector3(0f, 0.78f, 0.9f), rot, new Vector3(0.95f, 0.06f, 1.15f), nn => 0, new[] { Mat("SeatWhite", new Color(0.97f, 0.97f, 0.96f), Look.Toon) }, false, 0, false);
        var col = new GameObject("Toilet Collider"); col.transform.SetParent(wing, false);
        col.transform.position = f + rot * new Vector3(0f, 0.6f, 0.65f); col.transform.rotation = rot;
        col.AddComponent<BoxCollider>().size = new Vector3(1.0f, 1.2f, 1.3f);
        blocked.Add(new Bounds(f + inward * 0.7f + Vector3.up * 0.8f, new Vector3(1.6f, 1.6f, 1.6f)));
    }

    // Vanity: cabinet with a basin, tap and a mirror above, against a wall.
    static void Vanity(Vector3 wallPoint, Vector3 inward)
    {
        var rot = Quaternion.LookRotation(inward, Vector3.up);
        Vector3 f = wallPoint;
        BoxPiece("Vanity", f + rot * new Vector3(0f, 0.55f, 0.4f), rot, new Vector3(1.6f, 1.1f, 0.8f), nn => 0, new[] { woodDark }, false, 0);
        BoxPiece("Vanity Top", f + rot * new Vector3(0f, 1.13f, 0.42f), rot, new Vector3(1.7f, 0.06f, 0.86f), nn => 0, new[] { porcelain }, false, 0, false);
        BoxPiece("Basin", f + rot * new Vector3(0f, 1.15f, 0.45f), rot, new Vector3(0.8f, 0.03f, 0.5f), nn => 0, new[] { Mat("BathWater", new Color(0.55f, 0.75f, 0.85f), Look.Toon) }, false, 0, false);
        var chrome = Mat("Chrome", new Color(0.78f, 0.8f, 0.83f), Look.Toon);
        BoxPiece("Tap", f + rot * new Vector3(0f, 1.3f, 0.12f), rot, new Vector3(0.08f, 0.3f, 0.08f), nn => 0, new[] { chrome }, false, 0, false);
        BoxPiece("Mirror", f + rot * new Vector3(0f, 2.3f, 0.03f), rot, new Vector3(1.4f, 1.3f, 0.04f), nn => 0, new[] { Mat("Mirror", new Color(0.72f, 0.82f, 0.88f), Look.Shiny) }, false, 0, false);
        BoxPiece("Mirror Frame", f + rot * new Vector3(0f, 2.3f, 0.02f), rot, new Vector3(1.55f, 1.45f, 0.03f), nn => 0, new[] { chrome }, false, 0, false);
        blocked.Add(new Bounds(f + inward * 0.4f + Vector3.up * 0.6f, new Vector3(1.8f, 1.2f, 1.8f)));
    }

    // Average height of the mesh near the given side, used to find an object's tall "back"
    // (sofa back, bed headboard, toilet tank).
    static float SideHeight(GameObject go, Vector3 dir, Bounds b)
    {
        float sum = 0f; int n = 0;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            var mr = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || mr == null || !mr.enabled) continue;
            Vector3[] verts;
            try { verts = mf.sharedMesh.vertices; } catch { continue; }
            var m = mf.transform.localToWorldMatrix;
            int stride = Mathf.Max(1, verts.Length / 600);
            for (int i = 0; i < verts.Length; i += stride)
            {
                Vector3 p = m.MultiplyPoint3x4(verts[i]);
                float t = Vector3.Dot(p - b.center, dir) / Mathf.Max(0.01f, Mathf.Abs(Vector3.Dot(b.extents, dir)));
                if (t > 0.45f) { sum += p.y - b.min.y; n++; }
            }
        }
        return n > 0 ? sum / n : 0f;
    }

    // Copies a piece of furniture, turns it to face the room (tall side or long side to the wall),
    // and stands it against the wall whose inside face is at wallCoord, centred at `along`. If it
    // would cut into a cottage wall, a doorway, a window, a client, cash or another piece, it is
    // tried again at 85% and 70% size, and otherwise left out.
    static GameObject Furniture(Transform src, string label, Vector3 wallInward, float wallCoord, float along, float floorY, Fit2 fit, float gap = 0.05f, float scale = 1f)
    {
        if (src == null) { Warn("Furniture to copy is missing for " + label); return null; }
        string why = "";
        foreach (float s in new[] { 1f, 0.85f, 0.7f })
        {
            var copy = Object.Instantiate(src.gameObject, wing);
            copy.name = src.name + " (Lodge " + label + ")";
            copy.transform.position = src.position;
            copy.transform.rotation = src.rotation;
            copy.transform.localScale = src.lossyScale * (s * scale);
            Vector3 toWall = -wallInward;
            if (fit != Fit2.Keep)
            {
                float bestScore = float.MinValue, bestYaw = 0f;
                foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    copy.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * src.rotation;
                    Bounds b = RenderBounds(copy);
                    float alongSize = Mathf.Abs(toWall.x) > 0.5f ? b.size.z : b.size.x;
                    float depthSize = Mathf.Abs(toWall.x) > 0.5f ? b.size.x : b.size.z;
                    float score = SideHeight(copy, toWall, b) - SideHeight(copy, -toWall, b);
                    if (fit == Fit2.LongAlong) score += alongSize >= depthSize ? 10f : 0f;
                    if (score > bestScore) { bestScore = score; bestYaw = yaw; }
                }
                copy.transform.rotation = Quaternion.AngleAxis(bestYaw, Vector3.up) * src.rotation;
            }
            Bounds f = RenderBounds(copy);
            Vector3 target = Mathf.Abs(wallInward.x) > 0.5f
                ? new Vector3(wallCoord + wallInward.x * (f.extents.x + gap), floorY + f.extents.y + 0.01f, along)
                : new Vector3(along, floorY + f.extents.y + 0.01f, wallCoord + wallInward.z * (f.extents.z + gap));
            copy.transform.position += target - f.center;
            Physics.SyncTransforms();
            Bounds fb = RenderBounds(copy);
            var shrunk = new Bounds(fb.center, fb.size - Vector3.one * 0.12f);
            var wallHit = Physics.OverlapBox(shrunk.center, shrunk.extents, Quaternion.identity, 1 << terrainLayer, QueryTriggerInteraction.Ignore)
                .FirstOrDefault(c => c.transform.IsChildOf(wing) && !c.transform.IsChildOf(copy.transform));
            int blockIdx = blocked.FindIndex(bb => bb.Intersects(shrunk));
            if (wallHit == null && blockIdx < 0)
            {
                blocked.Add(fb);
                if (s < 1f) Log("  " + label + " (" + src.name + ") shrunk to " + Mathf.RoundToInt(s * scale * 100f) + "% to fit.");
                return copy;
            }
            why = wallHit != null ? "wall " + wallHit.name : "keep-clear area " + blockIdx;
            Object.DestroyImmediate(copy);
        }
        Warn("  " + label + " (" + src.name + ") does not fit (" + why + "); left out.");
        return null;
    }

    static void Rug(Vector3 centre, Vector2 size, Color c)
    {
        BoxPiece("Rug", centre + Vector3.up * 0.012f, Quaternion.identity, new Vector3(size.x, 0.02f, size.y), nn => 0, new[] { Mat("Rug_" + ColorUtility.ToHtmlStringRGB(c), c, Look.Toon) }, false, 0, false);
    }

    // A wrapped present (visual only) with a ribbon cross.
    static void Present(Vector3 floor, Vector3 size, Color paper, Color ribbon, float yaw)
    {
        var rot = Quaternion.Euler(0f, yaw, 0f);
        var p = Mat("Paper_" + ColorUtility.ToHtmlStringRGB(paper), paper, Look.Toon);
        var r = Mat("Ribbon_" + ColorUtility.ToHtmlStringRGB(ribbon), ribbon, Look.Toon);
        Vector3 c = floor + Vector3.up * (size.y / 2f);
        BoxPiece("Present", c, rot, size, nn => 0, new[] { p }, false, 0, false);
        BoxPiece("Ribbon", c, rot, new Vector3(size.x + 0.02f, size.y + 0.02f, 0.06f), nn => 0, new[] { r }, false, 0, false);
        BoxPiece("Ribbon", c, rot, new Vector3(0.06f, size.y + 0.02f, size.z + 0.02f), nn => 0, new[] { r }, false, 0, false);
    }


    // ================================================================== materials

    static Material TexMaterial(string name, int size, System.Func<int, int, Color> px, float emission = 0f)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var c = new Color32[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) c[y * size + x] = px(x, y);
        tex.SetPixels32(c);
        tex.Apply();
        string path = Root + "/Textures/Holiday_" + name + ".png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.wrapMode = TextureWrapMode.Repeat; ti.sRGBTexture = true; ti.mipmapEnabled = true;
        ti.SaveAndReimport();
        var t2 = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Material m;
        if (emission > 0f)
        {
            m = new Material(Shader.Find("Standard")) { name = "Holiday_" + name };
            m.mainTexture = t2;
            m.SetFloat("_Glossiness", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", t2);
            m.SetColor("_EmissionColor", new Color(emission, emission, emission));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        else if (toonTemplate != null)
        {
            m = Object.Instantiate(toonTemplate);
            SetTextureSlot(m, "_Albedo", t2);
            SetTextureSlot(m, "_EmissionMap", null);
            m.DisableKeyword("_EMISSION_ON");
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            m.name = "Holiday_" + name;
        }
        else m = new Material(Shader.Find("Standard")) { name = "Holiday_" + name, mainTexture = t2 };
        SaveAsset(m, Root + "/Materials/Holiday_" + name + ".mat");
        return m;
    }

    static float Noise(float x, float y) { return Mathf.PerlinNoise(x, y); }

    // 256 px = 2.5 m (BoxPiece maps 2.5 m per UV tile)
    static Color LogPixel(int x, int y, Color baseC)
    {
        const float band = 256f / 6f;                 // ~0.42 m logs
        float v = (y % band) / band;
        float round = Mathf.Sin(Mathf.PI * v);
        float grain = 0.9f + 0.1f * Noise(x * 0.02f, y * 0.6f) + 0.05f * Noise(x * 0.2f, y * 0.05f);
        if (v < 0.06f || v > 0.94f) return new Color(0.86f, 0.80f, 0.68f);      // chinking
        float k = (0.55f + 0.45f * round) * grain;
        return new Color(baseC.r * k, baseC.g * k, baseC.b * k);
    }

    static void MakeLodgeMaterials()
    {
        logExt = TexMaterial("LogExterior", 256, (x, y) => LogPixel(x, y, new Color(0.62f, 0.40f, 0.22f)));
        logInt = TexMaterial("LogInterior", 256, (x, y) => LogPixel(x, y, new Color(0.80f, 0.56f, 0.33f)));
        planks = TexMaterial("PinePlanks", 256, (x, y) =>
        {
            int b = x % 21;
            float g = 0.88f + 0.12f * Noise(x * 0.3f, y * 0.02f) + (((x / 21) * 37) % 5) * 0.015f;
            if (b < 1) g *= 0.6f;
            return new Color(0.84f * g, 0.64f * g, 0.42f * g);
        });
        ceiling = TexMaterial("CeilingPlanks", 256, (x, y) =>
        {
            int b = y % 21;
            float g = 0.88f + 0.12f * Noise(x * 0.02f, y * 0.3f);
            if (b < 1) g *= 0.65f;
            return new Color(0.80f * g, 0.60f * g, 0.40f * g);
        }, 0.55f);
        // fieldstone: nearest of 46 scattered stones, mortar between them
        var rng = new System.Random(7);
        var pts = Enumerable.Range(0, 46).Select(i => new Vector2((float)rng.NextDouble() * 256f, (float)rng.NextDouble() * 256f)).ToArray();
        var tones = pts.Select(p => 0.5f + (float)rng.NextDouble() * 0.35f).ToArray();
        stone = TexMaterial("Fieldstone", 256, (x, y) =>
        {
            float d1 = 1e9f, d2 = 1e9f; int best = 0;
            for (int i = 0; i < pts.Length; i++)
                for (int ox = -1; ox <= 1; ox++) for (int oy = -1; oy <= 1; oy++)
                {
                    float dx = x - (pts[i].x + ox * 256f), dy = y - (pts[i].y + oy * 256f);
                    float d = dx * dx + dy * dy;
                    if (d < d1) { d2 = d1; d1 = d; best = i; } else if (d < d2) d2 = d;
                }
            if (Mathf.Sqrt(d2) - Mathf.Sqrt(d1) < 3f) return new Color(0.78f, 0.75f, 0.70f);
            float t = tones[best] * (0.9f + 0.1f * Noise(x * 0.1f, y * 0.1f));
            return new Color(t * 1.0f, t * 0.96f, t * 0.9f);
        });
        roofMat = TexMaterial("MetalRoof", 256, (x, y) =>
        {
            int b = x % 51;
            float g = b < 3 ? 1.35f : 1f;
            return new Color(0.19f * g, 0.24f * g, 0.22f * g);
        });
        trimWhite = Mat("TimberDark", new Color(0.30f, 0.19f, 0.11f), Look.Toon);
        woodDark = trimWhite;
        blackMetal = Mat("BlackMetal", new Color(0.09f, 0.09f, 0.1f), Look.Toon);
        porcelain = Mat("Porcelain", new Color(0.92f, 0.93f, 0.94f), Look.Toon);
        snowMat = Mat("Snow", SnowWhite, Look.Toon);
        iceMat = Mat("Ice", new Color(0.70f, 0.86f, 0.95f), Look.Shiny);
        wood = SceneMat("Wood_D_07", new Color(0.55f, 0.38f, 0.25f));
        carpet = SceneMat("Carpet_D_04", new Color(0.6f, 0.2f, 0.2f));
        hardwood = SceneMat("Hardwood Floor_D_02", new Color(0.55f, 0.35f, 0.2f));
        tile = Mat("BathTile", new Color(0.78f, 0.86f, 0.88f), Look.Toon);
        drywall = Mat("WarmPlaster", new Color(0.93f, 0.88f, 0.80f), Look.Toon);
    }

    // ================================================================== shell

    static List<Opening>[] Sides() { return new[] { new List<Opening>(), new List<Opening>(), new List<Opening>(), new List<Opening>() }; }   // S, N, W, E

    static void BuildShell()
    {
        float wS = Z0 + WALL / 2f, wN = Z1 - WALL / 2f, wW = X0 + WALL / 2f, wE = X1 - WALL / 2f;

        // foundation: stone sides, hardwood main floor on top
        BoxPiece("Lodge Foundation", new Vector3((X0 + X1) / 2f, F0 / 2f, (Z0 + Z1) / 2f), Quaternion.identity, new Vector3(X1 - X0, F0, Z1 - Z0),
                 n => n.y > 0.5f ? 0 : 1, new[] { hardwood, stone }, true, terrainLayer);

        var g = Sides(); var u = Sides(); var t = Sides(); var l = Sides();
        // ---- main floor
        Door(doorSrc, "Front L", true, new Vector3(wW, F0, 5.95f), Vector3.left, g[2]);
        Door(doorSrc, "Front R", true, new Vector3(wW, F0, 8.05f), Vector3.left, g[2]);
        Window(winSrc, "Library W", new Vector3(wW, F0, -0.75f), Vector3.left, g[2]);
        Window(winSrc, "Powder W", new Vector3(wW, F0, 19.2f), Vector3.left, g[2], 1.0f, 1.2f, 2.4f, false);
        Window(winSrc, "Library S", new Vector3(14.25f, F0, wS), Vector3.back, g[0]);
        foreach (float x in new[] { 22f, 25f, 31f, 34f })
            Window(winSrc, "Great S" + x, new Vector3(x, F0, wS), Vector3.back, g[0], 2.2f, 3.6f, 0.5f);
        Door(doorSrc, "Deck", true, new Vector3(28f, F0, wS), Vector3.back, g[0]);
        Window(winSrc, "Games S", new Vector3(40.4f, F0, wS), Vector3.back, g[0]);
        Door(doorSrc, "Games Deck", true, new Vector3(43.8f, F0, wS), Vector3.back, g[0]);
        Window(winSrc, "Games E", new Vector3(wE, F0, 5.8f), Vector3.right, g[3]);
        Door(doorSrc, "Back", true, new Vector3(wE, F0, 20.25f), Vector3.right, g[3]);
        Window(winSrc, "Kitchen N1", new Vector3(21.6f, F0, wN), Vector3.forward, g[1]);
        Window(winSrc, "Kitchen N2", new Vector3(24.4f, F0, wN), Vector3.forward, g[1], 2.2f, 2.0f, 1.6f);
        Window(winSrc, "Powder N", new Vector3(14.25f, F0, wN), Vector3.forward, g[1], 1.0f, 1.2f, 2.4f, false);
        // ---- second
        foreach (float x in new[] { 22f, 25f, 28f, 31f, 34f })
            Window(winSrc, "Great S2 " + x, new Vector3(x, F1, wS), Vector3.back, u[0], 2.2f, 3.6f, 0.4f);
        Window(winSrc, "Bed2 S", new Vector3(14.25f, F1, wS), Vector3.back, u[0]);
        Window(winSrc, "Bed2 W", new Vector3(wW, F1, 5.6f), Vector3.left, u[2]);
        Window(winSrc, "Bath2 W", new Vector3(wW, F1, 19.2f), Vector3.left, u[2], 1.0f, 1.2f, 2.4f, false);
        Window(winSrc, "Kids S", new Vector3(41.75f, F1, wS), Vector3.back, u[0]);
        Window(winSrc, "Primary N1", new Vector3(19.6f, F1, wN), Vector3.forward, u[1]);
        Window(winSrc, "Primary N2", new Vector3(28.4f, F1, wN), Vector3.forward, u[1]);
        Window(winSrc, "Ensuite N", new Vector3(36.0f, F1, wN), Vector3.forward, u[1], 1.2f, 1.2f, 2.4f, false);
        // ---- third
        Window(winSrc, "GuestA S", new Vector3(16f, F2, wS), Vector3.back, t[0]);
        Window(winSrc, "GuestA W", new Vector3(wW, F2, 5.6f), Vector3.left, t[2]);
        Window(winSrc, "Gift S", new Vector3(28.4f, F2, wS), Vector3.back, t[0]);
        Window(winSrc, "Office S", new Vector3(34.0f, F2, wS), Vector3.back, t[0]);
        Window(winSrc, "GuestB S", new Vector3(41.75f, F2, wS), Vector3.back, t[0]);
        Window(winSrc, "GuestB E", new Vector3(wE, F2, 5.6f), Vector3.right, t[3]);
        Window(winSrc, "GuestC W", new Vector3(wW, F2, 15.2f), Vector3.left, t[2]);
        Window(winSrc, "Bath3 N", new Vector3(23f, F2, wN), Vector3.forward, t[1], 1.0f, 1.2f, 2.4f, false);
        Window(winSrc, "Media N", new Vector3(32f, F2, wN), Vector3.forward, t[1]);
        // ---- loft (gable ends)
        Window(winSrc, "Loft W", new Vector3(wW, F3, 9f), Vector3.left, l[2], 3.0f, 2.6f, 0.6f);
        Window(winSrc, "Loft E", new Vector3(wE, F3, 9f), Vector3.right, l[3], 3.0f, 2.6f, 0.6f);

        var floors = new[] { new[] { F0, F1 }, new[] { F1, F2 }, new[] { F2, F3 } };
        var ops = new[] { g, u, t };
        string[] fl = { "G", "2", "3" };
        for (int f = 0; f < 3; f++)
        {
            float y0 = floors[f][0], y1 = floors[f][1];
            WallX("Lodge S " + fl[f], wS, X0, X1, y0, y1, ops[f][0], Vector3.forward, logInt, logExt, WALL);
            WallX("Lodge N " + fl[f], wN, X0, X1, y0, y1, ops[f][1], Vector3.back, logInt, logExt, WALL);
            WallZ("Lodge W " + fl[f], wW, Z0 + WALL, Z1 - WALL, y0, y1, ops[f][2], Vector3.right, logInt, logExt, WALL);
            WallZ("Lodge E " + fl[f], wE, Z0 + WALL, Z1 - WALL, y0, y1, ops[f][3], Vector3.left, logInt, logExt, WALL);
        }
        // loft level: knee walls on the long sides, full walls on the gable ends up to the loft ceiling
        WallX("Lodge S Knee", wS, X0, X1, F3, EAVE, new List<Opening>(), Vector3.forward, logInt, logExt, WALL);
        WallX("Lodge N Knee", wN, X0, X1, F3, EAVE, new List<Opening>(), Vector3.back, logInt, logExt, WALL);
        foreach (var e in new[] { new KeyValuePair<float, int>(wW, 2), new KeyValuePair<float, int>(wE, 3) })
        {
            Vector3 inward = e.Value == 2 ? Vector3.right : Vector3.left;
            WallZ("Lodge End Loft", e.Key, LZ0, LZ1, F3, LOFTTOP, l[e.Value], inward, logInt, logExt, WALL);
            WallZ("Lodge End Knee", e.Key, Z0 + WALL, LZ0, F3, EAVE, new List<Opening>(), inward, logInt, logExt, WALL);
            WallZ("Lodge End Knee", e.Key, LZ1, Z1 - WALL, F3, EAVE, new List<Opening>(), inward, logInt, logExt, WALL);
        }

        // ---- floors (the great-room void and the stair well are left open)
        Slab("Floor2 A", new Vector3(iW, F1 - 0.2f, iS), new Vector3(VX0, F1, iN), hardwood, ceiling);
        Slab("Floor2 B", new Vector3(VX0, F1 - 0.2f, VZ1), new Vector3(CX0, F1, iN), hardwood, ceiling);
        Slab("Floor2 Landing", new Vector3(32f, F1 - 0.2f, 6f), new Vector3(VX1, F1, VZ1), hardwood, ceiling);
        Slab("Floor2 C", new Vector3(CX0, F1 - 0.2f, iS), new Vector3(iE, F1, CZ0), hardwood, ceiling);
        Slab("Floor2 D", new Vector3(WX1, F1 - 0.2f, CZ0), new Vector3(iE, F1, iN), hardwood, ceiling);
        Slab("Floor2 E", new Vector3(CX0, F1 - 0.2f, WZ1), new Vector3(WX1, F1, iN), hardwood, ceiling);
        foreach (var fy in new[] { F2, F3 })
        {
            string n = fy == F2 ? "Floor3" : "LoftFloor";
            Slab(n + " A", new Vector3(iW, fy - 0.2f, iS), new Vector3(WX0, fy, iN), hardwood, ceiling);
            Slab(n + " B", new Vector3(WX1, fy - 0.2f, iS), new Vector3(iE, fy, iN), hardwood, ceiling);
            Slab(n + " C", new Vector3(WX0, fy - 0.2f, iS), new Vector3(WX1, fy, CZ0), hardwood, ceiling);
            Slab(n + " D", new Vector3(WX0, fy - 0.2f, WZ1), new Vector3(WX1, fy, iN), hardwood, ceiling);
        }
        Slab("Loft Ceiling", new Vector3(iW, LOFTTOP - 0.2f, LZ0), new Vector3(iE, LOFTTOP, LZ1), ceiling, ceiling);
        // floor finishes
        FloorFinish(new Vector3(VX0, F0, 10f), new Vector3(32f, F0, iN), tile);                 // kitchen
        FloorFinish(new Vector3(iW, F0, 16.1f), new Vector3(VX0, F0, iN), tile);                // powder room
        FloorFinish(new Vector3(30f, F1, 16f), new Vector3(CX0, F1, iN), tile);                 // ensuite
        FloorFinish(new Vector3(iW, F1, 12f), new Vector3(VX0, F1, iN), tile);                  // bathroom 2
        FloorFinish(new Vector3(20f, F2, 12f), new Vector3(26f, F2, iN), tile);                 // bathroom 3
        // great-room beams under the ceiling
        for (float z = -2.0f; z <= 6.5f; z += 2.8f)
            BoxPiece("Beam", new Vector3((VX0 + VX1) / 2f, F2 - 0.5f, z), Quaternion.identity, new Vector3(VX1 - VX0, 0.5f, 0.4f), nn => 0, new[] { woodDark }, false, 0, false);
        Log("Lodge shell: 36 x 26 m on a stone foundation; floors at " + F0 + ", " + F1 + ", " + F2 + ", loft " + F3 + ".");
    }

    // Interior partitions, room by room (see the plan in the file header).
    static void BuildInteriorWalls()
    {
        // ---------------- main floor
        var w18 = new List<Opening> { new Opening(7f, 4.0f, F0, F0 + 4.3f) };                    // foyer -> great room archway
        Door(doorSrc, "Powder", false, new Vector3(VX0, F0, 20.2f), Vector3.right, w18);
        WallZ("Main W18", VX0, iS, iN, F0, F1, w18, Vector3.right, logInt, planks, PART);
        var lib = new List<Opening>();
        Door(doorSrc, "Library", false, new Vector3(14.25f, F0, 2f), Vector3.back, lib);
        WallX("Library N", 2f, iW, VX0, F0, F1, lib, Vector3.forward, planks, logInt, PART);
        var coat = new List<Opening>();
        ClosetDoor("Coat closet", new Vector3(14.25f, F0, 12f), Vector3.forward, coat);
        WallX("Coat S", 12f, iW, VX0, F0, F1, coat, Vector3.back, drywall, logInt, PART);
        WallX("Coat N", 16f, iW, VX0, F0, F1, new List<Opening>(), Vector3.forward, tile, drywall, PART);
        var e38 = new List<Opening> { new Opening(6.5f, 2.0f, F0, F0 + 4.1f), new Opening(10f, 3.0f, F0, F0 + 4.1f) };
        WallZ("Main E38", CX0, iS, iN, F0, F1, e38, Vector3.left, logInt, planks, PART);
        WallX("Games N", VZ1, CX0, iE, F0, F1, new List<Opening>(), Vector3.back, planks, planks, PART);
        var pan = new List<Opening>();
        ClosetDoor("Pantry", new Vector3(35f, F0, 17f), Vector3.back, pan);
        WallX("Pantry S", 17f, 32f, CX0, F0, F1, pan, Vector3.forward, drywall, planks, PART);
        WallZ("Pantry W", 32f, 17f, iN, F0, F1, new List<Opening>(), Vector3.right, drywall, planks, PART);
        WallZ("Core E", CX1, CZ0, iN, F0, F1, new List<Opening>(), Vector3.left, wood, planks, PART);   // core | corridor strip
        WallX("Core N", CZN, CX0, CX1, F0, F1, new List<Opening>(), Vector3.back, wood, planks, PART);
        // corridor strip x 42.6..45.5 links the hall to the mudroom; open at both ends

        // ---------------- second floor
        var g8w = new List<Opening>();
        Door(doorSrc, "Bedroom 2", false, new Vector3(14f, F1, VZ1), Vector3.back, g8w);
        WallX("Gallery S W", VZ1, iW, VX0, F1, F2, g8w, Vector3.back, planks, planks, PART);
        var g8e = new List<Opening>();
        Door(doorSrc, "Kids", false, new Vector3(41.5f, F1, VZ1), Vector3.back, g8e);
        WallX("Gallery S E", VZ1, CX0, iE, F1, F2, g8e, Vector3.back, planks, planks, PART);
        var g12 = new List<Opening>();
        Door(doorSrc, "Bath 2", false, new Vector3(14f, F1, CZ0), Vector3.forward, g12);
        Door(doorSrc, "Primary", false, new Vector3(22f, F1, CZ0), Vector3.forward, g12);
        WallX("Gallery N", CZ0, iW, CX0, F1, F2, g12, Vector3.forward, planks, planks, PART);
        var lin = new List<Opening>();
        ClosetDoor("Linen", new Vector3(CLOSETX, F1, CZ0), Vector3.forward, lin, 1.8f);   // a stud and a half of wall after the stair casing
        lin.Add(SecretHole);                                                                 // the hall wire goes into the closet here (HolidayLodgeSecret.cs)
        WallX("Linen S", CZ0, CX1, iE, F1, F2, lin, Vector3.back, planks, drywall, PART);
        WallZ("Void W", VX0, iS, VZ1, F1, F2, new List<Opening>(), Vector3.right, logInt, planks, PART);
        WallZ("Void E", VX1, iS, VZ1, F1, F2, new List<Opening>(), Vector3.left, logInt, planks, PART);
        WallZ("Bath2 E", VX0, CZ0, iN, F1, F2, new List<Opening>(), Vector3.left, planks, tile, PART);
        var p30 = new List<Opening>();
        ClosetDoor("Walk-in", new Vector3(30f, F1, 14.2f), Vector3.right, p30);
        Door(doorSrc, "Ensuite", false, new Vector3(30f, F1, 18.7f), Vector3.right, p30);
        WallZ("Primary E30", 30f, CZ0, iN, F1, F2, p30, Vector3.left, planks, drywall, PART);
        WallX("Walk-in N", 16f, 30f, CX0, F1, F2, new List<Opening>(), Vector3.back, drywall, tile, PART);
        WallZ("Core W 2", CX0, CZ0, iN, F1, F2, new List<Opening>(), Vector3.right, wood, drywall, PART);
        WallZ("Core E 2", CX1, CZ0, iN, F1, F2, new List<Opening>(), Vector3.left, wood, drywall, PART);
        WallX("Core N 2", CZN, CX0, CX1, F1, F2, new List<Opening>(), Vector3.back, wood, drywall, PART);

        // ---------------- third floor
        var c8 = new List<Opening>();
        foreach (var d in new[] { new KeyValuePair<string, float>("Guest A", 16f), new KeyValuePair<string, float>("Gift", 30.5f), new KeyValuePair<string, float>("Office", 34.6f), new KeyValuePair<string, float>("Guest B", 41.5f) })
            Door(doorSrc, d.Key, false, new Vector3(d.Value, F2, VZ1), Vector3.back, c8);
        WallX("Corridor S", VZ1, iW, iE, F2, F3, c8, Vector3.back, planks, planks, PART);
        var c12 = new List<Opening>();
        foreach (var d in new[] { new KeyValuePair<string, float>("Guest C", 15f), new KeyValuePair<string, float>("Bath 3", 23f), new KeyValuePair<string, float>("Media", 32f) })
            Door(doorSrc, d.Key, false, new Vector3(d.Value, F2, CZ0), Vector3.forward, c12);
        WallX("Corridor N", CZ0, iW, CX0, F2, F3, c12, Vector3.forward, planks, planks, PART);
        var st = new List<Opening>();
        ClosetDoor("Storage", new Vector3(CLOSETX, F2, CZ0), Vector3.forward, st, 1.8f);
        WallX("Storage S", CZ0, CX1, iE, F2, F3, st, Vector3.back, planks, drywall, PART);
        WallZ("GuestA-Gift", 22f, iS, VZ1, F2, F3, new List<Opening>(), Vector3.left, planks, planks, PART);
        WallZ("Gift-Office", 32f, iS, VZ1, F2, F3, new List<Opening>(), Vector3.left, planks, planks, PART);
        WallZ("Office-GuestB", CX0, iS, VZ1, F2, F3, new List<Opening>(), Vector3.left, planks, planks, PART);
        WallZ("Gift Nook", 24.6f, iS, 2.0f, F2, F3, new List<Opening>(), Vector3.right, planks, planks, PART);
        WallZ("GuestC-Bath", 20f, CZ0, iN, F2, F3, new List<Opening>(), Vector3.left, planks, tile, PART);
        WallZ("Bath-Media", 26f, CZ0, iN, F2, F3, new List<Opening>(), Vector3.right, planks, tile, PART);
        WallZ("Core W 3", CX0, CZ0, iN, F2, F3, new List<Opening>(), Vector3.right, wood, planks, PART);
        WallZ("Core E 3", CX1, CZ0, iN, F2, F3, new List<Opening>(), Vector3.left, wood, drywall, PART);
        WallX("Core N 3", CZN, CX0, CX1, F2, F3, new List<Opening>(), Vector3.back, wood, drywall, PART);

        // ---------------- loft
        WallX("Loft S", LZ0, iW, iE, F3, LOFTTOP, new List<Opening>(), Vector3.forward, logInt, logInt, PART);
        WallX("Loft N", LZ1, iW, iE, F3, LOFTTOP, new List<Opening>(), Vector3.back, logInt, logInt, PART);
        WallZ("Loft Core W", CX0, CZ0, LZ1, F3, LOFTTOP, new List<Opening>(), Vector3.right, wood, planks, PART);
        WallZ("Loft Core E", CX1, CZ0, LZ1, F3, LOFTTOP, new List<Opening>(), Vector3.left, wood, planks, PART);
        var lc = new List<Opening>();
        ClosetDoor("Loft closet", new Vector3(14.5f, F3, 4.25f), Vector3.right, lc);
        WallZ("Loft Closet E", 14.5f, LZ0, 6.5f, F3, LOFTTOP, lc, Vector3.left, drywall, planks, PART);
        WallX("Loft Closet N", 6.5f, iW, 14.5f, F3, LOFTTOP, new List<Opening>(), Vector3.back, drywall, planks, PART);
    }

    // Grand stair in the great room (main floor -> gallery) and the U-shaped core to every floor.
    static void BuildStairs()
    {
        FlightX("Grand Stair", 6.1f, 7.9f, 20f, 32f, F0, F1, 24);
        BuildRail("GrandRail", new Vector3(20f, F0, 6.05f), new Vector3(32f, F1, 6.05f), woodDark, false);
        BuildRail("LandingRail", new Vector3(32f, F1, 6.05f), new Vector3(VX1, F1, 6.05f), woodDark, false);
        BuildRail("GalleryRail", new Vector3(VX0, F1, VZ1 + 0.05f), new Vector3(32f, F1, VZ1 + 0.05f), woodDark, false);
        var core = new[] { F0, F1, F2, F3 };
        for (int f = 0; f < 3; f++)
        {
            float y0 = core[f], y1 = core[f + 1], ym = (y0 + y1) / 2f;
            Flight("Core W", WX0, 40.2f, CZ0, LANDZ, y0, ym, 12);
            Slab("Core Landing", new Vector3(WX0, ym - 0.25f, LANDZ), new Vector3(WX1, ym, WZ1), wood, ceiling);
            Flight("Core E", 40.4f, WX1, LANDZ, CZ0, ym, y1, 12);
            WallZ("Newel", 40.3f, CZ0, LANDZ, y0, y1 + (f == 2 ? 1.1f : 0f), new List<Opening>(), Vector3.right, wood, wood, 0.1f);
            // the way out of the core: a cased opening with a header wall above it, so the hall reads
            // stair casing | wall | closet instead of one long gap
            var coreOpen = new List<Opening> { new Opening((CX0 + CX1) / 2f + 0.0f, CX1 - CX0 - 0.3f, y0 - 0.02f, y0 + COREOPEN) };
            WallX("Core S", CZ0, CX0, CX1, y0, y1, coreOpen, Vector3.forward, wood, planks, PART);
            Casing(new Vector3((CX0 + CX1) / 2f, y0, CZ0), true, CX1 - CX0 - 0.3f, y0, y0 + COREOPEN, PART, false);
        }
        BuildRail("LoftWellRail", new Vector3(WX0, F3, CZ0 + 0.05f), new Vector3(40.3f, F3, CZ0 + 0.05f), woodDark, false);
    }

    // A straight flight along x (zA..zB wide) from (xs, ys) to (xe, ye).
    static void FlightX(string name, float zA, float zB, float xs, float xe, float ys, float ye, int steps)
    {
        float dir = Mathf.Sign(xe - xs), run = Mathf.Abs(xe - xs) / steps, rise = (ye - ys) / steps, w = zB - zA, zc = (zA + zB) / 2f;
        var treads = new List<KeyValuePair<Mesh, Matrix4x4>>();
        var runner = new List<KeyValuePair<Mesh, Matrix4x4>>();
        for (int i = 0; i < steps; i++)
        {
            float top = ys + rise * (i + 1), xc = xs + dir * run * (i + 0.5f), under = ys + rise * i - 0.35f;
            treads.Add(new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Box(new Vector3(run + 0.02f, top - under, w)), Matrix4x4.Translate(new Vector3(xc, (top + under) / 2f, zc))));
            runner.Add(new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Box(new Vector3(run + 0.02f, 0.012f, w * 0.6f)), Matrix4x4.Translate(new Vector3(xc, top + 0.006f, zc))));
        }
        MeshObject(name, wing, SaveMesh(MeshKit.Combine(name, treads), "Holiday_Lodge_" + Safe(name) + "_" + (++pieceId)), wood);
        MeshObject(name + " Runner", wing, SaveMesh(MeshKit.Combine(name + "R", runner), "Holiday_Lodge_" + Safe(name) + "_R_" + (++pieceId)), carpet, false);
        Ramp(name + " Collision", new Vector3(xs, ys, zc), new Vector3(xe, ye, zc), w);
    }

    // ================================================================== roof, chimney, fireplace, corners

    static float RoofAt(float z) { return EAVE + (13f - Mathf.Abs(z - RIDGEZ)) * (RIDGE - EAVE) / 13f; }

    static List<Vector3> SwapXZ(List<Vector3> tris) { return tris.Select(v => new Vector3(v.z, v.y, v.x)).ToList(); }

    static void BuildRoofAndChimney()
    {
        const float over = 0.9f;
        float pitch = (RIDGE - EAVE) / 13f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 eave = new Vector3(0f, EAVE - over * pitch, side < 0 ? Z0 - over : Z1 + over);
            Vector3 ridge = new Vector3(0f, RIDGE, RIDGEZ);
            Vector3 dir = ridge - eave;
            Vector3 up = Vector3.Cross(Vector3.right, dir.normalized);
            if (up.y < 0f) up = -up;
            Vector3 mid = (eave + ridge) / 2f;
            BoxPiece("Lodge Roof " + (side < 0 ? "S" : "N"), new Vector3((X0 + X1) / 2f, mid.y + 0.15f, mid.z), Quaternion.LookRotation(dir.normalized, up),
                     new Vector3(X1 - X0 + 2f * over, 0.3f, dir.magnitude + 0.12f), nn => nn.y > 0.3f ? 0 : 1, new[] { roofMat, woodDark }, false, 0);
            BoxPiece("Lodge Eave Gutter", new Vector3((X0 + X1) / 2f, eave.y - 0.08f, eave.z), Quaternion.identity, new Vector3(X1 - X0 + 2f * over, 0.18f, 0.18f), nn => 0, new[] { woodDark }, false, 0, false);
        }
        BoxPiece("RidgeCap", new Vector3((X0 + X1) / 2f, RIDGE + 0.3f, RIDGEZ), Quaternion.identity, new Vector3(X1 - X0 + 1.8f, 0.18f, 0.5f), nn => 0, new[] { blackMetal }, false, 0, false);
        // gable ends: side triangles below the loft ceiling, and the top piece above it
        foreach (float x in new[] { X0 + WALL / 2f, X1 - WALL / 2f })
        {
            float x0 = x - WALL / 2f, x1 = x + WALL / 2f;
            var polys = new[]
            {
                new[] { new Vector2(Z0, EAVE), new Vector2(LZ0, EAVE), new Vector2(LZ0, RoofAt(LZ0)) },
                new[] { new Vector2(LZ1, EAVE), new Vector2(Z1, EAVE), new Vector2(LZ1, RoofAt(LZ1)) },
                new[] { new Vector2(LZ0, LOFTTOP), new Vector2(LZ1, LOFTTOP), new Vector2(LZ1, RoofAt(LZ1)), new Vector2(RIDGEZ, RIDGE), new Vector2(LZ0, RoofAt(LZ0)) },
            };
            foreach (var p in polys)
                Solid("Gable", SwapXZ(MeshKit.PrismTriangles(p, x0, x1)), nn => 0, new[] { logExt }, true);
            // round attic window high in the gable
            float off = x < 20f ? -0.28f : 0.28f;
            var glass = MeshObject("GableWindow", wing, SaveMesh(MeshKit.Cylinder(1.0f, 0.05f, 20), "Holiday_Lodge_GableGlass_" + (++pieceId)), Mat("NightGlass", new Color(0.95f, 0.75f, 0.45f), Look.Glow), false);
            glass.transform.position = new Vector3(x + off, 25.6f, RIDGEZ);
            glass.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            var rim = MeshObject("GableWindowRim", wing, SaveMesh(MeshKit.Torus(1.0f, 0.12f, 24, 8), "Holiday_Lodge_GableRim_" + (++pieceId)), blackMetal, false);
            rim.transform.position = glass.transform.position;
            rim.transform.rotation = glass.transform.rotation;
        }

        // two-storey stone fireplace on the great room's east wall; the chimney runs up and out
        float fx0 = 36.3f, fx1 = 37.9f, fz0 = 0.6f, fz1 = 4.4f, fzc = (fz0 + fz1) / 2f;
        BoxPiece("Chimney", new Vector3((fx0 + fx1) / 2f, (F0 + 29.6f) / 2f, fzc), Quaternion.identity, new Vector3(fx1 - fx0, 29.6f - F0, fz1 - fz0), nn => 0, new[] { stone }, true, terrainLayer);
        BoxPiece("ChimneyCap", new Vector3((fx0 + fx1) / 2f, 29.7f, fzc), Quaternion.identity, new Vector3(fx1 - fx0 + 0.3f, 0.2f, fz1 - fz0 + 0.3f), nn => 0, new[] { blackMetal }, false, 0, false);
        BoxPiece("Hearth", new Vector3(fx0 - 0.5f, F0 + 0.2f, fzc), Quaternion.identity, new Vector3(1.0f, 0.4f, fz1 - fz0 + 0.8f), nn => 0, new[] { stone }, false, 0);
        BoxPiece("Firebox", new Vector3(fx0 - 0.01f, F0 + 1.3f, fzc), Quaternion.identity, new Vector3(0.03f, 1.6f, 2.0f), nn => 0, new[] { Mat("Soot", new Color(0.06f, 0.05f, 0.05f), Look.Toon) }, false, 0, false);
        BoxPiece("Embers", new Vector3(fx0 - 0.25f, F0 + 0.5f, fzc), Quaternion.identity, new Vector3(0.4f, 0.12f, 1.3f), nn => 0, new[] { Mat("Embers", new Color(1f, 0.45f, 0.1f), Look.Glow) }, false, 0, false);
        for (int i = 0; i < 3; i++)
        {
            var log = MeshObject("FireLog", wing, SaveMeshOnce("Holiday_Lodge_FireLog", () => CenteredCylinder(0.14f, 1.3f, 10)), wood, false);
            log.transform.position = new Vector3(fx0 - 0.3f, F0 + 0.65f + i * 0.12f, fzc - 0.65f);
            log.transform.rotation = Quaternion.Euler(90f, i * 25f - 25f, 0f);
        }
        BoxPiece("Mantel", new Vector3(fx0 - 0.25f, F0 + 2.55f, fzc), Quaternion.identity, new Vector3(0.55f, 0.32f, fz1 - fz0 + 0.6f), nn => 0, new[] { woodDark }, false, 0, false);
        var glow = new GameObject("FireGlow");
        glow.transform.SetParent(wing, false);
        glow.transform.position = new Vector3(fx0 - 1.2f, F0 + 1.0f, fzc);
        var gl = glow.AddComponent<Light>();
        gl.type = LightType.Point; gl.color = new Color(1f, 0.55f, 0.25f); gl.range = 8f; gl.intensity = 1.8f; gl.shadows = LightShadows.None;
        var red = Mat("Red", Red, Look.Toon); var white = Mat("Snow", SnowWhite, Look.Toon); var pine = Mat("Pine", Pine, Look.Toon);
        for (int i = 0; i < 5; i++)
        {
            float z = fz0 + 0.5f + i * 0.7f; var m = i % 2 == 1 ? pine : red;
            BoxPiece("Stocking", new Vector3(fx0 - 0.55f, F0 + 2.1f, z), Quaternion.identity, new Vector3(0.08f, 0.6f, 0.22f), nn => 0, new[] { m }, false, 0, false);
            BoxPiece("StockingToe", new Vector3(fx0 - 0.55f, F0 + 1.85f, z + 0.11f), Quaternion.identity, new Vector3(0.08f, 0.14f, 0.3f), nn => 0, new[] { m }, false, 0, false);
            BoxPiece("StockingCuff", new Vector3(fx0 - 0.56f, F0 + 2.38f, z), Quaternion.identity, new Vector3(0.09f, 0.12f, 0.25f), nn => 0, new[] { white }, false, 0, false);
        }
        var wr = MeshObject("ChimneyWreath", wing, SaveMesh(MeshKit.Torus(0.9f, 0.25f, 28, 10), "Holiday_Lodge_ChimneyWreath"), Mat("Wreath", WreathGreen, Look.Toon), false);
        wr.transform.position = new Vector3(fx0 - 0.2f, F0 + 5.2f, fzc);
        wr.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        BoxPiece("ChimneyBow", new Vector3(fx0 - 0.26f, F0 + 4.35f, fzc), Quaternion.identity, new Vector3(0.1f, 0.3f, 0.7f), nn => 0, new[] { red }, false, 0, false);
        blocked.Add(new Bounds(new Vector3(fx0 - 1.5f, F0 + 1.5f, fzc), new Vector3(3.2f, 3f, fz1 - fz0 + 1.2f)));
    }

    // Saddle-notched log ends sticking out at the four corners.
    static void BuildLogCorners()
    {
        var logEnd = Mat("LogEnd", new Color(0.66f, 0.45f, 0.26f), Look.Toon);
        var cyl = CenteredCylinder(0.21f, 1.3f, 10);
        foreach (var c in new[] { new Vector2(X0, Z0), new Vector2(X1, Z0), new Vector2(X0, Z1), new Vector2(X1, Z1) })
        {
            var parts = new List<KeyValuePair<Mesh, Matrix4x4>>();
            float sx = c.x < 20f ? -1f : 1f, sz = c.y < 5f ? -1f : 1f;
            int i = 0;
            for (float y = F0 + 0.21f; y < EAVE; y += 0.42f, i++)
            {
                bool alongX = i % 2 == 0;
                Vector3 p = alongX ? new Vector3(c.x + sx * 0.05f, y, c.y - sz * WALL / 2f) : new Vector3(c.x - sx * WALL / 2f, y, c.y + sz * 0.05f);
                var rot = alongX ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(90f, 0f, 0f);
                parts.Add(new KeyValuePair<Mesh, Matrix4x4>(cyl, Matrix4x4.TRS(p, rot, Vector3.one)));
            }
            MeshObject("LogCorner", wing, SaveMesh(MeshKit.Combine("LogCorner", parts), "Holiday_Lodge_LogCorner_" + (++pieceId)), logEnd, false);
        }
    }

    // ================================================================== outside

    static float GroundY(float x, float z, float fallback)
    {
        RaycastHit h;
        var hits = Physics.RaycastAll(new Vector3(x, 40f, z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(r => r.distance);
        foreach (var r in hits) if (!r.transform.IsChildOf(wing) || r.collider.name == "GroundPatch") return r.point.y;
        return fallback;
    }

    static GameObject PlaceProp(Transform src, string label, Vector3 floor, float yaw)
    {
        if (src == null) return null;
        var copy = Object.Instantiate(src.gameObject, wing);
        copy.name = src.name + " (Lodge " + label + ")";
        copy.SetActive(true);
        copy.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * src.rotation;
        copy.transform.localScale = src.lossyScale;
        Bounds b = RenderBounds(copy);
        copy.transform.position += new Vector3(floor.x - b.center.x, floor.y - b.min.y + 0.01f, floor.z - b.center.z);
        blocked.Add(RenderBounds(copy));
        return copy;
    }

    static void BuildPorchDeckYard()
    {
        // ---- front porch (west, facing the spawn) with a timber roof and steps
        float px0 = 5.2f, pz0 = 1f, pz1 = 13f;
        BoxPiece("Ground_Porch", new Vector3((px0 + X0) / 2f, F0 - 0.15f, (pz0 + pz1) / 2f), Quaternion.identity, new Vector3(X0 - px0, 0.3f, pz1 - pz0), nn => nn.y > 0.5f ? 0 : 1, new[] { wood, stone }, true, terrainLayer);
        BoxPiece("PorchBase", new Vector3((px0 + X0) / 2f, (F0 - 0.3f) / 2f + 1f, (pz0 + pz1) / 2f), Quaternion.identity, new Vector3(X0 - px0 - 0.2f, F0 - 0.3f - 2f, pz1 - pz0 - 0.2f), nn => 0, new[] { stone }, false, 0);
        foreach (float z in new[] { pz0 + 0.2f, 4.5f, 9.5f, pz1 - 0.2f })
            BoxPiece("PorchPost", new Vector3(px0 + 0.25f, (F0 + F1 - 0.3f) / 2f, z), Quaternion.identity, new Vector3(0.4f, F1 - 0.3f - F0, 0.4f), nn => 0, new[] { woodDark }, false, 0);
        BoxPiece("PorchRoof", new Vector3((px0 + X0) / 2f - 0.2f, F1 - 0.15f, (pz0 + pz1) / 2f), Quaternion.Euler(0f, 0f, -8f), new Vector3(X0 - px0 + 1.2f, 0.25f, pz1 - pz0 + 1f), nn => nn.y > 0.3f ? 0 : 1, new[] { roofMat, woodDark }, false, 0);
        BoxPiece("Porch Gutter", new Vector3(px0 - 0.2f, F1 - 0.55f, (pz0 + pz1) / 2f), Quaternion.identity, new Vector3(0.15f, 0.15f, pz1 - pz0 + 1f), nn => 0, new[] { woodDark }, false, 0, false);
        float gyW = GroundY(px0 - 2.5f, 7f, 4.0f);
        int ws = Mathf.Max(2, Mathf.RoundToInt((F0 - gyW) / 0.2f));
        var wsteps = new List<KeyValuePair<Mesh, Matrix4x4>>();
        for (int i = 0; i < ws; i++)
        {
            float top = F0 - (F0 - gyW) * i / ws, x = px0 - 0.35f * (i + 0.5f), h = top - (gyW - 0.3f);
            wsteps.Add(new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Box(new Vector3(0.36f, h, 4.2f)), Matrix4x4.Translate(new Vector3(x, top - h / 2f, 7f))));
        }
        MeshObject("PorchSteps", wing, SaveMesh(MeshKit.Combine("PorchSteps", wsteps), "Holiday_Lodge_PorchSteps"), stone);
        Ramp("PorchStepRamp", new Vector3(px0 - 0.35f * ws, gyW, 7f), new Vector3(px0, F0, 7f), 4.2f);
        BuildRail("PorchRailN", new Vector3(px0 + 0.1f, F0, 9.2f), new Vector3(px0 + 0.1f, F0, pz1), woodDark, true);
        BuildRail("PorchRailS", new Vector3(px0 + 0.1f, F0, pz0), new Vector3(px0 + 0.1f, F0, 4.8f), woodDark, true);
        WoodPile(new Vector3(7.6f, F0, 12.4f), 2.4f, 4, true);
        var lantern = new GameObject("PorchLantern"); lantern.transform.SetParent(wing, false); lantern.transform.position = new Vector3(7f, F0 + 3.6f, 7f);
        var ll = lantern.AddComponent<Light>(); ll.type = LightType.Point; ll.color = new Color(1f, 0.7f, 0.4f); ll.range = 7f; ll.intensity = 1.3f; ll.shadows = LightShadows.None;
        // sled and skis leaning by the door
        BoxPiece("Sled", new Vector3(6.2f, F0 + 0.25f, 2.2f), Quaternion.Euler(0f, 10f, 0f), new Vector3(0.7f, 0.12f, 1.6f), nn => 0, new[] { Mat("SledRed", new Color(0.7f, 0.1f, 0.1f), Look.Toon) }, false, 0);
        foreach (float dz in new[] { 0f, 0.3f })
            BoxPiece("Ski", new Vector3(X0 - 0.45f, F0 + 1.0f, 11.6f + dz), Quaternion.Euler(0f, 0f, 12f), new Vector3(0.05f, 2.0f, 0.12f), nn => 0, new[] { Mat("SkiBlue", new Color(0.15f, 0.35f, 0.7f), Look.Toon) }, false, 0, false);

        // ---- south deck at main-floor level
        float dx0 = 8f, dx1 = 48f, dz0 = -11f;
        BoxPiece("Ground_Deck", new Vector3((dx0 + dx1) / 2f, F0 - 0.15f, (dz0 + Z0) / 2f), Quaternion.identity, new Vector3(dx1 - dx0, 0.3f, Z0 - dz0), nn => nn.y > 0.5f ? 0 : 1, new[] { wood, woodDark }, true, terrainLayer);
        for (float x = dx0 + 0.3f; x < dx1; x += 4f)
            foreach (float z in new[] { dz0 + 0.3f, -7.4f })
            {
                float gy = GroundY(x, z, 1f);
                BoxPiece("DeckPost", new Vector3(x, (gy + F0 - 0.3f) / 2f, z), Quaternion.identity, new Vector3(0.35f, F0 - 0.3f - gy + 0.3f, 0.35f), nn => 0, new[] { woodDark }, false, 0);
            }
        BuildRail("DeckRailSW", new Vector3(dx0, F0, dz0 + 0.1f), new Vector3(26f, F0, dz0 + 0.1f), woodDark, true);
        BuildRail("DeckRailSE", new Vector3(30f, F0, dz0 + 0.1f), new Vector3(dx1, F0, dz0 + 0.1f), woodDark, true);
        BuildRail("DeckRailW", new Vector3(dx0 + 0.1f, F0, dz0), new Vector3(dx0 + 0.1f, F0, Z0), woodDark, true);
        BuildRail("DeckRailE", new Vector3(dx1 - 0.1f, F0, dz0), new Vector3(dx1 - 0.1f, F0, Z0), woodDark, true);
        float gyS = GroundY(28f, dz0 - 5f, 1f);
        int ss = Mathf.Max(3, Mathf.RoundToInt((F0 - gyS) / 0.22f));
        var dsteps = new List<KeyValuePair<Mesh, Matrix4x4>>();
        for (int i = 0; i < ss; i++)
        {
            float top = F0 - (F0 - gyS) * i / ss, z = dz0 - 0.32f * (i + 0.5f), h = top - (gyS - 0.3f);
            dsteps.Add(new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Box(new Vector3(4f, h, 0.33f)), Matrix4x4.Translate(new Vector3(28f, top - h / 2f, z))));
        }
        MeshObject("DeckStairs", wing, SaveMesh(MeshKit.Combine("DeckStairs", dsteps), "Holiday_Lodge_DeckStairs"), wood);
        Ramp("DeckStairRamp", new Vector3(28f, gyS, dz0 - 0.32f * ss), new Vector3(28f, F0, dz0), 4f);
        // hot tub with a pergola
        Vector3 tub = new Vector3(42f, F0, -7.6f);
        var shell = MeshObject("HotTub", wing, SaveMeshOnce("Holiday_Lodge_HotTub", () => MeshKit.Cylinder(1.45f, 1.0f, 28)), woodDark);
        shell.transform.position = tub;
        shell.AddComponent<MeshCollider>().sharedMesh = shell.GetComponent<MeshFilter>().sharedMesh;
        var water = MeshObject("HotTubWater", wing, SaveMeshOnce("Holiday_Lodge_HotTubWater", () => MeshKit.Cylinder(1.3f, 0.04f, 28)), Mat("TubWater", new Color(0.35f, 0.75f, 0.85f), Look.Shiny), false);
        water.transform.position = tub + Vector3.up * 0.98f;
        Steam(tub + Vector3.up * 1.05f);
        foreach (var o in new[] { new Vector2(-2f, -2f), new Vector2(2f, -2f), new Vector2(-2f, 2f), new Vector2(2f, 2f) })
            BoxPiece("PergolaPost", tub + new Vector3(o.x, 1.7f, o.y), Quaternion.identity, new Vector3(0.25f, 3.4f, 0.25f), nn => 0, new[] { woodDark }, false, 0);
        for (float k = -2.2f; k <= 2.21f; k += 0.55f)
            BoxPiece("Pergola Gutter", tub + new Vector3(k, 3.45f, 0f), Quaternion.identity, new Vector3(0.12f, 0.2f, 4.8f), nn => 0, new[] { woodDark }, false, 0, false);
        blocked.Add(new Bounds(tub + Vector3.up, new Vector3(3.4f, 2f, 3.4f)));
        var deckChair = Prefab("Deck Chair_1");
        PlaceProp(deckChair, "Deck chair 1", new Vector3(35f, F0, -9.3f), 180f);
        PlaceProp(deckChair, "Deck chair 2", new Vector3(32.4f, F0, -9.3f), 180f);
        PlaceProp(deckChair, "Deck chair 3", new Vector3(16f, F0, -9.3f), 200f);

        // ---- fire pit with log benches, south yard
        float fpy = GroundY(28f, -21f, 1f);
        Vector3 fp = new Vector3(28f, fpy, -21f);
        var ring = MeshObject("FirePitRing", wing, SaveMeshOnce("Holiday_Lodge_FirePit", () => MeshKit.Torus(1.15f, 0.32f, 20, 8)), stone);
        ring.transform.position = fp + Vector3.up * 0.25f;
        BoxPiece("FirePitEmbers", fp + Vector3.up * 0.12f, Quaternion.identity, new Vector3(1.4f, 0.1f, 1.4f), nn => 0, new[] { Mat("Embers", new Color(1f, 0.45f, 0.1f), Look.Glow) }, false, 0, false);
        for (int i = 0; i < 4; i++)
        {
            var lg = MeshObject("FirePitLog", wing, SaveMeshOnce("Holiday_Lodge_FireLog", () => CenteredCylinder(0.14f, 1.3f, 10)), wood, false);
            lg.transform.position = fp + new Vector3(0f, 0.45f, 0f);
            lg.transform.rotation = Quaternion.Euler(70f, i * 90f, 0f);
        }
        var fl = new GameObject("FirePitGlow"); fl.transform.SetParent(wing, false); fl.transform.position = fp + Vector3.up * 1.2f;
        var fll = fl.AddComponent<Light>(); fll.type = LightType.Point; fll.color = new Color(1f, 0.55f, 0.25f); fll.range = 9f; fll.intensity = 1.6f; fll.shadows = LightShadows.None;
        var benchMesh = SaveMeshOnce("Holiday_Lodge_BenchLog", () => CenteredCylinder(0.32f, 2.6f, 12));
        for (int i = 0; i < 4; i++)
        {
            float a = i * 90f + 45f;
            Vector3 p = fp + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 3.4f);
            p.y = GroundY(p.x, p.z, fpy) + 0.32f;
            var b = MeshObject("LogBench", wing, benchMesh, wood);
            b.transform.position = p;
            b.transform.rotation = Quaternion.Euler(0f, a, 90f);
            var col = b.AddComponent<CapsuleCollider>(); col.radius = 0.32f; col.height = 2.6f; col.direction = 1; col.center = Vector3.zero;
        }
        WoodPile(new Vector3(23.2f, GroundY(23.2f, -19.6f, 1f), -19.6f), 2.0f, 4, false);

        // ---- snowmen
        Snowman(new Vector3(-3.5f, 0f, 15.5f));
        Snowman(new Vector3(50.5f, 0f, -16f));
        Snowman(new Vector3(14f, 0f, 33f));
        Log("Yard: porch with " + ws + " steps, 40 m deck with hot tub, pergola and " + ss + " stairs down to the fire pit; 3 snowmen.");
    }

    static Mesh CenteredCylinder(float r, float h, int seg)
    {
        return MeshKit.Combine("CenteredCylinder", new List<KeyValuePair<Mesh, Matrix4x4>> { new KeyValuePair<Mesh, Matrix4x4>(MeshKit.Cylinder(r, h, seg), Matrix4x4.Translate(new Vector3(0f, -h / 2f, 0f))) });
    }

    static void Steam(Vector3 at)
    {
        var go = new GameObject("HotTubSteam");
        go.transform.SetParent(wing, false);
        go.transform.position = at;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main; main.startLifetime = 3.5f; main.startSpeed = 0.35f; main.startSize = 1.1f; main.maxParticles = 60;
        main.startColor = new Color(1f, 1f, 1f, 0.18f); main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 12f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.1f; sh.rotation = new Vector3(-90f, 0f, 0f);
        var col = ps.colorOverLifetime; col.enabled = true;
        var grad = new Gradient(); grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.22f, 0.3f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var r = go.GetComponent<ParticleSystemRenderer>();
        var sh2 = Shader.Find("Legacy Shaders/Particles/Alpha Blended") ?? Shader.Find("Particles/Standard Unlit");
        if (sh2 != null) { var m = new Material(sh2) { name = "Holiday_Steam" }; m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/Holiday_Snowflake.png"); SaveAsset(m, Root + "/Materials/Holiday_Steam.mat"); r.sharedMaterial = m; }
    }

    // Stacked firewood: rows of short logs, ends showing.
    static void WoodPile(Vector3 floor, float length, int rows, bool alongZ)
    {
        var cyl = CenteredCylinder(0.16f, 0.9f, 8);
        var parts = new List<KeyValuePair<Mesh, Matrix4x4>>();
        int perRow = Mathf.Max(2, Mathf.FloorToInt(length / 0.33f));
        for (int r = 0; r < rows; r++)
            for (int i = 0; i < perRow - (r % 2); i++)
            {
                float a = -length / 2f + 0.16f + i * 0.33f + (r % 2) * 0.165f;
                Vector3 p = floor + (alongZ ? new Vector3(0f, 0.16f + r * 0.29f, a) : new Vector3(a, 0.16f + r * 0.29f, 0f)) ;
                var rot = alongZ ? Quaternion.Euler(0f, 0f, -90f) : Quaternion.Euler(90f, 0f, 0f);
                parts.Add(new KeyValuePair<Mesh, Matrix4x4>(cyl, Matrix4x4.TRS(p, rot, Vector3.one)));
            }
        var go = MeshObject("WoodPile", wing, SaveMesh(MeshKit.Combine("WoodPile", parts), "Holiday_Lodge_WoodPile_" + (++pieceId)), Mat("Firewood", new Color(0.55f, 0.37f, 0.2f), Look.Toon));
        var bc = go.AddComponent<BoxCollider>();
        bc.center = go.transform.InverseTransformPoint(floor + Vector3.up * rows * 0.15f);
        bc.size = alongZ ? new Vector3(0.95f, rows * 0.3f, length) : new Vector3(length, rows * 0.3f, 0.95f);
        blocked.Add(new Bounds(floor + Vector3.up * rows * 0.15f, alongZ ? new Vector3(1.2f, rows * 0.3f, length + 0.2f) : new Vector3(length + 0.2f, rows * 0.3f, 1.2f)));
    }

    static void Snowman(Vector3 at)
    {
        at.y = GroundY(at.x, at.z, 3f);
        var white = Mat("Snow", SnowWhite, Look.Toon); var coal = Mat("Coal", Coal, Look.Toon);
        float[] r = { 0.9f, 0.65f, 0.45f }; float y = at.y;
        for (int i = 0; i < 3; i++)
        {
            y += r[i] * (i == 0 ? 0.85f : 1.6f);
            var b = MeshObject("SnowmanBall", wing, SaveMeshOnce("Holiday_Lodge_SnowBall" + i, () => MeshKit.Sphere(r[i], 14, 10)), white);
            b.transform.position = new Vector3(at.x, y, at.z);
        }
        float head = y;
        var hat = MeshObject("SnowmanHat", wing, SaveMeshOnce("Holiday_Lodge_SnowHat", () => MeshKit.Cylinder(0.3f, 0.5f, 12)), coal, false);
        hat.transform.position = new Vector3(at.x, head + 0.3f, at.z);
        var brim = MeshObject("SnowmanBrim", wing, SaveMeshOnce("Holiday_Lodge_SnowBrim", () => MeshKit.Cylinder(0.48f, 0.05f, 16)), coal, false);
        brim.transform.position = new Vector3(at.x, head + 0.3f, at.z);
        var nose = MeshObject("SnowmanNose", wing, SaveMeshOnce("Holiday_Lodge_SnowNose", () => MeshKit.Cone(0.07f, 0.35f, 8)), Mat("Carrot", Carrot, Look.Toon), false);
        nose.transform.position = new Vector3(at.x, head, at.z - 0.42f);
        nose.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var scarf = MeshObject("SnowmanScarf", wing, SaveMeshOnce("Holiday_Lodge_SnowScarf", () => MeshKit.Torus(0.42f, 0.09f, 18, 6)), Mat("Red", Red, Look.Toon), false);
        scarf.transform.position = new Vector3(at.x, head - 0.4f, at.z);
        var col = new GameObject("SnowmanCollider"); col.transform.SetParent(wing, false); col.transform.position = at;
        var cc = col.AddComponent<CapsuleCollider>(); cc.radius = 0.8f; cc.height = 3f; cc.center = new Vector3(0f, 1.5f, 0f);
    }

    // Detached timber garage / workshop east of the lodge (no fire; one bonus cash inside).
    static void BuildGarage()
    {
        const float gx0 = 56f, gx1 = 70f, gz0 = 10f, gz1 = 24f, gw = 0.4f;
        float gf = Mathf.Max(GroundY(63f, gz1, 4.8f), GroundY(gx0, 17f, 4f)) + 0.2f;
        float gt = gf + 5.4f;
        BoxPiece("Garage Foundation", new Vector3((gx0 + gx1) / 2f, gf / 2f, (gz0 + gz1) / 2f), Quaternion.identity, new Vector3(gx1 - gx0, gf, gz1 - gz0), nn => nn.y > 0.5f ? 0 : 1, new[] { Mat("Concrete", new Color(0.62f, 0.62f, 0.6f), Look.Toon), stone }, true, terrainLayer);
        var s = new List<Opening> { new Opening(63f, 6.0f, gf, gf + 4.4f) };       // big door (closed panel below)
        var w = new List<Opening>();
        Door(doorSrc, "Garage", true, new Vector3(gx0 + gw / 2f, gf, 21.5f), Vector3.left, w, 1f, gw);
        Window(winSrc, "Garage W", new Vector3(gx0 + gw / 2f, gf, 14.5f), Vector3.left, w, 1.6f, 2.8f, 1.0f, true, gw);
        var n = new List<Opening>(); var e = new List<Opening>();
        Window(winSrc, "Garage E", new Vector3(gx1 - gw / 2f, gf, 17f), Vector3.right, e, 1.6f, 2.8f, 1.0f, true, gw);
        WallX("Garage S", gz0 + gw / 2f, gx0, gx1, gf, gt, s, Vector3.forward, planks, logExt, gw);
        WallX("Garage N", gz1 - gw / 2f, gx0, gx1, gf, gt, n, Vector3.back, planks, logExt, gw);
        WallZ("Garage W", gx0 + gw / 2f, gz0 + gw, gz1 - gw, gf, gt, w, Vector3.right, planks, logExt, gw);
        WallZ("Garage E", gx1 - gw / 2f, gz0 + gw, gz1 - gw, gf, gt, e, Vector3.left, planks, logExt, gw);
        // carriage-style garage door panels (closed)
        var gd = Mat("GarageDoor", new Color(0.45f, 0.28f, 0.15f), Look.Toon);
        BoxPiece("GarageDoor", new Vector3(63f, gf + 2.2f, gz0 + 0.1f), Quaternion.identity, new Vector3(6.0f, 4.4f, 0.2f), nn => 0, new[] { gd }, false, 0);
        for (int i = 0; i < 4; i++) BoxPiece("GarageDoorBoard", new Vector3(60.75f + i * 1.5f, gf + 2.2f, gz0 - 0.02f), Quaternion.identity, new Vector3(0.08f, 4.4f, 0.06f), nn => 0, new[] { woodDark }, false, 0, false);
        for (int i = 0; i < 3; i++) BoxPiece("GarageDoorGlass", new Vector3(61f + i * 2f, gf + 3.6f, gz0 - 0.03f), Quaternion.identity, new Vector3(1.4f, 0.6f, 0.04f), nn => 0, new[] { Mat("NightGlass", new Color(0.95f, 0.75f, 0.45f), Look.Glow) }, false, 0, false);
        // gable roof, ridge along z
        float half = (gx1 - gx0) / 2f, rise = 3.2f, over = 0.5f;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 eave = new Vector3(side < 0 ? gx0 - over : gx1 + over, gt - over * rise / half, 0f);
            Vector3 ridge = new Vector3((gx0 + gx1) / 2f, gt + rise, 0f);
            Vector3 d = ridge - eave; Vector3 up = Vector3.Cross(d.normalized, Vector3.forward); if (up.y < 0f) up = -up;
            Vector3 m = (eave + ridge) / 2f;
            BoxPiece("Garage Roof", new Vector3(m.x, m.y + 0.12f, (gz0 + gz1) / 2f), Quaternion.LookRotation(Vector3.forward, up), new Vector3(d.magnitude + 0.1f, 0.24f, gz1 - gz0 + 2f * over), nn => nn.y > 0.3f ? 0 : 1, new[] { roofMat, woodDark }, false, 0);
            BoxPiece("Garage Gutter", new Vector3(eave.x, eave.y - 0.06f, (gz0 + gz1) / 2f), Quaternion.identity, new Vector3(0.14f, 0.14f, gz1 - gz0 + 2f * over), nn => 0, new[] { woodDark }, false, 0, false);
        }
        foreach (float z in new[] { gz0 + gw / 2f, gz1 - gw / 2f })
            Solid("Garage Gable", MeshKit.PrismTriangles(new[] { new Vector2(gx0, gt), new Vector2(gx1, gt), new Vector2((gx0 + gx1) / 2f, gt + rise - 0.05f) }, z - gw / 2f, z + gw / 2f), nn => 0, new[] { logExt }, true);
        Slab("Garage Ceiling", new Vector3(gx0, gt - 0.15f, gz0), new Vector3(gx1, gt, gz1), ceiling, ceiling);
        // steps to the side door
        float gyd = GroundY(gx0 - 1.5f, 21.5f, gf - 0.6f);
        if (gf - gyd > 0.15f)
            BoxPiece("GarageStep", new Vector3(gx0 - 0.7f, (gyd + gf) / 2f - 0.1f, 21.5f), Quaternion.identity, new Vector3(1.4f, gf - gyd + 0.2f, 2.4f), nn => nn.y > 0.5f ? 0 : 1, new[] { wood, stone }, false, 0);
        // workshop inside: workbench, pegboard, shelves, snowmobile, crates
        var bench = Mat("Workbench", new Color(0.6f, 0.45f, 0.28f), Look.Toon);
        BoxPiece("Workbench", new Vector3(66f, gf + 0.55f, gz1 - 0.9f), Quaternion.identity, new Vector3(4.0f, 0.12f, 1.2f), nn => 0, new[] { bench }, false, 0);
        foreach (var o in new[] { new Vector2(64.15f, gz1 - 0.4f), new Vector2(67.85f, gz1 - 0.4f), new Vector2(64.15f, gz1 - 1.4f), new Vector2(67.85f, gz1 - 1.4f) })
            BoxPiece("WorkbenchLeg", new Vector3(o.x, gf + 0.25f, o.y), Quaternion.identity, new Vector3(0.12f, 0.5f, 0.12f), nn => 0, new[] { woodDark }, false, 0, false);
        BoxPiece("Pegboard", new Vector3(66f, gf + 1.7f, gz1 - gw - 0.03f), Quaternion.identity, new Vector3(3.6f, 1.6f, 0.05f), nn => 0, new[] { Mat("Pegboard", new Color(0.75f, 0.62f, 0.45f), Look.Toon) }, false, 0, false);
        var tool = Mat("ToolRed", new Color(0.75f, 0.12f, 0.1f), Look.Toon);
        for (int i = 0; i < 6; i++) BoxPiece("Tool", new Vector3(64.6f + i * 0.55f, gf + 1.7f + (i % 2) * 0.3f, gz1 - gw - 0.08f), Quaternion.Euler(0f, 0f, i * 17f), new Vector3(0.08f, 0.6f, 0.04f), nn => 0, new[] { i % 2 == 0 ? tool : blackMetal }, false, 0, false);
        for (int sh = 0; sh < 3; sh++) BoxPiece("GarageShelf", new Vector3(gx1 - gw - 0.4f, gf + 0.6f + sh * 1.1f, 13.2f), Quaternion.identity, new Vector3(0.8f, 0.06f, 4.0f), nn => 0, new[] { bench }, false, 0, false);
        var sled = Mat("SnowmobileRed", new Color(0.8f, 0.1f, 0.12f), Look.Toon);
        BoxPiece("Snowmobile", new Vector3(59.5f, gf + 0.7f, 15f), Quaternion.identity, new Vector3(1.2f, 0.7f, 2.8f), nn => 0, new[] { sled }, false, 0);
        BoxPiece("SnowmobileSeat", new Vector3(59.5f, gf + 1.15f, 15.5f), Quaternion.identity, new Vector3(0.9f, 0.25f, 1.4f), nn => 0, new[] { blackMetal }, false, 0, false);
        BoxPiece("SnowmobileScreen", new Vector3(59.5f, gf + 1.35f, 14.0f), Quaternion.Euler(-30f, 0f, 0f), new Vector3(0.9f, 0.5f, 0.05f), nn => 0, new[] { Mat("NightGlass", new Color(0.95f, 0.75f, 0.45f), Look.Glow) }, false, 0, false);
        foreach (float sx in new[] { -0.5f, 0.5f }) BoxPiece("SnowmobileSki", new Vector3(59.5f + sx, gf + 0.08f, 14.4f), Quaternion.identity, new Vector3(0.18f, 0.08f, 2.2f), nn => 0, new[] { blackMetal }, false, 0, false);
        Crate(new Vector3(57.3f, gf, 22.8f), 1.0f, 10f);
        Crate(new Vector3(57.3f, gf + 1.0f, 22.8f), 0.7f, 30f);
        WoodPile(new Vector3(gx1 + 0.6f, GroundY(gx1 + 0.6f, 20f, gf - 0.5f), 20f), 3.0f, 5, true);
        var l1 = new GameObject("GarageLight"); l1.transform.SetParent(wing, false); l1.transform.position = new Vector3(63f, gt - 0.8f, 17f);
        var lg = l1.AddComponent<Light>(); lg.type = LightType.Point; lg.color = new Color(1f, 0.8f, 0.55f); lg.range = 11f; lg.intensity = 1.2f; lg.shadows = LightShadows.None;
        CashSpots[3] = new Vector3(68.6f, gf + 0.45f, gz1 - 0.75f);   // tucked under the workbench at the back
        Log("Garage/workshop: floor y " + gf.ToString("0.0") + ", side door + windows, workbench, snowmobile, shelves.");
    }

    // Frozen pond north of the lodge with a little dock, snow banks and pines around it.
    static void BuildPond()
    {
        Vector3 c = new Vector3(30f, 0f, 37f);
        c.y = GroundY(c.x, c.z, 5.6f);
        var ice = MeshObject("PondIce", wing, SaveMeshOnce("Holiday_Lodge_PondIce", () => MeshKit.Cylinder(1f, 0.06f, 40)), iceMat);
        ice.transform.position = c + Vector3.up * 0.01f;
        ice.transform.localScale = new Vector3(11f, 1f, 5.5f);
        var bank = MeshObject("PondBank", wing, SaveMeshOnce("Holiday_Lodge_PondBank", () => MeshKit.Torus(1f, 0.08f, 40, 8)), snowMat, false);
        bank.transform.position = c + Vector3.up * 0.06f;
        bank.transform.localScale = new Vector3(11.3f, 2.5f, 5.8f);
        BoxPiece("Dock", new Vector3(30f, c.y + 0.25f, 31.8f), Quaternion.identity, new Vector3(1.6f, 0.15f, 3.2f), nn => 0, new[] { wood }, false, 0);
        foreach (var o in new[] { new Vector2(29.3f, 30.4f), new Vector2(30.7f, 30.4f), new Vector2(29.3f, 33.2f), new Vector2(30.7f, 33.2f) })
            BoxPiece("DockPost", new Vector3(o.x, c.y + 0.3f, o.y), Quaternion.identity, new Vector3(0.15f, 0.6f, 0.15f), nn => 0, new[] { woodDark }, false, 0, false);
        // skates and a hockey goal on the ice
        BoxPiece("HockeyGoal", new Vector3(38f, c.y + 0.5f, 37f), Quaternion.identity, new Vector3(0.6f, 1.0f, 1.6f), nn => 0, new[] { Mat("SledRed", new Color(0.7f, 0.1f, 0.1f), Look.Toon) }, false, 0);
        // pines
        int n = 0;
        var rng = new System.Random(11);
        var spots = new List<Vector2>();
        for (float x = 2f; x <= 58f; x += 5.5f) spots.Add(new Vector2(x + (float)rng.NextDouble() * 2f, 44.5f + (float)rng.NextDouble() * 1.5f));
        for (float a = 0f; a < 360f; a += 32f)
        {
            float r = (float)rng.NextDouble() * 2f;
            var p = new Vector2(30f + Mathf.Cos(a * Mathf.Deg2Rad) * (14.5f + r), 37f + Mathf.Sin(a * Mathf.Deg2Rad) * (8f + r));
            if (p.y > 30f) spots.Add(p);
        }
        spots.Add(new Vector2(-6f, 28f)); spots.Add(new Vector2(-10f, 34f)); spots.Add(new Vector2(52f, 30f)); spots.Add(new Vector2(78f, 32f)); spots.Add(new Vector2(80f, 12f));
        foreach (var p in spots)
        {
            if (p.y > 47f || p.x < -15f || p.x > 85f) continue;
            SnowPine(new Vector3(p.x, GroundY(p.x, p.y, 5.5f), p.y), 6f + (float)rng.NextDouble() * 4f, (float)rng.NextDouble() * 360f);
            n++;
        }
        Log("Pond: frozen pond with a dock and " + n + " snowy pines.");
    }

    static void SnowPine(Vector3 at, float height, float yaw)
    {
        var mesh = SaveMeshOnce("Holiday_Lodge_Pine", () =>
        {
            var t = new List<Vector3>();
            MeshKit.AddFacetedFrustum(t, Vector3.zero, 0.28f, 0.2f, 0.25f, 6);
            float[] ys = { 0.12f, 0.36f, 0.58f, 0.76f }, rs = { 0.42f, 0.34f, 0.25f, 0.15f }, hs = { 0.36f, 0.3f, 0.26f, 0.24f };
            for (int i = 0; i < 4; i++) MeshKit.AddPineTier(t, ys[i], rs[i], hs[i], 7, 0.62f, 0.03f, i * 0.4f);
            return MeshKit.Faceted("Pine", t);
        });
        var snow = SaveMeshOnce("Holiday_Lodge_PineSnow", () =>
        {
            var t = new List<Vector3>();
            float[] ys = { 0.2f, 0.42f, 0.62f, 0.8f }, rs = { 0.3f, 0.24f, 0.17f, 0.1f }, hs = { 0.22f, 0.2f, 0.18f, 0.18f };
            for (int i = 0; i < 4; i++) MeshKit.AddPineTier(t, ys[i] + 0.04f, rs[i], hs[i], 7, 0.62f, 0.02f, i * 0.4f + 0.2f);
            return MeshKit.Faceted("PineSnow", t);
        });
        var tree = MeshObject("Pine", wing, mesh, Mat("Pine", Pine, Look.Toon));
        tree.transform.position = at;
        tree.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        tree.transform.localScale = Vector3.one * height;
        var cap = MeshObject("PineSnow", tree.transform, snow, snowMat, false);
        cap.transform.localPosition = Vector3.zero; cap.transform.localRotation = Quaternion.identity; cap.transform.localScale = Vector3.one;
        var cc = tree.AddComponent<CapsuleCollider>(); cc.radius = 0.06f; cc.height = 1f; cc.center = new Vector3(0f, 0.5f, 0f);
    }

    // ================================================================== lights, furniture

    static void LodgeLights()
    {
        var pts = new[]
        {
            new Vector3(28f, F1 + 2.5f, 2f), new Vector3(22f, F0 + 3.5f, 6f), new Vector3(25f, F1 - 0.8f, 16f), new Vector3(14f, F1 - 0.8f, 7f),
            new Vector3(14f, F1 - 0.8f, -1f), new Vector3(14f, F1 - 0.8f, 19f), new Vector3(35f, F1 - 0.8f, 19f), new Vector3(42f, F1 - 0.8f, 2f),
            new Vector3(42f, F1 - 0.8f, 10f), new Vector3(42f, F1 - 0.8f, 20.2f),
            new Vector3(24f, F2 - 0.8f, 10f), new Vector3(24f, F2 - 0.8f, 17f), new Vector3(34f, F2 - 0.8f, 19f), new Vector3(34f, F2 - 0.8f, 14f),
            new Vector3(14f, F2 - 0.8f, 2f), new Vector3(14f, F2 - 0.8f, 17f), new Vector3(42f, F2 - 0.8f, 2f), new Vector3(44f, F2 - 0.8f, 17f),
            new Vector3(16f, F3 - 0.8f, 2f), new Vector3(27f, F3 - 0.8f, 2f), new Vector3(35f, F3 - 0.8f, 2f), new Vector3(42f, F3 - 0.8f, 2f),
            new Vector3(15f, F3 - 0.8f, 17f), new Vector3(23f, F3 - 0.8f, 17f), new Vector3(32f, F3 - 0.8f, 17f), new Vector3(24f, F3 - 0.8f, 10f),
            new Vector3(20f, LOFTTOP - 0.8f, 9f), new Vector3(32f, LOFTTOP - 0.8f, 9f), new Vector3(44f, LOFTTOP - 0.8f, 9f),
            new Vector3(40.3f, F1 + 1f, 15f), new Vector3(40.3f, F2 + 1f, 15f), new Vector3(40.3f, F3 + 1f, 15f),
        };
        foreach (var p in pts) RoomLight(p, 8.5f);
    }

    static void FurnishLodge()
    {
        var sofa = Prefab("Couch_12"); var sofa2 = Prefab("Couch_15");
        var coffee = Prefab("Coffee Table_3"); var dining = Prefab("Dining Table_6") ?? Prefab("Large Table");
        var bench = Prefab("Kitchen Bench"); var island = Prefab("Kitchen Island_3");
        var plant = Prefab("Medium Plant_1"); var small = Prefab("Small Plant_1");
        var piano = Prefab("Piano_1"); var tvCab = Prefab("TV Cabinet");
        var shelf = Prefab("Bookshelf_4"); var shelf2 = Prefab("Bookshelf_2");
        var bedBig = Prefab("Bed_4") ?? Prefab("Bed_2"); var bed = Prefab("Bed_2"); var bedKid = Prefab("Bed_3") ?? bed;
        var wardrobe = Prefab("Wardrobe_2"); var dresser = Prefab("Dresser_2");
        var desk = Prefab("Desk_2"); var antique = Prefab("Antique_Desk_1") ?? desk;
        var chair = Prefab("Office Chair") ?? Prefab("Chair_17"); var armchair = Prefab("Chair_18") ?? Prefab("Chair_17");
        var table = Prefab("Dining Table_5") ?? dining;
        int placed = 0, wanted = 0;
        bool P = HasPropLibrary;   // with the harvested props, FurnishLodgeProps does most rooms
        System.Func<GameObject, GameObject> n = g => { wanted++; if (g != null) placed++; return g; };
        float pf = PART / 2f;
        var red = new Color(0.75f, 0.1f, 0.12f); var green = new Color(0.15f, 0.45f, 0.25f); var gold = new Color(0.95f, 0.85f, 0.3f);
        var blue = new Color(0.2f, 0.35f, 0.7f); var cream = new Color(0.95f, 0.9f, 0.8f); var white = new Color(0.95f, 0.95f, 0.95f);

        // ---------- great room: 6 m tree, sofas facing the fireplace, rug
        var treePos = new Vector3(21.2f, F0 + 0.01f, 0.4f);
        BuildTree(wing, treePos, 6.0f, Quaternion.LookRotation(new Vector3(1f, 0f, 1f)));
        blocked.Add(new Bounds(treePos + Vector3.up * 3f, new Vector3(4.4f, 6f, 4.4f)));
        Present(treePos + new Vector3(2.0f, 0f, -0.8f), new Vector3(0.8f, 0.55f, 0.7f), red, gold, 15f);
        Present(treePos + new Vector3(1.3f, 0f, 1.9f), new Vector3(0.6f, 0.7f, 0.6f), blue, white, -20f);
        Present(treePos + new Vector3(2.3f, 0f, 0.9f), new Vector3(0.9f, 0.4f, 0.5f), green, red, 40f);
        Present(treePos + new Vector3(-0.2f, 0f, 2.2f), new Vector3(0.5f, 0.5f, 0.5f), cream, red, 10f);
        Rug(new Vector3(32.4f, F0, 2.5f), new Vector2(5.6f, 4.8f), new Color(0.55f, 0.08f, 0.1f));
        GameObject s1 = null;
        if (!P) s1 = n(Furniture(sofa, "Great sofa", Vector3.right, 29.2f, 2.5f, F0, Fit2.TallBack, 0f));
        if (!P && s1 != null) s1.name = "Sofa (Lodge Great room)";
        if (!P) n(Furniture(coffee, "Coffee table", Vector3.right, 29.2f, 2.5f, F0, Fit2.Keep, 2.4f));
        if (!P) n(Furniture(armchair, "Armchair 2", Vector3.back, 5.8f, 33.6f, F0, Fit2.TallBack, 0.2f));
        // ---------- dining + kitchen
        if (!P) KitchenLodge();
        if (!P) n(Furniture(island, "Island", Vector3.back, iN, 25.0f, F0, Fit2.LongAlong, 3.2f));
        if (!P) n(Furniture(dining, "Dining table", Vector3.forward, 10.0f, 24.5f, F0, Fit2.LongAlong, 1.0f));
        if (!P) n(Furniture(bench, "Dining bench", Vector3.forward, 10.0f, 24.5f, F0, Fit2.LongAlong, 0.1f));
        // ---------- foyer, library, games room
        if (!P) n(Furniture(bench, "Foyer bench", Vector3.forward, 2f + pf, 16.8f, F0, Fit2.LongAlong));
        if (!P) n(Furniture(plant, "Foyer plant", Vector3.right, iW, 10.8f, F0, Fit2.Keep));
        if (!P) n(Furniture(shelf, "Library shelf 1", Vector3.left, VX0 - pf, -1.6f, F0, Fit2.LongAlong));
        if (!P) n(Furniture(shelf2, "Library shelf 2", Vector3.forward, iS, 11.6f, F0, Fit2.LongAlong));
        if (!P) n(Furniture(armchair, "Library chair", Vector3.right, iW, 0.8f, F0, Fit2.TallBack, 0.6f));
        if (!P) Rug(new Vector3(14f, F0, -0.8f), new Vector2(3.2f, 2.6f), new Color(0.2f, 0.32f, 0.22f));
        if (!P) n(Furniture(piano, "Piano", Vector3.left, iE, 1.8f, F0, Fit2.TallBack));
        if (!P) n(Furniture(tvCab, "Games TV", Vector3.back, VZ1 - pf, 41.8f, F0, Fit2.LongAlong, 0.05f, 0.8f));
        if (!P) n(Furniture(sofa2, "Games sofa", Vector3.forward, 2.6f, 41.8f, F0, Fit2.TallBack, 0f));
        // ---------- second floor
        if (!P) n(Furniture(bedBig, "Primary bed", Vector3.back, iN, 24f, F1, Fit2.TallBack));
        if (!P) n(Furniture(dresser, "Primary dresser", Vector3.right, VX0 + pf, 15.6f, F1, Fit2.LongAlong));
        if (!P) n(Furniture(wardrobe, "Primary wardrobe", Vector3.forward, CZ0 + pf, 27.6f, F1, Fit2.TallBack));
        if (!P) n(Furniture(small, "Primary plant", Vector3.left, 30f - pf, 20.8f, F1, Fit2.Keep));
        Rug(new Vector3(24f, F1, 16.2f), new Vector2(5f, 3.2f), new Color(0.6f, 0.15f, 0.15f));
        if (!P) Toilet(new Vector3(CX0 - pf, F1, 19.0f), Vector3.left);
        if (!P) Vanity(new Vector3(33.2f, F1, iN), Vector3.back);
        if (!P) Bathtub(new Vector3(34.6f, F1, 16.95f), true);
        ClothesRail(new Vector3(30.5f, F1, 16f - pf), new Vector3(36.4f, F1, 16f - pf), Vector3.back);
        if (!P) n(Furniture(bed, "Bed 2", Vector3.right, iW, 1.0f, F1, Fit2.TallBack));
        if (!P) n(Furniture(dresser, "Bed 2 dresser", Vector3.left, VX0 - pf, 2.6f, F1, Fit2.LongAlong));
        if (!P) n(Furniture(bedKid, "Kids bed 1", Vector3.left, iE, -1.4f, F1, Fit2.TallBack));
        if (!P) n(Furniture(bedKid, "Kids bed 2", Vector3.left, iE, 3.6f, F1, Fit2.TallBack));
        Crate(new Vector3(39f, F1, -2.8f), 0.8f, 15f);
        Present(new Vector3(40.2f, F1, -2.9f), new Vector3(0.6f, 0.5f, 0.6f), red, white, 10f);
        if (!P) Toilet(new Vector3(iW, F1, 14.4f), Vector3.right);
        if (!P) Vanity(new Vector3(iW, F1, 16.9f), Vector3.right);
        if (!P) Bathtub(new Vector3(14.6f, F1, iN - 0.85f), true);
        n(Furniture(plant, "Gallery plant", Vector3.back, CZ0 - pf, 34.5f, F1, Fit2.Keep));
        // ---------- third floor
        if (!P) n(Furniture(bed, "Guest A bed", Vector3.right, iW, 0.8f, F2, Fit2.TallBack));
        if (!P) n(Furniture(dresser, "Guest A dresser", Vector3.left, 22f - pf, 2.4f, F2, Fit2.LongAlong));
        if (!P) n(Furniture(desk, "Wrapping desk", Vector3.left, 32f - pf, 2.0f, F2, Fit2.LongAlong));
        if (!P) n(Furniture(chair, "Wrapping chair", Vector3.left, 32f - pf, 2.0f, F2, Fit2.Keep, 1.6f));
        Present(new Vector3(27.0f, F2, -2.6f), new Vector3(0.8f, 0.5f, 0.6f), red, gold, 12f);
        Present(new Vector3(27.0f, F2 + 0.5f, -2.6f), new Vector3(0.5f, 0.4f, 0.5f), green, white, 40f);
        Present(new Vector3(28.6f, F2, -2.5f), new Vector3(0.6f, 0.6f, 0.6f), blue, red, -20f);
        Present(new Vector3(26.0f, F2, 5.5f), new Vector3(1.0f, 0.3f, 0.5f), cream, red, 70f);
        if (!P) n(Furniture(antique, "Office desk", Vector3.right, 32f + pf, 3.6f, F2, Fit2.LongAlong));
        if (!P) n(Furniture(shelf, "Office shelf", Vector3.back, VZ1 - pf, 36.2f, F2, Fit2.LongAlong));
        if (!P) n(Furniture(bed, "Guest B bed", Vector3.left, iE, 1.0f, F2, Fit2.TallBack));
        if (!P) n(Furniture(bed, "Guest C bed", Vector3.back, iN, 15.6f, F2, Fit2.TallBack));
        if (!P) n(Furniture(wardrobe, "Guest C wardrobe", Vector3.left, 20f - pf, 18.6f, F2, Fit2.TallBack));
        if (!P) Toilet(new Vector3(20f + pf, F2, 14.6f), Vector3.right);
        if (!P) Vanity(new Vector3(26f - pf, F2, 15.2f), Vector3.left);
        if (!P) Bathtub(new Vector3(23f, F2, iN - 0.85f), true);
        if (!P) n(Furniture(tvCab, "Media TV", Vector3.right, 26f + pf, 17.4f, F2, Fit2.LongAlong, 0.05f, 0.8f));
        if (!P) n(Furniture(sofa2, "Media sofa", Vector3.left, 33.2f, 17.4f, F2, Fit2.TallBack, 0f));
        Rug(new Vector3(30f, F2, 17.4f), new Vector2(3.6f, 4.2f), new Color(0.15f, 0.3f, 0.45f));
        Crate(new Vector3(43.4f, F2, 14.0f), 0.9f, 0f); Crate(new Vector3(43.4f, F2 + 0.9f, 14.0f), 0.6f, 25f);
        // ---------- loft
        n(Furniture(tvCab, "Loft TV", Vector3.forward, LZ0 + pf, 24f, F3, Fit2.LongAlong, 0.05f, 0.8f));
        n(Furniture(sofa, "Loft sofa", Vector3.back, 9.0f, 24f, F3, Fit2.TallBack, 0f));
        n(Furniture(shelf2, "Loft shelf", Vector3.back, LZ1 - pf, 18f, F3, Fit2.LongAlong));
        n(Furniture(table, "Loft game table", Vector3.back, LZ1 - pf, 29.5f, F3, Fit2.Keep, 2.4f));
        Rug(new Vector3(24f, F3, 6.4f), new Vector2(4.4f, 3.2f), new Color(0.55f, 0.08f, 0.1f));
        Crate(new Vector3(44.6f, F3, 15.2f), 0.9f, 0f); Crate(new Vector3(44.6f, F3, 3.0f), 1.0f, 20f); Crate(new Vector3(43.5f, F3, 3.0f), 0.7f, 40f);
        Present(new Vector3(36f, F3, 15f), new Vector3(0.8f, 0.6f, 0.8f), red, green, 30f);
        Present(new Vector3(35f, F3, 15.3f), new Vector3(0.5f, 0.4f, 0.5f), gold, red, -15f);
        Crate(new Vector3(12.6f, F3, 5.7f), 0.8f, 10f);
        Log("Lodge furniture: " + placed + " of " + wanted + " pieces placed" + (P ? " (the rest from the prop library)." : "."));
        if (P) { KitchenProps(); FurnishLodgeProps(); }
    }

    // Kitchen with the prop library: the corner kitchen, fridge, stove and hood are props
    // (FurnishLodgeProps); this keeps two plain counter runs on the west wall either side of the
    // stove, and pendant lights over the island and the dining table.
    static void KitchenProps()
    {
        float y = F0, cw = VX0 + PART / 2f;
        var cab = Mat("KitchenSage", new Color(0.55f, 0.65f, 0.55f), Look.Toon);
        var top = Mat("Worktop", new Color(0.22f, 0.22f, 0.24f), Look.Toon);
        var handle = Mat("Handle", new Color(0.85f, 0.75f, 0.45f), Look.Toon);
        var black = Mat("Hob", new Color(0.08f, 0.08f, 0.09f), Look.Toon);
        CounterRun(new Vector3(cw, y, 11.65f), new Vector3(cw, y, 13.4f), Vector3.right, cab, top, handle, -1f, -1f, true);
        CounterRun(new Vector3(cw, y, 15.85f), new Vector3(cw, y, 18.6f), Vector3.right, cab, top, handle, -1f, -1f, true);
        foreach (var p in new[] { new Vector3(23.6f, 0f, 15.4f), new Vector3(25.2f, 0f, 15.4f), new Vector3(25.2f, 0f, 10.9f) })
        {
            BoxPiece("Pendant Cord", new Vector3(p.x, F1 - 0.9f, p.z), Quaternion.identity, new Vector3(0.03f, 1.6f, 0.03f), nn => 0, new[] { black }, false, 0, false);
            var shade = MeshObject("Pendant", wing, SaveMeshOnce("Holiday_Lodge_Pendant", () => MeshKit.Frustum(0.35f, 0.12f, 0.4f, 14)), Mat("PendantGlow", new Color(1f, 0.8f, 0.5f), Look.Glow), false);
            shade.transform.position = new Vector3(p.x, F1 - 2.1f, p.z);
        }
    }

    // Kitchen: counters on the north wall (sink under the window), fridge by the pantry, a second
    // run with the stove and hood on the foyer-side wall, wall cupboards above.
    static void KitchenLodge()
    {
        float y = F0, cw = VX0 + PART / 2f;
        var cab = Mat("KitchenSage", new Color(0.55f, 0.65f, 0.55f), Look.Toon);
        var top = Mat("Worktop", new Color(0.22f, 0.22f, 0.24f), Look.Toon);
        var steel = Mat("Steel", new Color(0.72f, 0.74f, 0.76f), Look.Toon);
        var black = Mat("Hob", new Color(0.08f, 0.08f, 0.09f), Look.Toon);
        var handle = Mat("Handle", new Color(0.85f, 0.75f, 0.45f), Look.Toon);
        float fx0 = 30.55f, fx1 = 31.85f;
        BoxPiece("Fridge", new Vector3((fx0 + fx1) / 2f, y + 1.7f, iN - 0.55f), Quaternion.identity, new Vector3(fx1 - fx0, 3.4f, 1.1f), nn => 0, new[] { steel }, false, 0);
        BoxPiece("Fridge Handle", new Vector3(fx0 + 0.15f, y + 2.0f, iN - 1.14f), Quaternion.identity, new Vector3(0.05f, 1.2f, 0.05f), nn => 0, new[] { handle }, false, 0, false);
        blocked.Add(new Bounds(new Vector3((fx0 + fx1) / 2f, y + 1.7f, iN - 0.55f), new Vector3(fx1 - fx0, 3.4f, 1.1f)));
        CounterRun(new Vector3(cw + 0.9f, y, iN), new Vector3(fx0, y, iN), Vector3.back, cab, top, handle, 25.0f, -1f, false);
        CounterRun(new Vector3(cw, y, 10.6f), new Vector3(cw, y, 18.6f), Vector3.right, cab, top, handle, -1f, 14.6f, true);
        BoxPiece("Hob", new Vector3(cw + 0.45f, y + 1.065f, 14.6f), Quaternion.identity, new Vector3(0.7f, 0.02f, 0.8f), nn => 0, new[] { black }, false, 0, false);
        BoxPiece("Oven Door", new Vector3(cw + 0.91f, y + 0.55f, 14.6f), Quaternion.identity, new Vector3(0.03f, 0.7f, 0.75f), nn => 0, new[] { black }, false, 0, false);
        BoxPiece("Range Hood", new Vector3(cw + 0.4f, y + 2.6f, 14.6f), Quaternion.identity, new Vector3(0.8f, 0.4f, 1.0f), nn => 0, new[] { steel }, false, 0, false);
        BoxPiece("Hood Flue", new Vector3(cw + 0.2f, y + 3.6f, 14.6f), Quaternion.identity, new Vector3(0.35f, 1.6f, 0.4f), nn => 0, new[] { steel }, false, 0, false);
        // pendant lights over the island
        foreach (float x in new[] { 23.5f, 26.5f })
        {
            BoxPiece("Pendant Cord", new Vector3(x, F1 - 0.9f, 16.5f), Quaternion.identity, new Vector3(0.03f, 1.6f, 0.03f), nn => 0, new[] { black }, false, 0, false);
            var shade = MeshObject("Pendant", wing, SaveMeshOnce("Holiday_Lodge_Pendant", () => MeshKit.Frustum(0.35f, 0.12f, 0.4f, 14)), Mat("PendantGlow", new Color(1f, 0.8f, 0.5f), Look.Glow), false);
            shade.transform.position = new Vector3(x, F1 - 2.1f, 16.5f);
        }
    }

    // ================================================================== gameplay

    static void LodgeGameplay(Scene scene, Mission mission, RescueMission rescue)
    {
        var ai = new GameObject("Random AI");
        ai.transform.SetParent(mission.transform, false);
        var placements = new RandomRescuePlacement[Spots.Length];
        for (int i = 0; i < Spots.Length; i++)
        {
            var go = new GameObject("LodgeClient" + (i + 1));
            go.transform.SetParent(ai.transform, false);
            go.transform.position = Spots[i];
            Vector3 toCentre = new Vector3(28f, Spots[i].y, 9f) - Spots[i];
            go.transform.rotation = Quaternion.LookRotation(new Vector3(toCentre.x, 0f, toCentre.z).normalized, Vector3.up);
            var p = go.AddComponent<RandomRescuePlacement>();
            p.isStatic = true;
            p.noNavMesh = true;
            placements[i] = p;
        }
        var so = new SerializedObject(rescue);
        var lists = new[] { new KeyValuePair<string, int[]>("RandomVicPlacementA", ListA), new KeyValuePair<string, int[]>("RandomVicPlacementsB", ListB), new KeyValuePair<string, int[]>("RandomVicPlacementsC", ListC) };
        foreach (var l in lists)
        {
            var prop = so.FindProperty(l.Key);
            if (prop == null) { Warn("Client list " + l.Key + " not found."); continue; }
            prop.ClearArray();
            for (int k = 0; k < l.Value.Length; k++)
            {
                prop.InsertArrayElementAtIndex(k);
                prop.GetArrayElementAtIndex(k).objectReferenceValue = placements[l.Value[k]];
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        rescue.victimsToSpawn.Clear(); rescue.victimsToSpawn.AddRange(new[] { 6, 8, 10, 12 });
        rescue.minRescueToWin.Clear(); rescue.minRescueToWin.AddRange(new[] { 4, 5, 7, 8 });
        EditorUtility.SetDirty(rescue);
        Log("Clients: " + Spots.Length + " hiding spots in three lists of 12; victims 6/8/10/12 by player count, 4/5/7/8 to win (First Ave was 5/7/9/10, 3/4/6/7).");

        // bonus cash
        int cash = 0;
        if (moneySrc != null)
            foreach (var p in CashSpots)
            {
                var copy = Object.Instantiate(moneySrc.gameObject);
                copy.SetActive(true);
                copy.name = "PileOfMoney (Lodge " + (++cash) + ")";
                SceneManager.MoveGameObjectToScene(copy, scene);
                copy.transform.position = p;
                copy.transform.rotation = Quaternion.Euler(0f, 30f * cash, 0f) * moneySrc.rotation;
            }
        Log("Bonus cash: " + cash + " piles (coat closet, secret vault, loft closet, garage workbench).");

        // fire starters, each well away from every client spot
        int s = 0;
        foreach (var p in StarterSpots)
        {
            var go = new GameObject("FireStarter (Lodge " + (++s) + ")");
            go.transform.SetParent(mission.transform, false);
            go.transform.position = p;
            mission.fireStarters.Add(go.AddComponent<FireStarter>());
            float nearest = Spots.Min(c => Vector3.Distance(c + Vector3.up, p));
            if (nearest < 8f) Warn("Fire starter " + s + " is only " + nearest.ToString("0.0") + " m from a client spot.");
        }
        EditorUtility.SetDirty(mission);
        Log("Fire starters: " + s + " (great room, office, loft); nearest client spot " + StarterSpots.Min(p => Spots.Min(c => Vector3.Distance(c + Vector3.up, p))).ToString("0.0") + " m.");
    }

    static bool InLodge(Vector3 p)
    {
        if (p.x <= X0 + 0.05f || p.x >= X1 - 0.05f || p.z <= Z0 + 0.05f || p.z >= Z1 - 0.05f) return false;
        if (p.y > F0 && p.y < F3) return true;
        return p.y >= F3 && p.y < LOFTTOP - 0.15f && p.z > LZ0 + 0.05f && p.z < LZ1 - 0.05f;
    }

    // Fire cells for the whole lodge: plugs in the outside doors and windows during the flood, a
    // seed in every room, cells outside the lodge dropped (their neighbours walled off), linked.
    static void LodgeFireCells(FireGridManager grid, Mission mission)
    {
        var refField = typeof(FireObject).GetField("fireGridManagerRef", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        grid.fireObjectPositions.Clear();
        // cell centres sit at x .8 / z .75, at least 10 cm from every wall face (walls are at whole
        // metres +- 0.1, or .5/.6); at .1 they landed right on wall faces and fire leaked through
        float ox = 0.8f, oy = 0.1f, oz = 0.75f;
        System.Func<Vector3, Vector3> snap = v => new Vector3(Mathf.Floor(v.x - ox) + ox, Mathf.Floor(v.y - oy) + oy, Mathf.Floor(v.z - oz) + oz);
        var plugs = new List<GameObject>();
        foreach (var kv in plugsFor)
        {
            if (kv.Key == null) continue;
            Bounds fb = RenderBounds(kv.Key);
            bool alongX = Mathf.Abs(kv.Value.x) < 0.5f;
            var plug = new GameObject("FirePlug");
            plug.layer = terrainLayer;
            plug.transform.position = fb.center;
            plug.AddComponent<BoxCollider>().size = alongX ? new Vector3(fb.size.x + 0.12f, fb.size.y + 0.12f, Mathf.Max(fb.size.z, WALL) + 0.1f)
                                                           : new Vector3(Mathf.Max(fb.size.x, WALL) + 0.1f, fb.size.y + 0.12f, fb.size.z + 0.12f);
            plugs.Add(plug);
        }
        Physics.SyncTransforms();
        grid.fireObjects = new List<FireObject>();
        grid.fireCells.Clear();
        grid.newFireObjects = new List<GameObject>();
        var seeds = new List<Vector3>();
        foreach (var y in new[] { F0 + 1.5f, F1 + 1.5f, F2 + 1.5f })
            for (float x = 12f; x < 46f; x += 3f)
                for (float z = -2.5f; z < 22f; z += 3f) seeds.Add(new Vector3(x, y, z));
        for (float x = 12f; x < 46f; x += 3f) foreach (var z in new[] { 4f, 9f, 14f }) seeds.Add(new Vector3(x, F3 + 1.5f, z));
        seeds.Add(new Vector3(28f, F1 + 2.5f, 0f));
        seeds.Add(new Vector3(44.1f, F1 + 1.5f, 16.75f)); seeds.Add(new Vector3(44.1f, F1 + 1.5f, 20.0f));   // secret room and vault
        int seeded = 0;
        foreach (var s in seeds)
        {
            var p = snap(s);
            var key = Vector3Int.FloorToInt(p);
            if (grid.fireObjectPositions.ContainsKey(key) || !InLodge(p)) continue;
            if (Physics.CheckBox(p, Vector3.one * 0.3f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            var go = Object.Instantiate(grid.FireObjectPrefab, p, Quaternion.identity, grid.transform);
            var fo = go.GetComponent<FireObject>();
            fo.Initilize(grid);
            grid.newFireObjects.Add(go); grid.fireObjects.Add(fo); grid.fireCells.Add(fo.cell);
            grid.fireObjectPositions.Add(key, fo);
            if (seeded++ % 6 == 0 && !InSecret(p))
            {
                var marker = new GameObject("FireGridStart (Lodge)");
                marker.transform.SetParent(mission.transform, false);
                marker.transform.position = p;
                mission.fireStartPoints.Add(marker);
            }
        }
        int guard = 0, outside = 0;
        const int Cap = 30000;
        while (grid.newFireObjects.Count > 0 && guard++ < 5000 && grid.fireObjects.Count < Cap)
        {
            int before = grid.fireObjects.Count;
            grid.DoGenerateStep();
            for (int i = grid.fireObjects.Count - 1; i >= before; i--)
            {
                var f = grid.fireObjects[i];
                if (InLodge(f.transform.position)) continue;
                grid.fireObjectPositions[Vector3Int.FloorToInt(f.transform.position)] = null;
                grid.newFireObjects.Remove(f.gameObject);
                grid.fireCells.Remove(f.cell);
                grid.fireObjects.RemoveAt(i);
                Object.DestroyImmediate(f.gameObject);
                outside++;
            }
        }
        foreach (var plug in plugs) Object.DestroyImmediate(plug);
        Physics.SyncTransforms();
        int walled = 0;
        foreach (var f in grid.fireObjects)
            for (int i = 0; i < 6; i++)
            {
                FireObject nb;
                var key = Vector3Int.FloorToInt(f.cell.position + DirectionFlagUtility.IndexToVector(i) * SimulationCell.cellLength);
                if (grid.fireObjectPositions.TryGetValue(key, out nb) && nb == null)
                {
                    var flag = DirectionFlagUtility.IndexToDirectionFlag(i);
                    f.wallDirections |= flag; f.cell.WallDirections |= flag; f.postDestructionDirections |= flag;
                    if (f.material == null && wallProps != null) f.material = wallProps.flammableMaterial;
                    walled++;
                }
            }
        foreach (var key in grid.fireObjectPositions.Where(kv => kv.Value == null).Select(kv => kv.Key).ToList()) grid.fireObjectPositions.Remove(key);
        foreach (var f in grid.fireObjects) f.ReconnectPass();
        Log("Fire cells: " + grid.fireObjects.Count + " in the lodge from " + seeded + " seeds; " + outside + " outside cells dropped, " + walled + " sides walled off" + (grid.fireObjects.Count >= Cap ? " (cap reached!)" : "") + ".");
        grid.fireObjects.Clear(); grid.fireCells.Clear(); grid.fireObjectPositions.Clear(); grid.newFireObjects.Clear();
        EditorUtility.SetDirty(grid);
    }
}
#endif
