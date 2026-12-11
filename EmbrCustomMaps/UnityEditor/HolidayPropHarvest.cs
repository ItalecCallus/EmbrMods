// Prop harvest: builds a library of decorative props from the stock Embr maps, so custom maps can
// be dressed with the same kitchens, toys, bathroom bits and clutter the game itself uses.
//
// The stock scenes are statically batched: their props draw from big "Combined Mesh" assets, so
// copying one gives the wrong mesh. For each prop this opens the stock scene, cuts its own
// triangles back out of the combined mesh (the renderer's m_StaticBatchInfo says which submeshes
// are its), moves them back into the object's local space, and saves a clean prefab:
//   Assets/Holiday/Props/<Name>.prefab        (meshes in Assets/Holiday/Props/Meshes)
// Props with networked, destructible or physics parts are skipped (those need the game's own
// prefabs). One prefab per distinct name; the first good instance wins.
//
// It also renders contact sheets so the props can be picked by eye:
//   Builds/Survey/props/sheet_NN.png  + props.json (sheet, cell, name, size, source scene)
// Menu: Embr > Holiday > Harvest Props   (or Builds/run_harvest.txt with HolidayAutoRun)
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HolidayPropHarvest
{
    const string PropDir = "Assets/Holiday/Props";
    const string OutDir = "Builds/Survey/props";
    static readonly string[] Scenes =
    {
        "RescueUniform", "RescueYankee", "RescuePapa", "RescueNovember", "RescueOscar", "RescueVictor", "RescueWhiskey",
        "RescueFroyo", "RescueCupcake", "RescueIceCream", "RescueDonut", "RescueAppleCrumble", "RescueMarshmallow2", "RescueEcho2", "RescueKilo",
    };

    class Entry { public string name, scene, path; public Vector3 size; public int tris, parts; public bool stock; }

    static readonly StringBuilder log = new StringBuilder();
    static void L(string s) { log.AppendLine(s); Debug.Log("[Holiday] " + s); }

    [MenuItem("Embr/Holiday/Harvest Props")]
    public static void Run()
    {
        log.Length = 0;
        var t0 = System.DateTime.Now;
        Directory.CreateDirectory(OutDir);
        HolidayMapToolsBridge.Folder(PropDir + "/Meshes");
        var entries = new List<Entry>();
        var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PropDir }))
            seen.Add(Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid)));   // keep earlier harvests

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        int skippedNet = 0, skippedSize = 0, skippedRead = 0;
        foreach (var sceneName in Scenes)
        {
            if ((System.DateTime.Now - t0).TotalMinutes > 14) { L("Time budget reached; stopping before " + sceneName); break; }
            var guids = AssetDatabase.FindAssets(sceneName + " t:Scene");
            string path = guids.Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == sceneName);
            if (path == null) { L("Scene not found: " + sceneName); continue; }
            var sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            int before = entries.Count;
            var groups = new Dictionary<Transform, List<MeshRenderer>>();
            foreach (var root in sc.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (Regex.IsMatch(r.name, @"LOD[1-9]")) continue;
                    var pr = PropRoot(r.transform);
                    if (pr == null) continue;
                    List<MeshRenderer> l;
                    if (!groups.TryGetValue(pr, out l)) groups[pr] = l = new List<MeshRenderer>();
                    l.Add(r);
                }
            foreach (var kv in groups)
            {
                string key = BaseName(kv.Key.name);
                if (key.Length < 3 || seen.Contains(key)) continue;
                // visuals only: a prop's game scripts (burning, breaking, networking) are not copied
                if (junk.IsMatch(key)) { skippedNet++; continue; }
                Bounds b = kv.Value[0].bounds; bool first = true;
                // bounds from the extracted meshes, not the batched renderers
                var parts = new List<KeyValuePair<MeshRenderer, Mesh>>();
                bool fail = false;
                foreach (var r in kv.Value)
                {
                    var m = Extract(r, out fail);
                    if (fail) break;
                    if (m == null) continue;
                    parts.Add(new KeyValuePair<MeshRenderer, Mesh>(r, m));
                    var wb = TransformBounds(m.bounds, r.transform.localToWorldMatrix);
                    if (first) { b = wb; first = false; } else b.Encapsulate(wb);
                }
                if (fail) { skippedRead++; continue; }
                if (parts.Count == 0) continue;
                if (b.size.magnitude < 0.12f || b.size.x > 7f || b.size.y > 7f || b.size.z > 7f) { skippedSize++; continue; }
                var e = SaveProp(key, kv.Key, parts, sceneName);
                if (e == null) continue;
                e.size = b.size;
                entries.Add(e);
                seen.Add(key);
            }
            L(sceneName + ": " + (entries.Count - before) + " new props");
            EditorSceneManager.CloseScene(sc, true);
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }
        AssetDatabase.SaveAssets();
        L("Skipped " + skippedNet + " structural/generic names, " + skippedSize + " by size, " + skippedRead + " unreadable.");

        // the game's own placeable prefabs too, for the contact sheets
        foreach (var folder in new[] { "Props/Static", "Props/Physics" })
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Networked Resources/" + folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (p.Substring(("Assets/Prefabs/Networked Resources/" + folder + "/").Length).Contains("/")) continue;
                entries.Add(new Entry { name = Path.GetFileNameWithoutExtension(p), path = p, scene = "(stock prefab " + folder + ")", stock = true });
            }
        // earlier harvests too
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PropDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (entries.Any(x => x.path == p)) continue;
            entries.Add(new Entry { name = Path.GetFileNameWithoutExtension(p), path = p, scene = "(earlier harvest)" });
        }
        ContactSheets(entries);
        File.WriteAllText(OutDir + "/harvest_log.txt", log.ToString());
        L("Harvest done in " + (System.DateTime.Now - t0).TotalSeconds.ToString("0") + " s: " + entries.Count(x => !x.stock) + " props, " + entries.Count(x => x.stock) + " stock prefabs.");
        File.WriteAllText(OutDir + "/harvest_log.txt", log.ToString());
    }

    // ------------------------------------------------------------------ facing survey
    // For every harvested prop name: which side of it faced a wall in the stock maps (votes over all
    // instances, in the prefab's own frame), and how high above the surface below it sat. Lets the
    // dressing code put fridges, beds and pictures the right way round.
    [MenuItem("Embr/Holiday/Survey Prop Facing")]
    public static void RunFacing()
    {
        log.Length = 0;
        var t0 = System.DateTime.Now;
        Directory.CreateDirectory(OutDir);
        var names = new HashSet<string>(AssetDatabase.FindAssets("t:Prefab", new[] { PropDir }).Select(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g))), System.StringComparer.OrdinalIgnoreCase);
        var votes = new Dictionary<string, int[]>(System.StringComparer.OrdinalIgnoreCase);
        var heights = new Dictionary<string, List<float>>(System.StringComparer.OrdinalIgnoreCase);
        var dirs = new[] { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (var sceneName in Scenes)
        {
            var guids = AssetDatabase.FindAssets(sceneName + " t:Scene");
            string path = guids.Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == sceneName);
            if (path == null) continue;
            var sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            Physics.SyncTransforms();
            var groups = new Dictionary<Transform, List<MeshRenderer>>();
            foreach (var root in sc.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy || Regex.IsMatch(r.name, @"LOD[1-9]")) continue;
                    var rmf = r.GetComponent<MeshFilter>();
                    if (rmf == null || rmf.sharedMesh == null) continue;
                    var pr = PropRoot(r.transform);
                    if (pr == null) continue;
                    List<MeshRenderer> l;
                    if (!groups.TryGetValue(pr, out l)) groups[pr] = l = new List<MeshRenderer>();
                    l.Add(r);
                }
            int n = 0;
            foreach (var kv in groups)
            {
                string key = Regex.Replace(BaseName(kv.Key.name), @"[^A-Za-z0-9_\- ]+", "_").Trim();
                if (!names.Contains(key)) continue;
                // bounds from the colliders/renderers that are not batched, else from the extracted mesh
                Bounds b = new Bounds(); bool first = true; bool fail = false;
                foreach (var r in kv.Value)
                {
                    var m = Extract(r, out fail);
                    if (fail || m == null) { fail = false; continue; }
                    var wb = TransformBounds(m.bounds, r.transform.localToWorldMatrix);
                    if (first) { b = wb; first = false; } else b.Encapsulate(wb);
                }
                if (first) continue;
                var rot = Quaternion.Euler(0f, kv.Key.eulerAngles.y, 0f);
                int[] v; if (!votes.TryGetValue(key, out v)) votes[key] = v = new int[5];
                v[4]++;
                for (int i = 0; i < 4; i++)
                {
                    var d = rot * dirs[i];
                    float half = Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.z) * b.extents.z;
                    foreach (float hy in new[] { 0.3f, 0.6f })
                    {
                        var o = new Vector3(b.center.x, b.min.y + b.size.y * hy, b.center.z);
                        bool hitWall = false;
                        foreach (var h in Physics.RaycastAll(o, d, half + 0.9f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                        {
                            if (h.transform.IsChildOf(kv.Key)) continue;
                            if (h.distance - half < 0.75f && h.collider.bounds.size.y > 2.0f) hitWall = true;
                            break;
                        }
                        if (hitWall) { v[i]++; break; }
                    }
                }
                foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                {
                    if (h.transform.IsChildOf(kv.Key)) continue;
                    List<float> hl; if (!heights.TryGetValue(key, out hl)) heights[key] = hl = new List<float>();
                    hl.Add(h.distance - 0.05f);
                    break;
                }
                n++;
            }
            L(sceneName + ": " + n + " instances checked");
            EditorSceneManager.CloseScene(sc, true);
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }
        var sb = new StringBuilder("{\n");
        string[] dn = { "+z", "-z", "+x", "-x" };
        foreach (var kv in votes.OrderBy(k => k.Key))
        {
            var v = kv.Value;
            int best = -1, bv = 0;
            for (int i = 0; i < 4; i++) if (v[i] > bv) { bv = v[i]; best = i; }
            List<float> hl; heights.TryGetValue(kv.Key, out hl);
            float med = hl != null && hl.Count > 0 ? hl.OrderBy(x => x).ElementAt(hl.Count / 2) : -1f;
            sb.Append("  \"" + kv.Key.Replace("\"", "'") + "\": {\"back\": " + (best >= 0 && bv * 2 >= v[4] ? "\"" + dn[best] + "\"" : "null") +
                      ", \"votes\": [" + string.Join(", ", v.Take(4).Select(x => x.ToString()).ToArray()) + "], \"n\": " + v[4] + ", \"lift\": " + med.ToString("0.00") + "},\n");
        }
        File.WriteAllText(OutDir + "/facing.json", sb.ToString().TrimEnd(',', '\n') + "\n}\n");
        L("Facing survey done in " + (System.DateTime.Now - t0).TotalSeconds.ToString("0") + " s for " + votes.Count + " props.");
        File.WriteAllText(OutDir + "/facing_log.txt", log.ToString());
    }

    static bool IsGameplay(MonoBehaviour c)
    {
        if (c == null) return false;
        var t = c.GetType();
        string n = t.Name;
        if (t.Namespace != null && (t.Namespace.StartsWith("UnityEngine") || t.Namespace.StartsWith("TMPro"))) return false;
        // purely visual helpers are fine
        if (n.Contains("LOD") || n.Contains("Billboard") || n == "MaterialProperties" || n.Contains("Decal") || n.Contains("Quality") || n.Contains("Occlusion")) return false;
        return true;
    }

    static readonly Regex junk = new Regex(@"^(gameobject|cube|cylinder|plane|sphere|quad|line|object\d*|mesh|default|pivot|root)$|clone|grp|deleteme|preview|bounds|collider|trigger|door|floor|ceiling|stair|elevator|laser|fire ?escape|announcement|kanban|portal|sealer|fall_|_start|_mid|_end|outsidelight", RegexOptions.IgnoreCase);

    static readonly Regex groupName = new Regex(@"^(group|combine|//|-|level|static|physics|room|zoe|bake|yard|bg_|terrain|mission|sealer|othermodels|portal|floor|wall|ceiling|house|building|interior|exterior|props?$)|setup|puzzle|collection|randomiz", RegexOptions.IgnoreCase);

    static Transform PropRoot(Transform t)
    {
        if (groupName.IsMatch(t.name) && !Regex.IsMatch(t.name, @"_\d|LOD", RegexOptions.IgnoreCase)) return null;
        Transform best = t, cur = t;
        while (cur.parent != null)
        {
            var p = cur.parent;
            if (groupName.IsMatch(p.name)) break;
            var rs = p.GetComponentsInChildren<MeshRenderer>();
            if (rs.Length > 12) break;
            Bounds pb = rs[0].bounds; foreach (var r in rs) pb.Encapsulate(r.bounds);
            if (pb.size.magnitude > 9f && !IsBatched(rs[0])) break;
            best = p; cur = p;
        }
        return best;
    }

    static bool IsBatched(MeshRenderer r)
    {
        var mf = r.GetComponent<MeshFilter>();
        return mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Combined Mesh");
    }

    static string BaseName(string n)
    {
        n = Regex.Replace(n, @"(\s*\(\d+\))+$", "");
        n = Regex.Replace(n, @"_LOD\d+$", "", RegexOptions.IgnoreCase);
        n = Regex.Replace(n, @"_LOD0.*$", "", RegexOptions.IgnoreCase);
        return n.Trim();
    }

    // The renderer's own mesh in its local space: the shared mesh if it is a real asset, or its
    // submeshes cut out of a static-batch combined mesh.
    static Mesh Extract(MeshRenderer r, out bool fail)
    {
        fail = false;
        var src = r.GetComponent<MeshFilter>().sharedMesh;
        if (!src.name.StartsWith("Combined Mesh")) return src;
        if (!src.isReadable)
        {
            // ripped mesh assets are flagged unreadable; flip the flag (in memory) so we can copy from it
            var ms = new SerializedObject(src);
            var rp = ms.FindProperty("m_IsReadable");
            if (rp != null) { rp.boolValue = true; ms.ApplyModifiedPropertiesWithoutUndo(); }
            if (!src.isReadable) { fail = true; return null; }
        }
        var so = new SerializedObject(r);
        var pf = so.FindProperty("m_StaticBatchInfo.firstSubMesh");
        var pc = so.FindProperty("m_StaticBatchInfo.subMeshCount");
        int first = pf != null ? pf.intValue : 0, count = pc != null ? pc.intValue : 0;
        if (count <= 0) { fail = true; return null; }
        var sv = src.vertices; var sn = src.normals; var su = src.uv; var sc = src.colors;
        var map = new Dictionary<int, int>();
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>();
        var subs = new List<List<int>>();
        for (int s = 0; s < count; s++)
        {
            if (first + s >= src.subMeshCount) break;
            var list = new List<int>();
            foreach (int i in src.GetTriangles(first + s))
            {
                int j;
                if (!map.TryGetValue(i, out j))
                {
                    j = v.Count; map[i] = j;
                    v.Add(sv[i]);
                    if (sn.Length == sv.Length) n.Add(sn[i]);
                    if (su.Length == sv.Length) uv.Add(su[i]);
                    if (sc.Length == sv.Length) col.Add(sc[i]);
                }
                list.Add(j);
            }
            subs.Add(list);
        }
        if (v.Count == 0) return null;
        // batched vertices are in world space; bring them back into the object's space
        var w2l = r.transform.worldToLocalMatrix;
        var lv = v.Select(p => w2l.MultiplyPoint3x4(p)).ToList();
        var bw = new Bounds(v[0], Vector3.zero); foreach (var p in v) bw.Encapsulate(p);
        var bl = new Bounds(lv[0], Vector3.zero); foreach (var p in lv) bl.Encapsulate(p);
        bool world = bw.Contains(r.transform.position) || Vector3.Distance(bw.center, r.transform.position) < Vector3.Distance(bl.center, r.transform.position) + 0.5f;
        var m = new Mesh { name = r.name };
        if (lv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(world ? lv : v);
        if (n.Count == v.Count) m.SetNormals(world ? n.Select(x => w2l.MultiplyVector(x).normalized).ToList() : n);
        if (uv.Count == v.Count) m.SetUVs(0, uv);
        if (col.Count == v.Count) m.SetColors(col);
        m.subMeshCount = subs.Count;
        for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
        if (n.Count != v.Count) m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Bounds TransformBounds(Bounds b, Matrix4x4 m)
    {
        var c = b.center; var e = b.extents;
        var r = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
            r.Encapsulate(m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
        return r;
    }

    static Entry SaveProp(string key, Transform root, List<KeyValuePair<MeshRenderer, Mesh>> parts, string scene)
    {
        string safe = Regex.Replace(key, @"[^A-Za-z0-9_\- ]+", "_").Trim();
        if (safe.Length == 0) return null;
        var go = new GameObject(safe);
        int tris = 0, idx = 0;
        // pivot: centre bottom of the prop, upright, in the root's yaw
        Bounds wb = new Bounds();
        bool first = true;
        foreach (var kv in parts)
        {
            var bb = TransformBounds(kv.Value.bounds, kv.Key.transform.localToWorldMatrix);
            if (first) { wb = bb; first = false; } else wb.Encapsulate(bb);
        }
        var pivot = new Vector3(wb.center.x, wb.min.y, wb.center.z);
        var rootRot = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
        var toRoot = Matrix4x4.TRS(pivot, rootRot, Vector3.one).inverse;
        foreach (var kv in parts)
        {
            var mesh = kv.Value;
            if (!AssetDatabase.Contains(mesh))
            {
                string mp = PropDir + "/Meshes/" + safe + "_" + (idx++) + ".asset";
                if (AssetDatabase.LoadAssetAtPath<Object>(mp) != null) AssetDatabase.DeleteAsset(mp);
                AssetDatabase.CreateAsset(mesh, mp);
            }
            var child = new GameObject(kv.Key.name);
            child.transform.SetParent(go.transform, false);
            var m = toRoot * kv.Key.transform.localToWorldMatrix;
            child.transform.localPosition = m.GetColumn(3);
            child.transform.localRotation = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
            child.transform.localScale = new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = child.AddComponent<MeshRenderer>();
            mr.sharedMaterials = kv.Key.sharedMaterials;
            mr.shadowCastingMode = kv.Key.shadowCastingMode;
            tris += mesh.triangles.Length / 3;
        }
        string path = PropDir + "/" + safe + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return new Entry { name = safe, scene = scene, path = path, tris = tris, parts = parts.Count };
    }

    // ------------------------------------------------------------------ contact sheets

    static void ContactSheets(List<Entry> entries)
    {
        const int cell = 160, cols = 8, rows = 8;
        var camGo = new GameObject("PropCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.32f, 0.34f, 0.38f);
        cam.fieldOfView = 30f; cam.nearClipPlane = 0.02f; cam.farClipPlane = 200f;
        var lightGo = new GameObject("PropLight");
        var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.1f;
        lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
        var rt = new RenderTexture(cell, cell, 24);
        cam.targetTexture = rt;
        var json = new StringBuilder("[\n");
        int sheet = 0, cellIdx = 0;
        Texture2D page = null;
        var at = new Vector3(5000f, 5000f, 5000f);
        System.Action flush = () =>
        {
            if (page == null) return;
            page.Apply();
            File.WriteAllBytes(OutDir + "/sheet_" + sheet.ToString("00") + ".png", page.EncodeToPNG());
            Object.DestroyImmediate(page); page = null; sheet++; cellIdx = 0;
        };
        foreach (var e in entries.OrderBy(x => x.stock).ThenBy(x => x.name))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(e.path);
            if (prefab == null) continue;
            if (page == null) { page = new Texture2D(cell * cols, cell * rows, TextureFormat.RGB24, false); var fill = new Color[page.width * page.height]; for (int i = 0; i < fill.Length; i++) fill[i] = Color.black; page.SetPixels(fill); }
            var inst = Object.Instantiate(prefab);
            inst.transform.position = at;
            foreach (var mb in inst.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false;
            var rs = inst.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToList();
            var temp = new List<Material>();
            foreach (var r in rs)
            {
                // the game's shaders don't draw in the editor; show each material's texture on Standard
                var mats = r.sharedMaterials.Select(m =>
                {
                    var t = new Material(Shader.Find("Standard"));
                    Texture tex = null;
                    if (m != null) foreach (var slot in new[] { "_Albedo", "_MainTex", "_BaseMap", "_BaseColorMap" }) if (m.HasProperty(slot) && m.GetTexture(slot) != null) { tex = m.GetTexture(slot); break; }
                    t.mainTexture = tex;
                    t.color = m != null && m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
                    if (tex == null && m != null && m.HasProperty("_Color")) t.color = m.GetColor("_Color");
                    t.SetFloat("_Glossiness", 0.1f);
                    temp.Add(t);
                    return t;
                }).ToArray();
                r.sharedMaterials = mats;
            }
            if (rs.Count > 0)
            {
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (e.size == Vector3.zero) e.size = b.size;
                float rad = Mathf.Max(0.1f, b.extents.magnitude);
                var dir = new Vector3(-0.8f, 0.55f, -1f).normalized;
                camGo.transform.position = b.center + dir * rad / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
                camGo.transform.LookAt(b.center);
                cam.Render();
                RenderTexture.active = rt;
                int cx = cellIdx % cols, cy = rows - 1 - cellIdx / cols;
                page.ReadPixels(new Rect(0, 0, cell, cell), cx * cell, cy * cell);
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(inst);
            foreach (var t in temp) Object.DestroyImmediate(t);
            json.Append("  {\"sheet\": " + sheet + ", \"cell\": " + cellIdx + ", \"name\": \"" + e.name.Replace("\"", "'") + "\", \"path\": \"" + e.path + "\", \"scene\": \"" + e.scene +
                        "\", \"size\": [" + e.size.x.ToString("0.00") + ", " + e.size.y.ToString("0.00") + ", " + e.size.z.ToString("0.00") + "], \"tris\": " + e.tris + "},\n");
            cellIdx++;
            if (cellIdx >= cols * rows) flush();
        }
        flush();
        cam.targetTexture = null;
        Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo);
        File.WriteAllText(OutDir + "/props.json", json.ToString().TrimEnd(',', '\n') + "\n]\n");
        L("Contact sheets: " + sheet + " pages of " + (cols * rows) + ".");
    }
}

// small bridge so this file doesn't depend on HolidayMapTools internals
static class HolidayMapToolsBridge
{
    public static void Folder(string path)
    {
        string parent = "Assets";
        foreach (string part in path.Substring("Assets/".Length).Split('/'))
        {
            string next = parent + "/" + part;
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, part);
            parent = next;
        }
    }
}
#endif
