// L2EmbrSurf maps. Menu: Embr > Surf > Make Surf Maps (or the trigger file Builds/run_surf.txt).
// Builds three surf maps, each a copy of a stock level with a surf course in the sky above it:
//   SurfFirstAve  "Skyline"     over First Ave (RescueKilo)   Tier 1, 5 stages, ramps 18 m wide
//   SurfCanyon    "Canyon Run"  over RescueOscar              Tier 2, 6 stages, ramps 14 m wide
//   SurfSummit    "Summit"      over RescueUniform            Tier 3, 6 stages, ramps 11 m wide
// Everything of the stock level that you can see or touch is removed (SurfSky.cs: SurfStrip), each map
// gets its own seamless abstract sky (SurfSky), fire starters are removed (the plugin also keeps fire
// out of surf maps), and the job is won by finishing the course. The maps
// sit in their own districts behind the L2EmbrSurf button on the tablet (L2EmbrSurf mod; the bundles go
// to BepInEx/plugins/L2EmbrSurf/maps).
//
// The plugin (Surf.cs) gives the course its rules. It reads the markers built here by name:
//   SurfCourse/Stage<k>          spawn point of stage k (position, yaw)
//   SurfCourse/Stage<k>/Start    start zone (position = centre, scale = size; no collider)
//   SurfCourse/Stage<k>/End      end zone: entering it moves you to the next stage, or finishes
//   SurfCourse/Stage<k>/Floor    falling below its height puts you back at the stage start
// Ramps are triangular prisms (ridge on top, two faces steeper than 45 degrees, flat bottom) swept
// along straight lines and arcs, with frictionless mesh colliders on the terrain layer.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EmbrCustomMaps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class HolidayMapTools
{
    static readonly Vector3 SurfRoot = new Vector3(28f, 150f, 9f);
    static float RampW = 18f, RampH = 14f;
    static PhysicMaterial surfSlick;
    static Material surfPlatform, surfTrim, surfGold;

    class SurfSpec
    {
        public string Scene, Bundle, Source, Title;
        public float W, H;
        public string[] Stages;                                  // stage names
        public System.Func<int, List<List<Vector3>>> Ramps;      // stage index -> ridge lines
    }

    static List<List<Vector3>> R(params List<Vector3>[] r) { return r.ToList(); }
    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

    static readonly SurfSpec[] SurfMaps =
    {
        new SurfSpec
        {
            Scene = "SurfFirstAve", Bundle = "surffirstave", Source = "RescueKilo", Title = "Skyline", W = 18f, H = 14f,
            Stages = new[] { "Warm-up", "Zigzag", "Curve", "Long drop", "Finale" },
            Ramps = k =>
            {
                switch (k)
                {
                    case 0: return R(Line(V(0, -7, 16), V(0, -32, 78)), Line(V(0, -40, 92), V(0, -64, 150)));
                    case 1: return R(Line(V(-6, -7, 16), V(-6, -26, 60)), Line(V(9, -33, 72), V(9, -51, 114)), Line(V(-6, -58, 126), V(-6, -76, 168)));
                    case 2: return R(Arc(V(30, 0, 16), 30f, 180f, 90f, -7f, -40f), Line(V(38, -47, 46), V(90, -68, 46)));
                    case 3: return R(Line(V(0, -7, 16), V(0, -74, 136)), Line(V(8, -83, 150), V(8, -94, 188)));
                    default: return R(Arc(V(26, 0, 16), 26f, 180f, 90f, -7f, -32f), Arc(V(26, 0, 68), 26f, 285f, 360f, -38f, -62f), Line(V(52, -69, 80), V(52, -90, 134)));
                }
            }
        },
        new SurfSpec
        {
            Scene = "SurfCanyon", Bundle = "surfcanyon", Source = "RescueOscar", Title = "Canyon Run", W = 14f, H = 12f,
            Stages = new[] { "Slalom", "Hook", "Switchback", "Drop gap", "Spiral", "Gauntlet" },
            Ramps = k =>
            {
                switch (k)
                {
                    case 0: return R(Line(V(-5, -7, 16), V(-5, -24, 56)), Line(V(9, -31, 70), V(9, -46, 106)), Line(V(-5, -53, 120), V(-5, -68, 156)));
                    case 1: return R(Arc(V(24, 0, 16), 24f, 180f, 90f, -7f, -30f), Line(V(34, -38, 40), V(74, -52, 40)));
                    case 2: return R(Line(V(0, -7, 16), V(0, -26, 60)), Arc(V(-20, 0, 74), 20f, 0f, 90f, -33f, -46f), Line(V(-30, -53, 94), V(-72, -66, 94)));
                    case 3: return R(Line(V(0, -7, 16), V(0, -40, 80)), Line(V(0, -56, 100), V(0, -74, 140)));
                    case 4: return R(Arc(V(20, 0, 16), 20f, 180f, 0f, -7f, -45f), Line(V(40, -52, 4), V(40, -70, -36)));
                    default: return R(Line(V(-6, -7, 16), V(-6, -22, 50)), Line(V(10, -29, 64), V(10, -44, 98)), Line(V(-6, -51, 112), V(-6, -66, 146)), Line(V(10, -73, 160), V(10, -88, 194)));
                }
            }
        },
        new SurfSpec
        {
            Scene = "SurfSummit", Bundle = "surfsummit", Source = "RescueUniform", Title = "Summit", W = 11f, H = 10f,
            Stages = new[] { "Step-over", "Bend", "Zig", "Corkscrew", "Leap", "Last line" },
            Ramps = k =>
            {
                switch (k)
                {
                    case 0: return R(Line(V(0, -7, 16), V(0, -25, 56)), Line(V(12, -33, 72), V(12, -50, 110)));
                    case 1: return R(Arc(V(22, 0, 16), 22f, 180f, 60f, -7f, -38f), Line(V(45.2f, -46, 28.1f), V(80, -60, 8)));
                    case 2: return R(Line(V(-7, -7, 16), V(-7, -19, 46)), Line(V(7, -26, 60), V(7, -38, 90)), Line(V(-7, -45, 104), V(-7, -57, 134)), Line(V(7, -64, 148), V(7, -76, 178)));
                    case 3: return R(Arc(V(18, 0, 16), 18f, 180f, -90f, -7f, -55f), Line(V(6, -62, -2), V(-34, -74, -2)));
                    case 4: return R(Line(V(0, -7, 16), V(0, -30, 70)), Line(V(0, -46, 94), V(0, -62, 130)), Line(V(14, -70, 146), V(14, -84, 180)));
                    default: return R(Arc(V(20, 0, 16), 20f, 180f, 90f, -7f, -26f), Arc(V(20, 0, 56), 20f, 285f, 360f, -32f, -50f), Line(V(40, -57, 66), V(40, -78, 120)));
                }
            }
        },
    };

    [MenuItem("Embr/Surf/Make Surf Maps")]
    public static void MakeSurf()
    {
        var all = new System.Text.StringBuilder();
        foreach (var spec in SurfMaps)
        {
            MakeSurfMap(spec);
            all.AppendLine("===== " + spec.Scene + " =====");
            all.Append(report.ToString());
            all.AppendLine();
        }
        try { Directory.CreateDirectory("Builds"); File.WriteAllText("Builds/SurfMaps_report.txt", all.ToString()); } catch { }
    }

    static void MakeSurfMap(SurfSpec spec)
    {
        report.Length = 0;
        materialCache.Clear();
        colorTexCache.Clear();
        boxMeshes.Clear();
        toonTemplate = null;
        RampW = spec.W; RampH = spec.H;
        string scenePath = "Assets/" + spec.Scene + ".unity";
        string source = "Assets/Scenes/Rescue Levels/" + spec.Source + ".unity";
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Log("Make " + spec.Scene + " (" + spec.Title + ") started " + System.DateTime.Now);
        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty) { Warn("'" + active.name + "' has unsaved changes. Save or discard them, then run this again."); return; }
        if (!File.Exists(source)) { Warn(source + " not found."); return; }
        try
        {
            EnsureFolder(Root + "/Textures");
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Meshes");
            EnsureFolder(Root + "/Surf");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (File.Exists(scenePath)) AssetDatabase.DeleteAsset(scenePath);
            if (!AssetDatabase.CopyAsset(source, scenePath)) { Warn("Could not copy " + source); return; }
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            Log("Copied " + spec.Source + " to " + scenePath);
            toonTemplate = FindToonTemplate(scene);
            Log(toonTemplate != null ? "Toon material template: " + toonTemplate.name : "No toon template; the course uses Standard.");

            Step("No fire", () => SurfNoFire(scene));
            Step("Surf course", () => BuildSurfCourse(spec));
            Step("Strip the stock level", () => SurfStrip(scene));
            Step("Sky", () => SurfSky(spec));

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) { Warn("Saving the scene failed."); return; }
            AssetDatabase.SaveAssets();
            Log("Saved " + scenePath);
            EmbrMapTools.CheckMap();
            var importer = AssetImporter.GetAtPath(scenePath);
            importer.assetBundleName = spec.Bundle;
            importer.SaveAndReimport();
            string built = EmbrMapTools.BuildSceneBundle(scenePath, spec.Bundle, "Builds/Maps");
            if (built == null) Warn("Bundle build failed. See the Console.");
            else
            {
                Log("Built " + built + " (" + new FileInfo(built).Length / (1024 * 1024) + " MB)");
                // surf maps belong to the L2EmbrSurf mod: BepInEx/plugins/L2EmbrSurf/maps
                string surfMaps = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(EmbrMapTools.GamePluginMaps)), "L2EmbrSurf", "maps");
                Directory.CreateDirectory(surfMaps);
                string dest = Path.Combine(surfMaps, spec.Bundle);
                string old = Path.Combine(EmbrMapTools.GamePluginMaps, spec.Bundle);
                if (File.Exists(old)) { File.Delete(old); Log("Removed the old copy in " + old); }
                File.Copy(built, dest, true);
                Log("Copied to " + dest);
            }
        }
        catch (System.Exception e) { Warn("Stopped with an error: " + e); }
        Log("Finished in " + sw.Elapsed.TotalSeconds.ToString("0") + " s.");
    }

    // surf maps have no fire: no fire starters, no fire start points, no precalculated fire start
    static void SurfNoFire(Scene scene)
    {
        int starters = 0, points = 0, stored = 0;
        foreach (var m in AllInScene<Mission>(scene))
        {
            if (m.fireStarters != null) { starters += m.fireStarters.Count; m.fireStarters.Clear(); }
            if (m.fireStartPoints != null) { points += m.fireStartPoints.Count; m.fireStartPoints.Clear(); }
            EditorUtility.SetDirty(m);
        }
        foreach (var f in AllInScene<FireStarter>(scene).ToList()) { Object.DestroyImmediate(f); starters++; }
        foreach (var s in AllInScene<FireGridStartDataStorage>(scene).ToList()) { Object.DestroyImmediate(s); stored++; }
        Log("No fire: " + starters + " fire starters, " + points + " start points and " + stored + " precalculated fire starts removed.");
    }

    // the course is 150 m up: thin the fog so the ramps ahead are visible
    static void ClearSky()
    {
        if (!RenderSettings.fog) { Log("Fog: off already."); return; }
        if (RenderSettings.fogMode == FogMode.Linear)
        {
            RenderSettings.fogStartDistance = Mathf.Max(RenderSettings.fogStartDistance, 180f);
            RenderSettings.fogEndDistance = Mathf.Max(RenderSettings.fogEndDistance, 750f);
        }
        else RenderSettings.fogDensity = Mathf.Min(RenderSettings.fogDensity, 0.0025f);
        Log("Fog thinned (" + RenderSettings.fogMode + ").");
    }

    // ================================================================== course
    static void BuildSurfCourse(SurfSpec spec)
    {
        surfSlick = new PhysicMaterial("SurfRamp") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicMaterialCombine.Minimum, bounciness = 0f, bounceCombine = PhysicMaterialCombine.Minimum };
        surfSlick = SaveAsset(surfSlick, Root + "/Surf/SurfRamp.physicMaterial");
        surfPlatform = Mat("SurfPlatform", new Color(0.9f, 0.93f, 0.97f), Look.Toon);
        surfTrim = Mat("SurfTrim", new Color(0.1f, 0.12f, 0.2f), Look.Toon);
        surfGold = Mat("SurfGold", new Color(1f, 0.78f, 0.2f), Look.Glow);

        var root = new GameObject("SurfCourse");
        root.transform.position = SurfRoot;
        Color[] tint = { new Color(0.31f, 0.76f, 0.97f), new Color(0.4f, 0.85f, 0.45f), new Color(1f, 0.66f, 0.2f), new Color(0.73f, 0.4f, 0.85f), new Color(0.95f, 0.36f, 0.55f), new Color(0.2f, 0.85f, 0.8f) };
        int n = spec.Stages.Length;
        for (int k = 0; k < n; k++)
        {
            var stage = new GameObject("Stage" + (k + 1)).transform;
            stage.SetParent(root.transform, false);
            stage.localPosition = new Vector3(k * 150f - (n - 1) * 75f, 0f, -60f);
            var mat = Mat("SurfRamp" + (k + 1), tint[k % tint.Length], Look.Toon);
            var geo = new GameObject("Geometry").transform;
            geo.SetParent(stage, false);
            float low;
            Vector3 end = BuildStage(spec.Ramps(k), geo, mat, out low);
            Marker(stage, "Start", new Vector3(0f, 2f, 0f), new Vector3(12f, 4f, 12f));
            Marker(stage, "End", end + new Vector3(0f, 4f, 0f), new Vector3(30f, 10f, 30f));
            Marker(stage, "Floor", new Vector3(0f, low - 18f, 0f), Vector3.one);
            // the stage object is the spawn point: lift it onto the start platform, keep its children in place
            Vector3 spawnUp = new Vector3(0f, 1.3f, -3f);
            stage.localPosition += spawnUp;
            foreach (Transform c in stage) c.localPosition -= spawnUp;
            Log("Stage " + (k + 1) + " (" + spec.Stages[k] + "): spawn " + stage.position.ToString("F0") + ", finish platform " + (stage.position + end - spawnUp).ToString("F0") + ", reset below y " + (stage.position.y - spawnUp.y + low - 18f).ToString("F0") + ".");
        }
        Log("Surf course: " + n + " stages, ramps " + RampW + " m wide, faces " + (Mathf.Atan2(RampH, RampW / 2f) * Mathf.Rad2Deg).ToString("0") + " degrees.");
    }

    // builds one stage's ramps and platforms in 'geo' (local: start platform top at y 0, course starts
    // towards +z); returns the centre of the end platform's top
    static Vector3 BuildStage(List<List<Vector3>> ramps, Transform geo, Material ramp, out float low)
    {
        Platform(geo, "Start platform", Vector3.zero, new Vector2(12f, 12f), false);
        for (int i = 0; i < ramps.Count; i++) SurfRamp("Ramp " + (i + 1), geo, ramps[i], ramp);
        // end platform: lower than the last ramp's end, long enough to land at speed
        var last = ramps[ramps.Count - 1];
        Vector3 tip = last[last.Count - 1], dir = tip - last[last.Count - 2]; dir.y = 0; dir.Normalize();
        Vector3 end = tip + dir * 18f + Vector3.down * (RampH + 4f);
        Platform(geo, "End platform", end, new Vector2(28f, 30f), true, dir);
        low = Mathf.Min(end.y, ramps.Min(r => r.Min(p => p.y)) - RampH);
        return end;
    }

    static List<Vector3> Line(Vector3 a, Vector3 b, float step = 3f)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / step) + 1);
        var list = new List<Vector3>();
        for (int i = 0; i < n; i++) list.Add(Vector3.Lerp(a, b, i / (float)(n - 1)));
        return list;
    }

    // ridge along an arc (degrees: x = cx + r cos, z = cz + r sin), descending from y0 to y1
    static List<Vector3> Arc(Vector3 c, float r, float a0, float a1, float y0, float y1)
    {
        int n = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(a1 - a0) * Mathf.Deg2Rad * r / 2.5f) + 1);
        var list = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1), a = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
            list.Add(new Vector3(c.x + r * Mathf.Cos(a), Mathf.Lerp(y0, y1, t), c.z + r * Mathf.Sin(a)));
        }
        return list;
    }

    // a triangular-prism surf ramp: sharp ridge along the path, two steep faces, flat bottom
    static void SurfRamp(string name, Transform parent, List<Vector3> ridge, Material mat)
    {
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
        int n = ridge.Count;
        var right = new Vector3[n];
        float[] along = new float[n];
        for (int i = 0; i < n; i++)
        {
            var t = ridge[Mathf.Min(i + 1, n - 1)] - ridge[Mathf.Max(i - 1, 0)]; t.y = 0; t.Normalize();
            right[i] = Vector3.Cross(Vector3.up, t).normalized;
            along[i] = i == 0 ? 0f : along[i - 1] + Vector3.Distance(ridge[i], ridge[i - 1]);
        }
        System.Func<int, Vector3> L = i => ridge[i] - right[i] * RampW / 2f + Vector3.down * RampH;
        System.Func<int, Vector3> R = i => ridge[i] + right[i] * RampW / 2f + Vector3.down * RampH;
        System.Action<Vector3, Vector3, Vector3, Vector3, Vector2, Vector2, Vector2> tri = (a, b, c, outward, ua, ub, uc) =>
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { var tmp = b; b = c; c = tmp; var tu = ub; ub = uc; uc = tu; }
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c); uv.Add(ua); uv.Add(ub); uv.Add(uc);
            tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
        };
        float side = Mathf.Sqrt(RampH * RampH + RampW * RampW / 4f) / 4f;
        for (int i = 0; i < n - 1; i++)
        {
            float u0 = along[i] / 4f, u1 = along[i + 1] / 4f;
            Vector3 outL = (-right[i] * RampH + Vector3.up * RampW / 2f).normalized, outR = (right[i] * RampH + Vector3.up * RampW / 2f).normalized;
            Vector3 P0 = ridge[i], P1 = ridge[i + 1], L0 = L(i), L1 = L(i + 1), R0 = R(i), R1 = R(i + 1);
            tri(P0, L0, P1, outL, new Vector2(u0, side), new Vector2(u0, 0), new Vector2(u1, side));
            tri(P1, L0, L1, outL, new Vector2(u1, side), new Vector2(u0, 0), new Vector2(u1, 0));
            tri(P0, R0, P1, outR, new Vector2(u0, side), new Vector2(u0, 0), new Vector2(u1, side));
            tri(P1, R0, R1, outR, new Vector2(u1, side), new Vector2(u0, 0), new Vector2(u1, 0));
            tri(L0, R0, L1, Vector3.down, new Vector2(u0, 0), new Vector2(u0, 1), new Vector2(u1, 0));
            tri(L1, R0, R1, Vector3.down, new Vector2(u1, 0), new Vector2(u0, 1), new Vector2(u1, 1));
        }
        var t0 = ridge[1] - ridge[0]; var t1 = ridge[n - 1] - ridge[n - 2];
        tri(ridge[0], L(0), R(0), -t0, new Vector2(0.5f, 1), Vector2.zero, Vector2.right);
        tri(ridge[n - 1], L(n - 1), R(n - 1), t1, new Vector2(0.5f, 1), Vector2.zero, Vector2.right);
        var mesh = new Mesh { name = parent.parent.name + " " + name };
        mesh.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        SaveMesh(mesh, "Surf_" + parent.parent.name + "_" + name);
        var go = MeshObject(name, parent, mesh, mat);
        go.layer = terrainLayer;
        var mc = go.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh; mc.sharedMaterial = surfSlick;
    }

    static void Platform(Transform parent, string name, Vector3 topCentre, Vector2 size, bool finish, Vector3 facing = default(Vector3))
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = topCentre;
        if (facing != Vector3.zero) go.transform.localRotation = Quaternion.LookRotation(facing, Vector3.up);
        var slab = MeshObject("Slab", go.transform, BoxMesh(new Vector3(size.x, 1f, size.y)), finish ? surfGold : surfPlatform);
        slab.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        slab.layer = terrainLayer;
        slab.AddComponent<BoxCollider>().size = new Vector3(size.x, 1f, size.y);
        // dark rim so the edge reads at speed
        var rim = MeshObject("Rim", go.transform, BoxMesh(new Vector3(size.x + 0.4f, 0.5f, size.y + 0.4f)), surfTrim);
        rim.transform.localPosition = new Vector3(0f, -1.15f, 0f);
        if (!finish) return;
        // gold arch over the far end
        float hw = size.x / 2f - 1f;
        foreach (float sx in new[] { -hw, hw })
        {
            var post = MeshObject("Arch post", go.transform, BoxMesh(new Vector3(0.8f, 7f, 0.8f)), surfGold);
            post.transform.localPosition = new Vector3(sx, 3.5f, size.y / 2f - 2f);
        }
        var beam = MeshObject("Arch beam", go.transform, BoxMesh(new Vector3(size.x - 1.2f, 0.8f, 0.8f)), surfGold);
        beam.transform.localPosition = new Vector3(0f, 7.2f, size.y / 2f - 2f);
        var lamp = new GameObject("Finish light").AddComponent<Light>();
        lamp.transform.SetParent(go.transform, false); lamp.transform.localPosition = new Vector3(0f, 5f, 0f);
        lamp.color = new Color(1f, 0.85f, 0.45f); lamp.range = 25f; lamp.intensity = 1.5f;
    }

    static readonly Dictionary<string, Mesh> boxMeshes = new Dictionary<string, Mesh>();
    static Mesh BoxMesh(Vector3 size)
    {
        string key = size.ToString("F2");
        Mesh m;
        if (boxMeshes.TryGetValue(key, out m) && m != null) return m;
        m = SaveMesh(MeshKit.Box(size), "Surf_Box_" + key);
        boxMeshes[key] = m;
        return m;
    }

    static void Marker(Transform stage, string name, Vector3 local, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(stage, false);
        go.transform.localPosition = local;
        go.transform.localScale = size;
    }
}
#endif
