// L2EmbrSurf maps, part 2: strip the stock level and give each map its own sky.
//
// SurfStrip: every stock object goes (houses, terrain, props, trees, clouds, walls, kill pits), except
// what the job needs to run: the Mission (with RescueMission), the fire grid manager, the rescue zone,
// level light settings, the scene loader and other script-only objects with nothing to see or touch.
// Those stay, with their meshes and solid colliders switched off. Objects the Mission points at
// (player start, vehicle spawns, rescue boxes) are kept, moved out of the deleted groups. The
// directional sun is kept for lighting. Then:
//   - players spawn on stage 1's start platform;
//   - clients wait on a "Client lounge" island next to stage 1 (8 spots; 2/3/4/4 clients by player
//     count, the same number to win, so the job still ends by finishing the course);
//   - the fire truck parks on the lounge;
//   - occlusion culling and the baked lighting of the old level are dropped (they described objects
//     that no longer exist).
//
// SurfSky: a seamless 360 panorama painted in code on the unit sphere (3D noise, so there is no seam
// at the wrap or the poles), on the built-in Skybox/Panoramic shader, plus matching sun, ambient light
// and distance haze. The lower half is painted too: falling past the kill barrier you see only calm
// colour, never the old town. One look per map:
//   Skyline     "Dusk drift"    indigo to peach, slow lavender swirls, a warm glow on the horizon
//   Canyon Run  "Lagoon"        deep teal to mint, soft aurora ribbons, light caustics below
//   Summit      "Nebula"        midnight violet, magenta and blue nebula clouds, faint stars
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static partial class HolidayMapTools
{
    class SkyLook
    {
        public string Name;
        public int Style;                       // 0 dusk swirls, 1 aurora ribbons, 2 nebula and stars
        public Color Zenith, Horizon, Below, Accent1, Accent2, Sun;
        public float SunYaw, SunPitch;
    }

    static SkyLook SkyFor(string scene)
    {
        switch (scene)
        {
            case "SurfCanyon":
                return new SkyLook { Name = "Lagoon", Style = 1, Zenith = C(0.03f, 0.20f, 0.28f), Horizon = C(0.55f, 0.88f, 0.80f), Below = C(0.02f, 0.15f, 0.21f),
                    Accent1 = C(0.40f, 1.00f, 0.85f), Accent2 = C(0.60f, 0.95f, 1.00f), Sun = C(0.88f, 1.00f, 0.96f), SunYaw = 140f, SunPitch = 50f };
            case "SurfSummit":
                return new SkyLook { Name = "Nebula", Style = 2, Zenith = C(0.03f, 0.03f, 0.12f), Horizon = C(0.30f, 0.22f, 0.55f), Below = C(0.06f, 0.03f, 0.16f),
                    Accent1 = C(0.85f, 0.35f, 0.85f), Accent2 = C(0.35f, 0.55f, 1.00f), Sun = C(0.85f, 0.85f, 1.00f), SunYaw = 210f, SunPitch = 55f };
            default:
                return new SkyLook { Name = "Dusk drift", Style = 0, Zenith = C(0.17f, 0.18f, 0.42f), Horizon = C(0.98f, 0.68f, 0.60f), Below = C(0.27f, 0.20f, 0.45f),
                    Accent1 = C(0.75f, 0.60f, 0.95f), Accent2 = C(1.00f, 0.80f, 0.60f), Sun = C(1.00f, 0.86f, 0.76f), SunYaw = 60f, SunPitch = 35f };
        }
    }

    static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

    // ================================================================== strip
    static void SurfStrip(Scene scene)
    {
        var mission = AllInScene<Mission>(scene).FirstOrDefault();
        var rescue = mission as RescueMission;
        var course = GameObject.Find("SurfCourse");
        if (course == null) { Warn("Strip: no SurfCourse; build the course first."); return; }
        Transform stage1 = course.transform.Find("Stage1");

        // the sun stays
        var lighting = new GameObject("Surf Lighting");
        foreach (var l in AllInScene<Light>(scene).Where(l => l.type == LightType.Directional).ToList()) l.transform.SetParent(lighting.transform, true);

        var anchors = new GameObject("Surf Mission Anchors");
        var keep = new HashSet<GameObject> { course, lighting, anchors };
        foreach (var r in scene.GetRootGameObjects())
        {
            if (keep.Contains(r)) continue;
            bool system = r.GetComponentsInChildren<Component>(true).Any(c => c is Mission || c is FireGridManager || c is RescueZone || c is LevelLightSettings || c is SceneAutoLoader);
            bool logicOnly = r.GetComponentsInChildren<Renderer>(true).Length == 0 && r.GetComponentsInChildren<Collider>(true).Length == 0 && r.GetComponentsInChildren<Terrain>(true).Length == 0;
            if (system || logicOnly) keep.Add(r);
        }

        // the job's lists: no bonus cash, no old client spots (new ones below)
        if (rescue != null)
        {
            var so = new SerializedObject(rescue);
            foreach (var l in new[] { "bonusObjectives", "RandomVicPlacementA", "RandomVicPlacementsB", "RandomVicPlacementsC", "RandomVicPlacementsD", "AllVictimGroups" })
            {
                var p = so.FindProperty(l);
                if (p != null && p.isArray) p.ClearArray();
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        // anything else the Mission points at survives: move it out of the groups that go
        int moved = 0;
        if (mission != null)
        {
            var it = new SerializedObject(mission).GetIterator();
            while (it.Next(true))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                Transform t = it.objectReferenceValue is GameObject ? ((GameObject)it.objectReferenceValue).transform
                            : it.objectReferenceValue is Component ? ((Component)it.objectReferenceValue).transform : null;
                if (t == null || t.gameObject.scene != scene || keep.Contains(t.root.gameObject)) continue;
                t.SetParent(anchors.transform, true);
                moved++;
            }
        }

        int deleted = 0;
        foreach (var r in scene.GetRootGameObjects())
            if (!keep.Contains(r)) { Object.DestroyImmediate(r); deleted++; }

        // what stays is invisible and not solid (the course and the sun aside)
        int hidden = 0;
        foreach (var r in keep)
        {
            if (r == null || r == course || r == lighting) continue;
            foreach (var t in r.GetComponentsInChildren<Terrain>(true).ToList()) Object.DestroyImmediate(t.gameObject);
            foreach (var mr in r.GetComponentsInChildren<MeshRenderer>(true)) { mr.enabled = false; hidden++; }
            foreach (var sr in r.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { sr.enabled = false; hidden++; }
            foreach (var lod in r.GetComponentsInChildren<LODGroup>(true)) lod.enabled = false;
            foreach (var c in r.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) c.enabled = false;
        }
        Log("Strip: removed " + deleted + " stock object groups; kept " + (keep.Count - 3) + " for the job (" + hidden + " meshes hidden), " + moved + " mission references moved out first.");

        // players start on stage 1, clients wait on a lounge island beside it, the truck parks there too
        if (stage1 == null || mission == null) return;
        Vector3 top = stage1.position + Vector3.down * 1.3f;
        Vector3 lounge = top + stage1.right * -40f + stage1.forward * 3f;
        Platform(course.transform, "Client lounge", course.transform.InverseTransformPoint(lounge), new Vector2(26f, 26f), false);
        if (mission.playerStartPosition != null) mission.playerStartPosition.transform.SetPositionAndRotation(stage1.position, stage1.rotation);
        if (rescue != null)
        {
            var ai = new GameObject("Surf clients");
            ai.transform.SetParent(mission.transform, false);
            var spots = new RandomRescuePlacement[8];
            for (int i = 0; i < spots.Length; i++)
            {
                float a = i * Mathf.PI * 2f / spots.Length;
                var go = new GameObject("SurfClient" + (i + 1));
                go.transform.SetParent(ai.transform, false);
                go.transform.position = lounge + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 6f + Vector3.up * 0.05f;
                go.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a)), Vector3.up);
                var p = go.AddComponent<RandomRescuePlacement>();
                p.isStatic = true; p.noNavMesh = true;
                spots[i] = p;
            }
            var so = new SerializedObject(rescue);
            foreach (var l in new[] { "RandomVicPlacementA", "RandomVicPlacementsB", "RandomVicPlacementsC" })
            {
                var prop = so.FindProperty(l);
                if (prop == null) continue;
                prop.ClearArray();
                for (int k = 0; k < spots.Length; k++) { prop.InsertArrayElementAtIndex(k); prop.GetArrayElementAtIndex(k).objectReferenceValue = spots[k]; }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            rescue.victimsToSpawn.Clear(); rescue.victimsToSpawn.AddRange(new[] { 2, 3, 4, 4 });
            rescue.minRescueToWin.Clear(); rescue.minRescueToWin.AddRange(new[] { 2, 3, 4, 4 });
            EditorUtility.SetDirty(rescue);
        }
        // vehicle spawn points (the fire truck) onto the lounge's far edge
        var vso = new SerializedObject(mission);
        var vp = vso.FindProperty("vehicleSpawnLocations");
        if (vp != null && vp.isArray)
            for (int i = 0; i < vp.arraySize; i++)
            {
                var o = vp.GetArrayElementAtIndex(i).objectReferenceValue;
                Transform t = o is GameObject ? ((GameObject)o).transform : o is Component ? ((Component)o).transform : null;
                if (t != null) t.SetPositionAndRotation(lounge + stage1.right * -8f + stage1.forward * (i * 6f - 4f) + Vector3.up * 0.2f, stage1.rotation);
            }
        EditorUtility.SetDirty(mission);

        StaticOcclusionCulling.Clear();
        Lightmapping.lightingDataAsset = null;
        Log("Strip: players start on stage 1; 8 client spots on the lounge island (2/3/4/4 clients); occlusion and old baked lighting cleared.");
    }

    // ================================================================== sky
    static void SurfSky(SurfSpec spec)
    {
        var look = SkyFor(spec.Scene);
        const int W = 2048, H = 1024;
        var px = new Color32[W * H];
        var rng = new System.Random(spec.Scene.GetHashCode());
        for (int y = 0; y < H; y++)
        {
            float lat = ((y + 0.5f) / H - 0.5f) * Mathf.PI;            // -pi/2 (down) .. pi/2 (up)
            float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat);
            for (int x = 0; x < W; x++)
            {
                float lon = (x + 0.5f) / W * Mathf.PI * 2f;
                var d = new Vector3(cl * Mathf.Sin(lon), sl, cl * Mathf.Cos(lon));
                Color c = SkyColor(look, d);
                float dither = ((float)rng.NextDouble() - 0.5f) / 255f;
                px[y * W + x] = new Color(c.r + dither, c.g + dither, c.b + dither, 1f);
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.SetPixels32(px);
        tex.Apply();
        string png = Root + "/Surf/Sky_" + spec.Scene + ".png";
        File.WriteAllBytes(png, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(png);
        imp.textureShape = TextureImporterShape.Texture2D;
        imp.mipmapEnabled = false;
        imp.wrapModeU = TextureWrapMode.Repeat;
        imp.wrapModeV = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Bilinear;
        imp.maxTextureSize = 2048;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.sRGBTexture = true;
        imp.SaveAndReimport();
        var skyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);

        var shader = Shader.Find("Skybox/Panoramic");
        if (shader == null) { Warn("Sky: Skybox/Panoramic shader not found."); return; }
        var mat = new Material(shader) { name = "Sky_" + spec.Scene };
        mat.SetTexture("_MainTex", skyTex);
        mat.SetFloat("_Mapping", 1f);
        mat.SetFloat("_ImageType", 0f);
        mat.SetFloat("_MirrorOnBack", 0f);
        mat.SetFloat("_Exposure", 1f);
        mat.SetFloat("_Rotation", 0f);
        mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        mat.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
        mat.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
        mat = SaveAsset(mat, Root + "/Surf/Sky_" + spec.Scene + ".mat");

        RenderSettings.skybox = mat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        // calm ambient: the sky's own colours, brightest band no higher than 0.6
        Color sky = Color.Lerp(look.Zenith, Color.white, 0.2f), eq = look.Horizon, gr = look.Below;
        float k = Mathf.Min(1f, 0.6f / Mathf.Max(0.01f, eq.maxColorComponent));
        RenderSettings.ambientSkyColor = sky * k;
        RenderSettings.ambientEquatorColor = eq * k;
        RenderSettings.ambientGroundColor = gr * k;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Color.Lerp(look.Horizon, look.Zenith, 0.25f);
        RenderSettings.fogStartDistance = 300f;
        RenderSettings.fogEndDistance = 1400f;

        var lighting = GameObject.Find("Surf Lighting");
        var suns = lighting != null ? lighting.GetComponentsInChildren<Light>(true).Where(l => l.type == LightType.Directional).ToList() : new List<Light>();
        if (suns.Count == 0)
        {
            if (lighting == null) lighting = new GameObject("Surf Lighting");
            var go = new GameObject("Sun"); go.transform.SetParent(lighting.transform, false);
            var l = go.AddComponent<Light>(); l.type = LightType.Directional; l.shadows = LightShadows.Soft;
            suns.Add(l);
        }
        // one sun only: the level's extra directional lights (fills) would all become suns and stack
        for (int i = suns.Count - 1; i >= 1; i--) { Object.DestroyImmediate(suns[i]); suns.RemoveAt(i); }
        foreach (var l in suns)
        {
            l.color = look.Sun;
            l.intensity = 1f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.transform.rotation = Quaternion.Euler(look.SunPitch, look.SunYaw, 0f);
        }
        RenderSettings.sun = suns[0];
        Log("Sky: '" + look.Name + "' panorama " + W + "x" + H + " (seamless, painted below the horizon too), matching sun, ambient and haze.");
    }

    static Color SkyColor(SkyLook k, Vector3 d)
    {
        float h = d.y;
        Color c = h >= 0f ? Color.Lerp(k.Horizon, k.Zenith, Mathf.Pow(h, 0.55f)) : Color.Lerp(k.Horizon, k.Below, Mathf.Pow(-h, 0.6f));
        float band = Mathf.Exp(-h * h / 0.015f);                                   // the horizon line
        switch (k.Style)
        {
            case 0: // dusk drift: slow warped swirls and a warm horizon glow
            {
                Vector3 w = d * 1.6f + new Vector3(Fbm(d * 1.1f, 3), Fbm(d * 1.1f + Vector3.one * 7f, 3), 0f) * 0.9f;
                float n = Fbm(w, 5) * 0.5f + 0.5f;
                float s = Mathf.SmoothStep(0.45f, 0.75f, n);
                c = Color.Lerp(c, k.Accent1, s * 0.32f * (1f - Mathf.Abs(h) * 0.6f));
                c += k.Accent2 * band * 0.22f;
                break;
            }
            case 1: // lagoon: aurora ribbons above, soft caustics below
            {
                float warp = Fbm(d * 1.4f, 4);
                float rib = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(h * 7f + warp * 2.6f)), 7f);
                float above = Mathf.SmoothStep(0.03f, 0.25f, h) * (1f - Mathf.SmoothStep(0.7f, 0.95f, h));
                c = Color.Lerp(c, k.Accent1, rib * above * 0.45f);
                if (h < 0f)
                {
                    float cau = Mathf.Pow(Mathf.Abs(Fbm(d * 3.2f + Vector3.one * 3f, 4)), 0.6f);
                    c = Color.Lerp(c, k.Accent2, (1f - cau) * 0.18f * Mathf.SmoothStep(0f, 0.3f, -h));
                }
                c += k.Accent2 * band * 0.12f;
                break;
            }
            default: // nebula: two soft cloud layers and faint stars
            {
                Vector3 w = d * 1.8f + new Vector3(Fbm(d * 0.9f, 3), Fbm(d * 0.9f + Vector3.one * 5f, 3), Fbm(d * 0.9f + Vector3.one * 11f, 3)) * 0.8f;
                float n1 = Fbm(w, 5) * 0.5f + 0.5f, n2 = Fbm(w * 1.3f + Vector3.one * 19f, 5) * 0.5f + 0.5f;
                c += k.Accent1 * Mathf.SmoothStep(0.52f, 0.82f, n1) * 0.45f;
                c += k.Accent2 * Mathf.SmoothStep(0.55f, 0.85f, n2) * 0.38f;
                Vector3 g = d * 220f;
                Vector3 cell = new Vector3(Mathf.Floor(g.x), Mathf.Floor(g.y), Mathf.Floor(g.z));
                float hsh = Hash(cell);
                if (hsh > 0.9965f)
                {
                    Vector3 centre = cell + new Vector3(Hash(cell + Vector3.right), Hash(cell + Vector3.up), Hash(cell + Vector3.forward));
                    float dist = (g - centre).magnitude;
                    float star = Mathf.Clamp01(1f - dist / 0.55f);
                    c += Color.white * star * star * (0.55f + 0.45f * Hash(cell * 1.7f));
                }
                c += k.Horizon * band * 0.15f;
                break;
            }
        }
        return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }

    // ---- 3D gradient noise (Perlin) and fractal sum, sampled on the sphere: seamless everywhere
    static readonly int[] Perm = MakePerm();
    static int[] MakePerm()
    {
        var p = Enumerable.Range(0, 256).ToArray();
        var r = new System.Random(1337);
        for (int i = 255; i > 0; i--) { int j = r.Next(i + 1); int t = p[i]; p[i] = p[j]; p[j] = t; }
        var q = new int[512];
        for (int i = 0; i < 512; i++) q[i] = p[i & 255];
        return q;
    }

    static float Fade(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }

    static float Grad(int h, float x, float y, float z)
    {
        h &= 15;
        float u = h < 8 ? x : y, v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    static float Noise(Vector3 p)
    {
        int X = Mathf.FloorToInt(p.x) & 255, Y = Mathf.FloorToInt(p.y) & 255, Z = Mathf.FloorToInt(p.z) & 255;
        float x = p.x - Mathf.Floor(p.x), y = p.y - Mathf.Floor(p.y), z = p.z - Mathf.Floor(p.z);
        float u = Fade(x), v = Fade(y), w = Fade(z);
        int A = Perm[X] + Y, AA = Perm[A] + Z, AB = Perm[A + 1] + Z, B = Perm[X + 1] + Y, BA = Perm[B] + Z, BB = Perm[B + 1] + Z;
        return Mathf.Lerp(
            Mathf.Lerp(Mathf.Lerp(Grad(Perm[AA], x, y, z), Grad(Perm[BA], x - 1, y, z), u), Mathf.Lerp(Grad(Perm[AB], x, y - 1, z), Grad(Perm[BB], x - 1, y - 1, z), u), v),
            Mathf.Lerp(Mathf.Lerp(Grad(Perm[AA + 1], x, y, z - 1), Grad(Perm[BA + 1], x - 1, y, z - 1), u), Mathf.Lerp(Grad(Perm[AB + 1], x, y - 1, z - 1), Grad(Perm[BB + 1], x - 1, y - 1, z - 1), u), v), w);
    }

    static float Fbm(Vector3 p, int octaves)
    {
        float sum = 0f, amp = 0.5f;
        for (int i = 0; i < octaves; i++) { sum += Noise(p) * amp; p = p * 2.03f + new Vector3(17.1f, 9.2f, 3.7f); amp *= 0.5f; }
        return sum;
    }

    static float Hash(Vector3 p)
    {
        float h = Mathf.Sin(Vector3.Dot(p, new Vector3(127.1f, 311.7f, 74.7f))) * 43758.5453f;
        return h - Mathf.Floor(h);
    }
}
#endif
