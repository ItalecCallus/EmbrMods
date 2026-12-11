// Put this file in Assets/Editor/ of your Unity 2019.4.41f1 project
// (the AssetRipper export of Embr, so the game's scripts are present).
#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EmbrMapTools
{
    internal const string GamePluginMaps =
        @"C:\Program Files (x86)\Steam\steamapps\common\Embr\BepInEx\plugins\EmbrCustomMaps\maps";

    // First end-to-end test: adds a tall marker pillar outside the building next to the
    // player start, sets the bundle name, builds the bundle and copies it into the plugin's
    // maps folder. Leaves the building, fire grid and FireGridStartDataStorage untouched.
    [MenuItem("Embr/Quick Test - Build MyFirstMap")]
    public static void QuickTestBuild()
    {
        const string scenePath = "Assets/MyFirstMap.unity";
        const string bundleName = "myfirstmap";
        Debug.Log("[Embr Tools] Quick test started.");

        var active = EditorSceneManager.GetActiveScene();
        if (active.path != scenePath)
        {
            if (active.isDirty)
            {
                Debug.LogError("[Embr Tools] '" + active.name + "' has unsaved changes. Save or discard them, then run this again.");
                return;
            }
            if (!File.Exists(scenePath)) { Debug.LogError("[Embr Tools] " + scenePath + " not found."); return; }
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        }

        var mission = Object.FindObjectOfType<Mission>();
        if (mission == null || mission.playerStartPosition == null)
        {
            Debug.LogError("[Embr Tools] No Mission.playerStartPosition in MyFirstMap.");
            return;
        }

        var marker = GameObject.Find("EmbrTestMarker");
        if (marker == null)
        {
            marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = "EmbrTestMarker";
            Object.DestroyImmediate(marker.GetComponent<Collider>()); // never blocks players or fire
        }
        Transform start = mission.playerStartPosition.transform;
        Vector3 side = start.right.sqrMagnitude > 0.01f ? start.right : Vector3.right;
        marker.transform.position = start.position + side * 6f + Vector3.up * 5f;
        marker.transform.localScale = new Vector3(3f, 10f, 3f);
        Debug.Log("[Embr Tools] Marker placed at " + marker.transform.position + " (player start " + start.position + ").");

        EditorSceneManager.MarkSceneDirty(marker.scene);
        if (!EditorSceneManager.SaveScene(marker.scene)) { Debug.LogError("[Embr Tools] Saving the scene failed."); return; }

        var importer = AssetImporter.GetAtPath(scenePath);
        importer.assetBundleName = bundleName;
        importer.SaveAndReimport();

        const string outDir = "Builds/Maps";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        string built = BuildSceneBundle(scenePath, bundleName, outDir);
        if (built == null)
        {
            Debug.LogError("[Embr Tools] Bundle build failed. See errors above.");
            return;
        }
        Debug.Log("[Embr Tools] Built " + built + " (" + new FileInfo(built).Length / (1024 * 1024) + " MB) in " + sw.Elapsed.TotalSeconds.ToString("0") + " s.");

        try
        {
            Directory.CreateDirectory(GamePluginMaps);
            string dest = Path.Combine(GamePluginMaps, bundleName);
            File.Copy(built, dest, true);
            Debug.Log("[Embr Tools] Copied bundle to " + dest + ". Quick test done: start RescueUniform solo in Embr.");
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Embr Tools] Could not copy to the game folder: " + e.Message);
        }
    }

    // Embr's fire cells are FireObject children of the FireGridManager, generated
    // at edit time by FireGridManager.SetupSimulation(), which flood-fills from
    // Mission.fireStartPoints. Run this after you change your level's layout.
    [MenuItem("Embr/Bake Fire Grid")]
    public static void BakeFireGrid()
    {
        var grid = Object.FindObjectOfType<FireGridManager>();
        if (grid == null) { Debug.LogError("No FireGridManager in the open scene."); return; }

        // Remove the old cells first so they are not doubled.
        var old = grid.GetComponentsInChildren<FireObject>(true);
        foreach (var f in old) Object.DestroyImmediate(f.gameObject);
        grid.fireObjects.Clear();
        grid.fireCells.Clear();
        grid.fireObjectPositions.Clear();

        grid.SetupSimulation();
        EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        Debug.Log("Fire grid baked: " + grid.GetComponentsInChildren<FireObject>(true).Length + " cells.");
    }

    // Catches the setup mistakes that would make the map fail in game.
    [MenuItem("Embr/Check Map")]
    public static void CheckMap()
    {
        int problems = 0;
        System.Action<string> fail = msg => { Debug.LogError("[Check Map] " + msg); problems++; };

        // Scene references are stored as script GUIDs from the "Scripts" assembly. If the
        // AssetRipper export compiled them into a different assembly, the game can't match them.
        string asm = typeof(FireGridManager).Assembly.GetName().Name;
        if (asm != "Scripts")
            fail("Embr's scripts compile into assembly '" + asm + "', but the game expects 'Scripts'. " +
                 "Keep the Scripts.asmdef that AssetRipper exported.");

        var gm = Object.FindObjectOfType<FireGameplayManager>();
        var grid = Object.FindObjectOfType<FireGridManager>();
        var mission = Object.FindObjectOfType<Mission>();
        if (gm == null) fail("No FireGameplayManager in the scene.");
        if (grid == null) fail("No FireGridManager in the scene.");
        if (mission == null) fail("No Mission (e.g. RescueMission) in the scene.");
        if (gm != null && gm.mission == null) fail("FireGameplayManager.mission is not assigned.");
        if (gm != null && gm.FireGrid == null) fail("FireGameplayManager.FireGrid is not assigned.");

        if (mission != null)
        {
            if (mission.playerStartPosition == null) fail("Mission.playerStartPosition is not set.");
            if (mission.fireStartPoints == null || mission.fireStartPoints.Count == 0)
                fail("Mission.fireStartPoints is empty, so Bake Fire Grid has nowhere to start.");
            if (mission.fireStarters == null || mission.fireStarters.Count == 0)
                fail("Mission.fireStarters is empty, so no fire will start when the level loads.");
            var rescue = mission as RescueMission;
            if (rescue != null && (rescue.winZones == null || rescue.winZones.Count == 0))
                fail("RescueMission.winZones is empty, so victims can't be delivered.");
        }

        if (grid != null && grid.GetComponentsInChildren<FireObject>(true).Length == 0)
            fail("The fire grid has no cells. Run Embr > Bake Fire Grid.");

        if (Object.FindObjectOfType<FireGridStartDataStorage>() != null)
            Debug.LogWarning("[Check Map] FireGridStartDataStorage is still in the scene. Its precalculated " +
                             "fire data only matches the original layout. Delete it if you changed the level.");

        string sceneName = EditorSceneManager.GetActiveScene().name;
        if (sceneName.StartsWith("Rescue") || sceneName.StartsWith("Boss") || sceneName.StartsWith("Escape") ||
            sceneName == "Lobby" || sceneName == "Title" || sceneName == "Transition" || sceneName == "DummyMenu3")
            Debug.LogWarning("[Check Map] Scene name '" + sceneName + "' may clash with a stock scene. " +
                             "Use a unique name such as MyFirstMap.");

        if (problems == 0) Debug.Log("[Check Map] No problems found in '" + sceneName + "'.");
        else Debug.LogError("[Check Map] " + problems + " problem(s) found.");
    }

    // Builds ONE scene into its own self-contained bundle. The AssetRipper export keeps the game's
    // original (Addressables) bundle names on many assets; the plain BuildAssetBundles(outDir, ...)
    // overload would rebuild all of those and leave shared assets out of the map bundle. Passing an
    // explicit build list ignores those names, so everything the scene uses is packed into it.
    internal static string BuildSceneBundle(string scenePath, string bundleName, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var build = new AssetBundleBuild { assetBundleName = bundleName, assetNames = new[] { scenePath } };
        var manifest = BuildPipeline.BuildAssetBundles(outDir, new[] { build },
            BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        string built = Path.Combine(outDir, bundleName);
        return manifest != null && File.Exists(built) ? built : null;
    }

    // Builds every scene under Assets that has an AssetBundle name set, each into its own
    // self-contained bundle in Builds/Maps, and copies them to the plugin's maps folder.
    [MenuItem("Embr/Build Map Bundles")]
    public static void BuildBundles()
    {
        const string outDir = "Builds/Maps";
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path);
            if (importer == null || string.IsNullOrEmpty(importer.assetBundleName)) continue;
            // Skip the game's own scenes; only scenes in the root of Assets are treated as custom maps.
            if (Path.GetDirectoryName(path).Replace('\\', '/') != "Assets") continue;

            string built = BuildSceneBundle(path, importer.assetBundleName, outDir);
            if (built == null) { Debug.LogError("[Embr Tools] Building " + path + " failed."); continue; }
            Directory.CreateDirectory(GamePluginMaps);
            File.Copy(built, Path.Combine(GamePluginMaps, importer.assetBundleName), true);
            Debug.Log("[Embr Tools] Built and copied " + path + " -> " + importer.assetBundleName);
            count++;
        }
        Debug.Log("[Embr Tools] Build Map Bundles: " + count + " map(s) built.");
        EditorUtility.RevealInFinder(outDir);
    }
}
#endif
