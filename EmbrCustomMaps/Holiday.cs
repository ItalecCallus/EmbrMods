// Holiday outfits for rescued clients in the scenes listed in [Holiday] Scenes:
//  - ugly Christmas sweaters, painted into the game's shirt slot (_Albedo2) using the shape
//    (alpha mask) of the game's own long-sleeve shirts, so they fit the body UVs;
//  - Santa hats, elf hats, bobble beanies and scarves, built from simple meshes and attached
//    to the head and neck bones.
// Everything is picked from the client's synced appearance values, so every player in a
// co-op game sees the same outfit on the same client.
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EmbrCustomMaps
{
    internal static class Holiday
    {
        static readonly HashSet<string> Scenes = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        internal static bool Sweaters = true;
        internal static bool Accessories = true;

        static Texture2D[] sweaterTextures;
        static readonly Dictionary<Color, Texture2D> colorTextures = new Dictionary<Color, Texture2D>();
        static Texture2D clearTexture;

        internal static void Configure(string scenes, bool sweaters, bool accessories)
        {
            Scenes.Clear();
            foreach (string s in (scenes ?? "").Split(new[] { ',' }))
                if (s.Trim().Length > 0) Scenes.Add(s.Trim());
            Sweaters = sweaters;
            Accessories = accessories;
            Plugin.Log.LogInfo("Holiday outfits: " + (Scenes.Count == 0 ? "no scenes" : string.Join(", ", new List<string>(Scenes).ToArray())) +
                               " (sweaters " + sweaters + ", hats/scarves " + accessories + ")");
        }

        internal static bool IsHolidayScene(GameObject go)
        {
            if (Scenes.Count == 0) return false;
            if (go != null && Scenes.Contains(go.scene.name)) return true;
            return Scenes.Contains(SceneManager.GetActiveScene().name);
        }

        internal static Texture2D ColorTex(Color c)
        {
            Texture2D t;
            if (!colorTextures.TryGetValue(c, out t) || t == null)
            {
                t = MeshKit.ColorTexture(c);
                Object.DontDestroyOnLoad(t);
                colorTextures[c] = t;
            }
            return t;
        }

        internal static Texture2D ClearTex()
        {
            if (clearTexture == null)
            {
                clearTexture = MeshKit.ColorTexture(new Color(0, 0, 0, 0), "Clear");
                Object.DontDestroyOnLoad(clearTexture);
            }
            return clearTexture;
        }

        // ---------------------------------------------------------------- sweaters

        internal static Texture2D GetSweater(VictimMeshRenderController c, int shirt, int pants, int skin)
        {
            if (sweaterTextures == null) BuildSweaters(c);
            if (sweaterTextures == null || sweaterTextures.Length == 0) return null;
            int i = Mathf.Abs(shirt * 7 + pants * 3 + skin) % sweaterTextures.Length;
            return sweaterTextures[i];
        }

        static Color32[] ReadTexture(Texture src, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tmp.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tmp.GetPixels32();
            Object.Destroy(tmp);
            return px;
        }

        static void BuildSweaters(VictimMeshRenderController c)
        {
            const int size = 512;
            var mask = new byte[size * size];
            int used = 0;
            if (c.shirtTextures != null)
            {
                foreach (var tex in c.shirtTextures)
                {
                    if (tex == null) continue;
                    var px = ReadTexture(tex, size, size);
                    for (int i = 0; i < px.Length; i++) if (px[i].a > mask[i]) mask[i] = px[i].a;
                    used++;
                }
            }
            if (used == 0)
            {
                Plugin.Log.LogWarning("Holiday: no shirt textures to take the sweater shape from.");
                sweaterTextures = new Texture2D[0];
                return;
            }

            var palettes = new[]
            {
                // base, accent, second accent
                new[] { new Color32(178, 28, 36, 255), new Color32(245, 245, 240, 255), new Color32(30, 110, 55, 255) },
                new[] { new Color32(24, 105, 52, 255), new Color32(245, 245, 240, 255), new Color32(196, 30, 40, 255) },
                new[] { new Color32(28, 40, 92, 255), new Color32(240, 240, 245, 255), new Color32(200, 40, 50, 255) },
                new[] { new Color32(120, 20, 40, 255), new Color32(236, 190, 70, 255), new Color32(245, 245, 240, 255) },
                new[] { new Color32(16, 72, 50, 255), new Color32(236, 190, 70, 255), new Color32(245, 245, 240, 255) },
                new[] { new Color32(230, 230, 225, 255), new Color32(196, 30, 40, 255), new Color32(30, 110, 55, 255) },
            };
            sweaterTextures = new Texture2D[palettes.Length];
            for (int v = 0; v < palettes.Length; v++)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
                {
                    name = "HolidaySweater_" + v,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                tex.SetPixels32(PaintSweater(v, palettes[v], mask, size));
                tex.Apply(true);
                Object.DontDestroyOnLoad(tex);
                sweaterTextures[v] = tex;
            }
            Plugin.Log.LogInfo("Holiday: built " + sweaterTextures.Length + " sweater patterns from " + used + " shirt shapes.");
        }

        static readonly string[] Snowflake =
        {
            "....#....",
            ".#..#..#.",
            "..#.#.#..",
            "...###...",
            "#########",
            "...###...",
            "..#.#.#..",
            ".#..#..#.",
            "....#....",
        };

        static readonly string[] Tree =
        {
            "....#....",
            "...###...",
            "..#####..",
            "...###...",
            "..#####..",
            ".#######.",
            "..#####..",
            ".#######.",
            "#########",
            "....#....",
            "....#....",
        };

        static readonly string[] Reindeer =
        {
            ".#.#......",
            "..#.......",
            ".##.......",
            "###.......",
            ".#########",
            "..########",
            "..##....##",
            "..#.....#.",
            "..#.....#.",
        };

        static bool Stamp(string[] art, int cx, int cy, int ox, int oy)
        {
            int lx = cx - ox, ly = cy - oy;
            if (ly < 0 || ly >= art.Length) return false;
            string row = art[art.Length - 1 - ly]; // textures are stored bottom-up
            if (lx < 0 || lx >= row.Length) return false;
            return row[lx] == '#';
        }

        static Color32 Shade(Color32 c, float f)
        {
            return new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), 255);
        }

        // Paints one sweater: knit stitches, zigzag bands, motif bands (snowflakes, trees,
        // reindeer), a polka-dot band and scattered snowflakes. Units are 4-pixel stitches.
        static Color32[] PaintSweater(int variant, Color32[] pal, byte[] mask, int size)
        {
            var px = new Color32[size * size];
            const int stitch = 4;
            int motifShift = variant * 5;

            for (int y = 0; y < size; y++)
            {
                int cy = y / stitch;
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x;
                    byte a = mask[i];
                    if (a == 0) { px[i] = new Color32(0, 0, 0, 0); continue; }
                    int cx = x / stitch;
                    Color32 col = pal[0];

                    // ribbed hem and cuffs every 32 rows of stitches
                    int band = cy % 32;
                    if (band < 2) col = pal[2];
                    else if (band == 2) col = pal[1];
                    else if (band >= 5 && band <= 8)
                    {
                        // zigzag
                        int tri = Mathf.Abs(((cx + motifShift) % 8) - 4);
                        if (band - 5 == tri / 1 || band - 5 == tri - 1) col = pal[1];
                    }
                    else if (band >= 11 && band <= 21)
                    {
                        int slot = (cx + motifShift) / 12;
                        int ox = slot * 12 + 1 - motifShift;
                        int kind = (slot + cy / 32 + variant) % 3;
                        bool hit = kind == 0 ? Stamp(Snowflake, cx, cy, ox, (cy / 32) * 32 + 12)
                                 : kind == 1 ? Stamp(Tree, cx, cy, ox, (cy / 32) * 32 + 11)
                                 : Stamp(Reindeer, cx, cy, ox, (cy / 32) * 32 + 12);
                        if (hit) col = kind == 1 ? pal[2] : pal[1];
                    }
                    else if (band == 24)
                    {
                        if ((cx + motifShift) % 4 == 0) col = pal[1];
                    }
                    else if (band >= 26 && band <= 29)
                    {
                        // checker of the two accents
                        if (((cx + band) / 2) % 2 == 0) col = band % 2 == 0 ? pal[1] : pal[2];
                    }

                    // knit "V" stitch shading inside each 4x4 cell plus a little per-stitch noise
                    int lx = x % stitch, ly = y % stitch;
                    float v = 1f - 0.10f * Mathf.Abs(lx - 1.5f) / 1.5f + (ly == 0 ? -0.06f : 0f);
                    float noise = ((cx * 73856093 ^ cy * 19349663 ^ variant * 83492791) & 15) / 15f;
                    v *= 0.96f + 0.06f * noise;
                    var shaded = Shade(col, v);
                    shaded.a = a;
                    px[i] = shaded;
                }
            }
            return px;
        }

        // ---------------------------------------------------------------- hats and scarves

        internal static Material MakeAccessoryMaterial(VictimMeshRenderController c, Color color)
        {
            Material m;
            var baseMat = c != null && c.victimMesh != null ? c.victimMesh.sharedMaterial : null;
            if (baseMat != null)
            {
                // Same toon shader as the client's body, with only the skin layer, coloured.
                m = new Material(baseMat) { name = "HolidayAccessory" };
                m.SetTexture("_Albedo", ColorTex(color));
                if (m.HasProperty("_Albedo2")) m.SetTexture("_Albedo2", ClearTex());
                if (m.HasProperty("_Albedo3")) m.SetTexture("_Albedo3", ClearTex());
            }
            else
            {
                var shader = Shader.Find("Standard");
                m = new Material(shader) { name = "HolidayAccessory", color = color };
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            }
            return m;
        }
    }

    // Lives on the client's VictimMeshRenderController object. Builds the hat and scarf once the
    // client is standing up, keeps them hidden whenever the body mesh is hidden (dead, skeleton).
    internal class HolidayAccessories : MonoBehaviour
    {
        internal VictimMeshRenderController controller;
        internal int seed;
        GameObject hat, scarf;
        readonly List<Material> materials = new List<Material>();

        static Mesh coneTall, coneMedium, brim, pompom, beanie, scarfRing, scarfTail, elfBrim;

        static readonly Color Red = new Color(0.78f, 0.08f, 0.1f);
        static readonly Color White = new Color(0.96f, 0.96f, 0.94f);
        static readonly Color Green = new Color(0.08f, 0.45f, 0.18f);
        static readonly Color Gold = new Color(0.93f, 0.74f, 0.25f);
        static readonly Color Navy = new Color(0.12f, 0.16f, 0.4f);

        static void EnsureMeshes()
        {
            if (coneTall != null) return;
            coneTall = MeshKit.Cone(0.27f, 0.62f, 18);
            coneMedium = MeshKit.Cone(0.29f, 0.5f, 18);
            brim = MeshKit.Torus(0.28f, 0.075f, 24, 10);
            elfBrim = MeshKit.Torus(0.28f, 0.05f, 24, 8);
            pompom = MeshKit.Sphere(0.085f, 10, 8);
            beanie = MeshKit.Sphere(0.3f, 18, 9, 0.5f);
            scarfRing = MeshKit.Torus(0.152f, 0.06f, 22, 10);
            scarfTail = MeshKit.Box(new Vector3(0.12f, 0.36f, 0.045f));
            foreach (var m in new[] { coneTall, coneMedium, brim, elfBrim, pompom, beanie, scarfRing, scarfTail })
                DontDestroyOnLoad(m);
        }

        void Start()
        {
            StartCoroutine(Build());
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        IEnumerator Build()
        {
            var victim = controller != null ? controller.GetComponentInParent<RescueVictim>() : null;
            Transform root = victim != null ? victim.transform : transform.root;
            Transform head = FindDeep(root, "head_JNT1") ?? FindDeep(root, "head1_head");
            Transform neck = FindDeep(root, "head1_neck") ?? head;
            if (head == null) { Plugin.Log.LogWarning("Holiday: client has no head bone; skipping hat."); yield break; }

            // Wait (up to 30 s) until the client stands upright, so the hat sits straight.
            for (float waited = 0f; waited < 30f; waited += 0.25f)
            {
                float s0 = Mathf.Max(root.lossyScale.y, 0.01f);
                if (Vector3.Dot(root.up, Vector3.up) > 0.95f && (head.position - root.position).y > 1.9f * s0) break;
                yield return new WaitForSeconds(0.25f);
            }

            EnsureMeshes();
            float s = Mathf.Max(root.lossyScale.y, 0.01f);
            Vector3 up = root.up, fwd = root.forward;
            var rng = new System.Random(seed);

            // Rest-pose measurements of RescueVictim4: head joint 2.20 m, top of head ~2.55 m,
            // neck ~1.88 m, head radius ~0.29 m.
            if (Holiday.Accessories)
            {
                int kind = rng.Next(100);
                if (kind < 50) hat = MakeHat("SantaHat", head, up, fwd, s, Red, White, coneTall, brim, true, -18f);
                else if (kind < 75) hat = MakeHat("ElfHat", head, up, fwd, s, Green, Red, coneMedium, elfBrim, true, -8f);
                else hat = MakeBeanie(head, up, s, rng.Next(2) == 0 ? Navy : Green, rng.Next(2) == 0 ? White : Red);

                if (rng.Next(100) < 75)
                {
                    Color sc = new[] { Red, Green, White, Gold }[rng.Next(4)];
                    scarf = MakeScarf(neck, root, up, fwd, s, sc);
                }
            }
        }

        GameObject Part(string name, Transform parent, Mesh mesh, Color color, Vector3 worldPos, Quaternion worldRot, float scale)
        {
            var go = new GameObject(name);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.localScale = Vector3.one * scale;
            go.transform.SetParent(parent, true);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = Holiday.MakeAccessoryMaterial(controller, color);
            materials.Add(mat);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        GameObject MakeHat(string name, Transform head, Vector3 up, Vector3 fwd, float s, Color body, Color trim, Mesh cone, Mesh ring, bool pom, float tiltBack)
        {
            Vector3 basePos = head.position + up * (0.27f * s) - fwd * (0.02f * s);
            Quaternion rot = Quaternion.LookRotation(fwd, up);
            Quaternion tilted = rot * Quaternion.Euler(tiltBack, 0f, 0f);
            var root = new GameObject(name);
            root.transform.position = basePos;
            root.transform.rotation = tilted;
            root.transform.SetParent(head, true);
            Part("Brim", root.transform, ring, trim, basePos, tilted, s);
            Part("Cone", root.transform, cone, body, basePos + tilted * Vector3.up * (0.03f * s), tilted, s);
            if (pom)
            {
                float coneHeight = cone.bounds.max.y;
                Part("Pompom", root.transform, pompom, trim, basePos + tilted * Vector3.up * ((coneHeight + 0.03f) * s), tilted, s);
            }
            return root;
        }

        GameObject MakeBeanie(Transform head, Vector3 up, float s, Color body, Color trim)
        {
            Vector3 basePos = head.position + up * (0.2f * s);
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, up);
            var root = new GameObject("Beanie");
            root.transform.position = basePos;
            root.transform.rotation = rot;
            root.transform.SetParent(head, true);
            Part("Dome", root.transform, beanie, body, basePos, rot, s * 1.02f);
            Part("Brim", root.transform, brim, trim, basePos, rot, s * 1.05f);
            Part("Pompom", root.transform, pompom, trim, basePos + up * (0.32f * s), rot, s * 1.2f);
            return root;
        }

        GameObject MakeScarf(Transform neck, Transform root, Vector3 up, Vector3 fwd, float s, Color color)
        {
            // Measured on RescueVictim4 (rest pose): neck 1.80-1.88 m, half-width 0.12 m, centred
            // 0.03 m forward; shoulders start at ~1.75 m; the chin juts forward from ~1.9 m, so the
            // wrap sits low (1.80 m) and is slightly flattened. The tail lies on the chest.
            Vector3 centre = root.position + up * (1.80f * s) + fwd * (0.03f * s);
            if (neck != null)
            {
                Vector3 n = neck.position;
                Vector3 flat = n - Vector3.Dot(n - root.position, up) * up; // neck position at the root's height
                centre = flat + up * (1.80f * s) + fwd * (0.03f * s);
            }
            Quaternion rot = Quaternion.LookRotation(fwd, up);
            var go = new GameObject("Scarf");
            go.transform.position = centre;
            go.transform.rotation = rot;
            go.transform.SetParent(neck != null ? neck : root, true);
            var wrap = Part("Wrap", go.transform, scarfRing, color, centre, rot * Quaternion.Euler(-6f, 0f, 0f), s);
            wrap.transform.localScale = new Vector3(1f, 0.8f, 1f) * wrap.transform.localScale.x;
            Vector3 tailPos = centre + fwd * (0.15f * s) + root.right * (0.07f * s) - up * (0.2f * s);
            Part("Tail", go.transform, scarfTail, color, tailPos, rot * Quaternion.Euler(-6f, 0f, 5f), s);
            return go;
        }

        void LateUpdate()
        {
            bool visible = controller != null && controller.victimMesh != null && controller.victimMesh.enabled;
            if (hat != null && hat.activeSelf != visible) hat.SetActive(visible);
            if (scarf != null && scarf.activeSelf != visible) scarf.SetActive(visible);
        }

        void OnDestroy()
        {
            if (hat != null) Destroy(hat);
            if (scarf != null) Destroy(scarf);
            foreach (var m in materials) if (m != null) Destroy(m);
        }
    }

    [HarmonyPatch(typeof(VictimMeshRenderController), "SetRandomTextures")]
    internal static class SweaterPatch
    {
        static void Postfix(VictimMeshRenderController __instance, int _ShirtTex, int _PantsTex, int _SkinTex)
        {
            try
            {
                if (!Holiday.Sweaters || !Holiday.IsHolidayScene(__instance.gameObject) || __instance.victimMesh == null) return;
                var tex = Holiday.GetSweater(__instance, _ShirtTex, _PantsTex, _SkinTex);
                if (tex != null) __instance.victimMesh.material.SetTexture("_Albedo2", tex);
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("Holiday sweater failed: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(VictimMeshRenderController), "SetHairColors")]
    internal static class AccessoriesPatch
    {
        static void Postfix(VictimMeshRenderController __instance, int hairColor, int beardColor)
        {
            try
            {
                if (!Holiday.Accessories || !Holiday.IsHolidayScene(__instance.gameObject)) return;
                if (__instance.GetComponent<HolidayAccessories>() != null) return; // appearance re-sent; keep the outfit
                var victim = __instance.GetComponentInParent<RescueVictim>();
                int seed = hairColor * 31 + beardColor * 17;
                if (victim != null) seed += victim.ShirtTex * 131 + victim.PantsTex * 53 + victim.myHair * 7;
                var acc = __instance.gameObject.AddComponent<HolidayAccessories>();
                acc.controller = __instance;
                acc.seed = seed;
            }
            catch (System.Exception e)
            {
                Plugin.Log.LogWarning("Holiday accessories failed: " + e.Message);
            }
        }
    }
}
