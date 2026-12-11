// First Ave: Christmas, log lodge: the land around it. Part of the "Log lodge" step (HolidayLodge.cs).
//
// 1. PatchGround: snowy ground (with a collider) wherever the old house's ground, basement and
//    sealer pieces left a hole, found by casting down over a 1 m grid around the lodge.
// 2. ReplaceBackdrop: the town around First Ave goes. Houses, cars, street lights and fences
//    outside the play area are removed; every flower bed, hedge and leafy tree is removed and its
//    spot remembered.
// 3. PlantForest (after the lodge is built): evergreens where the trees and hedges stood (some
//    with Christmas lights and a star), a dense pine forest all around the play area, and a ring
//    of snowy mountains on the horizon. Trees outside the play area are merged into a few meshes.
// 4. FloatCheck: lists anything left hanging in the air; leftovers that aren't ours are removed.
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
    // play area (the level's bounds)
    const float PX0 = -22f, PX1 = 90f, PZ0 = -56f, PZ1 = 50f;

    static bool InPlay(Vector3 p, float margin)
    {
        return p.x > PX0 - margin && p.x < PX1 + margin && p.z > PZ0 - margin && p.z < PZ1 + margin;
    }

    // places where nothing may grow: spawn, vehicles, rescue and win zones
    static readonly Vector3[] KeepOpen =
    {
        new Vector3(-15f, 6f, 6.5f), new Vector3(0.5f, 1f, -24.5f), new Vector3(1.8f, 1f, -39f), new Vector3(66f, 1f, -36f), new Vector3(76f, 1f, -36f),
        new Vector3(-12.3f, 1f, -19f), new Vector3(62.8f, 1f, -7.1f), new Vector3(-4f, 3.3f, -33f), new Vector3(74f, 3.3f, -28f),
    };

    struct TreeSpot { public Vector3 p; public float h; public bool hedge; }
    static readonly List<TreeSpot> treeSpots = new List<TreeSpot>();

    // ------------------------------------------------------------------ ground

    // the old house's basement floor was only ~1 m below the yard; outside its footprint the
    // survey's slope is a rougher guess, so allow more
    static float LowTol(float x) { return x > 53f || x < -1f ? 3f : 0.7f; }

    // ground far outside, ignoring the level's invisible walls
    static float FarGround(float x, float z)
    {
        foreach (var h in Physics.RaycastAll(new Vector3(x, 120f, z), Vector3.down, 300f, ~0, QueryTriggerInteraction.Ignore).OrderBy(r => r.distance))
        {
            string root = h.transform.root.name;
            if (root == "Level Bounds" || root == "Invisible Wall" || (wing != null && h.transform.IsChildOf(wing))) continue;
            if (h.point.y > 40f) continue;
            return h.point.y;
        }
        return SlopeY(x, z);
    }

    static float GroundAt(float x, float z, out bool found)
    {
        float s = SlopeY(x, z);
        found = false;
        foreach (var h in Physics.RaycastAll(new Vector3(x, 60f, z), Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore).OrderBy(r => r.distance))
        {
            if (wing != null && h.transform.IsChildOf(wing)) continue;
            if (h.point.y > s + 1.5f) continue;          // tree tops, fences, cars
            if (h.point.y < s - LowTol(x)) break;        // a basement floor: a hole
            found = true;
            return h.point.y;
        }
        return s;
    }

    static bool RenderedAt(float x, float z)
    {
        float s = SlopeY(x, z);
        foreach (var h in Physics.RaycastAll(new Vector3(x, 60f, z), Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore).OrderBy(r => r.distance))
        {
            if (wing != null && h.transform.IsChildOf(wing)) continue;
            if (h.point.y > s + 1.5f) continue;
            if (h.point.y < s - LowTol(x)) return false;
            // the ground there must be drawn: a renderer on the collider, or one beside it covering the spot
            var r = h.collider.GetComponent<Renderer>();
            if (r != null && r.enabled && r.gameObject.activeInHierarchy) return true;
            var par = h.collider.transform.parent;
            if (par != null)
                foreach (var o in par.GetComponentsInChildren<Renderer>())
                {
                    var b = o.bounds;
                    if (o.enabled && x >= b.min.x && x <= b.max.x && z >= b.min.z && z <= b.max.z && Mathf.Abs(b.max.y - h.point.y) < 0.6f) return true;
                }
            return false;
        }
        return false;
    }

    static void PatchGround()
    {
        const float gx0 = -4f, gx1 = 88f, gz0 = -30f, gz1 = 36f;
        int nx = (int)(gx1 - gx0), nz = (int)(gz1 - gz0);
        var need = new bool[nx, nz];
        int holes = 0;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float x = gx0 + i + 0.5f, z = gz0 + j + 0.5f;
                if (x > X0 + 0.3f && x < X1 - 0.3f && z > Z0 + 0.3f && z < Z1 - 0.3f) continue;   // under the foundation
                if (!RenderedAt(x, z)) { need[i, j] = true; holes++; }
            }
        // one cell of overlap onto the real ground hides the seams
        var grow = (bool[,])need.Clone();
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
                if (need[i, j])
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                        {
                            int a = i + di, b = j + dj;
                            if (a < 0 || b < 0 || a >= nx || b >= nz) continue;
                            float x = gx0 + a + 0.5f, z = gz0 + b + 0.5f;
                            if (x > X0 + 0.3f && x < X1 - 0.3f && z > Z0 + 0.3f && z < Z1 - 0.3f) continue;
                            grow[a, b] = true;
                        }
        var heights = new Dictionary<long, float>();
        System.Func<int, int, float> H = (i, j) =>
        {
            long k = i * 100000L + j;
            float y;
            if (heights.TryGetValue(k, out y)) return y;
            bool found;
            y = GroundAt(gx0 + i, gz0 + j, out found) + 0.05f;
            heights[k] = y;
            return y;
        };
        var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
        int cells = 0;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                if (!grow[i, j]) continue;
                int b = v.Count;
                v.Add(new Vector3(gx0 + i, H(i, j), gz0 + j));
                v.Add(new Vector3(gx0 + i, H(i, j + 1), gz0 + j + 1));
                v.Add(new Vector3(gx0 + i + 1, H(i + 1, j + 1), gz0 + j + 1));
                v.Add(new Vector3(gx0 + i + 1, H(i + 1, j), gz0 + j));
                for (int k = 0; k < 4; k++) uv.Add(new Vector2(v[b + k].x / 4f, v[b + k].z / 4f));
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                cells++;
            }
        if (cells == 0) { Log("Ground: no holes around the lodge."); return; }
        var mesh = new Mesh { name = "GroundPatch" };
        if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        SaveMesh(mesh, "Holiday_Lodge_GroundPatch");
        var go = MeshObject("GroundPatch", wing, mesh, snowMat);
        go.layer = terrainLayer;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        if (wallProps != null) EditorUtility.CopySerialized(wallProps, go.AddComponent<MaterialProperties>());
        Log("Ground: " + holes + " m2 of holes where the old house stood, covered with " + cells + " m2 of snowy ground.");
    }

    // ------------------------------------------------------------------ backdrop

    static void ReplaceBackdrop(Scene scene)
    {
        treeSpots.Clear();
        var groups = new List<Transform>();
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == "//Bake Originals//")
                foreach (Transform c in r.transform) if (c.name.StartsWith("Yard") || c.name.StartsWith("BG")) groups.Add(c);

        int trees = 0, hedges = 0, flowers = 0, town = 0, cars = 0;
        var big = new List<string>();
        System.Func<Transform, Bounds?> boundsOf = t =>
        {
            var rs = t.GetComponentsInChildren<Renderer>(true).Where(x => !(x is ParticleSystemRenderer)).Select(x => x.bounds)
                      .Concat(t.GetComponentsInChildren<Collider>(true).Select(x => x.bounds)).ToList();
            if (rs.Count == 0) return null;
            Bounds b = rs[0]; foreach (var x in rs) b.Encapsulate(x);
            return b;
        };
        foreach (var g in groups)
        {
            var stack = new Stack<Transform>();
            foreach (Transform c in g) stack.Push(c);
            while (stack.Count > 0)
            {
                var t = stack.Pop();
                if (t == null) continue;
                var bb = boundsOf(t);
                if (bb == null) continue;
                Bounds b = bb.Value;
                string nm = t.name.ToLowerInvariant();
                bool tree = nm.Contains("tree"), hedge = nm.Contains("shrub") || nm.Contains("bush") || nm.Contains("hedge"), flower = nm.Contains("flower");
                bool car = nm.StartsWith("car") || nm.Contains(" car") || nm.Contains("truck") || nm.Contains("van_"), lamp = nm.Contains("street light") || nm.Contains("streetlight") || nm.Contains("lamp");
                if (tree || hedge || flower)
                {
                    // one spot per small piece; a combined group gives one per child piece
                    var pieces = new List<Bounds>();
                    if (b.size.x < 16f && b.size.z < 16f) pieces.Add(b);
                    else
                        foreach (var c in t.GetComponentsInChildren<Transform>(true))
                        {
                            if (c == t) continue;
                            var cb = c.GetComponent<Renderer>() != null ? c.GetComponent<Renderer>().bounds : (c.GetComponent<Collider>() != null ? c.GetComponent<Collider>().bounds : (Bounds?)null);
                            if (cb != null && cb.Value.size.x < 16f && cb.Value.size.z < 16f) pieces.Add(cb.Value);
                        }
                    foreach (var p in pieces)
                    {
                        if (flower)
                        {
                            // planters become a row of young pines, every 5 m along their length
                            bool alongX = p.size.x >= p.size.z;
                            float len = alongX ? p.size.x : p.size.z;
                            int n = Mathf.Max(1, Mathf.RoundToInt(len / 5f));
                            for (int k = 0; k < n; k++)
                            {
                                float f = (k + 0.5f) / n - 0.5f;
                                var at = new Vector3(p.center.x + (alongX ? f * len : 0f), p.min.y, p.center.z + (alongX ? 0f : f * len));
                                treeSpots.Add(new TreeSpot { p = at, h = 4.5f, hedge = true });
                            }
                        }
                        else treeSpots.Add(new TreeSpot { p = new Vector3(p.center.x, p.min.y, p.center.z), h = Mathf.Max(p.size.y, 4f), hedge = hedge });
                    }
                    if (tree) trees += pieces.Count; else if (hedge) hedges += pieces.Count; else flowers += pieces.Count;
                    Object.DestroyImmediate(t.gameObject);
                    continue;
                }
                if (car || lamp)
                {
                    if (b.size.x < 16f && b.size.z < 16f) { Object.DestroyImmediate(t.gameObject); cars++; continue; }
                }
                bool outside = !InPlay(b.center, 2f);
                bool groundish = new[] { "ground", "road", "street", "terrain", "grass", "sidewalk", "path", "floor", "curb" }.Any(w => nm.Contains(w));
                bool building = new[] { "house", "building", "roof", "wall", "window", "chimney", "garage", "porch", "door", "stair", "balcony", "awning", "shop", "store" }.Any(w => nm.Contains(w));
                if (!groundish && (building || (outside && b.size.y > 1.2f)) && !(InPlay(b.center, -5f) && b.size.x < 16f && b.size.z < 16f))
                {
                    // town houses (some are 50-70 m meshes) and anything tall outside the fence
                    Object.DestroyImmediate(t.gameObject); town++; continue;
                }
                if (b.size.x < 60f && b.size.z < 60f)
                {
                    if (outside && b.size.y > 1.2f) { Object.DestroyImmediate(t.gameObject); town++; continue; }
                    foreach (Transform c in t) stack.Push(c);
                    continue;
                }
                if (t.childCount > 0) { foreach (Transform c in t) stack.Push(c); continue; }
                if (outside || b.size.y > 3f) big.Add(t.name + " " + b.size.ToString("0"));
            }
        }
        Log("Backdrop: removed " + town + " town buildings/fences outside the play area, " + cars + " cars and street lights, " +
            trees + " leafy trees, " + hedges + " hedges and " + flowers + " flower beds (" + treeSpots.Count + " spots kept for evergreens).");
        if (big.Count > 0) Log("  large backdrop pieces kept (combined meshes): " + string.Join(", ", big.Take(12).ToArray()));
    }

    // ------------------------------------------------------------------ forest

    static readonly List<Matrix4x4>[] bulbs = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };

    static Mesh FarPineMesh(bool snow)
    {
        return SaveMeshOnce(snow ? "Holiday_Lodge_FarPineSnow" : "Holiday_Lodge_FarPine", () =>
        {
            var t = new List<Vector3>();
            if (!snow) MeshKit.AddFacetedFrustum(t, Vector3.zero, 0.07f, 0.05f, 0.2f, 5, false);
            float[] ys = { 0.14f, 0.42f, 0.66f }, rs = { 0.4f, 0.3f, 0.19f }, hs = { 0.38f, 0.32f, 0.3f };
            for (int i = 0; i < 3; i++)
                if (snow) MeshKit.AddPineTier(t, ys[i] + 0.06f, rs[i] * 0.7f, hs[i] * 0.62f, 6, 0.62f, 0.02f, i * 0.5f + 0.25f);
                else MeshKit.AddPineTier(t, ys[i], rs[i], hs[i], 6, 0.62f, 0.03f, i * 0.5f);
            return MeshKit.Faceted(snow ? "FarPineSnow" : "FarPine", t);
        });
    }

    static bool Clear(Vector3 p, float r)
    {
        if (Footprints.Any(f => { var g = f; g.Expand(new Vector3(r * 2f, 0f, r * 2f)); return g.Contains(new Vector3(p.x, g.center.y, p.z)); })) return false;
        if (KeepOpen.Any(k => new Vector2(k.x - p.x, k.z - p.z).magnitude < 8f)) return false;
        foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 3f, r, ~0, QueryTriggerInteraction.Ignore))
            if (c.transform.IsChildOf(wing) && c.name != "GroundPatch") return false;
        return true;
    }

    static void DecoratePine(Vector3 at, float height, int seed)
    {
        // a spiral of coloured bulbs over the tiers, and a gold star on top
        int n = Mathf.RoundToInt(18 + height * 2f);
        float turns = 4.5f, s = Mathf.Clamp(height / 7f, 0.7f, 1.4f);
        for (int k = 0; k < n; k++)
        {
            float f = (k + 0.5f) / n;
            float y = 0.12f + 0.66f * f;
            float r = Mathf.Lerp(0.43f, 0.12f, f) * 0.92f;
            float a = (f * turns + seed * 0.13f) * Mathf.PI * 2f;
            var p = at + new Vector3(Mathf.Cos(a) * r * height, y * height, Mathf.Sin(a) * r * height);
            bulbs[(k + seed) % 4].Add(Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * s));
        }
        var star = MeshObject("PineStar", wing, SaveMeshOnce("Holiday_Lodge_PineStar", () => MeshKit.ChunkyStar("PineStar", 0.45f, 0.2f, 0.16f)), Mat("Gold", Gold, Look.Glow), false);
        star.transform.position = at + Vector3.up * (height * 0.86f + 0.3f);
        star.transform.localScale = Vector3.one * s;
    }

    static void PlantForest(Scene scene)
    {
        var rng = new System.Random(2512);
        System.Func<float> R = () => (float)rng.NextDouble();
        int yard = 0, lit = 0;
        var far = new List<KeyValuePair<Mesh, Matrix4x4>>();
        var farSnow = new List<KeyValuePair<Mesh, Matrix4x4>>();
        System.Action<Vector3, float, float> farTree = (p, h, yaw) =>
        {
            var m = Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * h);
            far.Add(new KeyValuePair<Mesh, Matrix4x4>(FarPineMesh(false), m));
            farSnow.Add(new KeyValuePair<Mesh, Matrix4x4>(FarPineMesh(true), m));
        };
        var placed = new List<Vector3>();

        // 1. evergreens where the town's trees, hedges and planters stood
        foreach (var s in treeSpots.OrderBy(x => x.p.x * 7.13f + x.p.z))
        {
            if (placed.Any(q => new Vector2(q.x - s.p.x, q.z - s.p.z).magnitude < (s.hedge ? 3.2f : 4.5f))) continue;
            if (InPlay(s.p, -1f))
            {
                if (!Clear(s.p, s.hedge ? 1.2f : 1.6f)) continue;
                float h = s.hedge ? 4.5f + R() * 2.5f : Mathf.Clamp(s.h * 1.05f, 6.5f, 11f) + R() * 1.5f;
                var at = new Vector3(s.p.x, GroundY(s.p.x, s.p.z, s.p.y), s.p.z);
                SnowPine(at, h, R() * 360f);
                if (yard % 4 == 1) { DecoratePine(at, h, yard); lit++; }
                placed.Add(at); yard++;
            }
        }

        // 2. a forest all round the play area, thinning into the distance
        int forest = 0;
        // spaced out: one tree per ~11 m cell, thinning with distance, nothing past 90 m (lost in the haze)
        for (float x = PX0 - 90f; x <= PX1 + 90f; x += 11f)
            for (float z = PZ0 - 90f; z <= PZ1 + 90f; z += 11f)
            {
                var p = new Vector3(x + (R() - 0.5f) * 7f, 0f, z + (R() - 0.5f) * 7f);
                if (InPlay(p, 4f)) continue;
                float dx = Mathf.Max(PX0 - p.x, p.x - PX1, 0f), dz = Mathf.Max(PZ0 - p.z, p.z - PZ1, 0f);
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > 90f || R() < Mathf.Lerp(0.08f, 0.35f, d / 90f)) continue;
                if (placed.Any(q => new Vector2(q.x - p.x, q.z - p.z).magnitude < 7f)) continue;
                float y = FarGround(p.x, p.z);
                farTree(new Vector3(p.x, y - 0.2f, p.z), 11f + R() * 9f, R() * 360f);
                placed.Add(p);
                forest++;
            }

        // merge the forest into chunks of ~60k vertices
        var pineMat = Mat("Pine", Pine, Look.Toon);
        int chunks = 0;
        System.Action<List<KeyValuePair<Mesh, Matrix4x4>>, Material, string> merge = (list, mat, nm) =>
        {
            int per = Mathf.Max(1, 60000 / Mathf.Max(1, list.Count > 0 ? list[0].Key.vertexCount : 1));
            for (int i = 0; i < list.Count; i += per)
            {
                var part = list.Skip(i).Take(per).ToList();
                var mesh = SaveMesh(MeshKit.Combine(nm, part), "Holiday_Lodge_" + nm + "_" + (++chunks));
                MeshObject(nm, wing, mesh, mat, false);
            }
        };
        merge(far, pineMat, "Forest");
        merge(farSnow, snowMat, "ForestSnow");

        // 3. snowy mountains on the horizon
        var rock = new List<Vector3>(); var caps = new List<Vector3>();
        Vector3 c0 = new Vector3((PX0 + PX1) / 2f, 0f, (PZ0 + PZ1) / 2f);
        int peaks = 0;
        for (float a = 0f; a < 360f; a += 13f + R() * 6f)
        {
            float rad = 260f + R() * 110f, br = 70f + R() * 45f, h = 75f + R() * 70f;
            var bp = c0 + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rad, -6f, Mathf.Sin(a * Mathf.Deg2Rad) * rad);
            int sides = 6 + rng.Next(3);
            MeshKit.AddFacetedFrustum(rock, bp, br, br * 0.05f, h, sides, false);
            float cy = h * 0.58f;
            MeshKit.AddFacetedFrustum(caps, bp + Vector3.up * cy, br * (1f - 0.95f * 0.58f) * 1.04f, br * 0.06f, h - cy + 0.6f, sides, false);
            peaks++;
        }
        var rockMesh = SaveMesh(MeshKit.Faceted("Mountains", rock), "Holiday_Lodge_Mountains");
        MeshObject("Mountains", wing, rockMesh, Mat("MountainRock", new Color(0.34f, 0.38f, 0.45f), Look.Toon), false);
        var capMesh = SaveMesh(MeshKit.Faceted("MountainSnow", caps), "Holiday_Lodge_MountainSnow");
        MeshObject("MountainSnow", wing, capMesh, snowMat, false);

        // bulbs on the decorated pines, merged per colour
        var bulbMesh = SaveMeshOnce("Holiday_Lodge_Bulb", () => MeshKit.LowPolyBall("Bulb", 0.13f, 5, 3));
        Color[] cols = { Red, BulbGreen, Gold, Blue };
        string[] names = { "BulbRed", "BulbGreen", "BulbGold", "BulbBlue" };
        for (int i = 0; i < 4; i++)
        {
            if (bulbs[i].Count == 0) continue;
            var mesh = SaveMesh(MeshKit.Combine(names[i], bulbs[i].Select(m => new KeyValuePair<Mesh, Matrix4x4>(bulbMesh, m)).ToList()), "Holiday_Lodge_PineBulbs_" + i);
            MeshObject("PineBulbs", wing, mesh, Mat(names[i], cols[i], Look.Glow), false);
            bulbs[i].Clear();
        }
        Log("Forest: " + yard + " evergreens in the yard (" + lit + " with lights and a star), " + (far.Count) + " pines around the play area in " + chunks + " meshes, " + peaks + " snowy mountains.");
    }

    // ------------------------------------------------------------------ floating check

    static void FloatCheck(Scene scene)
    {
        Physics.SyncTransforms();
        int removed = 0, ours = 0;
        var skipRoots = new HashSet<string> { "Rescue", "Terrain_Standard", "_clouds_Fare", "Mission", "Level Bounds", "FireGameplayManager", "Invisible Wall", "Inventory", "Sealer" };
        string[] ourProps = { "(lodge", "pine", "snowman", "crate", "present", "woodpile", "log", "bench", "sled", "chair", "table" };
        foreach (var root in scene.GetRootGameObjects())
        {
            if (skipRoots.Contains(root.name) || !root.activeInHierarchy) continue;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                if (b.size.x > 30f || b.size.y > 30f || b.size.z > 30f) continue;
                if (!InPlay(b.center, 0f)) continue;
                bool own = wing != null && r.transform.IsChildOf(wing);
                string nm = r.name.ToLowerInvariant();
                if (nm == "pinesnow" || nm.Contains("zone") || nm.Contains("arrow") || nm.Contains("marker") || nm.Contains("rescue") || nm.Contains("win")) continue;
                // only leftovers where the old house stood are removed; elsewhere things may hang on purpose
                if (!own && !(b.center.x > -2f && b.center.x < 56f && b.center.z > -28f && b.center.z < 32f)) continue;
                if (own && !ourProps.Any(w => nm.Contains(w))) continue;
                if (!own && r.transform.root.name == wing.root.name) continue;   // other holiday decor
                var self = r.transform;
                float gap = 99f;
                foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 0.02f, b.center.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                {
                    if (h.transform.IsChildOf(self) || self.IsChildOf(h.transform)) continue;
                    gap = h.distance; break;
                }
                if (gap < (own ? 0.3f : 1.0f)) continue;
                bool touching = Physics.OverlapBox(b.center, b.extents + Vector3.one * 0.1f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Any(c => !c.transform.IsChildOf(self) && !self.IsChildOf(c.transform));
                if (touching) continue;
                if (own) { if (ours++ < 25) Warn("  floating: " + r.name + " at " + b.center.ToString("0.0") + ", " + gap.ToString("0.0") + " m above the floor"); continue; }
                Log("  removed floating leftover " + PathOf(r.transform) + " at " + b.center.ToString("0.0") + " (" + gap.ToString("0.0") + " m up)");
                Object.DestroyImmediate(r.gameObject);
                removed++;
            }
        }
        Log("Floating check: " + removed + " leftovers removed, " + ours + " of our props in the air.");
    }

    // An open doorway (no door) with trim on both faces.
    static void Doorway(string name, Vector3 at, Vector3 wallNormal, List<Opening> openings, float thick, float width = 2.03f, float height = 4.02f)
    {
        bool alongX = Mathf.Abs(wallNormal.x) < 0.5f;
        openings.Add(new Opening(alongX ? at.x : at.z, width, at.y - 0.02f, at.y + height));
        Casing(at, alongX, width, at.y, at.y + height, thick, false);
        blocked.Add(new Bounds(new Vector3(at.x, at.y + 2f, at.z), alongX ? new Vector3(width + 0.3f, 4f, 3.4f) : new Vector3(3.4f, 4f, width + 0.3f)));
    }
}
#endif
