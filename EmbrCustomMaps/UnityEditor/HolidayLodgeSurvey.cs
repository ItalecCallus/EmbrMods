// Menu: Embr > Holiday > Survey for the Lodge (or create Builds/run_survey.txt and let Unity reload).
// Read-only survey used to plan the log-lodge remake of First Ave. Writes Builds/Survey/lodge/:
//   roots.json       every root object and its direct children: active, layer, renderer/collider bounds
//   colliders.json   every collider: path, type, layer, trigger, rigidbody, world bounds
//   mission.json     player start, vehicle spots, win zones, fire starts/starters, client lists, paths
//   ground_full.png / ground_bare.png   top-down height of the first thing hit, with and without the
//                    old house's roots (house_roots below); ground_bare_roots.png colours by root
//   heights_bare.json  the bare-ground grid as numbers
//   difficulty.json  for every stock rescue map: victims per player count, min to win, fire starters,
//                    bonus cash, client spots, fire cells (to ramp the new map like the others)
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HolidayLodgeSurvey
{
    const string Out = "Builds/Survey/lodge";
    const float X0 = -60f, X1 = 120f, Z0 = -80f, Z1 = 90f, Step = 0.5f;

    // Roots that make up the old house (and its puzzles/props); hidden for the "bare" pass.
    static readonly string[] HouseRoots =
    {
        "Zoe_Group", "StaticDestructibles", "OtherModels", "PhysicsProps", "Refrigerator", "PortalOcclusion",
        "-Bake Level_Toon", "-Bake LevelStandard", "BasementGasPuzzle", "BasementFinishedSetup", "BasementBedroomSetup",
        "DiningRoom sprinkler", "PowerSetups", "Group_Water", "LevelTheme_Gas", "GasGroup (2)", "Safe", "MasterSwitch",
        "PileOfMoney", "PileOfMoney (1)", "PileOfMoney (2)", "SimpleOutlet", "Electric Fan", "Air Conditioner", "Cube",
        "Particle Smoke", "LevelRandomizer", "FirstTImeKiloFlintTutorial",
    };

    [MenuItem("Embr/Holiday/Survey for the Lodge")]
    public static void Run()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Directory.CreateDirectory(Out);
        var log = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Rescue Levels/RescueKilo.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        var roots = scene.GetRootGameObjects();

        // ---- roots.json
        var sb = new StringBuilder("[\n");
        foreach (var r in roots)
        {
            sb.Append(Entry(r.transform, r.name)).Append(",\n");
            foreach (Transform c in r.transform) sb.Append(Entry(c, r.name + "/" + c.name)).Append(",\n");
        }
        File.WriteAllText(Out + "/roots.json", sb.ToString().TrimEnd(',', '\n') + "\n]\n");

        // ---- colliders.json
        sb = new StringBuilder("[\n");
        foreach (var r in roots)
            foreach (var c in r.GetComponentsInChildren<Collider>(true))
            {
                var b = c.bounds;
                sb.Append("{\"path\":").Append(J(PathOf(c.transform))).Append(",\"type\":").Append(J(c.GetType().Name))
                  .Append(",\"layer\":").Append(c.gameObject.layer).Append(",\"active\":").Append(c.enabled && c.gameObject.activeInHierarchy ? "true" : "false")
                  .Append(",\"trigger\":").Append(c.isTrigger ? "true" : "false").Append(",\"rb\":").Append(c.attachedRigidbody != null ? "true" : "false")
                  .Append(",\"min\":").Append(V(b.min)).Append(",\"max\":").Append(V(b.max)).Append("},\n");
            }
        File.WriteAllText(Out + "/colliders.json", sb.ToString().TrimEnd(',', '\n') + "\n]\n");

        // ---- mission.json
        File.WriteAllText(Out + "/mission.json", MissionInfo(scene));

        // ---- ground maps
        Ground("ground_full", false, null);
        var hidden = new List<GameObject>();
        foreach (var r in roots) if (HouseRoots.Contains(r.name) && r.activeSelf) { r.SetActive(false); hidden.Add(r); }
        Physics.SyncTransforms();
        Ground("ground_bare", true, roots);
        foreach (var r in hidden) r.SetActive(true);
        log.AppendLine("Map surveyed in " + sw.Elapsed.TotalSeconds.ToString("0") + " s; hid " + hidden.Count + " house roots for the bare pass.");

        // ---- difficulty of the stock rescue maps
        var diff = new StringBuilder("[\n");
        var scenes = Directory.GetFiles("Assets/Scenes/Rescue Levels", "*.unity").OrderBy(p => p).ToList();
        foreach (var path in scenes)
        {
            if (sw.Elapsed.TotalMinutes > 12) { log.AppendLine("Stopped early (time) before " + path); break; }
            Scene s = default(Scene);
            try
            {
                s = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                diff.Append(Difficulty(s)).Append(",\n");
            }
            catch (System.Exception e) { log.AppendLine("Could not read " + path + ": " + e.Message); }
            finally { if (s.IsValid()) EditorSceneManager.CloseScene(s, true); }
        }
        File.WriteAllText(Out + "/difficulty.json", diff.ToString().TrimEnd(',', '\n') + "\n]\n");
        log.AppendLine("Read " + scenes.Count + " rescue maps. Total " + sw.Elapsed.TotalSeconds.ToString("0") + " s.");
        File.WriteAllText(Out + "/survey_log.txt", log.ToString());
        Debug.Log("[LodgeSurvey] " + log);
    }

    static string Entry(Transform t, string path)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        var cs = t.GetComponentsInChildren<Collider>(true);
        string rb = rs.Length > 0 ? BoundsJ(rs.Select(r => r.bounds)) : "null";
        string cb = cs.Length > 0 ? BoundsJ(cs.Select(c => c.bounds)) : "null";
        return "{\"path\":" + J(path) + ",\"active\":" + (t.gameObject.activeInHierarchy ? "true" : "false") + ",\"layer\":" + t.gameObject.layer +
               ",\"static\":" + (t.gameObject.isStatic ? "true" : "false") + ",\"pos\":" + V(t.position) + ",\"renderers\":" + rs.Length + ",\"colliders\":" + cs.Length +
               ",\"rbounds\":" + rb + ",\"cbounds\":" + cb + "}";
    }

    static string BoundsJ(IEnumerable<Bounds> bs)
    {
        Bounds? acc = null;
        foreach (var b in bs) { if (acc == null) acc = b; else { var a = acc.Value; a.Encapsulate(b); acc = a; } }
        return "{\"min\":" + V(acc.Value.min) + ",\"max\":" + V(acc.Value.max) + "}";
    }

    static void Ground(string name, bool rootsColour, GameObject[] roots)
    {
        int w = Mathf.RoundToInt((X1 - X0) / Step), h = Mathf.RoundToInt((Z1 - Z0) / Step);
        var px = new Color32[w * h];
        var rootPx = new Color32[w * h];
        var heights = new StringBuilder();
        var rootIds = new Dictionary<string, int>();
        for (int iz = 0; iz < h; iz++)
        {
            for (int ix = 0; ix < w; ix++)
            {
                float x = X0 + (ix + 0.5f) * Step, z = Z0 + (iz + 0.5f) * Step;
                RaycastHit hit;
                bool ok = Physics.Raycast(new Vector3(x, 80f, z), Vector3.down, out hit, 120f, ~0, QueryTriggerInteraction.Ignore);
                float y = ok ? hit.point.y : -99f;
                if (rootsColour) heights.Append(ok ? y.ToString("0.0") : "x").Append(ix < w - 1 ? "," : "");
                float t = Mathf.InverseLerp(-2f, 20f, y);
                px[iz * w + ix] = !ok ? new Color32(255, 0, 255, 255) : (Color32)Color.HSVToRGB(0.66f - 0.66f * t, 0.75f, 0.35f + 0.65f * t);
                if (rootsColour && ok)
                {
                    string root = hit.collider.transform.root.name;
                    if (root == "Terrain") root = "Terrain/" + hit.collider.name;
                    int id;
                    if (!rootIds.TryGetValue(root, out id)) { id = rootIds.Count; rootIds[root] = id; }
                    rootPx[iz * w + ix] = (Color32)Color.HSVToRGB((id * 0.137f) % 1f, 0.7f, 0.95f);
                }
            }
            if (rootsColour) heights.Append("\n");
        }
        Save(Out + "/" + name + ".png", w, h, px);
        if (rootsColour)
        {
            Save(Out + "/" + name + "_roots.png", w, h, rootPx);
            File.WriteAllText(Out + "/heights_bare.json", "{\"x0\":" + X0 + ",\"z0\":" + Z0 + ",\"step\":" + Step + ",\"w\":" + w + ",\"h\":" + h + ",\"rows\":\"\n" + heights + "\"}\n");
            File.WriteAllText(Out + "/ground_bare_roots.txt", string.Join("\n", rootIds.Select(kv => kv.Value + "\t" + kv.Key).ToArray()));
        }
    }

    static void Save(string path, int w, int h, Color32[] px)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.SetPixels32(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static string MissionInfo(Scene scene)
    {
        var sb = new StringBuilder("{\n");
        var mission = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Mission>(true)).FirstOrDefault();
        if (mission == null) return "{}";
        sb.Append("\"type\":").Append(J(mission.GetType().Name)).Append(",\n");
        foreach (var f in mission.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
        {
            object v;
            try { v = f.GetValue(mission); } catch { continue; }
            string s = Describe(v);
            if (s != null) sb.Append(J(f.Name)).Append(":").Append(s).Append(",\n");
        }
        // every object under Mission and Rescue with its position
        foreach (var rootName in new[] { "Mission", "Rescue", "Level Bounds", "Inventory", "Group_WorldspacePopup" })
        {
            var r = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName);
            if (r == null) continue;
            sb.Append(J("tree_" + rootName)).Append(":[");
            foreach (var t in r.GetComponentsInChildren<Transform>(true))
                sb.Append("{\"path\":").Append(J(PathOf(t))).Append(",\"pos\":").Append(V(t.position)).Append(",\"comps\":").Append(J(string.Join(",", t.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).ToArray()))).Append("},");
            sb.Length--; sb.Append("],\n");
        }
        return sb.ToString().TrimEnd(',', '\n') + "\n}\n";
    }

    static string Describe(object v)
    {
        if (v == null) return null;
        if (v is int || v is float || v is bool) return J(v.ToString());
        if (v is string) return J((string)v);
        if (v is Component) return J(PathOf(((Component)v).transform) + " @ " + ((Component)v).transform.position.ToString("0.0"));
        if (v is GameObject) return J(PathOf(((GameObject)v).transform) + " @ " + ((GameObject)v).transform.position.ToString("0.0"));
        if (v is System.Collections.IList)
        {
            var items = new List<string>();
            foreach (var o in (System.Collections.IList)v) { var d = Describe(o); if (d != null) items.Add(d); if (items.Count > 60) break; }
            return "[" + string.Join(",", items.ToArray()) + "]";
        }
        return null;
    }

    static string Difficulty(Scene s)
    {
        var all = s.GetRootGameObjects();
        var rm = all.SelectMany(r => r.GetComponentsInChildren<RescueMission>(true)).FirstOrDefault();
        var mission = all.SelectMany(r => r.GetComponentsInChildren<Mission>(true)).FirstOrDefault();
        int cash = 0;
        foreach (var pd in all.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
        {
            if (pd == null) continue;
            var f = pd.GetType().GetField("bonusCash");
            if (f == null) continue;
            var v = f.GetValue(pd);
            if (v is int && (int)v > 0) cash++;
            else if (v is float && (float)v > 0f) cash++;
            else if (v is bool && (bool)v) cash++;
        }
        int cells = all.SelectMany(r => r.GetComponentsInChildren<FireObject>(true)).Count();
        var sb = new StringBuilder("{\"scene\":" + J(s.name));
        if (rm != null)
        {
            sb.Append(",\"victims\":[").Append(string.Join(",", rm.victimsToSpawn.Select(x => x.ToString()).ToArray())).Append("]");
            sb.Append(",\"minToWin\":[").Append(string.Join(",", rm.minRescueToWin.Select(x => x.ToString()).ToArray())).Append("]");
            var so = new SerializedObject(rm);
            foreach (var l in new[] { "RandomVicPlacementA", "RandomVicPlacementsB", "RandomVicPlacementsC", "RandomVicPlacementsD" })
            {
                var p = so.FindProperty(l);
                sb.Append(",\"" + l + "\":" + (p != null ? p.arraySize : -1));
            }
        }
        if (mission != null)
        {
            sb.Append(",\"fireStarters\":" + (mission.fireStarters != null ? mission.fireStarters.Count : -1));
            sb.Append(",\"fireStartPoints\":" + (mission.fireStartPoints != null ? mission.fireStartPoints.Count : -1));
            foreach (var name in new[] { "startAllFires", "timeLimit", "missionTime", "fireSpreadMultiplier", "difficulty" })
            {
                var f = mission.GetType().GetField(name, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null) sb.Append(",\"" + name + "\":" + J(System.Convert.ToString(f.GetValue(mission))));
            }
        }
        sb.Append(",\"bonusCash\":" + cash + ",\"fireCells\":" + cells + "}");
        return sb.ToString();
    }

    static string PathOf(Transform t) { var p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
    static string V(Vector3 v) { return "[" + v.x.ToString("0.00") + "," + v.y.ToString("0.00") + "," + v.z.ToString("0.00") + "]"; }
    static string J(string s) { return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ") + "\""; }
}
#endif
