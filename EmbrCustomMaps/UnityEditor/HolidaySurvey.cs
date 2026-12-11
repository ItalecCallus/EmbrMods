// Menu: Embr > Holiday > Survey First Ave (writes Builds/Survey/*.png and survey.json)
// Draws top-down slices of the open scene's collision at several heights (walls black, floors
// shaded by height, roofed areas tinted) with the gameplay markers on top, so a new wing can be
// planned against the real layout. Read-only: changes nothing in the scene.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HolidaySurvey
{
    const float X0 = -35f, X1 = 80f, Z0 = -55f, Z1 = 55f, Step = 0.25f;
    static readonly float[] Slices = { 2.0f, 5.0f, 8.4f, 11.4f, 14.4f };

    [MenuItem("Embr/Holiday/Survey First Ave")]
    public static void Survey()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "FirstAveChristmas" && scene.name != "RescueKilo")
        {
            if (scene.isDirty) { Debug.LogWarning("[Survey] Save or discard changes in '" + scene.name + "' first."); return; }
            string path = File.Exists("Assets/FirstAveChristmas.unity") ? "Assets/FirstAveChristmas.unity" : "Assets/Scenes/Rescue Levels/RescueKilo.unity";
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        }
        Physics.SyncTransforms();
        Directory.CreateDirectory("Builds/Survey");
        var sw = System.Diagnostics.Stopwatch.StartNew();

        int w = Mathf.RoundToInt((X1 - X0) / Step), h = Mathf.RoundToInt((Z1 - Z0) / Step);
        var buffer = new Collider[16];
        var markers = CollectMarkers(scene);

        foreach (float y in Slices)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var px = new Color32[w * h];
            for (int iz = 0; iz < h; iz++)
                for (int ix = 0; ix < w; ix++)
                {
                    float x = X0 + (ix + 0.5f) * Step, z = Z0 + (iz + 0.5f) * Step;
                    var c = new Vector3(x, y, z);
                    Color32 col;
                    int n = Physics.OverlapBoxNonAlloc(c, new Vector3(Step * 0.45f, 0.6f, Step * 0.45f), buffer, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    bool wall = false, prop = false;
                    for (int k = 0; k < n; k++) { if (buffer[k].attachedRigidbody == null) wall = true; else prop = true; }
                    if (wall) col = new Color32(20, 20, 20, 255);
                    else
                    {
                        RaycastHit hit;
                        bool floor = Physics.Raycast(c, Vector3.down, out hit, 4f, ~0, QueryTriggerInteraction.Ignore);
                        bool roofed = Physics.Raycast(c, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore);
                        if (!floor) col = roofed ? new Color32(200, 200, 230, 255) : new Color32(255, 255, 255, 255);
                        else
                        {
                            float t = Mathf.Clamp01(hit.distance / 4f);
                            byte g = (byte)(150 + 90 * t);
                            col = roofed ? new Color32((byte)(g - 40), (byte)(g - 20), 255, 255) : new Color32(g, 235, (byte)(g - 40), 255);
                        }
                        if (prop) col = new Color32(230, 150, 60, 255);
                    }
                    px[iz * w + ix] = col;
                }
            // 5 m grid
            for (float gx = Mathf.Ceil(X0 / 5f) * 5f; gx < X1; gx += 5f)
            {
                int ix = Mathf.RoundToInt((gx - X0) / Step);
                for (int iz = 0; iz < h; iz += 2) Blend(px, w, h, ix, iz, gx == 0 ? new Color32(255, 0, 0, 255) : new Color32(150, 150, 150, 255));
            }
            for (float gz = Mathf.Ceil(Z0 / 5f) * 5f; gz < Z1; gz += 5f)
            {
                int iz = Mathf.RoundToInt((gz - Z0) / Step);
                for (int ix = 0; ix < w; ix += 2) Blend(px, w, h, ix, iz, gz == 0 ? new Color32(255, 0, 0, 255) : new Color32(150, 150, 150, 255));
            }
            foreach (var m in markers)
            {
                if (Mathf.Abs(m.pos.y - y) > 3.2f && m.kind != "bounds" && m.kind != "start" && m.kind != "truck" && m.kind != "exit") continue;
                Dot(px, w, h, m.pos, m.color, m.size);
            }
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes("Builds/Survey/slice_y" + y.ToString("0.0") + ".png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        // top surface height map (what you'd stand on outdoors)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var px = new Color32[w * h];
            for (int iz = 0; iz < h; iz++)
                for (int ix = 0; ix < w; ix++)
                {
                    float x = X0 + (ix + 0.5f) * Step, z = Z0 + (iz + 0.5f) * Step;
                    RaycastHit hit;
                    Color32 col = new Color32(255, 255, 255, 255);
                    if (Physics.Raycast(new Vector3(x, 60f, z), Vector3.down, out hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        float t = Mathf.Clamp01((hit.point.y + 2f) / 22f);
                        col = Color.HSVToRGB(0.66f * (1f - t), 0.6f, (Mathf.Repeat(hit.point.y, 1f) < 0.12f) ? 0.55f : 0.95f);
                    }
                    px[iz * w + ix] = col;
                }
            foreach (var m in markers) Dot(px, w, h, m.pos, m.color, m.size);
            tex.SetPixels32(px);
            tex.Apply();
            File.WriteAllBytes("Builds/Survey/top_heights.png", tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        var sb = new StringBuilder();
        sb.AppendLine("{\"area\":{\"x0\":" + X0 + ",\"x1\":" + X1 + ",\"z0\":" + Z0 + ",\"z1\":" + Z1 + ",\"step\":" + Step + "},");
        sb.AppendLine("\"slices\":[" + string.Join(",", Slices.Select(s => s.ToString("0.0")).ToArray()) + "],");
        sb.AppendLine("\"markers\":[");
        sb.AppendLine(string.Join(",\n", markers.Select(m => "{\"kind\":\"" + m.kind + "\",\"name\":\"" + m.name.Replace("\\", "/").Replace("\"", "'") +
            "\",\"x\":" + m.pos.x.ToString("0.00") + ",\"y\":" + m.pos.y.ToString("0.00") + ",\"z\":" + m.pos.z.ToString("0.00") +
            (m.extra != null ? ",\"extra\":\"" + m.extra + "\"" : "") + "}").ToArray()));
        sb.AppendLine("]}");
        File.WriteAllText("Builds/Survey/survey.json", sb.ToString());
        Debug.Log("[Survey] Wrote Builds/Survey (" + markers.Count + " markers) in " + sw.Elapsed.TotalSeconds.ToString("0") + " s.");
    }

    class Marker { public string kind, name, extra; public Vector3 pos; public Color32 color; public int size = 3; }

    static List<Marker> CollectMarkers(Scene scene)
    {
        var list = new List<Marker>();
        System.Action<string, Transform, Color32, int, string> add = (k, t, c, s, e) =>
            list.Add(new Marker { kind = k, name = Path(t), pos = t.position, color = c, size = s, extra = e });

        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name;
                if (n.Contains("DoorCol")) add("doorway", t, new Color32(255, 0, 0, 255), 3, null);
                else if (n.StartsWith("Wood Door") && t.parent != null && t.parent.name.StartsWith("Group_Wood Door")) add("door", t, new Color32(255, 140, 0, 255), 3, null);
                else if ((n.StartsWith("Window_") || n == "WindowStandard") && t.gameObject.activeInHierarchy && t.GetComponent<Collider>() == null && t.parent != null && !t.parent.name.StartsWith("Window_")) add("window", t, new Color32(0, 170, 255, 255), 3, null);
                else if (n.StartsWith("PileOfMoney") && t.parent == null) add("cash", t, new Color32(0, 200, 0, 255), 4, null);
                else if (n.StartsWith("Stair")) add("stairs", t, new Color32(120, 60, 0, 255), 3, null);
            }
        foreach (var fs in AllOf<FireStarter>(scene)) add("firestarter", fs.transform, new Color32(255, 0, 255, 255), 4, null);
        foreach (var rp in AllOf<RandomRescuePlacement>(scene)) add("client", rp.transform, new Color32(255, 220, 0, 255), 3, null);
        var mission = AllOf<Mission>(scene).FirstOrDefault();
        if (mission != null)
        {
            if (mission.playerStartPosition != null) add("start", mission.playerStartPosition.transform, new Color32(0, 0, 255, 255), 6, null);
            foreach (var p in mission.fireStartPoints) if (p != null) add("gridstart", p.transform, new Color32(128, 0, 255, 255), 5, null);
            var rescue = mission as RescueMission;
            if (rescue != null && rescue.winZones != null)
                foreach (var z in rescue.winZones) if (z != null) add("exit", z.transform, new Color32(0, 120, 0, 255), 7, z.bounds.size.ToString("0.0"));
        }
        var truck = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Fire Truck");
        if (truck != null) add("truck", truck, new Color32(200, 0, 0, 255), 7, null);
        return list;
    }

    static IEnumerable<T> AllOf<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));
    }

    static string Path(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }

    static void Blend(Color32[] px, int w, int h, int ix, int iz, Color32 c)
    {
        if (ix < 0 || iz < 0 || ix >= w || iz >= h) return;
        var o = px[iz * w + ix];
        px[iz * w + ix] = new Color32((byte)((o.r + c.r) / 2), (byte)((o.g + c.g) / 2), (byte)((o.b + c.b) / 2), 255);
    }

    static void Dot(Color32[] px, int w, int h, Vector3 p, Color32 c, int r)
    {
        int cx = Mathf.RoundToInt((p.x - X0) / Step), cz = Mathf.RoundToInt((p.z - Z0) / Step);
        for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dz * dz > r * r) continue;
                int ix = cx + dx, iz = cz + dz;
                if (ix < 0 || iz < 0 || ix >= w || iz >= h) continue;
                px[iz * w + ix] = c;
            }
    }
}
#endif
