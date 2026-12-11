// Embr > Holiday > Survey Wires and Breakable Walls (trigger: Builds/run_wires.txt)
// Opens every Rescue scene additively and writes Builds/Survey/wires/wires.txt: each switch, electric source,
// wire-break source/receiver, wire (LineEditor), power door, switched light, logic gate and breakable wall,
// with its prefab, position, size and the objects its fields point at. Also describes the stock prefabs
// for these (Hazards/, Props/Static/BreakableWalls/) and takes camera shots of everything in First Ave
// (RescueKilo) into Builds/Survey/wires/shots/. Read-only: no scene or asset is saved.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

static class HolidayWireSurvey
{
    const string OutDir = "Builds/Survey/wires";
    static readonly StringBuilder log = new StringBuilder();
    static void L(string s) { log.AppendLine(s); }

    static readonly HashSet<string> Types = new HashSet<string> {
        "Switch", "ElectricSource", "ElectricityReceiver", "LineEditor", "PowerDoor", "SwitchedLight", "ORGate", "ANDGate",
        "XORGate", "TimerGate", "AboveCountGate", "LogicGateDisable", "LogicGateObjective", "SwitchMasterVisual", "SwitchMREmmisive",
        "SwitchedExplosive", "PressurePlate" };

    static bool IsBreakableWall(GameObject go, string prefabPath)
    {
        if (prefabPath != null && prefabPath.Contains("BreakableWalls")) return true;
        if (!Regex.IsMatch(go.name, @"(?i)wall|destruct|breakable|dropmesh")) return false;
        return go.GetComponents<Component>().Any(c => c != null && (c.GetType().Name == "Destructible" || c.GetType().Name == "PhysicsDestructible"));
    }

    [MenuItem("Embr/Holiday/Survey Wires and Breakable Walls")]
    public static void Run()
    {
        log.Length = 0;
        var t0 = System.DateTime.Now;
        Directory.CreateDirectory(OutDir + "/shots");
        foreach (var f in Directory.GetFiles(OutDir + "/shots", "*.png")) File.Delete(f);

        // ---- stock prefabs
        L("==== PREFABS");
        var prefabPaths = new List<string>();
        foreach (var dir in new[] { "Assets/Prefabs/Networked Resources/Hazards", "Assets/Prefabs/Networked Resources/Props/Static/BreakableWalls", "Assets/Prefabs/Networked Resources/Props/Static" })
            foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { dir }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (dir.EndsWith("/Static") && !Regex.IsMatch(Path.GetFileName(p), @"(?i)destructible|wall")) continue;
                if (dir.EndsWith("Hazards") && !Regex.IsMatch(Path.GetFileName(p), @"(?i)wire|switch|outlet|power|light|lever")) continue;
                if (!prefabPaths.Contains(p)) prefabPaths.Add(p);
            }
        foreach (var p in prefabPaths)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (go == null) continue;
            L("PREFAB " + p);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                var comps = t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name).ToArray();
                var mf = t.GetComponent<MeshFilter>();
                string mesh = mf != null && mf.sharedMesh != null ? " mesh=" + mf.sharedMesh.name + " " + V(mf.sharedMesh.bounds.size) : "";
                var mr = t.GetComponent<Renderer>();
                string mats = mr != null ? " mats=" + string.Join(",", mr.sharedMaterials.Where(m => m != null).Select(m => m.name + "(" + (m.shader != null ? m.shader.name : "?") + ")")) : "";
                L("  " + Rel(go.transform, t) + " lp=" + V(t.localPosition) + " lr=" + V(t.localEulerAngles) + " ls=" + V(t.localScale) + " [" + string.Join(",", comps) + "]" + mesh + mats);
                foreach (var c in t.GetComponents<Component>())
                    if (c != null && (Types.Contains(c.GetType().Name) || c.GetType().Name == "Destructible" || c.GetType().Name == "PhysicsDestructible" || c is LineRenderer))
                        Fields(c, "    ");
            }
        }

        // ---- scenes
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p).StartsWith("Rescue")).Distinct().OrderBy(p => p).ToList();
        int shots = 0;
        foreach (var path in scenes)
        {
            if ((System.DateTime.Now - t0).TotalMinutes > 14) { L("Time budget reached before " + path); break; }
            string sn = Path.GetFileNameWithoutExtension(path);
            UnityEngine.SceneManagement.Scene sc;
            try { sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); }
            catch (System.Exception e) { L("==== SCENE " + sn + " failed to open: " + e.Message); continue; }
            var hits = new List<KeyValuePair<Component, string>>();
            var walls = new List<GameObject>();
            foreach (var root in sc.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    string pp = PrefabPath(t.gameObject);
                    foreach (var c in t.GetComponents<Component>())
                        if (c != null && Types.Contains(c.GetType().Name)) hits.Add(new KeyValuePair<Component, string>(c, pp));
                    if (IsBreakableWall(t.gameObject, pp) && (t.parent == null || !IsBreakableWall(t.parent.gameObject, PrefabPath(t.parent.gameObject)))) walls.Add(t.gameObject);
                }
            L("==== SCENE " + sn + ": " + hits.Count + " wiring components, " + walls.Count + " breakable walls");
            bool kilo = sn == "RescueKilo";
            foreach (var kv in hits)
            {
                var c = kv.Key;
                var b = Bounds(c.gameObject);
                L(c.GetType().Name + " | " + PathOf(c.transform) + " | prefab=" + (kv.Value ?? "-") + " | pos=" + V(c.transform.position) + " rot=" + V(c.transform.eulerAngles) + " size=" + V(b.size) + (c.gameObject.activeInHierarchy ? "" : " (inactive)"));
                Fields(c, "    ");
                var lr = c.GetComponent<LineRenderer>();
                if (lr != null)
                {
                    var pts = new Vector3[lr.positionCount]; lr.GetPositions(pts);
                    if (!lr.useWorldSpace) for (int i = 0; i < pts.Length; i++) pts[i] = lr.transform.TransformPoint(pts[i]);
                    L("    line " + pts.Length + " pts width=" + lr.widthMultiplier.ToString("0.###") + " mat=" + (lr.sharedMaterial != null ? lr.sharedMaterial.name + "(" + lr.sharedMaterial.shader.name + ")" : "-") + ": " + string.Join(" ", pts.Take(12).Select(V)) + (pts.Length > 12 ? " ..." : ""));
                }
                if (kilo && shots < 60 && !(c is LineRenderer) && c.GetType().Name != "LineEditor") shots += Shot(c.gameObject, sn + "_" + c.GetType().Name + "_" + shots);
            }
            foreach (var w in walls)
            {
                var b = Bounds(w);
                L("BreakableWall | " + PathOf(w.transform) + " | prefab=" + (PrefabPath(w) ?? "-") + " | pos=" + V(w.transform.position) + " rot=" + V(w.transform.eulerAngles) + " size=" + V(b.size));
                foreach (var c in w.GetComponentsInChildren<Component>(true))
                    if (c != null && (c.GetType().Name == "Destructible" || c.GetType().Name == "PhysicsDestructible")) { L("    on " + c.name + ":"); Fields(c, "      "); break; }
                if (kilo && shots < 60) shots += Shot(w, sn + "_Wall_" + shots);
            }
            EditorSceneManager.CloseScene(sc, true);
        }
        L("Shots: " + shots + ". Finished in " + (int)(System.DateTime.Now - t0).TotalSeconds + " s.");
        File.WriteAllText(OutDir + "/wires.txt", log.ToString());
        Debug.Log("[Holiday] Wire survey written to " + OutDir + "/wires.txt");
    }

    // every visible serialized field one level down: references by path, plain values as text
    static void Fields(Component c, string ind)
    {
        var so = new SerializedObject(c);
        var it = so.GetIterator();
        var parts = new List<string>();
        bool enter = true;
        while (it.NextVisible(enter))
        {
            enter = false;
            if (it.name == "m_Script") continue;
            switch (it.propertyType)
            {
                case SerializedPropertyType.ObjectReference:
                    var o = it.objectReferenceValue;
                    if (o == null) continue;
                    parts.Add(it.name + "=" + (o is Component ? PathOf(((Component)o).transform) + "<" + o.GetType().Name + ">" : o is GameObject ? PathOf(((GameObject)o).transform) : o.name + "<" + o.GetType().Name + ">"));
                    break;
                case SerializedPropertyType.Boolean: parts.Add(it.name + "=" + it.boolValue); break;
                case SerializedPropertyType.Float: parts.Add(it.name + "=" + it.floatValue.ToString("0.###")); break;
                case SerializedPropertyType.Integer: parts.Add(it.name + "=" + it.intValue); break;
                case SerializedPropertyType.String: if (!string.IsNullOrEmpty(it.stringValue)) parts.Add(it.name + "=\"" + it.stringValue + "\""); break;
                case SerializedPropertyType.Enum: parts.Add(it.name + "=" + (it.enumValueIndex >= 0 && it.enumValueIndex < it.enumDisplayNames.Length ? it.enumDisplayNames[it.enumValueIndex] : it.intValue.ToString())); break;
                case SerializedPropertyType.Vector3: parts.Add(it.name + "=" + V(it.vector3Value)); break;
                case SerializedPropertyType.Generic:
                    if (it.isArray)
                    {
                        var items = new List<string>();
                        for (int i = 0; i < Mathf.Min(it.arraySize, 12); i++)
                        {
                            var e = it.GetArrayElementAtIndex(i);
                            if (e.propertyType == SerializedPropertyType.ObjectReference && e.objectReferenceValue != null)
                                items.Add(e.objectReferenceValue is Component ? PathOf(((Component)e.objectReferenceValue).transform) : e.objectReferenceValue.name);
                        }
                        if (it.arraySize > 0) parts.Add(it.name + "[" + it.arraySize + "]" + (items.Count > 0 ? "={" + string.Join("; ", items) + "}" : ""));
                    }
                    break;
            }
        }
        if (parts.Count > 0) L(ind + c.GetType().Name + ": " + string.Join(" ", parts));
    }

    static int Shot(GameObject go, string name)
    {
        var b = Bounds(go);
        if (b.size == Vector3.zero) b = new Bounds(go.transform.position, Vector3.one * 0.3f);
        // look along the thinnest horizontal axis, from both sides
        Vector3 n = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
        float dist = Mathf.Clamp(Mathf.Max(b.size.x, b.size.y, b.size.z) * 1.1f, 1.6f, 6f);
        int made = 0;
        foreach (float s in new[] { 1f, -1f })
        {
            var camGo = new GameObject("WireSurveyCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.4f, 0.5f, 0.6f);
            camGo.transform.position = b.center + n * s * dist + Vector3.up * 0.2f;
            camGo.transform.LookAt(b.center);
            var rt = new RenderTexture(640, 400, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(640, 400, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 640, 400), 0, 0); tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(OutDir + "/shots/" + Regex.Replace(name, @"[^A-Za-z0-9_]", "") + (s > 0 ? "_a" : "_b") + ".png", tex.EncodeToPNG());
            cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(tex); Object.DestroyImmediate(camGo);
            made++;
        }
        return made;
    }

    static Bounds Bounds(GameObject go)
    {
        bool any = false; var b = new Bounds(go.transform.position, Vector3.zero);
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static string PrefabPath(GameObject go)
    {
        var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
        return src != null ? AssetDatabase.GetAssetPath(src) : null;
    }

    static string V(Vector3 v) { return "(" + v.x.ToString("0.##") + "," + v.y.ToString("0.##") + "," + v.z.ToString("0.##") + ")"; }
    static string PathOf(Transform t) { var p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
    static string Rel(Transform root, Transform t) { if (t == root) return t.name; var p = t.name; while (t.parent != null && t.parent != root) { t = t.parent; p = t.name + "/" + p; } return root.name + "/" + p; }
}
#endif
