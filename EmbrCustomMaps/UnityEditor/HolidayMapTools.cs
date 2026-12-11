// Put this file (and MeshKit.cs) in Assets/Editor/ of the Unity project.
// Menu: Embr > Holiday > Make First Ave Christmas
//   Copies First Ave (RescueKilo) to Assets/FirstAveChristmas.unity, gives it a warm, cozy
//   Christmas-day look, adds the two-storey Christmas wing (HolidayWing.cs), saves it, checks it,
//   builds the bundle and copies it to the game.
// The house itself is untouched; the wing gets its own fire cells, clients, cash and fire starters,
// and the precalculated fire start is removed so the game lights all fire starters at load.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using EmbrCustomMaps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class HolidayMapTools
{
    const string SourceScene = "Assets/Scenes/Rescue Levels/RescueKilo.unity";
    const string ScenePath = "Assets/FirstAveChristmas.unity";
    const string BundleName = "firstavechristmas";
    const string Root = "Assets/Holiday";
    const string ReportPath = "Builds/FirstAveChristmas_report.txt";

    static readonly StringBuilder report = new StringBuilder();
    static Material toonTemplate;
    static readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
    static readonly Dictionary<string, Texture2D> colorTexCache = new Dictionary<string, Texture2D>();

    static readonly Color Pine = new Color(0.07f, 0.33f, 0.16f);
    static readonly Color Trunk = new Color(0.36f, 0.22f, 0.12f);
    static readonly Color Red = new Color(0.78f, 0.07f, 0.09f);
    static readonly Color Gold = new Color(0.95f, 0.74f, 0.22f);
    static readonly Color Silver = new Color(0.82f, 0.84f, 0.88f);
    static readonly Color Blue = new Color(0.15f, 0.3f, 0.85f);
    static readonly Color WarmWhite = new Color(1f, 0.86f, 0.6f);
    static readonly Color BulbGreen = new Color(0.15f, 0.85f, 0.25f);
    static readonly Color SnowWhite = new Color(0.95f, 0.96f, 1f);
    static readonly Color Coal = new Color(0.07f, 0.07f, 0.08f);
    static readonly Color Carrot = new Color(1f, 0.45f, 0.08f);
    static readonly Color WreathGreen = new Color(0.1f, 0.38f, 0.17f);

    static void Log(string msg)
    {
        report.AppendLine(msg);
        Debug.Log("[Holiday] " + msg);
    }

    static void Warn(string msg)
    {
        report.AppendLine("WARNING: " + msg);
        Debug.LogWarning("[Holiday] " + msg);
    }

    [MenuItem("Embr/Holiday/Make First Ave Christmas")]
    public static void MakeAndBuild() { Make(true); }

    [MenuItem("Embr/Holiday/Make First Ave Christmas (scene only, no build)")]
    public static void MakeOnly() { Make(false); }

    static void Make(bool build)
    {
        report.Length = 0;
        materialCache.Clear();
        colorTexCache.Clear();
        toonTemplate = null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Log("Make First Ave Christmas started " + System.DateTime.Now);

        var active = EditorSceneManager.GetActiveScene();
        if (active.isDirty)
        {
            Warn("'" + active.name + "' has unsaved changes. Save or discard them, then run this again.");
            WriteReport();
            return;
        }
        if (!File.Exists(SourceScene)) { Warn(SourceScene + " not found."); WriteReport(); return; }

        try
        {
            EnsureFolder(Root + "/Textures");
            EnsureFolder(Root + "/Materials");
            EnsureFolder(Root + "/Meshes");

            // A fresh copy every run, so running it again never stacks decorations.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (File.Exists(ScenePath)) AssetDatabase.DeleteAsset(ScenePath);
            if (!AssetDatabase.CopyAsset(SourceScene, ScenePath)) { Warn("Could not copy " + SourceScene); WriteReport(); return; }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Log("Copied RescueKilo (First Ave) to " + ScenePath);

            Physics.SyncTransforms();
            toonTemplate = FindToonTemplate(scene);
            Log(toonTemplate != null ? "Toon material template: " + toonTemplate.name : "No QuesoToonColor material found; decorations use Standard.");

            var decor = new GameObject("HolidayDecor");

            Step("Warm lighting", () => WarmLighting(scene));
            Step("Log lodge", () => BuildLodge(scene, decor.transform));
            Step("Snow and frost", () => FrostMaterials(scene));
            Step("Falling snow", () => AddSnowfall(scene, decor.transform));
            Step("String lights", () => AddStringLights(scene, decor.transform));
            Step("Wreaths", () => AddWreaths(scene, decor.transform));
            // (the old per-room trees and snowmen steps were for the original house; the lodge
            //  places its own tree, pines and snowmen)

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) { Warn("Saving the scene failed."); WriteReport(); return; }
            AssetDatabase.SaveAssets();
            Log("Saved " + ScenePath);

            EmbrMapTools.CheckMap();

            var importer = AssetImporter.GetAtPath(ScenePath);
            importer.assetBundleName = BundleName;
            importer.SaveAndReimport();

            if (build)
            {
                string built = EmbrMapTools.BuildSceneBundle(ScenePath, BundleName, "Builds/Maps");
                if (built == null) Warn("Bundle build failed. See the Console.");
                else
                {
                    Log("Built " + built + " (" + new FileInfo(built).Length / (1024 * 1024) + " MB)");
                    Directory.CreateDirectory(EmbrMapTools.GamePluginMaps);
                    string dest = Path.Combine(EmbrMapTools.GamePluginMaps, BundleName);
                    File.Copy(built, dest, true);
                    Log("Copied to " + dest);
                }
            }
        }
        catch (System.Exception e)
        {
            Warn("Stopped with an error: " + e);
        }
        Log("Finished in " + sw.Elapsed.TotalSeconds.ToString("0") + " s.");
        WriteReport();
    }

    static void Step(string name, System.Action action)
    {
        try { action(); }
        catch (System.Exception e) { Warn(name + " failed: " + e); }
    }

    static void WriteReport()
    {
        try
        {
            Directory.CreateDirectory("Builds");
            File.WriteAllText(ReportPath, report.ToString());
        }
        catch { }
    }

    // ------------------------------------------------------------------ helpers

    static void EnsureFolder(string path)
    {
        string parent = "Assets";
        foreach (string part in path.Substring("Assets/".Length).Split('/'))
        {
            string next = parent + "/" + part;
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, part);
            parent = next;
        }
    }

    static string Safe(string s)
    {
        return Regex.Replace(s, @"[^A-Za-z0-9_\-]+", "_");
    }

    static T SaveAsset<T>(T obj, string path) where T : Object
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }

    static Mesh SaveMesh(Mesh mesh, string name)
    {
        mesh.name = name;
        return SaveAsset(mesh, Root + "/Meshes/" + Safe(name) + ".asset");
    }

    static IEnumerable<T> AllInScene<T>(Scene scene) where T : Component
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<T>(true))
                yield return c;
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }

    static bool IsBakeOriginal(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name.Contains("Bake Originals")) return true;
        return false;
    }

    static Texture2D ColorTex(Color c)
    {
        string hex = ColorUtility.ToHtmlStringRGBA(c);
        Texture2D tex;
        if (colorTexCache.TryGetValue(hex, out tex) && tex != null) return tex;
        string path = Root + "/Textures/Color_" + hex + ".png";
        var t = MeshKit.ColorTexture(c);
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.mipmapEnabled = false;
        ti.sRGBTexture = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.SaveAndReimport();
        tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        colorTexCache[hex] = tex;
        return tex;
    }

    // Reads and writes material texture slots through the serialized data, which works even when
    // the material's (placeholder) shader doesn't declare the property.
    static List<KeyValuePair<string, Texture>> TextureSlots(Material m)
    {
        var list = new List<KeyValuePair<string, Texture>>();
        var so = new SerializedObject(m);
        var envs = so.FindProperty("m_SavedProperties.m_TexEnvs");
        if (envs == null) return list;
        for (int i = 0; i < envs.arraySize; i++)
        {
            var e = envs.GetArrayElementAtIndex(i);
            var name = e.FindPropertyRelative("first");
            var tex = e.FindPropertyRelative("second.m_Texture");
            if (name != null && tex != null) list.Add(new KeyValuePair<string, Texture>(name.stringValue, tex.objectReferenceValue as Texture));
        }
        return list;
    }

    static bool SetTextureSlot(Material m, string slot, Texture value)
    {
        var so = new SerializedObject(m);
        var envs = so.FindProperty("m_SavedProperties.m_TexEnvs");
        if (envs == null) return false;
        for (int i = 0; i < envs.arraySize; i++)
        {
            var e = envs.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("first").stringValue != slot) continue;
            e.FindPropertyRelative("second.m_Texture").objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
        if (m.HasProperty(slot)) { m.SetTexture(slot, value); return true; }
        return false;
    }

    static Texture AlbedoOf(Material m)
    {
        foreach (var kv in TextureSlots(m))
            if ((kv.Key == "_Albedo" || kv.Key == "_MainTex") && kv.Value != null) return kv.Value;
        return null;
    }

    static Material FindToonTemplate(Scene scene)
    {
        foreach (var r in AllInScene<Renderer>(scene))
            foreach (var m in r.sharedMaterials)
                if (m != null && m.shader != null && m.shader.name == "QuesoToonColor" && AlbedoOf(m) != null)
                    return m;
        return null;
    }

    enum Look { Toon, Glow, Shiny }

    static Material Mat(string name, Color color, Look look)
    {
        string key = name + "_" + look;
        Material cached;
        if (materialCache.TryGetValue(key, out cached) && cached != null) return cached;

        Material m;
        if (look == Look.Toon && toonTemplate != null)
        {
            // Same toon shader as the level, coloured by a tiny texture.
            m = Object.Instantiate(toonTemplate);
            SetTextureSlot(m, "_Albedo", ColorTex(color));
            SetTextureSlot(m, "_EmissionMap", null);
            m.DisableKeyword("_EMISSION_ON");
            m.DisableKeyword("_EMISSION");
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        }
        else
        {
            m = new Material(Shader.Find("Standard")) { color = color };
            m.SetFloat("_Glossiness", look == Look.Shiny ? 0.78f : 0.15f);
            m.SetFloat("_Metallic", look == Look.Shiny ? 0.55f : 0f);
            if (look == Look.Glow)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * 1.8f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
        }
        m.name = "Holiday_" + key;
        SaveAsset(m, Root + "/Materials/" + Safe(m.name) + ".mat");
        materialCache[key] = m;
        return m;
    }

    static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, bool shadows = true)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = shadows;
        return go;
    }

    // ------------------------------------------------------------------ lighting

    static void WarmLighting(Scene scene)
    {
        int dirs = 0, others = 0;
        foreach (var l in AllInScene<Light>(scene))
        {
            if (l.type == LightType.Directional)
            {
                bool key = l.intensity >= 0.9f;
                // golden mid-afternoon sun; the cool purple fill lights become soft peach
                l.color = Color.Lerp(l.color, key ? new Color(1f, 0.8f, 0.58f) : new Color(1f, 0.84f, 0.74f), key ? 0.7f : 0.6f);
                if (key) l.intensity *= 1.05f;
                dirs++;
            }
            else
            {
                // lamps and ceiling lights: warm candle/fireside colour
                l.color = Color.Lerp(l.color, new Color(1f, 0.68f, 0.4f), 0.55f);
                l.intensity *= 1.1f;
                others++;
            }
        }
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.47f, 0.45f);
        RenderSettings.ambientEquatorColor = new Color(0.2f, 0.16f, 0.14f);
        RenderSettings.ambientGroundColor = new Color(0.08f, 0.06f, 0.05f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.94f, 0.88f, 0.84f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 35f;
        RenderSettings.fogEndDistance = 230f;
        Log("Lighting: warmed " + dirs + " sun/fill lights and " + others + " lamps; warm ambient and a soft snowy haze.");
    }

    // ------------------------------------------------------------------ snow and frost

    enum Frost { Snow, Greens }

    static bool FrostRule(string tex, List<string> users, out Frost kind, out float amount)
    {
        string t = tex.ToLowerInvariant();
        kind = Frost.Snow; amount = 0f;
        if (t.Contains("crosswalk")) return false;
        if (t.Contains("grass")) { amount = 0.88f; return true; }
        if (t.Contains("soil")) { amount = 0.78f; return true; }
        if (t.Contains("roof")) { amount = 0.7f; return true; }
        if (t.Contains("asphalt")) { amount = 0.6f; return true; }
        if (t.Contains("outdoor flower bed") || t.Contains("shrub") || Regex.IsMatch(t, @"(^|[^a-z])tree")) { kind = Frost.Greens; amount = 0.7f; return true; }
        if (t.Contains("yard_toon") || t.Contains("bg_toon") || t.Contains("bg_standard")) { kind = Frost.Greens; amount = 0.6f; return true; }
        if (users.Count > 0 && users.All(u => u.StartsWith("Ground_"))) { amount = 0.45f; return true; }
        return false;
    }

    static void FrostMaterials(Scene scene)
    {
        var users = new Dictionary<Material, List<string>>();
        var renderers = AllInScene<Renderer>(scene).Where(r => !(r is ParticleSystemRenderer)).ToList();
        foreach (var r in renderers)
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                List<string> list;
                if (!users.TryGetValue(m, out list)) users[m] = list = new List<string>();
                list.Add(r.name);
            }

        var swap = new Dictionary<Material, Material>();
        var texCache = new Dictionary<string, Texture2D>();
        foreach (var kv in users)
        {
            var mat = kv.Key;
            var albedo = AlbedoOf(mat);
            if (albedo == null) continue;
            Frost kind; float amount;
            if (!FrostRule(albedo.name, kv.Value, out kind, out amount)) continue;

            string key = albedo.name + "_" + kind + "_" + amount;
            Texture2D frosted;
            if (!texCache.TryGetValue(key, out frosted))
            {
                frosted = FrostTexture(albedo, kind, amount);
                texCache[key] = frosted;
            }
            if (frosted == null) continue;

            var copy = Object.Instantiate(mat);
            copy.name = mat.name + "_Xmas";
            foreach (var slot in TextureSlots(mat))
                if (slot.Value == albedo) SetTextureSlot(copy, slot.Key, frosted);
            SaveAsset(copy, Root + "/Materials/" + Safe(copy.name) + ".mat");
            swap[mat] = copy;
            Log("  frost " + kind + " " + amount.ToString("0.00") + ": " + mat.name + " (" + albedo.name + ", " + kv.Value.Count + " objects)");
        }

        int changed = 0;
        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials;
            bool any = false;
            for (int i = 0; i < mats.Length; i++)
            {
                Material s;
                if (mats[i] != null && swap.TryGetValue(mats[i], out s)) { mats[i] = s; any = true; }
            }
            if (any) { r.sharedMaterials = mats; changed++; }
        }
        Log("Snow: " + swap.Count + " materials snowed/frosted on " + changed + " objects.");
    }

    static Texture2D FrostTexture(Texture src, Frost kind, float amount)
    {
        string srcPath = AssetDatabase.GetAssetPath(src);
        var srcImporter = AssetImporter.GetAtPath(srcPath) as TextureImporter;
        bool srgb = srcImporter == null || srcImporter.sRGBTexture;
        int w = src.width, h = src.height;

        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
        var prev = RenderTexture.active;
        Graphics.Blit(src, rt);
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        var px = tex.GetPixels32();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                var c = px[i];
                float u = x / (float)w, v = y / (float)h;
                float n1 = Mathf.PerlinNoise(u * 9f, v * 9f);
                float n2 = Mathf.PerlinNoise(u * 31f + 7f, v * 31f + 3f);
                float a;
                if (kind == Frost.Snow) a = amount * (0.82f + 0.18f * n1);
                else
                {
                    float green = (c.g - Mathf.Max(c.r, c.b)) / 255f;
                    a = amount * Mathf.Clamp01(green / 0.08f) * (0.75f + 0.25f * n1);
                }
                float snow = 0.9f + 0.1f * n2;
                var s = new Color32((byte)(242 * snow), (byte)(245 * snow), (byte)(252 * snow), c.a);
                px[i] = new Color32(
                    (byte)Mathf.Lerp(c.r, s.r, a), (byte)Mathf.Lerp(c.g, s.g, a), (byte)Mathf.Lerp(c.b, s.b, a), c.a);
            }
        tex.SetPixels32(px);
        tex.Apply();

        string path = Root + "/Textures/" + Safe(src.name) + "_Xmas_" + kind + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.sRGBTexture = srgb;
        ti.mipmapEnabled = true;
        ti.maxTextureSize = Mathf.Max(srcImporter != null ? srcImporter.maxTextureSize : 2048, Mathf.NextPowerOfTwo(Mathf.Max(w, h)));
        ti.wrapMode = srcImporter != null ? srcImporter.wrapMode : TextureWrapMode.Repeat;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ------------------------------------------------------------------ falling snow

    static void AddSnowfall(Scene scene, Transform parent)
    {
        var mission = Object.FindObjectOfType<Mission>();
        Vector3 start = mission != null && mission.playerStartPosition != null ? mission.playerStartPosition.transform.position : Vector3.zero;

        // soft round flake
        const int n = 64;
        var dot = new Texture2D(n, n, TextureFormat.RGBA32, false);
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(1f - d * d) * Mathf.Clamp01((1f - d) * 3f)));
            }
        dot.SetPixels32(px);
        dot.Apply();
        string dotPath = Root + "/Textures/Snowflake.png";
        File.WriteAllBytes(dotPath, dot.EncodeToPNG());
        Object.DestroyImmediate(dot);
        AssetDatabase.ImportAsset(dotPath);
        var ti = (TextureImporter)AssetImporter.GetAtPath(dotPath);
        ti.alphaIsTransparency = true;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.SaveAndReimport();

        var mat = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended")) { name = "Holiday_Snowflake" };
        mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(dotPath));
        mat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        SaveAsset(mat, Root + "/Materials/Holiday_Snowflake.mat");

        var go = new GameObject("HolidaySnowfall");
        go.transform.SetParent(parent, false);
        go.transform.position = start + Vector3.up * 24f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 10f;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startLifetime = 13f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.15f);
        main.startColor = new Color(1f, 1f, 1f, 0.92f);
        main.maxParticles = 6000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 420f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(64f, 1f, 64f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        vel.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.7f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.25f;
        noise.quality = ParticleSystemNoiseQuality.Low;

        // flakes melt on the first roof or floor they touch, so none fall indoors
        var col = ps.collision;
        col.enabled = true;
        col.type = ParticleSystemCollisionType.World;
        col.mode = ParticleSystemCollisionMode.Collision3D;
        col.quality = ParticleSystemCollisionQuality.Medium;
        col.lifetimeLoss = 1f;
        col.radiusScale = 0.5f;
        col.enableDynamicColliders = false;
        col.collidesWith = ~(1 << 2);

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;

        // the game's own script that keeps a snow emitter above the local player
        go.AddComponent<SnowAbovePlayer>().RelativeHeight = 24f;
        Log("Falling snow: 420 flakes/s over 64x64 m that follows the player and stops at roofs.");
    }

    // ------------------------------------------------------------------ placement

    static List<Vector3> doorPoints;

    static List<Vector3> DoorPoints(Scene scene)
    {
        if (doorPoints != null) return doorPoints;
        doorPoints = new List<Vector3>();
        foreach (var t in AllInScene<Transform>(scene))
            if (t.gameObject.activeInHierarchy && (t.name.StartsWith("Door Portal") || t.name.StartsWith("Wood Door") || t.name.StartsWith("Window Portal")))
                doorPoints.Add(t.position);
        return doorPoints;
    }

    static float WallDistance(Vector3 floor)
    {
        float best = 99f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2f / 12f;
            RaycastHit h;
            if (Physics.Raycast(floor + Vector3.up * 1f, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), out h, 4f, ~0, QueryTriggerInteraction.Ignore))
                best = Mathf.Min(best, h.distance);
        }
        return best;
    }

    // Finds a free floor spot near an anchor: on a floor, free of colliders for the given
    // footprint, indoors (ceiling above) or outdoors (open sky), away from doors and windows.
    static bool FindSpot(Scene scene, Transform anchorObj, Vector3 anchor, float rMin, float rMax, float radius, float height,
                         bool indoors, List<Vector3> avoid, float avoidDist, out Vector3 spot, out float clearance)
    {
        spot = Vector3.zero; clearance = 0f;
        float bestScore = float.MinValue;
        bool found = false;
        var doors = DoorPoints(scene);
        for (int ri = 0; ri <= 4; ri++)
        {
            float r = Mathf.Lerp(rMin, rMax, ri / 4f);
            for (int ai = 0; ai < 20; ai++)
            {
                float a = ai * Mathf.PI * 2f / 20f;
                Vector3 p = anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                RaycastHit hit;
                float top = indoors ? anchor.y + 1.3f : anchor.y + 6f;
                if (!Physics.Raycast(new Vector3(p.x, top, p.z), Vector3.down, out hit, indoors ? 2.5f : 14f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.88f) continue;
                Vector3 f = hit.point;
                if (indoors && Mathf.Abs(f.y - anchor.y) > 0.5f) continue;

                RaycastHit ceil;
                bool roofed = Physics.Raycast(f + Vector3.up * 0.1f, Vector3.up, out ceil, indoors ? 6f : 40f, ~0, QueryTriggerInteraction.Ignore);
                if (indoors && !roofed) continue;
                if (!indoors && roofed && ceil.distance < 8f) continue; // outdoors: tall tree canopies are fine
                float clear = roofed ? ceil.distance + 0.1f : 99f;
                if (clear < height) continue;

                if (Physics.CheckCapsule(f + Vector3.up * (radius + 0.12f), f + Vector3.up * Mathf.Max(radius + 0.12f, height - radius),
                                         radius, ~0, QueryTriggerInteraction.Ignore)) continue;

                if (indoors && anchorObj != null)
                {
                    // same room as the anchor: nothing but the anchor itself between them
                    RaycastHit block;
                    Vector3 from = f + Vector3.up * 0.9f, to = new Vector3(anchor.x, f.y + 0.9f, anchor.z);
                    if (Physics.Linecast(from, to, out block, ~0, QueryTriggerInteraction.Ignore) && !block.transform.IsChildOf(anchorObj)) continue;
                }

                bool near = false;
                foreach (var d in doors) if ((d - f).sqrMagnitude < 1.8f * 1.8f) { near = true; break; }
                if (near) continue;
                if (avoid != null) foreach (var d in avoid) if ((d - f).sqrMagnitude < avoidDist * avoidDist) { near = true; break; }
                if (near) continue;

                float wall = WallDistance(f);
                float score = -Mathf.Abs(wall - (radius + 0.3f)) - 0.1f * r;
                if (score > bestScore) { bestScore = score; spot = f; clearance = clear; found = true; }
            }
        }
        return found;
    }

    // ------------------------------------------------------------------ Christmas trees
    // Low-poly, flat-shaded toon pine in the style of Embr's props: two-tone star-edged tiers,
    // a red pot, ornaments hanging from the branch tips, a chunky glowing star and twinkle lights.
    // Built at unit height and scaled.

    static Mesh treeDark, treeLight, treePot, treeTrunk, starMesh, ornament, bulb;
    static readonly Dictionary<Color, Mesh> treeLights = new Dictionary<Color, Mesh>();
    static readonly List<Vector3> ornamentSpots = new List<Vector3>();

    static readonly float[] TierBase = { 0.2f, 0.38f, 0.55f, 0.71f };
    static readonly float[] TierRadius = { 0.44f, 0.36f, 0.27f, 0.17f };
    static readonly float[] TierHeight = { 0.30f, 0.27f, 0.24f, 0.22f };
    static readonly int[] TierPoints = { 7, 7, 6, 5 };
    const float TierInner = 0.7f, TierDroop = 0.045f;

    static float TreeRadiusAt(float y)
    {
        float r = 0f;
        for (int i = 0; i < 4; i++)
            if (y >= TierBase[i] && y <= TierBase[i] + TierHeight[i])
                r = Mathf.Max(r, TierRadius[i] * (1f + TierInner) * 0.5f * (1f - (y - TierBase[i]) / TierHeight[i]));
        return r;
    }

    static readonly Color PineDark = new Color(0.05f, 0.27f, 0.13f);
    static readonly Color PotRed = new Color(0.72f, 0.12f, 0.1f);

    static void BuildTreeMeshes()
    {
        if (treeDark != null) return;
        var dark = new List<Vector3>();
        var light = new List<Vector3>();
        ornamentSpots.Clear();
        for (int i = 0; i < 4; i++)
        {
            float twist = i * 0.45f;
            MeshKit.AddPineTier(i % 2 == 0 ? dark : light, TierBase[i], TierRadius[i], TierHeight[i], TierPoints[i], TierInner, TierDroop, twist);
            int ring = TierPoints[i] * 2;
            for (int k = 0; k < ring; k += 2)
            {
                if ((k / 2 + i) % 2 == 1) continue; // every other tip
                float a = twist + k * Mathf.PI * 2f / ring;
                ornamentSpots.Add(new Vector3(Mathf.Cos(a) * TierRadius[i] * 0.93f, TierBase[i] - TierDroop - 0.035f, Mathf.Sin(a) * TierRadius[i] * 0.93f));
            }
        }
        treeDark = SaveMesh(MeshKit.Faceted("TreeDark", dark), "Holiday_TreeTiersDark");
        treeLight = SaveMesh(MeshKit.Faceted("TreeLight", light), "Holiday_TreeTiersLight");
        var pot = new List<Vector3>();
        MeshKit.AddFacetedFrustum(pot, Vector3.zero, 0.115f, 0.15f, 0.13f, 8);
        MeshKit.AddFacetedFrustum(pot, new Vector3(0f, 0.12f, 0f), 0.16f, 0.16f, 0.03f, 8);
        treePot = SaveMesh(MeshKit.Faceted("Pot", pot), "Holiday_TreePot");
        var trunk = new List<Vector3>();
        MeshKit.AddFacetedFrustum(trunk, new Vector3(0f, 0.12f, 0f), 0.05f, 0.04f, 0.12f, 6);
        treeTrunk = SaveMesh(MeshKit.Faceted("Trunk", trunk), "Holiday_TreeTrunk");
        starMesh = SaveMesh(MeshKit.ChunkyStar("Star", 0.085f, 0.04f, 0.035f), "Holiday_Star");
        ornament = SaveMesh(MeshKit.LowPolyBall("Ornament", 0.034f, 6, 4), "Holiday_Ornament");
        bulb = MeshKit.LowPolyBall("Bulb", 0.016f, 5, 3);

        var colors = new[] { WarmWhite, Red, BulbGreen, Blue, Gold };
        var lists = colors.ToDictionary(c => c, c => new List<KeyValuePair<Mesh, Matrix4x4>>());
        const int count = 56;
        for (int k = 0; k < count; k++)
        {
            float u = k / (float)(count - 1);
            float y = 0.22f + u * 0.66f;
            float a = u * Mathf.PI * 2f * 4.5f;
            float r = TreeRadiusAt(y) + 0.02f;
            lists[colors[k % colors.Length]].Add(new KeyValuePair<Mesh, Matrix4x4>(bulb, Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r))));
        }
        treeLights.Clear();
        foreach (var kv in lists)
            treeLights[kv.Key] = SaveMesh(MeshKit.Combine("TreeLights", kv.Value), "Holiday_TreeLights_" + ColorUtility.ToHtmlStringRGB(kv.Key));
    }

    static GameObject BuildTree(Transform parent, Vector3 floor, float height, Quaternion facing)
    {
        BuildTreeMeshes();
        var tree = new GameObject("ChristmasTree");
        tree.transform.SetParent(parent, false);
        tree.transform.position = floor;
        tree.transform.rotation = facing;
        tree.transform.localScale = Vector3.one * height;

        MeshObject("Pot", tree.transform, treePot, Mat("PotRed", PotRed, Look.Toon));
        MeshObject("Trunk", tree.transform, treeTrunk, Mat("Trunk", Trunk, Look.Toon));
        MeshObject("BranchesDark", tree.transform, treeDark, Mat("PineDark", PineDark, Look.Toon));
        MeshObject("BranchesLight", tree.transform, treeLight, Mat("Pine", Pine, Look.Toon));
        var star = MeshObject("Star", tree.transform, starMesh, Mat("Star", Gold, Look.Glow), false);
        star.transform.localPosition = new Vector3(0f, 0.99f, 0f);

        var ornColors = new[] { Red, Gold, Silver, Blue };
        for (int i = 0; i < ornamentSpots.Count; i++)
        {
            Color c = ornColors[i % ornColors.Length];
            var o = MeshObject("Ornament", tree.transform, ornament, Mat("Ornament_" + ColorUtility.ToHtmlStringRGB(c), c, Look.Toon), false);
            o.transform.localPosition = ornamentSpots[i];
        }
        foreach (var kv in treeLights)
            MeshObject("Lights", tree.transform, kv.Value, Mat("Bulb_" + ColorUtility.ToHtmlStringRGB(kv.Key), kv.Key, Look.Glow), false);

        var glow = new GameObject("TreeGlow");
        glow.transform.SetParent(tree.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        var light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.45f);
        light.range = 4.5f;
        light.intensity = 1.4f;
        light.shadows = LightShadows.None;

        var col = tree.AddComponent<CapsuleCollider>();
        col.radius = 0.17f;
        col.height = 0.9f;
        col.center = new Vector3(0f, 0.45f, 0f);
        return tree;
    }

    // Spots nothing should be put in front of: doorways (including the hidden ...DoorCol markers and
    // occlusion portals), windows, the clients' walking paths and spawn points.
    static List<Vector3> keepClear;

    static List<Vector3> KeepClear(Scene scene)
    {
        if (keepClear != null) return keepClear;
        keepClear = new List<Vector3>();
        foreach (var t in AllInScene<Transform>(scene))
        {
            string n = t.name;
            bool doorway = n.Contains("DoorCol") || n.StartsWith("Door Portal") || n.StartsWith("Window Portal") || n.StartsWith("Wood Door")
                           || n.StartsWith("Window_") || (n == "Portal" && t.parent != null && t.parent.name == "Portals");
            bool path = t.parent != null && t.parent.name.StartsWith("Path") && t.parent.parent != null && t.parent.parent.name == "Mission";
            if (doorway || path) keepClear.Add(t.position);
        }
        foreach (var p in AllInScene<RandomRescuePlacement>(scene)) keepClear.Add(p.transform.position);
        return keepClear;
    }

    // Finds a spot for a tree in the same room as the anchor (a couch): on the floor, in a corner
    // (or at least against a wall), clear of furniture that can be pushed around, at least 1.9 m from
    // doorways, windows, client paths and spawn points.
    static bool FindTreeSpot(Scene scene, Transform anchorObj, Vector3 anchor, float radius, float height, List<Vector3> placed,
                             out Vector3 spot, out float clearance, out Vector3 wallSide)
    {
        spot = Vector3.zero; clearance = 0f; wallSide = Vector3.zero;
        float bestScore = float.MinValue;
        bool found = false;
        var clear = KeepClear(scene);
        for (int ri = 0; ri <= 8; ri++)
        {
            float r = 0.6f + ri * 0.5f;
            for (int ai = 0; ai < 28; ai++)
            {
                float a = ai * Mathf.PI * 2f / 28f;
                Vector3 p = anchor + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                RaycastHit hit;
                if (!Physics.Raycast(new Vector3(p.x, anchor.y + 1.3f, p.z), Vector3.down, out hit, 2.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.normal.y < 0.9f || hit.rigidbody != null) continue;
                Vector3 f = hit.point;
                if (Mathf.Abs(f.y - anchor.y) > 0.4f) continue;

                RaycastHit ceil;
                if (!Physics.Raycast(f + Vector3.up * 0.1f, Vector3.up, out ceil, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float clr = ceil.distance + 0.1f;
                if (clr < height) continue;

                // free of walls and of anything movable nearby
                if (Physics.CheckCapsule(f + Vector3.up * (radius + 0.12f), f + Vector3.up * (height - radius), radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                bool props = Physics.OverlapCapsule(f + Vector3.up * 0.5f, f + Vector3.up * 1.5f, radius + 0.35f, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => c.attachedRigidbody != null);
                if (props) continue;

                // same room as the couch
                RaycastHit block;
                Vector3 from = f + Vector3.up * 0.9f, to = new Vector3(anchor.x, f.y + 0.9f, anchor.z);
                if (Physics.Linecast(from, to, out block, ~0, QueryTriggerInteraction.Ignore) && !block.transform.IsChildOf(anchorObj) && block.rigidbody == null) continue;

                bool near = false;
                foreach (var d in clear)
                {
                    Vector3 dd = d - f;
                    if (Mathf.Abs(dd.y) < 2.6f && new Vector2(dd.x, dd.z).sqrMagnitude < 1.9f * 1.9f) { near = true; break; }
                }
                if (near || placed.Any(q => (q - f).sqrMagnitude < 9f)) continue;

                // walls around: want two at roughly right angles (a corner), or at least one close by
                var walls = new List<Vector3>();
                for (int k = 0; k < 16; k++)
                {
                    float wa = k * Mathf.PI * 2f / 16f;
                    var dir = new Vector3(Mathf.Cos(wa), 0f, Mathf.Sin(wa));
                    RaycastHit wh;
                    if (Physics.Raycast(f + Vector3.up * 0.9f, dir, out wh, radius + 0.6f, ~0, QueryTriggerInteraction.Ignore) && wh.rigidbody == null && Mathf.Abs(wh.normal.y) < 0.3f)
                        walls.Add(dir);
                }
                if (walls.Count == 0) continue;
                bool corner = false;
                for (int x = 0; x < walls.Count && !corner; x++)
                    for (int y = x + 1; y < walls.Count && !corner; y++)
                    {
                        float ang = Vector3.Angle(walls[x], walls[y]);
                        if (ang > 65f && ang < 115f) corner = true;
                    }
                Vector3 side = Vector3.zero;
                foreach (var w in walls) side += w;

                float score = (corner ? 10f : 0f) - 0.3f * r;
                if (score > bestScore) { bestScore = score; spot = f; clearance = clr; wallSide = side.normalized; found = true; }
            }
        }
        return found;
    }

    static List<GameObject> giftPrefabs;

    static List<GameObject> GiftPrefabs()
    {
        if (giftPrefabs != null) return giftPrefabs;
        giftPrefabs = AssetDatabase.FindAssets("Gift Box t:Prefab")
            .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(p => p != null && p.name.StartsWith("Gift Box")).ToList();
        return giftPrefabs;
    }

    // A look-only copy of a gift prefab (no physics, no scripts), sized and sitting on y = 0.
    static GameObject GiftVisual(GameObject prefab, float size)
    {
        var holder = new GameObject("Gift");
        var inner = new GameObject(prefab.name);
        inner.transform.SetParent(holder.transform, false);

        IEnumerable<Renderer> renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
        var lod = prefab.GetComponentInChildren<LODGroup>(true);
        if (lod != null && lod.GetLODs().Length > 0) renderers = lod.GetLODs()[0].renderers.Where(r => r != null);

        foreach (var r in renderers)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            var part = new GameObject(r.name);
            part.transform.SetParent(inner.transform, false);
            part.transform.localPosition = prefab.transform.InverseTransformPoint(r.transform.position);
            part.transform.localRotation = Quaternion.Inverse(prefab.transform.rotation) * r.transform.rotation;
            part.transform.localScale = r.transform.lossyScale;
            part.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
            part.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials;
        }

        var parts = inner.GetComponentsInChildren<MeshRenderer>();
        if (parts.Length == 0) { Object.DestroyImmediate(holder); return null; }
        Bounds b = parts[0].bounds;
        foreach (var p in parts) b.Encapsulate(p.bounds);
        float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (maxDim < 0.001f) { Object.DestroyImmediate(holder); return null; }
        inner.transform.localPosition = -new Vector3(b.center.x, b.min.y, b.center.z);
        holder.transform.localScale = Vector3.one * (size / maxDim);
        return holder;
    }

    static GameObject SimpleGift(float size, Color box, Color ribbon)
    {
        var holder = new GameObject("Gift");
        var boxMesh = SaveMeshOnce("Holiday_GiftBox", () => MeshKit.Box(new Vector3(1f, 0.8f, 1f)));
        var ribA = SaveMeshOnce("Holiday_RibbonA", () => MeshKit.Box(new Vector3(1.02f, 0.82f, 0.16f)));
        var ribB = SaveMeshOnce("Holiday_RibbonB", () => MeshKit.Box(new Vector3(0.16f, 0.82f, 1.02f)));
        foreach (var part in new[] {
            MeshObject("Box", holder.transform, boxMesh, Mat("Gift_" + ColorUtility.ToHtmlStringRGB(box), box, Look.Toon)),
            MeshObject("Ribbon", holder.transform, ribA, Mat("Gift_" + ColorUtility.ToHtmlStringRGB(ribbon), ribbon, Look.Toon)),
            MeshObject("Ribbon", holder.transform, ribB, Mat("Gift_" + ColorUtility.ToHtmlStringRGB(ribbon), ribbon, Look.Toon)) })
            part.transform.localPosition = Vector3.up * 0.4f;
        holder.transform.localScale = Vector3.one * size;
        return holder;
    }

    static readonly Dictionary<string, Mesh> onceMeshes = new Dictionary<string, Mesh>();

    static Mesh SaveMeshOnce(string name, System.Func<Mesh> make)
    {
        Mesh m;
        if (onceMeshes.TryGetValue(name, out m) && m != null) return m;
        m = SaveMesh(make(), name);
        onceMeshes[name] = m;
        return m;
    }

    static void AddTrees(Scene scene, Transform parent)
    {
        treeDark = null;
        onceMeshes.Clear();
        doorPoints = null;
        keepClear = null;
        giftPrefabs = null;
        Physics.SyncTransforms();

        var couches = AllInScene<Transform>(scene)
            .Where(t => t.name.StartsWith("Couch") && t.gameObject.activeInHierarchy && !IsBakeOriginal(t)
                        && t.GetComponentsInChildren<Renderer>().Any(r => r.enabled))
            .ToList();
        var chosen = new List<Transform>();
        foreach (var c in couches)
            if (chosen.All(o => Vector3.Distance(o.position, c.position) > 6f)) chosen.Add(c);
        Log("Couches found: " + couches.Count + " -> living rooms: " + chosen.Count);

        var placed = new List<Vector3>();
        int trees = 0;
        foreach (var couch in chosen.Take(4))
        {
            Bounds cb = couch.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.bounds)
                .Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Vector3 anchor = new Vector3(cb.center.x, cb.min.y + 0.05f, cb.center.z);
            Vector3 spot, wallSide; float clear;
            if (!FindTreeSpot(scene, couch, anchor, 0.45f, 2.0f, placed, out spot, out clear, out wallSide))
            {
                Warn("No corner free of doorways and walkways for a tree near " + PathOf(couch) + " (skipped)");
                continue;
            }
            float h = Mathf.Clamp(clear - 0.35f, 2.2f, 3.0f);
            // face away from the walls, toward the room
            var facing = wallSide.sqrMagnitude > 0.01f ? Quaternion.LookRotation(-wallSide) : Quaternion.identity;

            var corner = new GameObject("ChristmasCorner");
            corner.transform.SetParent(parent, false);
            corner.transform.position = spot;
            BuildTree(corner.transform, spot, h, facing);

            // presents in front of the tree, on the room side
            var prefabs = GiftPrefabs();
            var rng = new System.Random(trees * 13 + 5);
            int gifts = 4;
            for (int g = 0; g < gifts; g++)
            {
                float a = (g / (float)(gifts - 1)) * Mathf.PI * 0.9f - Mathf.PI * 0.45f;
                Vector3 dir = facing * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float size = 0.26f + (float)rng.NextDouble() * 0.14f;
                Vector3 p = spot + dir * (0.33f * h + size * 0.3f);
                RaycastHit fh;
                if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out fh, 1.2f, ~0, QueryTriggerInteraction.Ignore)) p.y = fh.point.y;
                GameObject gift = prefabs.Count > 0 ? GiftVisual(prefabs[g % prefabs.Count], size) : null;
                if (gift == null)
                {
                    var boxes = new[] { Red, BulbGreen, Gold, Blue, Silver };
                    gift = SimpleGift(size, boxes[g % boxes.Length], g % 2 == 0 ? Gold : Red);
                }
                gift.transform.SetParent(corner.transform, true);
                gift.transform.position = p;
                gift.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
            }
            placed.Add(spot);
            trees++;
            Log("Tree " + trees + ": " + h.ToString("0.0") + " m at " + spot + " (corner of the room with " + PathOf(couch) + ")");
        }
        Log("Christmas trees placed: " + trees);
    }

    // ------------------------------------------------------------------ string lights

    static void AddStringLights(Scene scene, Transform parent)
    {
        var mission = Object.FindObjectOfType<Mission>();
        Vector3 centre = mission != null ? mission.transform.position : Vector3.zero;
        var bounds = AllInScene<Transform>(scene).FirstOrDefault(t => t.name == "Level Bounds");
        if (bounds != null) centre = bounds.position;

        var seen = new HashSet<string>();
        var points = new List<Vector3>();
        int sources = 0;
        foreach (var mf in AllInScene<MeshFilter>(scene))
        {
            string name = mf.name;
            bool gutter = name.IndexOf("Gutter", System.StringComparison.OrdinalIgnoreCase) >= 0;
            bool roof = name.IndexOf("Roof", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if ((!gutter && !roof) || name.Contains("LOD") || mf.sharedMesh == null) continue;
            Vector3 pos = mf.transform.position;
            if (Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(centre.x, 0, centre.z)) > 120f) continue;
            string key = mf.sharedMesh.GetInstanceID() + "_" + Vector3Int.RoundToInt(pos * 10f);
            if (!seen.Add(key)) continue;
            sources++;
            SampleEdge(mf, gutter, points);
        }

        // keep bulbs at least 0.45 m apart
        const float spacing = 0.45f;
        var grid = new Dictionary<Vector3Int, List<Vector3>>();
        var bulbs = new List<Vector3>();
        foreach (var p in points)
        {
            var cell = Vector3Int.FloorToInt(p / spacing);
            bool close = false;
            for (int x = -1; x <= 1 && !close; x++)
                for (int y = -1; y <= 1 && !close; y++)
                    for (int z = -1; z <= 1 && !close; z++)
                    {
                        List<Vector3> l;
                        if (!grid.TryGetValue(cell + new Vector3Int(x, y, z), out l)) continue;
                        foreach (var q in l) if ((q - p).sqrMagnitude < spacing * spacing) { close = true; break; }
                    }
            if (close) continue;
            List<Vector3> list;
            if (!grid.TryGetValue(cell, out list)) grid[cell] = list = new List<Vector3>();
            list.Add(p);
            bulbs.Add(p);
            if (bulbs.Count >= 4000) break;
        }

        var colors = new[] { Red, BulbGreen, Gold, Blue, WarmWhite };
        var bulbMesh = SaveMesh(MeshKit.Sphere(0.06f, 8, 6), "Holiday_RoofBulb");
        var groups = colors.ToDictionary(c => c, c => new List<KeyValuePair<Mesh, Matrix4x4>>());
        for (int i = 0; i < bulbs.Count; i++)
            groups[colors[i % colors.Length]].Add(new KeyValuePair<Mesh, Matrix4x4>(bulbMesh, Matrix4x4.Translate(bulbs[i] - Vector3.up * 0.07f)));

        var holder = new GameObject("HolidayStringLights");
        holder.transform.SetParent(parent, false);
        int meshes = 0;
        foreach (var kv in groups)
        {
            for (int start = 0; start < kv.Value.Count; start += 700)
            {
                var chunk = kv.Value.Skip(start).Take(700).ToList();
                var mesh = SaveMesh(MeshKit.Combine("StringLights", chunk), "Holiday_StringLights_" + ColorUtility.ToHtmlStringRGB(kv.Key) + "_" + start);
                MeshObject("Lights_" + ColorUtility.ToHtmlStringRGB(kv.Key), holder.transform, mesh,
                           Mat("Bulb_" + ColorUtility.ToHtmlStringRGB(kv.Key), kv.Key, Look.Glow), false);
                meshes++;
            }
        }
        Log("String lights: " + bulbs.Count + " bulbs along the eaves of " + sources + " roofs/gutters (" + meshes + " meshes).");
    }

    // Area-weighted random points on a mesh; for roofs only the lowest band (the eaves).
    static void SampleEdge(MeshFilter mf, bool keepAll, List<Vector3> output)
    {
        var mesh = mf.sharedMesh;
        Vector3[] v;
        int[] t;
        try { v = mesh.vertices; t = mesh.triangles; }
        catch { return; }
        if (v.Length == 0 || t.Length == 0) return;
        var m = mf.transform.localToWorldMatrix;
        var w = new Vector3[v.Length];
        float minY = float.MaxValue;
        for (int i = 0; i < v.Length; i++) { w[i] = m.MultiplyPoint3x4(v[i]); minY = Mathf.Min(minY, w[i].y); }

        var areas = new float[t.Length / 3];
        float total = 0f;
        for (int i = 0; i < areas.Length; i++)
        {
            Vector3 a = w[t[i * 3]], b = w[t[i * 3 + 1]], c = w[t[i * 3 + 2]];
            areas[i] = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
            total += areas[i];
        }
        if (total <= 0f) return;
        int samples = Mathf.Clamp((int)(total * 30f), 40, 6000);
        var rng = new System.Random(mesh.vertexCount + t.Length);
        var cumulative = new float[areas.Length];
        float acc = 0f;
        for (int i = 0; i < areas.Length; i++) { acc += areas[i]; cumulative[i] = acc; }
        for (int s = 0; s < samples; s++)
        {
            float pick = (float)rng.NextDouble() * total;
            int tri = System.Array.BinarySearch(cumulative, pick);
            if (tri < 0) tri = ~tri;
            tri = Mathf.Clamp(tri, 0, areas.Length - 1);
            float r1 = (float)rng.NextDouble(), r2 = (float)rng.NextDouble();
            if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }
            Vector3 a = w[t[tri * 3]], b = w[t[tri * 3 + 1]], c = w[t[tri * 3 + 2]];
            Vector3 p = a + (b - a) * r1 + (c - a) * r2;
            if (keepAll || p.y <= minY + 0.2f) output.Add(p);
        }
    }

    // ------------------------------------------------------------------ wreaths

    static void AddWreaths(Scene scene, Transform parent)
    {
        var ring = SaveMesh(MeshKit.Torus(0.2f, 0.065f, 24, 10), "Holiday_Wreath");
        var berry = SaveMesh(MeshKit.Sphere(0.025f, 8, 6), "Holiday_Berry");
        var bowA = SaveMesh(MeshKit.Box(new Vector3(0.16f, 0.06f, 0.035f)), "Holiday_Bow");
        var green = Mat("Wreath", WreathGreen, Look.Toon);
        var red = Mat("Red", Red, Look.Toon);

        var holder = new GameObject("HolidayWreaths");
        holder.transform.SetParent(parent, false);
        var done = new List<Vector3>();
        int count = 0, skipped = 0, candidates = 0;
        foreach (var door in AllInScene<Transform>(scene).Where(t => t.name.StartsWith("Wood Door") && t.gameObject.activeInHierarchy && !IsBakeOriginal(t)))
        {
            var rends = door.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToList();
            candidates++;
            if (rends.Count == 0) { skipped++; continue; }
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            if (b.size.y < 1.6f || b.size.y > 5.0f) { skipped++; continue; }
            if (done.Any(d => Vector3.Distance(d, b.center) < 0.6f)) continue;
            done.Add(b.center);
            Vector3 normal = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            Vector3 across = b.size.x < b.size.z ? Vector3.forward : Vector3.right;
            float halfWidth = (b.size.x < b.size.z ? b.size.z : b.size.x) * 0.5f;

            // One wreath on each face of the door leaf, at head height, parented to the leaf's
            // renderer so it swings with the door. (Editor physics sees few of the house's
            // batched walls, so wall raycasts beside the frame were unreliable.)
            var leaf = rends.OrderByDescending(r => r.bounds.size.y * Mathf.Max(r.bounds.size.x, r.bounds.size.z)).First().transform;
            float thick = Mathf.Min(b.size.x, b.size.z);
            foreach (float side in new[] { 1f, -1f })
            {
                Vector3 dir = normal * side;
                Vector3 c = new Vector3(b.center.x, b.min.y + b.size.y * 0.62f, b.center.z) + dir * (thick * 0.5f + 0.035f);
                var w = new GameObject("Wreath");
                w.transform.SetParent(holder.transform, false);
                w.transform.position = c;
                w.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
                w.transform.localScale = Vector3.one * Mathf.Clamp(b.size.y / 2.4f, 1f, 1.8f);
                var torus = MeshObject("Ring", w.transform, ring, green, false);
                torus.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // torus axis (Y) -> facing the room
                for (int k = 0; k < 7; k++)
                {
                    float a = k * Mathf.PI * 2f / 7f + 0.4f;
                    var be = MeshObject("Berry", w.transform, berry, red, false);
                    be.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f, -0.06f);
                }
                var bow = MeshObject("Bow", w.transform, bowA, red, false);
                bow.transform.localPosition = new Vector3(0f, -0.2f, -0.07f);
                var bow2 = MeshObject("Bow", w.transform, bowA, red, false);
                bow2.transform.localPosition = new Vector3(0f, -0.25f, -0.07f);
                bow2.transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
                w.transform.SetParent(leaf, true);
                count++;
            }
        }
        Log("Wreaths: " + count + " hung on door faces (" + candidates + " doors looked at, " + skipped + " skipped for size or no renderer).");
    }

    // ------------------------------------------------------------------ snowmen

    static void AddSnowmen(Scene scene, Transform parent)
    {
        var mission = Object.FindObjectOfType<Mission>();
        var anchors = new List<Vector3>();
        Vector3 start = Vector3.zero;
        if (mission != null && mission.playerStartPosition != null)
        {
            start = mission.playerStartPosition.transform.position;
            anchors.Add(start);
        }
        var truck = AllInScene<Transform>(scene).FirstOrDefault(t => t.name == "Fire Truck" && t.gameObject.activeInHierarchy);
        if (truck != null) anchors.Add(truck.position);
        if (anchors.Count == 2) anchors.Add((anchors[0] + anchors[1]) * 0.5f);
        var front = AllInScene<Transform>(scene).FirstOrDefault(t => t.name.StartsWith("FrontDoorCol"));
        if (front != null && anchors.Count > 0)
        {
            Vector3 outward = anchors[0] - front.position; outward.y = 0f;
            anchors.Add(front.position + outward.normalized * 7f);
        }

        var avoid = new List<Vector3>(anchors);
        var rescue = mission as RescueMission;
        if (rescue != null && rescue.winZones != null)
            foreach (var z in rescue.winZones) if (z != null) avoid.Add(z.transform.position);

        var white = Mat("Snow", SnowWhite, Look.Toon);
        var coal = Mat("Coal", Coal, Look.Toon);
        var carrot = Mat("Carrot", Carrot, Look.Toon);
        var scarfRed = Mat("Red", Red, Look.Toon);
        var big = SaveMesh(MeshKit.Sphere(0.5f, 18, 12), "Holiday_SnowBall_L");
        var mid = SaveMesh(MeshKit.Sphere(0.37f, 18, 12), "Holiday_SnowBall_M");
        var head = SaveMesh(MeshKit.Sphere(0.27f, 16, 10), "Holiday_SnowBall_S");
        var dotMesh = SaveMesh(MeshKit.Sphere(0.035f, 8, 6), "Holiday_Coal");
        var nose = SaveMesh(MeshKit.Cone(0.045f, 0.26f, 10), "Holiday_Carrot");
        var scarf = SaveMesh(MeshKit.Torus(0.25f, 0.06f, 20, 8), "Holiday_SnowmanScarf");
        var brim = SaveMesh(MeshKit.Cylinder(0.3f, 0.03f, 20), "Holiday_HatBrim");
        var crown = SaveMesh(MeshKit.Cylinder(0.19f, 0.32f, 20), "Holiday_HatCrown");

        int made = 0;
        var placed = new List<Vector3>();
        foreach (var anchor in anchors)
        {
            var allAvoid = avoid.Concat(placed).ToList();
            Vector3 spot; float clear;
            if (!FindSpot(scene, null, anchor, 4f, 16f, 0.65f, 2.2f, false, allAvoid, 3.5f, out spot, out clear))
            {
                Warn("No open outdoor spot for a snowman near " + anchor);
                continue;
            }
            Vector3 look = start - spot; look.y = 0f;
            var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;

            var s = new GameObject("Snowman");
            s.transform.SetParent(parent, false);
            s.transform.position = spot;
            s.transform.rotation = rot;
            MeshObject("Base", s.transform, big, white).transform.localPosition = new Vector3(0, 0.45f, 0);
            MeshObject("Body", s.transform, mid, white).transform.localPosition = new Vector3(0, 1.1f, 0);
            MeshObject("Head", s.transform, head, white).transform.localPosition = new Vector3(0, 1.62f, 0);
            MeshObject("EyeL", s.transform, dotMesh, coal, false).transform.localPosition = new Vector3(-0.09f, 1.7f, 0.23f);
            MeshObject("EyeR", s.transform, dotMesh, coal, false).transform.localPosition = new Vector3(0.09f, 1.7f, 0.23f);
            for (int b = 0; b < 3; b++)
                MeshObject("Button", s.transform, dotMesh, coal, false).transform.localPosition = new Vector3(0, 0.95f + b * 0.16f, 0.35f - Mathf.Abs(b - 1) * 0.02f);
            var n = MeshObject("Nose", s.transform, nose, carrot, false);
            n.transform.localPosition = new Vector3(0, 1.62f, 0.24f);
            n.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MeshObject("Scarf", s.transform, scarf, scarfRed).transform.localPosition = new Vector3(0, 1.38f, 0);
            MeshObject("HatBrim", s.transform, brim, coal).transform.localPosition = new Vector3(0, 1.84f, 0);
            MeshObject("HatCrown", s.transform, crown, coal).transform.localPosition = new Vector3(0, 1.86f, 0);
            var col = s.AddComponent<CapsuleCollider>();
            col.radius = 0.5f; col.height = 2.1f; col.center = new Vector3(0, 1.05f, 0);
            placed.Add(spot);
            made++;
            Log("Snowman " + made + " at " + spot);
        }
        Log("Snowmen: " + made);
    }
}
#endif
