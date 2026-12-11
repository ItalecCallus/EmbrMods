// First Ave: Christmas - the secret room and vault on the second floor (part of the Make First Ave
// Christmas build, see HolidayLodge.cs).
//
// The east strip beside the stair core (x 42.6..45.5) on the second floor is split in three:
//   linen closet  z 12..15    behind the white closet doors off the upstairs hall
//   secret room   z 15..18.5  behind a breakable wood panel at the back of the linen closet
//   vault         z 18.5..21.5 behind a power door, holding a pile of bonus cash
//
// Wiring, set up the way the stock maps do it (First Ave's PowerSetups and hall wire break, Donut's
// wire-break power door):
//   * a light switch in the secret room (on at the start) feeds a live outlet in the upstairs hall,
//     beside the stair opening. Its black wire runs up the hall wall, through small holes above the
//     closet door and above the panel, so the wire disappearing into the closet's back wall is the clue.
//     Turning the switch off makes the outlet safe.
//   * the same switch feeds a cut wire hanging from the secret room ceiling (Wire Break Source). The
//     other cut end (Wire Break Reciever) hangs 2.2 m further along; spraying water on the ends makes
//     the cells between them conduct, the receiver turns on and opens the vault's power door for as
//     long as it stays wet. So keeping the switch on (and the hall outlet live) is the price of the vault.
//
// Source and receiver sit in different fire-cell columns (cells are at x .8, y .1, z .75): the source's
// cell is (44.8, F1+3.3, 15.75), the receiver only listens to cells within 1 m, which are the two cells
// at z 17.75; nothing reaches it until the cells in between are wet.
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static partial class HolidayMapTools
{
    const float SECZ = 15f, VAULTZ = 18.5f;               // panel wall line, vault wall line
    const float SECX0 = 42.7f, SECX1 = 45.5f;             // inner faces of the strip
    const float WIREX = 42.95f;                           // where the hall wire runs, and its holes
    static float WireY { get { return F1 + 4.35f; } }
    static readonly Bounds SecretArea = new Bounds(new Vector3(44.1f, F1 + 2.3f, 18.25f), new Vector3(2.8f, 4.6f, 6.5f));

    // the small hole the hall wire uses in the linen closet's front wall (added to its openings)
    static Opening SecretHole { get { return new Opening(WIREX, 0.2f, F1 + 4.25f, F1 + 4.45f); } }

    static void BuildSecretRoom()
    {
        // ---- walls: header above the breakable panel (with the wire hole), and the vault wall
        WallX("Secret Head", SECZ, CX1, iE, F1 + 4.2f, F2, new List<Opening> { SecretHole }, Vector3.back, drywall, planks, PART);
        var vault = new List<Opening> { new Opening(44.1f, 2.03f, F1 - 0.02f, F1 + 4.02f) };
        WallX("Vault S", VAULTZ, CX1, iE, F1, F2, vault, Vector3.back, planks, planks, PART);
        blocked.Add(SecretArea);

        // ---- the breakable panel: Destructible Wall_2_1 (wood one side, drywall the other), wood toward the closet
        var panelSrc = Prefab("Destructible Wall_2_1") ?? Prefab("2x4x1_DestructibleWall");
        if (panelSrc != null)
        {
            var p = Object.Instantiate(panelSrc.gameObject, wing);
            p.name = panelSrc.name + " (Lodge Secret panel)";
            p.SetActive(true);
            p.transform.localScale = Vector3.one;
            // the mesh is a plane in local YZ (normal along local x): yaw 90 puts its normal along world z
            p.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            p.transform.position = Vector3.zero;
            Bounds b = RenderBounds(p);
            float sx = (SECX1 - SECX0 + 0.04f) / Mathf.Max(0.1f, b.size.x), sy = 4.2f / Mathf.Max(0.1f, b.size.y);
            p.transform.localScale = new Vector3(1f, sy, sx);          // local z runs along world x after the yaw
            b = RenderBounds(p);
            p.transform.position += new Vector3((SECX0 + SECX1) / 2f - b.center.x, F1 - b.min.y, SECZ - b.center.z);
            // wood face toward the closet (-z): if the wood renderer's mesh faces +z, turn it round
            var woodR = p.GetComponent<MeshFilter>();
            if (woodR != null && woodR.sharedMesh != null && woodR.sharedMesh.normals.Length > 0)
            {
                Vector3 n = p.transform.TransformDirection(woodR.sharedMesh.normals[0]);
                if (n.z > 0.1f) { b = RenderBounds(p); p.transform.RotateAround(b.center, Vector3.up, 180f); }
            }
            Log("Secret room: breakable panel " + panelSrc.name + " " + RenderBounds(p).size.ToString("0.00") + " at the back of the linen closet.");
        }
        else Warn("Secret room: no breakable wall prefab; the panel is missing (the room is still reachable through the gap).");

        // ---- power door into the vault
        Component door = null;
        var doorPrefab = Prefab("PowerDoor");
        if (doorPrefab != null)
        {
            var d = Object.Instantiate(doorPrefab.gameObject, wing);
            d.name = "PowerDoor (Lodge Vault)";
            d.SetActive(true);
            d.transform.rotation = Quaternion.identity;
            var db = RenderBounds(d);
            if (db.size.z > db.size.x) { d.transform.RotateAround(db.center, Vector3.up, 90f); db = RenderBounds(d); }
            d.transform.position += new Vector3(44.1f - db.center.x, F1 - db.min.y + 0.005f, VAULTZ - db.center.z);
            door = d.GetComponent("PowerDoor");
        }
        else Warn("Secret room: PowerDoor prefab missing.");

        // ---- the switch, the hall outlet and the cut wire
        var sw = Spawn("LightSwitch", "Secret switch", new Vector3(SECX1 - 0.08f, F1 + 1.7f, 16.2f), Quaternion.Euler(0f, 270f, 0f));
        var outlet = Spawn("Power Outlet", "Hall outlet", new Vector3(43.0f, F1 + 0.55f, CZ0 - PART / 2f - 0.03f), Quaternion.Euler(0f, 180f, 0f));
        var src = Spawn("Wire Break Source", "Cut wire", new Vector3(44.9f, F1 + 3.45f, 15.65f), Quaternion.LookRotation(Vector3.forward));
        var rcv = Spawn("Wire Break Reciever", "Cut wire end", new Vector3(44.9f, F1 + 3.45f, 17.85f), Quaternion.LookRotation(Vector3.forward));
        float top = F1 + 4.5f, swTop = F1 + 1.95f;
        var hallWire = Wire("Hall", new[] {
            new Vector3(SECX1 - 0.05f, swTop, 16.2f), new Vector3(SECX1 - 0.05f, top, 16.2f), new Vector3(WIREX, top, 16.2f),
            new Vector3(WIREX, WireY, SECZ + 0.3f), new Vector3(WIREX, WireY, CZ0 - 0.3f),
            new Vector3(WIREX, WireY, CZ0 - PART / 2f - 0.04f), new Vector3(WIREX, F1 + 0.85f, CZ0 - PART / 2f - 0.04f), new Vector3(43.0f, F1 + 0.8f, CZ0 - PART / 2f - 0.04f) });
        var cutWire = Wire("Cut", new[] {
            new Vector3(SECX1 - 0.05f, swTop, 16.25f), new Vector3(SECX1 - 0.05f, top, 16.25f), new Vector3(SECX1 - 0.05f, top, 15.65f),
            new Vector3(44.9f, top, 15.65f), new Vector3(44.9f, F1 + 3.5f, 15.65f) });
        var doorWire = Wire("Vault", new[] {
            new Vector3(44.9f, F1 + 3.5f, 17.85f), new Vector3(44.9f, top, 17.85f), new Vector3(44.9f, top, VAULTZ - 0.14f),
            new Vector3(44.1f, top, VAULTZ - 0.14f), new Vector3(44.1f, F1 + 4.05f, VAULTZ - 0.14f) });

        Set(outlet, "ElectricSource", "powerSource", sw, "Switch");
        Set(outlet, "ElectricSource", "lineEditor", hallWire, null);
        Set(src, "ElectricSource", "powerSource", sw, "Switch");
        Set(src, "ElectricSource", "lineEditor", cutWire, null);
        Set(rcv, "ElectricityReceiver", "lineEditor", doorWire, null);
        if (door != null && rcv != null)
        {
            var so = new SerializedObject(door);
            var g = so.FindProperty("gate");
            if (g != null) { g.objectReferenceValue = rcv.GetComponent("ElectricityReceiver"); so.ApplyModifiedPropertiesWithoutUndo(); }
            else Warn("Secret room: PowerDoor has no 'gate' field; the vault door will not open.");
        }

        // ---- a little light in each room, and a few boxes in the secret room
        foreach (var lp in new[] { new Vector3(44.1f, F1 + 3.2f, 16.6f), new Vector3(44.1f, F1 + 3.2f, 20.0f) })
        {
            var lg = new GameObject("Secret Light (Lodge)"); lg.transform.SetParent(wing, false); lg.transform.position = lp;
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.78f, 0.5f); l.range = 4.5f; l.intensity = 0.7f; l.shadows = LightShadows.None;
        }
        Log("Secret room: switch " + (sw != null) + ", hall outlet " + (outlet != null) + ", cut wire " + (src != null) + "/" + (rcv != null) + ", vault door " + (door != null) + "; switch starts on.");
    }

    // drop the secret room's fire-start markers (a fire should not start inside a room nobody can see)
    static bool InSecret(Vector3 p) { return SecretArea.Contains(p); }

    static GameObject Spawn(string prefab, string label, Vector3 at, Quaternion rot)
    {
        var src = Prefab(prefab);
        if (src == null) { Warn("Secret room: prefab " + prefab + " missing."); return null; }
        var go = Object.Instantiate(src.gameObject, wing);
        go.name = src.name + " (Lodge " + label + ")";
        go.SetActive(true);
        go.transform.rotation = rot;
        go.transform.position = at;
        return go;
    }

    static Material wireMat;
    static GameObject Wire(string label, Vector3[] pts)
    {
        if (wireMat == null)
            wireMat = AssetDatabase.FindAssets("t:Material").Select(AssetDatabase.GUIDToAssetPath)
                .Select(p => AssetDatabase.LoadAssetAtPath<Material>(p))
                .FirstOrDefault(m => m != null && m.shader != null && m.shader.name == "Embr/ElectricityWire" && m.name.StartsWith("Black"))
                ?? AssetDatabase.FindAssets("t:Material").Select(AssetDatabase.GUIDToAssetPath)
                .Select(p => AssetDatabase.LoadAssetAtPath<Material>(p))
                .FirstOrDefault(m => m != null && m.shader != null && m.shader.name == "Embr/ElectricityWire");
        if (wireMat == null) Warn("Secret room: no Embr/ElectricityWire material; wires will not glow.");
        var go = new GameObject("PowerLine (Secret " + label + ")");
        go.transform.SetParent(wing, false);
        go.transform.position = pts[0];
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.positionCount = pts.Length;
        lr.SetPositions(pts.Select(p => p - pts[0]).ToArray());
        lr.widthMultiplier = 0.1f;
        lr.textureMode = LineTextureMode.Tile;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.sharedMaterial = wireMat != null ? wireMat : blackMetal;
        var le = go.AddComponent<LineEditor>();
        le.lineRenderer = lr;
        le.doEffects = true;
        le.GUID = System.Guid.NewGuid().ToString();
        return go;
    }

    // set a component's object field through serialization (works for private [SerializeField] fields too)
    static void Set(GameObject on, string component, string field, GameObject target, string targetComponent)
    {
        if (on == null || target == null) return;
        var c = on.GetComponent(component);
        if (c == null) { Warn("Secret room: " + on.name + " has no " + component + "."); return; }
        var so = new SerializedObject(c);
        var p = so.FindProperty(field);
        if (p == null) { Warn("Secret room: " + component + " has no field " + field + "."); return; }
        p.objectReferenceValue = targetComponent == null ? (Object)target.GetComponent("LineEditor") : target.GetComponent(targetComponent);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
