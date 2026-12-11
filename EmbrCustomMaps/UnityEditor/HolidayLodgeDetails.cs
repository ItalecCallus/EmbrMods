// First Ave: Christmas, log lodge: the small things that make rooms feel lived in. Part of the
// "Log lodge" step, run after the furniture (HolidayLodge.cs FurnishLodge).
//
// Everything here is decoration: no colliders except nightstands. Pieces are merged per material
// into a few meshes at the end, so hundreds of small items cost only a handful of draw calls.
//   Stair core: wall handrails with brackets and a garland of lights, stringer boards along the
//     flights, framed pictures and a wall sconce on every landing.
//   Walls: framed pictures, antlers, a dartboard and a kitchen clock, placed by casting at the
//     wall first, so nothing lands on a door, window, shelf or cupboard.
//   Bedrooms: nightstands with lamps and books beside every bed, a blanket over the foot.
//   Bathrooms: towel rails with towels, bath mats.   Kitchen: kettle, canisters, fruit bowl,
//     chopping board.   Fireplace: garland and candles on the mantel, a log basket.
//   Windows: an inside sill with an electric candle in every window.
//   Halls: runner rugs; doormats; coat hooks with coats and boots in the foyer; pantry shelves
//     with jars; office desk lamp, globe and books; wrapping rolls in the gift room; toys in the
//     kids' room; bean bags in the media room; a board game in the loft.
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
    static readonly Dictionary<Material, List<KeyValuePair<Mesh, Matrix4x4>>> deco = new Dictionary<Material, List<KeyValuePair<Mesh, Matrix4x4>>>();
    static readonly List<Bounds> decoPlaced = new List<Bounds>();
    static int detailCount;

    static Mesh UBox { get { return SaveMeshOnce("Holiday_Lodge_UnitBox", () => MeshKit.Box(Vector3.one)); } }
    static Mesh UCyl { get { return SaveMeshOnce("Holiday_Lodge_UnitCyl", () => MeshKit.Cylinder(1f, 1f, 12)); } }
    static Mesh USph { get { return SaveMeshOnce("Holiday_Lodge_UnitSphere", () => MeshKit.Sphere(1f, 10, 7)); } }
    static Mesh UShade { get { return SaveMeshOnce("Holiday_Lodge_UnitShade", () => MeshKit.Frustum(1f, 0.62f, 1f, 14)); } }

    static void D(Mesh m, Matrix4x4 trs, Material mat)
    {
        List<KeyValuePair<Mesh, Matrix4x4>> l;
        if (!deco.TryGetValue(mat, out l)) deco[mat] = l = new List<KeyValuePair<Mesh, Matrix4x4>>();
        l.Add(new KeyValuePair<Mesh, Matrix4x4>(m, trs));
        detailCount++;
    }
    static void DBox(Vector3 c, Quaternion r, Vector3 s, Material m) { D(UBox, Matrix4x4.TRS(c, r, s), m); }
    static void DCyl(Vector3 bottom, float r, float h, Material m) { D(UCyl, Matrix4x4.TRS(bottom, Quaternion.identity, new Vector3(r, h, r)), m); }
    static void DCylBetween(Vector3 a, Vector3 b, float r, Material m)
    {
        var d = b - a;
        if (d.sqrMagnitude < 1e-6f) return;
        D(UCyl, Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d.normalized), new Vector3(r, d.magnitude, r)), m);
    }
    static void DBall(Vector3 c, Vector3 s, Material m) { D(USph, Matrix4x4.TRS(c, Quaternion.identity, s), m); }

    static void FlushDetails()
    {
        int meshes = 0;
        foreach (var kv in deco)
        {
            var list = kv.Value;
            int i = 0;
            while (i < list.Count)
            {
                var part = new List<KeyValuePair<Mesh, Matrix4x4>>();
                int verts = 0;
                while (i < list.Count && verts + list[i].Key.vertexCount < 60000) { verts += list[i].Key.vertexCount; part.Add(list[i]); i++; }
                if (part.Count == 0) { part.Add(list[i]); i++; }
                var mesh = SaveMesh(MeshKit.Combine("Details", part), "Holiday_Lodge_Details_" + (++pieceId));
                MeshObject("Details", wing, mesh, kv.Key, false);
                meshes++;
            }
        }
        deco.Clear();
        FlushBulbs("DetailBulbs");
        Log("Details: " + detailCount + " small pieces in " + meshes + " meshes.");
    }

    static void FlushBulbs(string tag)
    {
        var bulbMesh = SaveMeshOnce("Holiday_Lodge_Bulb", () => MeshKit.LowPolyBall("Bulb", 0.13f, 5, 3));
        Color[] cols = { Red, BulbGreen, Gold, Blue };
        string[] names = { "BulbRed", "BulbGreen", "BulbGold", "BulbBlue" };
        for (int i = 0; i < 4; i++)
        {
            if (bulbs[i].Count == 0) continue;
            var mesh = SaveMesh(MeshKit.Combine(names[i], bulbs[i].Select(m => new KeyValuePair<Mesh, Matrix4x4>(bulbMesh, m)).ToList()), "Holiday_Lodge_" + tag + "_" + i + "_" + (++pieceId));
            MeshObject(tag, wing, mesh, Mat(names[i], cols[i], Look.Glow), false);
            bulbs[i].Clear();
        }
    }

    // ------------------------------------------------------------------ finding walls

    static bool IsWall(Collider c)
    {
        if (c == null || c.isTrigger || wing == null || !c.transform.IsChildOf(wing)) return false;
        var b = c.bounds;
        if (b.size.y < 2.5f || (b.size.x > 0.8f && b.size.z > 0.8f)) return false;
        string n = c.name.ToLowerInvariant();
        return !(n.Contains("chimney") || n.Contains("door") || n.Contains("window") || n.Contains("(lodge") || n.Contains("newel") || n.Contains("casing"));
    }

    // Casts from `from` (at height y) along dir; succeeds only when a plain stretch of wall at least
    // 2*halfW wide and 2*halfH tall faces back, with nothing in front of it.
    static bool WallSpot(Vector3 from, Vector3 dir, float y, float halfW, float halfH, out Vector3 p, out Vector3 n)
    {
        p = n = Vector3.zero;
        var o = new Vector3(from.x, y, from.z);
        RaycastHit h;
        if (!Physics.Raycast(o, dir, out h, 9f, ~0, QueryTriggerInteraction.Ignore) || !IsWall(h.collider)) return false;
        var t = Vector3.Cross(Vector3.up, h.normal).normalized;
        foreach (var off in new[] { t * halfW, -t * halfW, Vector3.up * halfH, -Vector3.up * halfH, t * halfW + Vector3.up * halfH, -t * halfW - Vector3.up * halfH, t * halfW - Vector3.up * halfH, -t * halfW + Vector3.up * halfH })
        {
            RaycastHit h2;
            if (!Physics.Raycast(o + off, dir, out h2, 9f, ~0, QueryTriggerInteraction.Ignore) || !IsWall(h2.collider) || Mathf.Abs(h2.distance - h.distance) > 0.06f) return false;
        }
        var bb = new Bounds(h.point, new Vector3(halfW * 2f, halfH * 2f, halfW * 2f));
        if (decoPlaced.Any(x => x.Intersects(bb))) return false;
        decoPlaced.Add(bb);
        p = h.point; n = h.normal;
        return true;
    }

    // ------------------------------------------------------------------ wall pieces

    static readonly Color[][] ArtPalettes =
    {
        new[] { new Color(0.55f, 0.72f, 0.86f), new Color(0.93f, 0.95f, 0.98f), new Color(0.1f, 0.3f, 0.18f) },   // winter pines
        new[] { new Color(0.12f, 0.15f, 0.3f), new Color(0.85f, 0.88f, 0.95f), new Color(0.95f, 0.8f, 0.35f) },   // night, moon
        new[] { new Color(0.85f, 0.5f, 0.3f), new Color(0.35f, 0.28f, 0.35f), new Color(0.98f, 0.85f, 0.55f) },   // sunset peaks
        new[] { new Color(0.7f, 0.12f, 0.12f), new Color(0.95f, 0.92f, 0.85f), new Color(0.15f, 0.42f, 0.22f) },  // Christmas print
        new[] { new Color(0.55f, 0.65f, 0.5f), new Color(0.85f, 0.82f, 0.7f), new Color(0.3f, 0.22f, 0.15f) },    // cabin sketch
    };

    static void Picture(Vector3 p, Vector3 n, float w, float h, int art)
    {
        var rot = Quaternion.LookRotation(n);
        var pal = ArtPalettes[Mathf.Abs(art) % ArtPalettes.Length];
        var frame = art % 2 == 0 ? woodDark : Mat("FrameGold", new Color(0.72f, 0.56f, 0.25f), Look.Toon);
        DBox(p + n * 0.03f, rot, new Vector3(w + 0.14f, h + 0.14f, 0.06f), frame);
        // sky, ground, and a peak or tree shape in the middle
        DBox(p + n * 0.065f + Vector3.up * h * 0.2f, rot, new Vector3(w, h * 0.6f, 0.012f), Mat("Art_" + ColorUtility.ToHtmlStringRGB(pal[0]), pal[0], Look.Toon));
        DBox(p + n * 0.065f - Vector3.up * h * 0.3f, rot, new Vector3(w, h * 0.4f, 0.012f), Mat("Art_" + ColorUtility.ToHtmlStringRGB(pal[1]), pal[1], Look.Toon));
        var fg = Mat("Art_" + ColorUtility.ToHtmlStringRGB(pal[2]), pal[2], Look.Toon);
        var t = Vector3.Cross(Vector3.up, n).normalized;
        for (int i = 0; i < 3; i++)
        {
            float s = (i == 1 ? 0.34f : 0.22f) * h;
            DBox(p + n * 0.075f + t * (i - 1) * w * 0.28f - Vector3.up * h * (0.12f - s * 0.25f), rot * Quaternion.Euler(0f, 0f, 45f), new Vector3(s, s, 0.01f), fg);
        }
    }

    static void Antlers(Vector3 p, Vector3 n)
    {
        var bone = Mat("Antler", new Color(0.88f, 0.82f, 0.68f), Look.Toon);
        var t = Vector3.Cross(Vector3.up, n).normalized;
        DBox(p + n * 0.04f, Quaternion.LookRotation(n), new Vector3(0.55f, 0.7f, 0.08f), woodDark);
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 a = p + n * 0.12f + t * side * 0.12f, b = a + t * side * 0.45f + Vector3.up * 0.35f + n * 0.1f, c = b + t * side * 0.15f + Vector3.up * 0.45f;
            DCylBetween(a, b, 0.045f, bone); DCylBetween(b, c, 0.035f, bone);
            DCylBetween(Vector3.Lerp(a, b, 0.55f), Vector3.Lerp(a, b, 0.55f) + Vector3.up * 0.35f - t * side * 0.05f, 0.03f, bone);
            DCylBetween(b, b + Vector3.up * 0.3f - t * side * 0.12f, 0.028f, bone);
        }
    }

    static void Dartboard(Vector3 p, Vector3 n)
    {
        float[] r = { 0.5f, 0.42f, 0.3f, 0.18f, 0.06f };
        Color[] c = { new Color(0.08f, 0.08f, 0.08f), new Color(0.75f, 0.1f, 0.1f), new Color(0.92f, 0.88f, 0.75f), new Color(0.15f, 0.45f, 0.2f), new Color(0.75f, 0.1f, 0.1f) };
        for (int i = 0; i < r.Length; i++) DCylBetween(p, p + n * (0.04f + i * 0.008f), r[i], Mat("Dart_" + i, c[i], Look.Toon));
    }

    static void Clock(Vector3 p, Vector3 n)
    {
        DCylBetween(p, p + n * 0.06f, 0.42f, woodDark);
        DCylBetween(p, p + n * 0.07f, 0.36f, Mat("ClockFace", new Color(0.95f, 0.92f, 0.84f), Look.Toon));
        var rot = Quaternion.LookRotation(n);
        var black = Mat("Hob", new Color(0.08f, 0.08f, 0.09f), Look.Toon);
        DBox(p + n * 0.08f + Vector3.up * 0.1f, rot, new Vector3(0.03f, 0.22f, 0.01f), black);
        DBox(p + n * 0.08f + Vector3.Cross(Vector3.up, n).normalized * 0.12f, rot * Quaternion.Euler(0f, 0f, 70f), new Vector3(0.03f, 0.26f, 0.01f), black);
    }

    static void TryPicture(float x, float z, Vector3 dir, float floor, int art, float w = 1.3f, float h = 1.0f)
    {
        Vector3 p, n;
        if (WallSpot(new Vector3(x, 0f, z), dir, floor + 2.9f, w / 2f + 0.1f, h / 2f + 0.1f, out p, out n)) Picture(p, n, w, h, art);
    }

    static void Garland(Vector3 a, Vector3 b, float sag, int seed)
    {
        var green = Mat("Garland", new Color(0.09f, 0.32f, 0.14f), Look.Toon);
        int n = Mathf.Max(2, Mathf.RoundToInt((b - a).magnitude / 0.2f));
        for (int i = 0; i <= n; i++)
        {
            float f = i / (float)n;
            var p = Vector3.Lerp(a, b, f) - Vector3.up * sag * 4f * f * (1f - f);
            DBall(p, new Vector3(0.12f, 0.1f, 0.12f), green);
            if (((i + seed) % 3 + 3) % 3 == 0) bulbs[((i / 3 + seed) % 4 + 4) % 4].Add(Matrix4x4.TRS(p - Vector3.up * 0.1f, Quaternion.identity, Vector3.one * 0.6f));
        }
    }

    static Transform Placed(string label)
    {
        foreach (Transform t in wing) if (t.name.EndsWith("(Lodge " + label + ")")) return t;
        return null;
    }

    static Bounds PieceBounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToList();
        if (rs.Count == 0) return new Bounds(t.position, Vector3.zero);
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // the working surface of a desk: the lowest top found by casting down over it (skips hutches)
    static Vector3 DeskTop(Transform desk, Bounds b)
    {
        float best = float.MaxValue; Vector3 at = new Vector3(b.center.x, b.max.y, b.center.z);
        for (int i = 1; i < 6; i++)
            for (int j = 1; j < 6; j++)
            {
                var o = new Vector3(Mathf.Lerp(b.min.x, b.max.x, i / 6f), b.max.y + 0.3f, Mathf.Lerp(b.min.z, b.max.z, j / 6f));
                foreach (var h in Physics.RaycastAll(o, Vector3.down, b.size.y + 0.6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                {
                    if (!h.transform.IsChildOf(desk)) break;
                    if (h.point.y > b.min.y + 0.6f && h.point.y < best) { best = h.point.y; at = new Vector3(b.center.x, h.point.y, b.center.z); }
                    break;
                }
            }
        return at;
    }

    // ------------------------------------------------------------------ the pass

    static void DetailPass()
    {
        Physics.SyncTransforms();
        deco.Clear(); decoPlaced.Clear(); detailCount = 0;
        foreach (var l in bulbs) l.Clear();
        float pf = PART / 2f;
        var cream = Mat("Candle", new Color(0.96f, 0.92f, 0.82f), Look.Toon);
        var flame = Mat("Flame", new Color(1f, 0.75f, 0.35f), Look.Glow);
        var brass = Mat("Brass", new Color(0.78f, 0.6f, 0.28f), Look.Toon);
        var shadeM = Mat("LampShade", new Color(1f, 0.86f, 0.62f), Look.Glow);
        int pictures = 0;
        bool P = HasPropLibrary;   // props from the library replace the home-made nightstands, towels and kitchen bits

        // ---------- stair core: rails, garland, stringers, landing pictures and sconces
        var core = new[] { F0, F1, F2, F3 };
        for (int f = 0; f < 3; f++)
        {
            float y0 = core[f], y1 = core[f + 1], ym = (y0 + y1) / 2f, rh = 1.75f;
            Vector3 wA = new Vector3(CX0 + pf + 0.14f, y0 + rh, CZ0 + 0.3f), wB = new Vector3(CX0 + pf + 0.14f, ym + rh, LANDZ);
            Vector3 eA = new Vector3(CX1 - pf - 0.14f, ym + rh, LANDZ), eB = new Vector3(CX1 - pf - 0.14f, y1 + rh, CZ0 + 0.3f);
            Vector3 nA = new Vector3(CX0 + 0.3f, ym + rh, CZN - pf - 0.14f), nB = new Vector3(CX1 - 0.3f, ym + rh, CZN - pf - 0.14f);
            foreach (var seg in new[] { new[] { wA, wB, Vector3.left }, new[] { eA, eB, Vector3.right }, new[] { nA, nB, Vector3.forward } })
            {
                DCylBetween(seg[0], seg[1], 0.05f, woodDark);
                for (int k = 0; k < 3; k++)
                {
                    var q = Vector3.Lerp(seg[0], seg[1], 0.15f + k * 0.35f);
                    DBox(q + seg[2] * 0.08f - Vector3.up * 0.05f, Quaternion.LookRotation(seg[2]), new Vector3(0.05f, 0.1f, 0.16f), brass);
                }
                Garland(seg[0] - Vector3.up * 0.06f, seg[1] - Vector3.up * 0.06f, 0.12f, f + 2 + (int)seg[2].x * 2);
            }
            // stringer boards where the treads meet the walls
            foreach (var s in new[] { new[] { new Vector3(CX0 + pf + 0.04f, y0, CZ0), new Vector3(CX0 + pf + 0.04f, ym, LANDZ) }, new[] { new Vector3(CX1 - pf - 0.04f, ym, LANDZ), new Vector3(CX1 - pf - 0.04f, y1, CZ0) } })
            {
                var d = s[1] - s[0];
                DBox((s[0] + s[1]) / 2f + Vector3.up * 0.22f, Quaternion.LookRotation(d.normalized), new Vector3(0.06f, 0.4f, d.magnitude), woodDark);
            }
            // two pictures on the landing wall and a sconce on the side wall
            foreach (float x in new[] { 39.2f, 41.4f })
            {
                Vector3 p, n;
                if (WallSpot(new Vector3(x, 0f, 17.2f), Vector3.forward, ym + 2.9f, 0.5f, 0.55f, out p, out n)) { Picture(p, n, 0.8f, 0.95f, f * 2 + (x < 40f ? 0 : 1)); pictures++; }
            }
            {
                var sp = new Vector3(CX0 + pf + 0.02f, ym + 3.0f, 17.6f);
                DBox(sp + Vector3.right * 0.03f, Quaternion.identity, new Vector3(0.05f, 0.4f, 0.22f), brass);
                D(UShade, Matrix4x4.TRS(sp + Vector3.right * 0.2f - Vector3.up * 0.1f, Quaternion.identity, new Vector3(0.16f, 0.24f, 0.16f)), shadeM);
                var lg = new GameObject("StairSconce"); lg.transform.SetParent(wing, false); lg.transform.position = sp + Vector3.right * 0.6f;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.74f, 0.48f); l.range = 6f; l.intensity = 0.9f; l.shadows = LightShadows.None;
            }
        }

        // ---------- pictures, antlers, dartboard, clock on plain walls
        int art = 0;
        System.Action<float, float, Vector3, float> pic = (x, z, d, fl) => { Vector3 p, n; if (WallSpot(new Vector3(x, 0f, z), d, fl + 2.9f, 0.75f, 0.6f, out p, out n)) { Picture(p, n, 1.3f, 1.0f, art++); pictures++; } };
        // main floor
        pic(15f, 3.6f, Vector3.right, F0); pic(15f, 10.6f, Vector3.right, F0);           // foyer, either side of the archway
        pic(20f, 3.2f, Vector3.left, F0);                                                   // great room by the arch
        pic(41f, 1.5f, Vector3.left, F0); pic(14f, 18.8f, Vector3.left, F0);                // games room, powder room
        { Vector3 p, n; if (WallSpot(new Vector3(28f, 0f, 19.5f), Vector3.right, F0 + 3.3f, 0.5f, 0.5f, out p, out n)) Clock(p, n); }
        { Vector3 p, n; if (WallSpot(new Vector3(43.5f, 0f, 2.6f), Vector3.right, F0 + 2.9f, 0.55f, 0.55f, out p, out n)) Dartboard(p, n); }
        { Vector3 p, n; if (WallSpot(new Vector3(14f, 0f, -1f), Vector3.right, F0 + 3.4f, 0.5f, 0.6f, out p, out n) ||
                            WallSpot(new Vector3(14f, 0f, 0f), Vector3.back, F0 + 3.4f, 0.5f, 0.6f, out p, out n)) Antlers(p, n); }
        // second floor: gallery wall, rooms
        foreach (float x in new[] { 17.3f, 26f, 33f }) pic(x, 10f, Vector3.forward, F1);
        pic(16f, 2.6f, Vector3.right, F1); pic(41f, 2f, Vector3.left, F1); pic(21f, 15.6f, Vector3.left, F1);
        // third floor corridor, both walls, between the doors; office antlers
        foreach (float x in new[] { 12.6f, 20f, 26.6f, 38.4f, 44.3f }) pic(x, 10f, Vector3.back, F2);
        foreach (float x in new[] { 19f, 27.6f, 35.6f }) pic(x, 10f, Vector3.forward, F2);
        { Vector3 p, n; if (WallSpot(new Vector3(35f, 0f, 3.6f), Vector3.left, F2 + 3.2f, 0.5f, 0.6f, out p, out n)) Antlers(p, n); }
        pic(35f, 3f, Vector3.right, F2); pic(30f, 19f, Vector3.forward, F2);
        // loft
        foreach (float x in new[] { 18f, 30f, 36f }) pic(x, 6f, Vector3.back, F3);
        foreach (float x in new[] { 22f, 34f }) pic(x, 12f, Vector3.forward, F3);

        // ---------- bedrooms: picture over the bed, nightstands with lamps and books, blanket on the foot
        int stands = 0, blankets = 0;
        var blanketCols = new[] { new Color(0.62f, 0.1f, 0.12f), new Color(0.15f, 0.38f, 0.24f), new Color(0.78f, 0.7f, 0.55f) };
        int bi = 0;
        foreach (var label in new[] { "Primary bed", "Bed 2", "Kids bed 1", "Kids bed 2", "Guest A bed", "Guest B bed", "Guest C bed", "Kids bunk", "Dorm bunk" })
        {
            var bt = Placed(label);
            if (bt == null) continue;
            var b = PieceBounds(bt);
            float floor = b.min.y;
            // the head wall is the nearest wall to the bed's centre
            Vector3 head = Vector3.zero; float best = 99f; RaycastHit hw = new RaycastHit();
            foreach (var d in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, floor + 3.2f, b.center.z), d, 6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
                {
                    if (h.transform.IsChildOf(bt)) continue;
                    if (IsWall(h.collider) && h.distance < best) { best = h.distance; head = d; hw = h; }
                    break;
                }
            if (best > 5f) continue;
            Vector3 n = -head, t = Vector3.Cross(Vector3.up, n).normalized;
            float halfT = Mathf.Abs(t.x) * b.extents.x + Mathf.Abs(t.z) * b.extents.z;
            float halfN = Mathf.Abs(n.x) * b.extents.x + Mathf.Abs(n.z) * b.extents.z;
            var wallP = new Vector3(hw.point.x, floor, hw.point.z);
            { Vector3 p, nn; if (WallSpot(new Vector3(b.center.x, 0f, b.center.z), head, floor + 3.6f, 0.85f, 0.5f, out p, out nn)) { Picture(p, nn, 1.5f, 0.85f, art++); pictures++; } }
            if (!P) foreach (float side in new[] { -1f, 1f })
            {
                var c = wallP + n * 0.5f + t * side * (halfT + 0.55f) + Vector3.up * 0.55f;
                var size = new Vector3(0.9f, 1.1f, 0.85f);
                var bb = new Bounds(c, size * 0.95f);
                if (blocked.Any(x => x.Intersects(bb) && !(x.Intersects(b) && x.size.x < b.size.x + 0.5f))) continue;
                if (Physics.OverlapBox(c, size * 0.47f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any()) continue;
                BoxPiece("Nightstand", c, Quaternion.LookRotation(n), new Vector3(0.9f, 1.1f, 0.85f), nn => 0, new[] { woodDark }, false, 0);
                blocked.Add(bb);
                float top = c.y + 0.55f;
                DCyl(new Vector3(c.x, top, c.z) - t * side * 0.15f, 0.09f, 0.45f, brass);
                D(UShade, Matrix4x4.TRS(new Vector3(c.x, top + 0.4f, c.z) - t * side * 0.15f, Quaternion.identity, new Vector3(0.3f, 0.32f, 0.3f)), shadeM);
                for (int k = 0; k < 2; k++)
                    DBox(new Vector3(c.x, top + 0.04f + k * 0.07f, c.z) + t * side * 0.22f + n * 0.05f, Quaternion.LookRotation(n) * Quaternion.Euler(0f, k * 12f, 0f), new Vector3(0.3f, 0.06f, 0.42f),
                         Mat("Book_" + k, k == 0 ? new Color(0.55f, 0.12f, 0.12f) : new Color(0.15f, 0.3f, 0.5f), Look.Toon));
                stands++;
            }
            // blanket over the foot of the bed, draped down the end
            RaycastHit mh;
            var footP = new Vector3(b.center.x, 0f, b.center.z) + n * (halfN * 0.62f);
            if (!P && Physics.Raycast(new Vector3(footP.x, b.max.y + 0.5f, footP.z), Vector3.down, out mh, b.size.y + 1f, ~0, QueryTriggerInteraction.Ignore) && mh.transform.IsChildOf(bt))
            {
                var bc = Mat("Blanket_" + bi % 3, blanketCols[bi % 3], Look.Toon);
                var rot = Quaternion.LookRotation(n);
                DBox(new Vector3(footP.x, mh.point.y + 0.04f, footP.z), rot, new Vector3(halfT * 2f + 0.08f, 0.07f, halfN * 0.55f), bc);
                var endP = new Vector3(b.center.x, 0f, b.center.z) + n * (halfN + 0.03f);
                DBox(new Vector3(endP.x, mh.point.y - 0.25f, endP.z), rot, new Vector3(halfT * 2f + 0.08f, 0.6f, 0.06f), bc);
                // a stripe
                DBox(new Vector3(footP.x, mh.point.y + 0.08f, footP.z) + n * 0.25f, rot, new Vector3(halfT * 2f + 0.1f, 0.02f, 0.14f), Mat("BlanketStripe", new Color(0.93f, 0.9f, 0.82f), Look.Toon));
                blankets++; bi++;
            }
        }

        // ---------- bathrooms: towel rails, bath mats
        var towelCols = new[] { new Color(0.93f, 0.93f, 0.9f), new Color(0.62f, 0.12f, 0.14f), new Color(0.2f, 0.42f, 0.3f), new Color(0.82f, 0.74f, 0.6f) };
        int towels = 0;
        if (!P) foreach (var room in new[] { new Vector4(14f, F0, 18.8f, 0), new Vector4(14.5f, F1, 17.5f, 1), new Vector4(34f, F1, 19.3f, 2), new Vector4(23f, F2, 15.5f, 3) })
        {
            foreach (var d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Vector3 p, n;
                if (!WallSpot(new Vector3(room.x, 0f, room.z), d, room.y + 2.2f, 0.55f, 0.6f, out p, out n)) continue;
                var t = Vector3.Cross(Vector3.up, n).normalized;
                DCylBetween(p + n * 0.1f - t * 0.5f + Vector3.up * 0.3f, p + n * 0.1f + t * 0.5f + Vector3.up * 0.3f, 0.025f, Mat("Chrome", new Color(0.78f, 0.8f, 0.83f), Look.Toon));
                DBox(p + n * 0.12f - Vector3.up * 0.15f, Quaternion.LookRotation(n), new Vector3(0.7f, 0.95f, 0.07f), Mat("Towel_" + (int)room.w, towelCols[(int)room.w], Look.Toon));
                towels++;
                break;
            }
        }
        Rug(new Vector3(14.6f, F1, iN - 2.2f), new Vector2(1.8f, 0.9f), new Color(0.85f, 0.85f, 0.82f));
        Rug(new Vector3(34.6f, F1, 18.5f), new Vector2(1.8f, 0.9f), new Color(0.6f, 0.15f, 0.15f));
        Rug(new Vector3(23f, F2, iN - 2.2f), new Vector2(1.8f, 0.9f), new Color(0.2f, 0.42f, 0.3f));

        // ---------- halls and entries
        Rug(new Vector3(24f, F1, 10f), new Vector2(24f, 1.3f), new Color(0.55f, 0.08f, 0.1f));          // gallery runner
        Rug(new Vector3(24.5f, F2, 10f), new Vector2(27f, 1.3f), new Color(0.15f, 0.32f, 0.22f));        // corridor runner
        Rug(new Vector3(11.4f, F0, 7f), new Vector2(1.2f, 2.6f), new Color(0.35f, 0.24f, 0.15f));        // front doormat
        Rug(new Vector3(28f, F0, iS + 0.8f), new Vector2(2.4f, 1.1f), new Color(0.35f, 0.24f, 0.15f));   // deck doormat
        // coat hooks with coats and boots by the coat closet
        {
            Vector3 p, n;
            if (WallSpot(new Vector3(16.6f, 0f, 8.5f), Vector3.forward, F0 + 2.7f, 0.8f, 0.3f, out p, out n))
            {
                var t = Vector3.Cross(Vector3.up, n).normalized;
                DBox(p + n * 0.03f, Quaternion.LookRotation(n), new Vector3(1.5f, 0.16f, 0.05f), woodDark);
                Color[] coats = { new Color(0.6f, 0.12f, 0.12f), new Color(0.2f, 0.3f, 0.45f), new Color(0.35f, 0.38f, 0.25f) };
                for (int k = 0; k < 3; k++)
                {
                    var hp = p + t * (k - 1) * 0.5f;
                    DCylBetween(hp + n * 0.04f, hp + n * 0.18f + Vector3.up * 0.06f, 0.025f, brass);
                    DBox(hp + n * 0.16f - Vector3.up * 0.7f, Quaternion.LookRotation(n), new Vector3(0.45f, 1.3f, 0.18f), Mat("Coat_" + k, coats[k], Look.Toon));
                }
                foreach (float s in new[] { -0.3f, 0.3f })
                {
                    var fp = new Vector3(p.x, F0, p.z) + n * 0.35f + t * s;
                    DBox(fp + Vector3.up * 0.2f, Quaternion.LookRotation(n), new Vector3(0.18f, 0.4f, 0.3f), woodDark);
                    DBox(fp + Vector3.up * 0.06f + n * 0.08f, Quaternion.LookRotation(n), new Vector3(0.18f, 0.12f, 0.45f), woodDark);
                }
            }
        }

        // ---------- windows: inside sill and an electric candle
        int candles = 0;
        foreach (var kv in plugsFor)
        {
            var w = kv.Key;
            if (w == null || !w.name.StartsWith("Window (Lodge")) continue;
            var wb = PieceBounds(w.transform);
            Vector3 n = -kv.Value, t = Vector3.Cross(Vector3.up, n).normalized;
            float width = Mathf.Abs(t.x) * wb.size.x + Mathf.Abs(t.z) * wb.size.z;
            float depth = w.name.Contains("Garage") ? 0.2f : WALL / 2f;
            var sill = new Vector3(wb.center.x, wb.min.y - 0.03f, wb.center.z) + n * (depth + 0.12f);
            DBox(sill, Quaternion.LookRotation(n), new Vector3(width + 0.2f, 0.06f, 0.26f), woodDark);
            if (w.name.Contains("Garage")) continue;
            var cb = sill + Vector3.up * 0.03f;
            DCyl(cb, 0.11f, 0.06f, brass);
            DCyl(cb, 0.07f, 0.42f, cream);
            DBall(cb + Vector3.up * 0.5f, new Vector3(0.045f, 0.08f, 0.045f), flame);
            candles++;
        }

        // ---------- fireplace: garland and candles on the mantel, log basket on the hearth
        {
            float mx = 36.3f - 0.25f, mtop = F0 + 2.71f;
            Garland(new Vector3(mx - 0.22f, mtop + 0.08f, 0.35f), new Vector3(mx - 0.22f, mtop + 0.08f, 4.65f), 0.0f, 1);
            foreach (var z in new[] { 0.7f, 4.3f })
            {
                DCyl(new Vector3(mx, mtop, z), 0.09f, 0.5f, cream);
                DBall(new Vector3(mx, mtop + 0.58f, z), new Vector3(0.045f, 0.08f, 0.045f), flame);
            }
            var wicker = Mat("Wicker", new Color(0.62f, 0.45f, 0.25f), Look.Toon);
            var bp = new Vector3(35.0f, F0, -1.3f);
            DCyl(bp, 0.5f, 0.55f, wicker);
            for (int k = 0; k < 4; k++)
                DCylBetween(bp + new Vector3(-0.35f, 0.62f + (k / 2) * 0.17f, -0.2f + (k % 2) * 0.32f), bp + new Vector3(0.38f, 0.66f + (k / 2) * 0.17f, -0.15f + (k % 2) * 0.32f), 0.09f, wood);
        }

        // ---------- kitchen and pantry
        {
            float cw = VX0 + PART / 2f, top = F0 + 1.06f;
            var steel = Mat("Steel", new Color(0.72f, 0.74f, 0.76f), Look.Toon);
            Color[] jar = { new Color(0.85f, 0.82f, 0.75f), new Color(0.6f, 0.1f, 0.1f), new Color(0.2f, 0.35f, 0.25f) };
            if (!P) {
            DCyl(new Vector3(cw + 0.45f, top + 0.02f, 14.35f), 0.17f, 0.28f, Mat("KettleRed", new Color(0.72f, 0.1f, 0.1f), Look.Toon));   // kettle on the hob
            DCylBetween(new Vector3(cw + 0.45f, top + 0.3f, 14.25f), new Vector3(cw + 0.45f, top + 0.38f, 14.45f), 0.02f, steel);
            for (int k = 0; k < 3; k++) DCyl(new Vector3(20.0f + k * 0.42f, top, iN - 0.35f), 0.14f, 0.3f + k * 0.06f, Mat("Canister_" + k, jar[k], Look.Toon));
            DBox(new Vector3(27.6f, top + 0.02f, iN - 0.45f), Quaternion.Euler(0f, 8f, 0f), new Vector3(0.6f, 0.04f, 0.4f), wood);   // chopping board
            DCyl(new Vector3(cw + 0.45f, top, 16.4f), 0.12f, 0.28f, cream);                                                            // utensil crock
            for (int k = 0; k < 3; k++) DCylBetween(new Vector3(cw + 0.45f, top + 0.2f, 16.4f), new Vector3(cw + 0.42f + k * 0.04f, top + 0.62f, 16.32f + k * 0.08f), 0.015f, woodDark);
            }
            var island = Placed("Island");
            if (island != null && !P)
            {
                var ib = PieceBounds(island);
                var bowl = new Vector3(ib.center.x, ib.max.y, ib.center.z);
                D(UShade, Matrix4x4.TRS(bowl + Vector3.up * 0.14f, Quaternion.Euler(180f, 0f, 0f), new Vector3(0.32f, 0.14f, 0.32f)), cream);
                Color[] fruit = { new Color(0.85f, 0.15f, 0.1f), new Color(0.95f, 0.6f, 0.1f), new Color(0.5f, 0.75f, 0.2f), new Color(0.85f, 0.15f, 0.1f) };
                for (int k = 0; k < 4; k++) DBall(bowl + new Vector3(Mathf.Cos(k * 1.6f) * 0.12f, 0.2f + (k == 3 ? 0.1f : 0f), Mathf.Sin(k * 1.6f) * 0.12f), Vector3.one * 0.1f, Mat("Fruit_" + k, fruit[k], Look.Toon));
            }
            // pantry shelves with jars along the pantry's west wall
            for (int lvl = 0; lvl < 3; lvl++)
            {
                float sy = F0 + 1.0f + lvl * 1.0f;
                DBox(new Vector3(32f + pf + 0.25f, sy, 19.3f), Quaternion.identity, new Vector3(0.5f, 0.05f, 4.0f), wood);
                for (int k = 0; k < 6; k++)
                    DCyl(new Vector3(32f + pf + 0.25f, sy + 0.025f, 17.7f + k * 0.62f + (lvl % 2) * 0.2f), 0.11f, 0.22f + (k % 3) * 0.06f, Mat("Canister_" + ((k + lvl) % 3), jar[(k + lvl) % 3], Look.Toon));
            }
        }

        // ---------- office, gift room, kids, media, loft
        {
            var od = Placed("Office desk");
            if (od != null)
            {
                var ob = PieceBounds(od); var c = DeskTop(od, ob);
                DCyl(c + new Vector3(0.1f, 0f, -0.6f), 0.08f, 0.5f, brass);
                D(UShade, Matrix4x4.TRS(c + new Vector3(0.1f, 0.45f, -0.6f), Quaternion.identity, new Vector3(0.22f, 0.2f, 0.22f)), Mat("BankerGreen", new Color(0.1f, 0.4f, 0.22f), Look.Glow));
                DCyl(c + new Vector3(0.1f, 0f, 0.6f), 0.12f, 0.3f, woodDark);
                DBall(c + new Vector3(0.1f, 0.55f, 0.6f), Vector3.one * 0.24f, Mat("Globe", new Color(0.25f, 0.45f, 0.65f), Look.Toon));
                for (int k = 0; k < 3; k++) DBox(c + new Vector3(0.1f, 0.04f + k * 0.07f, 0.05f), Quaternion.Euler(0f, k * 15f, 0f), new Vector3(0.4f, 0.06f, 0.3f), Mat("Book_" + (k % 2), k % 2 == 0 ? new Color(0.55f, 0.12f, 0.12f) : new Color(0.15f, 0.3f, 0.5f), Look.Toon));
            }
            var gd = Placed("Wrapping desk");
            if (gd != null)
            {
                var gb = PieceBounds(gd); var c = DeskTop(gd, gb);
                Color[] paper = { new Color(0.75f, 0.1f, 0.12f), new Color(0.15f, 0.45f, 0.25f), new Color(0.9f, 0.75f, 0.3f) };
                for (int k = 0; k < 3; k++) DCylBetween(c + new Vector3(-0.25f + k * 0.18f, 0.09f, -0.7f), c + new Vector3(-0.25f + k * 0.18f, 0.09f, 0.4f), 0.08f, Mat("Wrap_" + k, paper[k], Look.Toon));
                DCyl(c + new Vector3(0.2f, 0f, 0.7f), 0.1f, 0.08f, Mat("Ribbon", new Color(0.95f, 0.85f, 0.3f), Look.Toon));
                DCyl(c + new Vector3(0.2f, 0.08f, 0.7f), 0.1f, 0.08f, Mat("RibbonRed", new Color(0.8f, 0.1f, 0.1f), Look.Toon));
            }
            // kids' room: a teddy on the crate and building blocks
            var fur = Mat("Teddy", new Color(0.55f, 0.36f, 0.2f), Look.Toon);
            var tb = new Vector3(39f, F1 + 0.8f, -2.8f);
            DBall(tb + Vector3.up * 0.28f, new Vector3(0.28f, 0.3f, 0.24f), fur);
            DBall(tb + Vector3.up * 0.72f, Vector3.one * 0.2f, fur);
            foreach (float s in new[] { -0.14f, 0.14f }) DBall(tb + new Vector3(s, 0.88f, 0f), Vector3.one * 0.07f, fur);
            Color[] blk = { new Color(0.8f, 0.15f, 0.15f), new Color(0.2f, 0.4f, 0.8f), new Color(0.95f, 0.8f, 0.2f) };
            for (int k = 0; k < 3; k++) DBox(new Vector3(41.6f + k * 0.35f, F1 + 0.15f + (k == 2 ? 0.3f : 0f), 5.6f + (k == 2 ? -0.17f : 0f)), Quaternion.Euler(0f, k * 20f, 0f), Vector3.one * 0.3f, Mat("Block_" + k, blk[k], Look.Toon));
            // media room: two bean bags
            foreach (float z in new[] { 15.0f, 19.8f }) DBall(new Vector3(30.2f, F2 + 0.35f, z), new Vector3(0.7f, 0.42f, 0.7f), Mat("BeanBag", new Color(0.45f, 0.18f, 0.2f), Look.Toon));
            // loft: a board game and mugs on the game table
            var lt = Placed("Loft game table");
            if (lt != null)
            {
                var lb = PieceBounds(lt); var c = new Vector3(lb.center.x, lb.max.y, lb.center.z);
                DBox(c + Vector3.up * 0.02f, Quaternion.Euler(0f, 10f, 0f), new Vector3(0.9f, 0.03f, 0.9f), Mat("BoardGame", new Color(0.9f, 0.85f, 0.7f), Look.Toon));
                DBox(c + Vector3.up * 0.04f, Quaternion.Euler(0f, 10f, 0f), new Vector3(0.6f, 0.01f, 0.6f), Mat("BoardGameRed", new Color(0.7f, 0.12f, 0.12f), Look.Toon));
                foreach (var o in new[] { new Vector3(0.7f, 0f, 0.3f), new Vector3(-0.6f, 0f, -0.5f) })
                    DCyl(c + o, 0.09f, 0.18f, Mat("Mug", new Color(0.85f, 0.2f, 0.15f), Look.Toon));
            }
        }

        FlushDetails();
        Log("  " + pictures + " pictures, " + stands + " nightstands with lamps, " + blankets + " bed blankets, " + towels + " towel rails, " + candles + " window candles.");
    }
}
#endif
