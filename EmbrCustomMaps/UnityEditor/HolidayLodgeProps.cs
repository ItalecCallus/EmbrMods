// First Ave: Christmas, log lodge: furnishing with the game's own props.
//
// Uses the library made by HolidayPropHarvest (Assets/Holiday/Props/<Name>.prefab, cut out of the
// stock maps) plus Builds/Survey/props/facing.json, which says which side of each prop stood
// against a wall in the stock maps. Every room is dressed from a list:
//   PutWall  - against a wall, back to the wall, centred at a point along it
//   PutFree  - free-standing, front facing a direction
//   PutOn    - on top of whatever is below (counter, table, nightstand), found by a ray
//   PutHang  - on a plain stretch of wall at a height (pictures, clocks, TV, cupboards, towels)
// A prop that would hit a wall, a door or window keep-clear area, a hiding spot or another prop is
// skipped and listed in the report, so a bad position never breaks the room. Furniture gets box
// colliders per part; small clutter gets none.
// Falls back to the old FurnishLodge when the library has not been harvested.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using EmbrCustomMaps;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class HolidayMapTools
{
    const string PropLib = "Assets/Holiday/Props";
    static Dictionary<string, Vector3> propBack;
    static readonly List<string> propSkips = new List<string>();
    static int propPlaced;

    static bool HasPropLibrary { get { return AssetDatabase.LoadAssetAtPath<GameObject>(PropLib + "/Toilet.prefab") != null; } }

    static Vector3 BackOf(string name)
    {
        if (propBack == null)
        {
            propBack = new Dictionary<string, Vector3>(System.StringComparer.OrdinalIgnoreCase);
            string f = "Builds/Survey/props/facing.json";
            if (File.Exists(f))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "\"([^\"]+)\": \\{\"back\": (null|\"([+-])([xz])\")"))
                {
                    if (m.Groups[2].Value == "null") continue;
                    float s = m.Groups[3].Value == "+" ? 1f : -1f;
                    propBack[m.Groups[1].Value] = m.Groups[4].Value == "x" ? new Vector3(s, 0f, 0f) : new Vector3(0f, 0f, s);
                }
        }
        Vector3 v;
        return propBack.TryGetValue(name, out v) ? v : Vector3.back;
    }

    static GameObject SpawnProp(string name, string label, Vector3 face)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(PropLib + "/" + name + ".prefab");
        if (src == null) { propSkips.Add(label + ": no prop '" + name + "'"); return null; }
        var go = Object.Instantiate(src, wing);
        go.name = name + " (Lodge " + label + ")";
        // turn so the side that faced walls in the stock maps faces away from `face`
        Vector3 back = BackOf(name);
        float yaw = Mathf.Atan2(-face.x, -face.z) * Mathf.Rad2Deg - Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = Vector3.zero;
        return go;
    }

    static Bounds PropBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToList();
        if (rs.Count == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static bool PropFits(GameObject go, Bounds b, string label, bool force)
    {
        if (force) return true;
        var inner = b; inner.Expand(new Vector3(-0.12f, -0.1f, -0.12f));
        foreach (var x in blocked)
            if (x.Intersects(inner)) { propSkips.Add(label + ": keep-clear area at " + x.center.ToString("0.0")); return false; }
        foreach (var c in Physics.OverlapBox(inner.center, inner.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(go.transform)) continue;
            if (c.name == "GroundPatch") continue;
            propSkips.Add(label + ": hits " + c.name);
            return false;
        }
        return true;
    }

    // colliders per part (the real mesh where it can be read), so players bump into furniture and
    // small things can sit on its true surfaces
    static void PropSolid(GameObject go)
    {
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
            if (mf.sharedMesh.isReadable && mf.sharedMesh.vertexCount < 20000)
                mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;   // true surfaces: seats, desk tops
            else
            {
                var bc = mf.gameObject.AddComponent<BoxCollider>();
                bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size;
            }
        }
    }

    static GameObject Finish(GameObject go, string label, bool solid, bool force)
    {
        var b = PropBounds(go);
        if (!PropFits(go, b, label, force)) { Object.DestroyImmediate(go); return null; }
        bool big = b.size.y > 0.6f && b.size.x * b.size.z > 0.35f;
        if (solid && big) PropSolid(go);
        if (big) blocked.Add(b);
        Physics.SyncTransforms();
        propPlaced++;
        return go;
    }

    // against a wall: wallCoord = the wall's inside face (x for walls running along z, z for walls along x),
    // along = centre along the wall, inward = into the room
    static GameObject PutWall(string name, string label, float wallCoord, float along, Vector3 inward, float floor, float lift = 0f, float gap = 0.03f, bool solid = true, bool force = false)
    {
        var go = SpawnProp(name, label, inward);
        if (go == null) return null;
        var b = PropBounds(go);
        bool wallAlongX = Mathf.Abs(inward.z) > 0.5f;
        float half = wallAlongX ? b.extents.z : b.extents.x;
        var want = wallAlongX ? new Vector3(along, 0f, wallCoord + Mathf.Sign(inward.z) * (half + gap)) : new Vector3(wallCoord + Mathf.Sign(inward.x) * (half + gap), 0f, along);
        go.transform.position += new Vector3(want.x - b.center.x, floor + lift - b.min.y, want.z - b.center.z);
        return Finish(go, label, solid, force);
    }

    static GameObject PutFree(string name, string label, float x, float z, Vector3 face, float floor, bool solid = true, bool force = false)
    {
        var go = SpawnProp(name, label, face);
        if (go == null) return null;
        var b = PropBounds(go);
        go.transform.position += new Vector3(x - b.center.x, floor - b.min.y, z - b.center.z);
        return Finish(go, label, solid, force);
    }

    // the first of several spots (x, z, face x, face z) that fits; only the last failure is logged
    static GameObject PutFreeAny(string name, string label, float floor, bool solid, params Vector4[] spots)
    {
        for (int i = 0; i < spots.Length; i++)
        {
            int mark = propSkips.Count;
            var g = PutFree(name, label, spots[i].x, spots[i].y, new Vector3(spots[i].z, 0f, spots[i].w).normalized, floor, solid);
            if (g != null) return g;
            if (i < spots.Length - 1) propSkips.RemoveRange(mark, propSkips.Count - mark);
        }
        return null;
    }

    // on the first surface below (top - 0..4 m), between yMin and yMax
    static GameObject PutOn(string name, string label, float x, float z, Vector3 face, float yMin, float yMax)
    {
        RaycastHit h;
        if (!Physics.Raycast(new Vector3(x, yMax, z), Vector3.down, out h, yMax - yMin, ~0, QueryTriggerInteraction.Ignore)) { propSkips.Add(label + ": nothing to stand on"); return null; }
        var go = SpawnProp(name, label, face);
        if (go == null) return null;
        var b = PropBounds(go);
        go.transform.position += new Vector3(x - b.center.x, h.point.y - b.min.y + 0.005f, z - b.center.z);
        propPlaced++;
        return go;
    }

    // on a wall, centred `centreH` above the floor; finds the wall by casting from (x, z) along dir
    static GameObject PutHang(string name, string label, float x, float z, Vector3 dir, float floor, float centreH, bool solid = false)
    {
        var go = SpawnProp(name, label, -dir);
        if (go == null) return null;
        var b = PropBounds(go);
        Vector3 t = Vector3.Cross(Vector3.up, dir).normalized;
        float halfW = Mathf.Abs(t.x) * b.extents.x + Mathf.Abs(t.z) * b.extents.z, halfD = Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;
        Vector3 p, n;
        if (!WallSpot(new Vector3(x, 0f, z), dir, floor + centreH, halfW + 0.05f, b.extents.y + 0.03f, out p, out n))
        { propSkips.Add(label + ": no plain wall"); Object.DestroyImmediate(go); return null; }
        var want = p + n * (halfD + 0.01f);
        go.transform.position += new Vector3(want.x - b.center.x, want.y - b.center.y, want.z - b.center.z);
        if (solid) PropSolid(go);
        propPlaced++;
        return go;
    }

    // An L-shaped corner kitchen: finds which side its arm is on and turns it to fit the corner.
    static GameObject PutCorner(string name, string label, Vector3 corner, Vector3 n1, Vector3 n2, float floor)
    {
        // n1, n2: the two walls' normals (into the room). Try back to wall 1 (arm on wall 2), else swapped.
        foreach (var pair in new[] { new[] { n1, n2 }, new[] { n2, n1 } })
        {
            var go = SpawnProp(name, label, pair[0]);
            if (go == null) return null;
            // which side is the arm on? compare vertex mass on the two sides of the front half
            var b = PropBounds(go);
            Vector3 armDir = -pair[1];   // the arm should reach toward wall 2
            float massTowardWall2 = 0f, massAway = 0f;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var w = mf.transform.TransformPoint(v) - b.center;
                    if (Vector3.Dot(w, pair[0]) < 0.05f * Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(pair[0].x), 0, Mathf.Abs(pair[0].z))))) continue; // front half only
                    if (Vector3.Dot(w, armDir) > 0f) massTowardWall2++; else massAway++;
                }
            }
            if (massTowardWall2 >= massAway)
            {
                var c = corner + pair[0] * 0.03f + pair[1] * 0.03f;
                // the corner of the bounds nearest the corner goes into the corner
                float ex = b.extents.x, ez = b.extents.z;
                var want = new Vector3(c.x + Mathf.Sign(n1.x + n2.x) * ex, 0f, c.z + Mathf.Sign(n1.z + n2.z) * ez);
                go.transform.position += new Vector3(want.x - b.center.x, floor - b.min.y, want.z - b.center.z);
                return Finish(go, label, true, false);
            }
            Object.DestroyImmediate(go);
        }
        propSkips.Add(label + ": corner did not fit");
        return null;
    }

    // throw pillows on a sofa's seat, near both ends
    static void SofaPillows(GameObject sofa, Vector3 face, string[] pillows)
    {
        if (sofa == null) return;
        var b = PropBounds(sofa);
        var t = Vector3.Cross(Vector3.up, face).normalized;
        float half = Mathf.Abs(t.x) * b.extents.x + Mathf.Abs(t.z) * b.extents.z;
        int i = 0;
        foreach (float s in new[] { -1f, 1f })
        {
            var p = b.center + t * s * (half - 0.55f) - face * 0.2f;
            PutOn(pillows[i++ % pillows.Length], "Pillow", p.x, p.z, face, b.min.y + 0.3f, b.max.y + 0.3f);
        }
    }

    // ------------------------------------------------------------------ the rooms

    static void FurnishLodgeProps()
    {
        propSkips.Clear(); propPlaced = 0; propBack = null;
        Physics.SyncTransforms();
        float pf = PART / 2f;
        Vector3 N = Vector3.forward, S = Vector3.back, E = Vector3.right, W = Vector3.left;

        // ================= main floor
        // foyer
        PutFree("Coat Rack_1", "Foyer coat rack", 11.4f, 3.0f, E, F0);
        PutWall("Kitchen Bench", "Foyer bench", 2f + pf, 16.2f, N, F0);
        PutFree("Medium Plant_3", "Foyer plant", 17.2f, 11.2f, W, F0, false);
        PutFree("Slipper_2", "Foyer slippers", 11.3f, 10.6f, E, F0, false);
        // library
        PutWall("Bookshelf_4", "Library shelf 1", VX0 - pf, -1.9f, W, F0);
        PutWall("Bookshelf_2", "Library shelf 2", iW, -2.4f, E, F0);
        PutFreeAny("Recliner_2", "Library chair", F0, true, new Vector4(16.5f, 0.6f, -1f, -1f), new Vector4(12.0f, -0.6f, 1f, 0f), new Vector4(15.4f, -1.0f, -1f, 0f), new Vector4(12.2f, 0.9f, 1f, -1f));
        PutFreeAny("Lamp_13", "Library lamp", F0, false, new Vector4(16.4f, -0.9f, -1f, 0f), new Vector4(11.2f, 2.6f, 1f, 0f), new Vector4(13.4f, 2.6f, 0f, -1f));
        PutFree("Book_1", "Library books", 11.3f, 1.3f, E, F0, false);
        PutFree("Carpet_4", "Library rug", 14f, -0.6f, N, F0, false, true);
        // great room: sofa facing the fireplace, coffee table, armchairs, lamp, gifts
        var sofa = PutFree("Couch_5", "Great sofa", 29.4f, 2.5f, E, F0);
        SofaPillows(sofa, E, new[] { "Throw Pillow_1", "Throw Pillow_4" });
        var ct = PutFree("Coffee Table_3", "Coffee table", 32.4f, 2.5f, E, F0);
        PutOn("Snow Globe_1", "Snow globe", 32.1f, 2.2f, W, F0 + 0.3f, F0 + 2f);
        PutOn("Candle_1", "Coffee candle", 32.7f, 3.0f, W, F0 + 0.3f, F0 + 2f);
        PutFreeAny("Recliner_2", "Great armchair", F0, true, new Vector4(32.2f, -0.9f, 0f, 1f), new Vector4(31.4f, -1.3f, 0.3f, 1f), new Vector4(32.2f, 5.9f, 0f, -1f));
        PutFreeAny("Lamp_13", "Great lamp", F0, false, new Vector4(28.6f, -0.9f, 1f, 0f), new Vector4(28.3f, -1.5f, 1f, 0f), new Vector4(28.6f, 6.0f, 1f, 0f));
        PutFree("Medium Plant_7", "Great plant", 36.9f, 6.9f, W, F0, false);
        foreach (var g in new[] { new Vector4(23.6f, 0f, 1.2f, 1), new Vector4(19.4f, 0f, 2.0f, 2), new Vector4(22.6f, 0f, -1.7f, 4), new Vector4(20.0f, 0f, -1.4f, 3) })
            PutFree("Gift Box_" + (int)g.w, "Tree gift", g.x, g.z, new Vector3(Mathf.Sin(g.w), 0f, Mathf.Cos(g.w)), F0, false, true);

        // kitchen: corner kitchen against the north and pantry walls, fridge, stove on the west wall
        PutCorner("Kitchen_2", "Corner kitchen", new Vector3(32f - pf, 0f, iN), S, W, F0);
        PutWall("Refrigerator_4", "Fridge", VX0 + pf, 10.35f, E, F0);
        PutWall("Stove_2", "Stove", VX0 + pf, 14.6f, E, F0);
        PutHang("Range Hood", "Range hood", 21f, 14.6f, W, F0, 3.7f);
        PutHang("Kitchen Cabinet_3", "Cupboard W", 21f, 17.4f, W, F0, 3.6f);
        PutHang("Kitchen Cabinet_5", "Cupboard W2", 21f, 12.45f, W, F0, 3.6f);
        PutHang("Kitchen Cabinet_3", "Cupboard N", 28.8f, 19f, N, F0, 3.7f);
        // counter clutter (on the corner kitchen and the side counters)
        foreach (var c in new[] {
            new KeyValuePair<string, Vector3>("Coffee Machine", new Vector3(26.6f, 0, 20.9f)), new KeyValuePair<string, Vector3>("Paper Bag_1", new Vector3(30.2f, 0, 20.8f)),
            new KeyValuePair<string, Vector3>("Toaster", new Vector3(31.3f, 0, 18.4f)), new KeyValuePair<string, Vector3>("Cutting Board", new Vector3(28.4f, 0, 20.8f)),
            new KeyValuePair<string, Vector3>("Fruit_3", new Vector3(31.2f, 0, 17.3f)), new KeyValuePair<string, Vector3>("Jar_1", new Vector3(27.3f, 0, 21.0f)),
            new KeyValuePair<string, Vector3>("Jar_3", new Vector3(27.8f, 0, 21.0f)), new KeyValuePair<string, Vector3>("Microwave", new Vector3(18.6f, 0, 17.4f)),
            new KeyValuePair<string, Vector3>("Cereal_1", new Vector3(18.5f, 0, 12.0f)), new KeyValuePair<string, Vector3>("Cereal_2", new Vector3(18.5f, 0, 12.5f)),
            new KeyValuePair<string, Vector3>("Bowl", new Vector3(18.6f, 0, 13.0f)), new KeyValuePair<string, Vector3>("Pot_1", new Vector3(18.9f, 0, 14.4f)) })
        {
            Vector3 face = c.Value.x < 20f ? E : (c.Value.z > 20.5f ? S : W);
            PutOn(c.Key, "Kitchen " + c.Key, c.Value.x, c.Value.z, face, F0 + 0.6f, F0 + 2.6f);
        }
        PutOn("Knife", "Kitchen knife", 28.5f, 21.05f, S, F0 + 0.6f, F0 + 2.6f);
        // island with benches, dining table with chairs
        var island = PutFree("Kitchen Island_4", "Island", 24.4f, 15.4f, S, F0);
        if (island == null) island = PutFree("Kitchen Island", "Island", 24.4f, 15.4f, S, F0);
        if (island != null)
        {
            var ib = PropBounds(island);
            PutOn("Fruit_1", "Island fruit", ib.center.x - 0.6f, ib.center.z, S, F0 + 0.4f, F0 + 2.5f);
            PutOn("CoffeeMug_1", "Island mug", ib.center.x + 0.8f, ib.center.z + 0.2f, S, F0 + 0.4f, F0 + 2.5f);
            foreach (float s in new[] { -0.8f, 0.8f }) PutFree("Kitchen Bench", "Island stool", ib.center.x + s, ib.min.z - 0.75f, N, F0);
        }
        GameObject table = null;
        foreach (var t in new[] { "Dining Table_5", "Dining Table_6", "Dining Table_1", "Large Table" }) { table = PutFree(t, "Dining table", 25.2f, 10.9f, S, F0); if (table != null) break; }
        if (table != null)
        {
            var tb = PropBounds(table);
            int ti = blocked.FindLastIndex(x => x.center == tb.center);
            if (ti >= 0) blocked.RemoveAt(ti);
            float lx = tb.size.x >= tb.size.z ? tb.extents.x : tb.extents.z;
            bool alongX = tb.size.x >= tb.size.z;
            foreach (float s in new[] { -0.5f, 0.5f })
                foreach (float side in new[] { -1f, 1f })
                {
                    var face = alongX ? new Vector3(0, 0, -side) : new Vector3(-side, 0, 0);
                    var src = Prefab("Chair_17");
                    if (src == null) continue;
                    // try a few spots per chair (pulled in along the table, or a little further out) before giving up
                    int mark = propSkips.Count;
                    bool done = false;
                    foreach (var tr in new[] { new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.75f), new Vector2(0.3f, 0.6f), new Vector2(0.3f, 0.8f) })
                    {
                        var off = alongX ? new Vector3(s * 2f * tr.x * lx, 0, side * (tb.extents.z + tr.y)) : new Vector3(side * (tb.extents.x + tr.y), 0, s * 2f * tr.x * lx);
                        var ch = Object.Instantiate(src.gameObject, wing);
                        ch.name = "Chair_17 (Lodge Dining chair)";
                        ch.transform.rotation = Quaternion.LookRotation(face) * src.rotation;
                        var cb = RenderBounds(ch);
                        ch.transform.position += new Vector3(tb.center.x + off.x - cb.center.x, F0 - cb.min.y + 0.01f, tb.center.z + off.z - cb.center.z);
                        Physics.SyncTransforms();
                        if (PropFits(ch, RenderBounds(ch), "Dining chair", false)) { PropSolid(ch); Physics.SyncTransforms(); propPlaced++; done = true; break; }
                        Object.DestroyImmediate(ch);
                    }
                    if (done) propSkips.RemoveRange(mark, propSkips.Count - mark);
                    else if (propSkips.Count > mark + 1) propSkips.RemoveRange(mark, propSkips.Count - mark - 1);
                }
            blocked.Add(tb);
            PutOn("Candle_1", "Table candle", tb.center.x, tb.center.z, S, F0 + 0.4f, F0 + 2.5f);
            PutOn("Dish", "Table plate", tb.center.x - 0.9f, tb.center.z, S, F0 + 0.4f, F0 + 2.5f);
            PutOn("Dish", "Table plate 2", tb.center.x + 0.9f, tb.center.z, S, F0 + 0.4f, F0 + 2.5f);
        }
        // pantry extras
        PutWall("Storage Box_1", "Pantry box", iN, 34.2f, S, F0);
        PutFree("Wine_1", "Pantry wine", 33.3f, 20.2f, E, F0, false);
        // powder room
        PutWall("Toilet", "Powder toilet", iW, 17.5f, E, F0);
        PutWall("Sink", "Powder sink", iN, 14.6f, S, F0);
        PutOn("Small Plant_1", "Powder plant", 15.3f, 21.1f, S, F0 + 0.5f, F0 + 2.5f);
        PutFree("Toilet Paper", "Powder paper", 11.0f, 19.3f, E, F0, false);
        PutHang("Bath Towel_4", "Powder towel", 14.5f, 18.5f, S, F0, 2.3f);
        // games room: pool table, jukebox, TV corner, wine barrel
        PutFree("Pool_Table_1", "Pool table", 41.8f, 1.6f, N, F0);
        PutWall("Jukeboxes_1", "Jukebox", VZ1 - pf, 44.5f, S, F0);
        PutFree("Wine Barrel_1", "Games barrel", 44.6f, -0.6f, W, F0);
        PutOn("Wine_2", "Barrel bottle", 44.6f, -0.6f, W, F0 + 0.5f, F0 + 2.5f);
        PutFree("Speaker_1", "Games speaker", 39.0f, 7.1f, S, F0);
        // mudroom by the back door
        PutWall("Coat Rack_2", "Mudroom hooks", iE, 17.4f, W, F0, 3.0f, 0.03f, false);
        PutFree("Slipper_1", "Mudroom boots", 44.8f, 16.4f, W, F0, false);

        // ================= second floor
        // gallery: console with lamp and vase
        var console = PutWall("Tea Table_3", "Gallery table", CZ0 - pf, 27.0f, S, F1);
        if (console != null) { var cb = PropBounds(console); PutOn("Vase", "Gallery vase", cb.center.x - 0.3f, cb.center.z, S, F1 + 0.3f, F1 + 2.5f); }
        // bedroom 2: green bed, nightstands with lamps, dresser, rug
        BedSet("Bed_5", "Bed 2", iW, 0.9f, E, F1, "Nightstand_2", "Desk Lamp");
        PutWall("Dresser_2", "Bed 2 dresser", VX0 - pf, 3.0f, W, F1);
        PutFree("Lamp_13", "Bed 2 lamp", 17.2f, -2.8f, W, F1, false);
        PutFree("Carpet_4", "Bed 2 rug", 14.3f, 1.0f, N, F1, false, true);
        // kids' room: wooden bunk bed, desk, toys, rug, posters
        PutWall("Bunk Bed_2", "Kids bunk", iE, 1.5f, W, F1);
        PutWall("Desk_4", "Kids desk", CX0 + pf, 1.6f, E, F1);
        PutFree("Carpet_1_Purple", "Kids rug", 40.5f, 4.6f, N, F1, false, true);
        PutFree("BasketBall_1", "Kids ball", 39.2f, 5.6f, N, F1, false);
        PutOn("Doll_Pim", "Kids doll", 44.0f, 1.5f, W, F1 + 0.3f, F1 + 1.8f);
        PutOn("Toy_1", "Kids toy", 38.7f, 1.0f, E, F1 + 0.5f, F1 + 2.0f);
        PutWall("Bookshelf_2", "Kids shelf", iS, 44.0f, N, F1);
        // bathroom 2
        PutWall("Toilet", "Bath 2 toilet", iW, 14.4f, E, F1);
        PutWall("Sink", "Bath 2 sink", iW, 17.2f, E, F1);
        PutWall("Bathtub", "Bath 2 tub", iN, 15.2f, S, F1);
        PutFree("Laundry Basket", "Bath 2 basket", 17.2f, 15.6f, W, F1, false);
        PutFree("Toilet Paper", "Bath 2 paper", 10.95f, 13.1f, E, F1, false);
        PutHang("Bath Towel_4", "Bath 2 towel", 14.2f, 14f, E, F1, 2.4f);
        PutOn("Tooth Mug", "Bath 2 mug", 11.0f, 17.6f, E, F1 + 0.5f, F1 + 2.2f);
        var tub2 = Placed("Bath 2 tub");
        if (tub2 != null) { var tb2 = PropBounds(tub2.gameObject); PutOn("Rubber Duck", "Bath 2 duck", tb2.center.x + 0.6f, tb2.center.z, S, F1 + 0.05f, tb2.max.y + 0.3f); }
        // primary suite
        BedSet("Bed_3", "Primary bed", iN, 24f, S, F1, "Nightstand_2", "Desk Lamp_2");
        PutWall("Dresser", "Primary dresser", VX0 + pf, 15.4f, E, F1);
        PutWall("Wardrobe_2", "Primary wardrobe", CZ0 + pf, 26.3f, N, F1);
        PutFree("Lamp_11", "Primary lamp", 19.0f, 12.9f, E, F1, false);
        PutFree("Slipper_3", "Primary slippers", 21.6f, 17.6f, N, F1, false);
        // walk-in
        PutFree("Laundry Basket", "Walk-in basket", 33.6f, 15.2f, N, F1, false);
        PutWall("Storage Box_2", "Walk-in box", CX0 - pf, 14.2f, W, F1);
        // ensuite: glass shower, toilet, vanity
        PutWall("Standing Shower_2", "Ensuite shower", 16f + pf, 34.9f, N, F1);
        PutWall("Toilet", "Ensuite toilet", CX0 - pf, 20.4f, W, F1);
        PutWall("SinkWithWater Variant", "Ensuite sink", iN, 33.2f, S, F1);
        PutHang("Bath Towel_4", "Ensuite towel", 34f, 19.6f, N, F1, 3.6f);
        PutOn("Toothbrush_1", "Ensuite brush", 32.8f, 21.0f, S, F1 + 0.5f, F1 + 2.2f);

        // ================= third floor
        PutFree("Medium Plant_2", "Corridor plant", 11.4f, 10.0f, E, F2, false);
        // guest A: dorm room
        PutWall("Bunk Bed", "Dorm bunk", iW, 0.6f, E, F2);
        var desk = PutWall("Desk_6", "Dorm desk", iS, 18.9f, N, F2);
        if (desk != null)
        {
            var db = PropBounds(desk);
            PutOn("Computer", "Dorm computer", db.center.x - 0.4f, db.center.z + 0.1f, N, F2 + 0.4f, F2 + 2.4f);
            PutOn("Desk Lamp_3", "Dorm desk lamp", db.center.x + 0.9f, db.center.z, N, F2 + 0.4f, F2 + 2.4f);
            PutOn("CoffeeMug_1", "Dorm mug", db.center.x + 0.5f, db.center.z + 0.4f, N, F2 + 0.4f, F2 + 2.4f);
            DorChair(new Vector3(db.center.x, F2, db.max.z + 0.7f), S);
        }
        var desk2 = PutWall("Desk_4", "Dorm desk 2", 22f - pf, 1.0f, W, F2);
        if (desk2 != null)
        {
            var db = PropBounds(desk2);
            PutOn("Computer_2", "Dorm computer 2", db.center.x, db.center.z, W, F2 + 0.4f, F2 + 2.4f);
            DorChair(new Vector3(db.min.x - 0.7f, F2, db.center.z), E);
        }
        var round = PutFree("Coffee Table_7", "Dorm table", 16.4f, 3.0f, N, F2);
        if (round != null)
        {
            var rb = PropBounds(round);
            PutOn("Laptop", "Dorm laptop", rb.center.x - 0.2f, rb.center.z, S, F2 + 0.3f, F2 + 2f);
            PutOn("Can_1", "Dorm can", rb.center.x + 0.5f, rb.center.z + 0.3f, S, F2 + 0.3f, F2 + 2f);
            PutOn("Can_5", "Dorm can 2", rb.center.x + 0.55f, rb.center.z - 0.3f, S, F2 + 0.3f, F2 + 2f);
            PutOn("Pizza Box", "Dorm pizza", rb.center.x - 0.1f, rb.center.z - 0.55f, S, F2 + 0.3f, F2 + 2f);
        }
        PutFree("Sleeping Bag_1", "Dorm sleeping bag", 19.8f, 6.2f, W, F2, false);
        PutFree("Electric_Guitar_1", "Dorm guitar", 21.4f, 3.0f, W, F2, false);
        PutFree("Lamp_13", "Dorm lamp", 21.3f, -3.0f, W, F2, false);
        // gift-wrapping room: sewing table, gift boxes, wrapping desk
        PutWall("Sewtable_1", "Gift sewing table", iS, 30.9f, N, F2);
        PutWall("Desk_2", "Wrapping desk", 32f - pf, 2.6f, W, F2);
        foreach (var g in new[] { new Vector4(26.2f, 0f, 6.6f, 2), new Vector4(27.4f, 0f, 6.9f, 2), new Vector4(25.0f, 0f, 6.9f, 1), new Vector4(28.6f, 0f, 6.9f, 4) })
        {
            if (g.y > 0f) PutOn("Gift Box_" + (int)g.w, "Gift stack", g.x, g.z, S, F2 + 0.5f, F2 + 2.5f);
            else PutFree("Gift Box_" + (int)g.w, "Gift pile", g.x, g.z, S, F2, false);
        }
        PutFree("Paper Bag_2", "Gift bag", 30.6f, 5.6f, W, F2, false);
        // office
        PutWall("Antique_Desk_1", "Office desk", 32f + pf, 3.6f, E, F2);
        PutWall("Bookshelf_3", "Office shelf", CX0 - pf, -1.8f, W, F2);
        PutOn("Trophy_1", "Office trophy", 37.4f, -1.8f, W, F2 + 0.8f, F2 + 3.0f);
        PutFree("Medium Plant_1", "Office plant", 37.2f, 6.8f, W, F2, false);
        PutFree("Office Chair_2", "Office chair", 35.4f, 3.6f, W, F2, false);
        // guest B
        BedSet("Bed_8", "Guest B bed", iE, 1.0f, W, F2, "Nightstand_2", "Desk Lamp");
        PutWall("Wardrobe_2", "Guest B wardrobe", CX0 + pf, 2.4f, E, F2);
        // guest C
        BedSet("Bed_6", "Guest C bed", iN, 15.4f, S, F2, "Nightstand_2", "Desk Lamp_2");
        PutWall("Wardrobe_2", "Guest C wardrobe", 20f - pf, 18.4f, W, F2);
        PutFree("Slipper_1", "Guest C slippers", 14.0f, 17.0f, N, F2, false);
        // bathroom 3
        PutWall("Toilet", "Bath 3 toilet", 20f + pf, 14.6f, E, F2);
        PutWall("Sink", "Bath 3 sink", 26f - pf, 15.4f, W, F2);
        PutWall("Bathtub", "Bath 3 tub", iN, 23f, S, F2);
        PutFree("Toilet Paper", "Bath 3 paper", 20.6f, 13.0f, E, F2, false);
        PutHang("Bath Towel_4", "Bath 3 towel", 23f, 14f, S, F2, 2.4f);
        PutFree("Laundry Basket", "Bath 3 basket", 25.3f, 17.5f, W, F2, false);
        // media room: wall TV over a cabinet, sofa, speakers, console
        PutWall("TV Cabinet", "Media cabinet", 26f + pf, 17.4f, E, F2);
        PutHang("TV_Hanging", "Media TV", 29f, 17.4f, W, F2, 3.0f);
        var msofa = PutFree("Couch_9", "Media sofa", 33.4f, 17.4f, W, F2);
        SofaPillows(msofa, W, new[] { "Throw Pillow_3", "Throw Pillow_2" });
        PutOn("PS4_1", "Media console", 26.6f, 17.4f, E, F2 + 0.3f, F2 + 2f);
        foreach (float z in new[] { 14.6f, 20.2f }) PutFree("Speaker_1", "Media speaker", 26.8f, z, E, F2);

        // ================= loft: rec room with foosball, telescope, recliners, a little tree
        PutFree("Foosball Table_1", "Loft foosball", 34.5f, 6.8f, N, F3);
        PutFree("Telescope_1", "Loft telescope", 43.6f, 9.0f, E, F3);
        PutFree("Recliner_2", "Loft recliner 1", 20.0f, 6.6f, S, F3);
        PutFree("Recliner_2", "Loft recliner 2", 28.0f, 6.6f, S, F3);
        PutFree("Lamp_13", "Loft lamp", 15.6f, 15.2f, S, F3, false);
        var ltree = new Vector3(13.5f, F3 + 0.01f, 13.6f);
        BuildTree(wing, ltree, 3.6f, Quaternion.identity);
        blocked.Add(new Bounds(ltree + Vector3.up * 1.8f, new Vector3(2.6f, 3.6f, 2.6f)));
        PutFree("Gift Box_1", "Loft gift", 15.0f, 12.6f, W, F3, false, true);
        PutFree("Gift Box_4", "Loft gift 2", 12.3f, 11.9f, N, F3, false, true);

        // ================= garage workshop
        float gf = GarageFloor();
        PutWall("Washing Machine_2", "Garage washer", 24f - 0.4f, 60.4f, S, gf);
        PutFree("Laundry Basket", "Garage basket", 62.3f, 22.6f, S, gf, false);
        PutFree("Car_Tire_1", "Garage tire", 68.9f, 11.0f, W, gf, false);
        PutFree("Bike_1", "Garage bike", 66.6f, 12.2f, N, gf);
        PutFree("GolfBag_1", "Garage golf", 68.8f, 13.2f, W, gf);
        PutFreeAny("Stacked Wood Pallets", "Garage pallets", gf, true, new Vector4(57.7f, 11.7f, 0f, 1f), new Vector4(58.0f, 11.9f, 1f, 0f), new Vector4(57.6f, 12.2f, 0f, 1f));
        PutFree("PaintTools_5", "Garage paint", 64.8f, 11.0f, N, gf, false);
        // workshop: tools on the built-in workbench (north wall), metal shelving beside the washer,
        // storage boxes clear of the side window, ladder, bucket, broom
        PutOn("BuildingTools_1", "Garage bench tools", 65.0f, 23.1f, S, gf + 0.3f, gf + 2.4f);
        PutOn("PaintTools_3", "Garage bench paint", 67.0f, 23.1f, S, gf + 0.3f, gf + 2.4f);
        PutWall("MetalShelf_1", "Garage shelving", 24f - 0.4f, 58.7f, S, gf);
        PutWall("Storage Box_2", "Garage storage", 56.4f, 16.6f, E, gf);
        PutFreeAny("Storage Box_1", "Garage storage 2", gf, true, new Vector4(57.2f, 18.2f, 1f, 0f), new Vector4(57.2f, 18.8f, 1f, 0f));
        PutWall("Ladder_1", "Garage ladder", 69.6f, 19.6f, W, gf);
        PutFree("Bucket", "Garage bucket", 68.6f, 16.4f, W, gf, false);
        PutFreeAny("Cleaning_Tools_1", "Garage broom", gf, false, new Vector4(68.5f, 21.8f, -1f, 0f), new Vector4(68.0f, 22.4f, 0f, -1f));
        Log("Props: " + propPlaced + " placed from the harvested library, " + propSkips.Count + " skipped.");
        foreach (var s in propSkips.Take(40)) Log("  skipped " + s);
        Log("Lodge furniture: done with props.");
    }

    // a bed against a wall with a nightstand and lamp on each side when there is room
    static void BedSet(string bed, string label, float wallCoord, float along, Vector3 inward, float floor, string stand, string lamp)
    {
        var b = PutWall(bed, label, wallCoord, along, inward, floor);
        if (b == null) return;
        var bb = PropBounds(b);
        bool wallAlongX = Mathf.Abs(inward.z) > 0.5f;
        float half = wallAlongX ? bb.extents.x : bb.extents.z;
        foreach (float s in new[] { -1f, 1f })
        {
            var ns = PutWall(stand, label + " nightstand", wallCoord, along + s * (half + 0.62f), inward, floor);
            if (ns == null) continue;
            var nb = PropBounds(ns);
            var t2 = Vector3.Cross(Vector3.up, inward).normalized;
            PutOn(lamp, label + " lamp", nb.center.x - t2.x * 0.2f, nb.center.z - t2.z * 0.2f, inward, floor + 0.3f, floor + 2.6f);
            if (s > 0f) PutOn("Alarm Clock", label + " clock", nb.center.x + t2.x * 0.3f, nb.center.z + t2.z * 0.3f, inward, floor + 0.3f, floor + 2.6f);
        }
    }

    static void DorChair(Vector3 floor, Vector3 face)
    {
        var src = Prefab("Office Chair") ?? Prefab("Chair_17");
        if (src == null) return;
        var ch = Object.Instantiate(src.gameObject, wing);
        ch.name = src.name + " (Lodge Desk chair)";
        ch.transform.rotation = Quaternion.LookRotation(face) * src.rotation;
        var cb = RenderBounds(ch);
        ch.transform.position += new Vector3(floor.x - cb.center.x, floor.y - cb.min.y + 0.01f, floor.z - cb.center.z);
        if (!PropFits(ch, RenderBounds(ch), "Desk chair", false)) Object.DestroyImmediate(ch); else propPlaced++;
    }

    static float GarageFloor()
    {
        foreach (Transform t in wing) if (t.name == "Garage Foundation") { var r = t.GetComponent<Renderer>(); if (r != null) return r.bounds.max.y; }
        return 5.1f;
    }
}
#endif
