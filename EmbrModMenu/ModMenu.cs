using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EmbrModMenu
{
    // In-game mod menu (F1 by default), drawn with Unity's IMGUI in Embr's tablet colours.
    // Five tabs: Player (air control, movement, jump fatigue, abilities), World (fire, snow, lights,
    // sun), Maps, Debug (readouts, overlays, teleport) and Network (peers, direct-connection time).
    //
    // Everything that would change the game for other players, or is a plain cheat (no damage, infinite
    // water, fly, teleport, all World actions), only works while you are the host (solo counts as host).
    // Movement tuning (air control, speed, jump, carry, jump fatigue) is applied to your own character
    // only, which Embr simulates on your own PC, so it works in anyone's lobby.
    //
    // Settings are BepInEx config entries ([ModMenu] in com.embrmods.custommaps.cfg), saved on change.
    internal partial class ModMenu : MonoBehaviour
    {
        internal static ModMenu I;

        // ---- settings
        internal static ConfigEntry<KeyCode> Key;
        internal static ConfigEntry<int> AirControl, MoveSpeed, JumpHeight, CarrySpeed, FatigueBuild, FatigueRecovery;
        internal static ConfigEntry<bool> FatigueOn, InfiniteWater, NoDamage, Fly, DoubleJump;
        internal static ConfigEntry<int> FireSpread, Snowfall, Lights, SunHour, DirectSeconds;
        internal static ConfigEntry<bool> SunOverride, FallingSnow, FreezeFire, RainbowFire;
        internal static ConfigEntry<bool> ShowFps, ShowPosition, CellOverlay, WireOverlay;
        private static List<ConfigEntryBase> all = new List<ConfigEntryBase>();

        internal static void Init(ConfigFile cfg, GameObject host)
        {
            Key = B(cfg, "MenuKey", KeyCode.F1, "Key that opens and closes the mod menu.");
            AirControl = B(cfg, "AirControl", 100, "Base air control in percent (gear bonuses are added on top). Game default 100.");
            MoveSpeed = B(cfg, "MoveSpeed", 100, "Move speed in percent of normal.");
            JumpHeight = B(cfg, "JumpHeight", 100, "Jump strength in percent of normal.");
            CarrySpeed = B(cfg, "ClientCarrySpeed", 100, "Speed while carrying a client, in percent of normal.");
            FatigueOn = B(cfg, "JumpFatigue", true, "Jump fatigue (slowed down after long or repeated jumps). Off = never.");
            FatigueBuild = B(cfg, "JumpFatigueBuildUp", 100, "How fast jump fatigue builds up in the air, percent of normal.");
            FatigueRecovery = B(cfg, "JumpFatigueRecovery", 100, "How fast jump fatigue wears off on the ground, percent of normal.");
            InfiniteWater = B(cfg, "InfiniteWater", false, "Hose never runs dry (host/solo only).");
            NoDamage = B(cfg, "NoDamage", false, "Take no damage (host/solo only).");
            Fly = B(cfg, "Fly", false, "Fly through walls with WASD, Space up, Ctrl down, Shift faster (host/solo only).");
            DoubleJump = B(cfg, "DoubleJump", false, "Double jump without the gear perk.");
            FireSpread = B(cfg, "FireSpread", 100, "Fire spread rate in percent (host only).");
            FreezeFire = B(cfg, "FreezeFire", false, "Fires stop spreading but can still be put out (host only).");
            RainbowFire = B(cfg, "RainbowFire", false, "Rainbow-coloured fire (the game's own easter egg).");
            Snowfall = B(cfg, "Snowfall", 100, "Falling snow amount in percent, on maps that have it.");
            FallingSnow = B(cfg, "FallingSnow", true, "Show falling snow on maps that have it.");
            Lights = B(cfg, "InteriorLights", 100, "Brightness of the map's lamps and lights, percent.");
            SunOverride = B(cfg, "OverrideSun", false, "Move the sun to the hour below.");
            SunHour = B(cfg, "SunHour", 17, "Hour of the day for the sun when OverrideSun is on (0-23).");
            ShowFps = B(cfg, "ShowFps", false, "FPS counter in the top-right corner.");
            ShowPosition = B(cfg, "ShowPosition", false, "Position readout under the FPS counter.");
            CellOverlay = B(cfg, "FireCellOverlay", false, "Draw nearby fire cells: orange burning, blue wet, yellow electrified.");
            WireOverlay = B(cfg, "WiringOverlay", false, "Highlight switches, outlets and wire breaks and what powers them.");
            DirectSeconds = B(cfg, "DirectConnectSeconds", 3, "Seconds to try a direct connection before using the relay (game default 3).");
            InitExtras(cfg);
            InitFun(cfg);
            I = host.AddComponent<ModMenu>();
            SceneManager.sceneLoaded += (s, m) => { if (I != null) I.OnSceneLoaded(); };
        }

        private static ConfigEntry<T> B<T>(ConfigFile cfg, string key, T def, string desc)
        {
            var e = cfg.Bind("ModMenu", key, def, desc);
            all.Add(e);
            return e;
        }

        // ---- state
        private bool open;
        private int tab;
        // built-in tabs, then any tab other mods add through MenuApi.AddTab (Custom Rescue Maps: Maps; L2EmbrSurf: Surf)
        private class Tab { public string Name, Sub; public Func<float, bool, float> Draw; public Vector2 Scroll; public float Height; }
        private List<Tab> tabs;
        private List<Tab> Tabs
        {
            get
            {
                if (tabs != null && tabs.Count == 7 + MenuApi.Tabs.Count) return tabs;
                tabs = new List<Tab>
                {
                    new Tab { Name = "Player", Sub = "Movement, abilities, damage", Draw = DrawPlayer },
                    new Tab { Name = "World", Sub = "Fire, sun, snow, physics", Draw = DrawWorld },
                    new Tab { Name = "Visual", Sub = "Camera, HUD, lighting", Draw = DrawVisual },
                    new Tab { Name = "Fun", Sub = "Gadgets and tracking", Draw = DrawFun },
                    new Tab { Name = "Wacky", Sub = "Monkey balunkey", Draw = DrawWacky },
                };
                foreach (var t in MenuApi.Tabs) tabs.Add(new Tab { Name = t.Name, Sub = t.Sub, Draw = t.Draw });
                tabs.Add(new Tab { Name = "Debug", Sub = "Clients, overlays, teleport", Draw = DrawDebug });
                tabs.Add(new Tab { Name = "Network", Sub = "Ping, relay, cross-play", Draw = DrawNetwork });
                return tabs;
            }
        }
        private bool prevControlsLocked, prevRotLock;
        private FireGridManager grid;
        private float gridOrigMult = -1f;
        private readonly Dictionary<int, float> lightOrig = new Dictionary<int, float>();
        private readonly Dictionary<int, float> snowOrig = new Dictionary<int, float>();
        private Light sun; private Quaternion sunRot; private float sunInt; private bool sunSaved;
        private float scanTimer, fps, fpsTimer; private int frames;
        private Vector3 spawn; private bool haveSpawn;
        private string toast; private float toastUntil;
        private bool flying;
        private Component[] wires = new Component[0];
        private float lastDirect = -1f;
        private int playerCount = 1;

        internal static bool IsHost
        {
            get
            {
                var gm = Muse.Multiplayer.GameManager.Instance;
                return gm == null || gm.IsServer;
            }
        }

        internal static EmbrPlayer Local { get { return EmbrPlayer.LocalEmbrPlayer; } }

        private void OnSceneLoaded()
        {
            grid = null; gridOrigMult = -1f; lightOrig.Clear(); snowOrig.Clear(); sunSaved = false; sun = null;
            haveSpawn = false; flying = false; scanTimer = 0f; wires = new Component[0];
            EmbrModMenu.RainbowFire.OnSceneLoaded();
            ExtrasSceneLoaded();
            FunSceneLoaded();
        }

        internal void Toast(string s) { toast = s; toastUntil = Time.unscaledTime + 3f; }
        internal static void Notify(string s) { if (I != null) I.Toast(s); }
        internal static bool MenuOpen { get { return I != null && I.open; } }
        internal void HudText(Rect r, string s, int size, Color c)
        {
            Text(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, size, new Color(0, 0, 0, 0.6f), true, TextAnchor.MiddleCenter);
            Text(r, s, size, c, true, TextAnchor.MiddleCenter);
        }
        internal void HudPanel(Rect r) { Fill(r, new Color(0, 0, 0, 0.5f), 10); }
        internal static Vector3 Spawn
        {
            get { return I != null && I.haveSpawn ? I.spawn : (Local != null ? Local.transform.position : Vector3.zero); }
        }

        // ================================================================== update
        private void Update()
        {
            if (Input.GetKeyDown(Key.Value)) SetOpen(!open);
            Belt.Ensure();
            frames++; fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f) { fps = frames / fpsTimer; frames = 0; fpsTimer = 0f; }

            var p = Local;
            if (p != null && !haveSpawn) { spawn = p.transform.position; haveSpawn = true; }
            bool host = IsHost;

            // cheats (host/solo only)
            if (p != null && host)
            {
                if (InfiniteWater.Value)
                {
                    var hose = Traverse.Create(p).Field("fireHose").GetValue<WaterJetController>();
                    if (hose != null && hose.WaterLevel < hose.maxWaterLevel) hose.WaterLevel = hose.maxWaterLevel;
                }
                Traverse.Create(p).Field("_debugInvincible").SetValue(NoDamage.Value);
                if (NoDamage.Value && p.Health < p.startingHealth) p.Health = p.startingHealth;
            }
            else if (p != null) Traverse.Create(p).Field("_debugInvincible").SetValue(false);
            if (flying && (!Fly.Value || !host || p == null)) StopFlying();
            UpdateExtras(p, host);
            UpdateFun(p, host);

            // world (re-applied every second: maps and lights appear while loading)
            scanTimer -= Time.unscaledDeltaTime;
            if (scanTimer <= 0f)
            {
                scanTimer = 1f;
                ApplyWorld(host);
                ApplyExtrasSlow(host);
                MapBounds.Tick();
                playerCount = FindObjectsOfType<EmbrPlayer>().Length;
                if (WireOverlay.Value) wires = FindObjectsOfType<MonoBehaviour>().Where(m => m is ElectricSource || m is ElectricityReceiver || m is Switch).Cast<Component>().ToArray();
            }
            if (DirectSeconds.Value != lastDirect)
            {
                var gm = Muse.Multiplayer.GameManager.Instance;
                if (gm != null) { Traverse.Create(gm).Field("forcePhotonThreshold").SetValue((float)DirectSeconds.Value); lastDirect = DirectSeconds.Value; }
            }
        }

        private void LateUpdate()
        {
            LateExtras();
            LateFun();
            if (!open) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        internal void SetOpen(bool o)
        {
            if (open == o) return;
            open = o;
            var p = Local;
            if (p != null && p.movementController != null)
            {
                if (o)
                {
                    prevRotLock = p.movementController.LockRotationForFilming;
                    p.movementController.AddMovementLock("ModMenu");
                    p.movementController.LockRotationForFilming = true;
                }
                else
                {
                    p.movementController.RemoveMovementLock("ModMenu");
                    p.movementController.LockRotationForFilming = prevRotLock;
                }
            }
            if (p != null && p.equipmentController != null)
            {
                if (o) { prevControlsLocked = p.equipmentController.ControlsLocked; p.equipmentController.ControlsLocked = true; }
                else p.equipmentController.ControlsLocked = prevControlsLocked;
            }
            if (!o && p != null) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        private FireGridManager Grid
        {
            get { if (grid == null) grid = FindObjectOfType<FireGridManager>(); return grid; }
        }

        private void ApplyWorld(bool host)
        {
            var g = Grid;
            if (g != null)
            {
                if (gridOrigMult < 0f) gridOrigMult = g.baseFireMultiplier;
                if (host) g.baseFireMultiplier = gridOrigMult * FireSpread.Value / 100f;
            }
            EmbrModMenu.RainbowFire.Tick(g);
            // lamps and lights (not the sun, not anything on a player)
            foreach (var l in FindObjectsOfType<Light>())
            {
                if (l.type == LightType.Directional || l.GetComponentInParent<EmbrPlayer>() != null) continue;
                float o;
                if (!lightOrig.TryGetValue(l.GetInstanceID(), out o)) { o = l.intensity; lightOrig[l.GetInstanceID()] = o; }
                l.intensity = o * Lights.Value / 100f;
            }
            // falling snow
            foreach (var s in FindObjectsOfType<SnowAbovePlayer>())
                foreach (var ps in s.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var em = ps.emission;
                    float o;
                    if (!snowOrig.TryGetValue(ps.GetInstanceID(), out o)) { o = em.rateOverTimeMultiplier; snowOrig[ps.GetInstanceID()] = o; }
                    em.rateOverTimeMultiplier = o * Snowfall.Value / 100f;
                    em.enabled = FallingSnow.Value;
                }
            // sun
            if (sun == null)
            {
                sun = RenderSettings.sun;
                if (sun == null) sun = FindObjectsOfType<Light>().Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
                sunSaved = false;
            }
            if (sun != null)
            {
                if (!sunSaved) { sunRot = sun.transform.rotation; sunInt = sun.intensity; sunSaved = true; }
                if (SunOverride.Value)
                {
                    float h = SunHour.Value;
                    float elev = Mathf.Sin((h - 6f) / 12f * Mathf.PI) * 70f;      // noon 70 deg, 6/18 h at the horizon
                    float yaw = (h - 12f) * 15f + sunRot.eulerAngles.y;
                    sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, -10f), yaw, 0f);
                    sun.intensity = sunInt * Mathf.Clamp01(elev / 25f + 0.15f);
                }
                else { sun.transform.rotation = sunRot; sun.intensity = sunInt; }
            }
        }

        // ---- host actions
        private void PutOutAll()
        {
            var g = Grid; if (g == null) { Toast("No fire on this map."); return; }
            foreach (var c in g.fireCells) { c.onFire = false; c.temperature = 0f; c.smoke = 0f; }
            Toast("All fires put out.");
        }

        private void ClearSmoke()
        {
            var g = Grid; if (g == null) return;
            foreach (var c in g.fireCells) c.smoke = 0f;
            Toast("Smoke cleared.");
        }

        private void StartFire()
        {
            var g = Grid; var p = Local;
            if (g == null || p == null || p.PlayerCamera == null) { Toast("Can't start a fire here."); return; }
            var cam = p.PlayerCamera.transform;
            Vector3 at = cam.position + cam.forward * 8f;
            foreach (var h in Physics.RaycastAll(cam.position, cam.forward, 40f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (h.collider.GetComponentInParent<EmbrPlayer>() == null) { at = h.point; break; }
            var near = g.fireCells.Where(c => (c.position - at).sqrMagnitude < 2.25f).OrderBy(c => (c.position - at).sqrMagnitude).ToList();
            var fuelled = near.Where(c => c.fuel > 0f).ToList();
            var light = (fuelled.Count > 0 ? fuelled : near).Take(4).ToList();
            foreach (var c in light) { c.temperature = 2000f; c.onFire = true; }
            Toast(light.Count > 0 ? "Fire started." : "No fire cells there.");
        }

        private void Teleport(Vector3 to)
        {
            var p = Local; if (p == null) return;
            p.transform.position = to;
            if (p.rigidbody != null) { p.rigidbody.position = to; p.rigidbody.velocity = Vector3.zero; }
            SetOpen(false);
        }

        // ---- fly (called from the movement patch)
        internal static bool DoFly(RigidbodyFirstPersonController rfpc)
        {
            var p = Local;
            if (I == null || p == null || rfpc != p.movementController || !Fly.Value || !IsHost) return false;
            var rb = p.rigidbody; if (rb == null) return false;
            if (!I.flying)
            {
                I.flying = true;
                rb.useGravity = false;
                foreach (var c in p.GetComponents<CapsuleCollider>()) c.enabled = false;
            }
            var cam = p.PlayerCamera != null ? p.PlayerCamera.transform : p.transform;
            Vector3 d = Vector3.zero;
            if (!I.open)
            {
                if (Input.GetKey(KeyCode.W)) d += cam.forward;
                if (Input.GetKey(KeyCode.S)) d -= cam.forward;
                if (Input.GetKey(KeyCode.D)) d += cam.right;
                if (Input.GetKey(KeyCode.A)) d -= cam.right;
                if (Input.GetKey(KeyCode.Space)) d += Vector3.up;
                if (Input.GetKey(KeyCode.LeftControl)) d -= Vector3.up;
            }
            float speed = Input.GetKey(KeyCode.LeftShift) ? 26f : 12f;
            rb.velocity = d.sqrMagnitude > 0.01f ? d.normalized * speed : Vector3.zero;
            return true;
        }

        private void StopFlying()
        {
            flying = false;
            var p = Local; if (p == null) return;
            if (p.rigidbody != null) p.rigidbody.useGravity = true;
            foreach (var c in p.GetComponents<CapsuleCollider>()) c.enabled = true;
        }

        // ================================================================== drawing
        internal static readonly Color Navy = C("13235c"), Side = C("0c1846"), Tile = C("1d3a8f"), TileHi = C("1d47a8"), Red = C("d42a2a"),
            RedDark = C("8f1717"), Orange = C("f58220"), Track = C("0a1440"), Green = C("17803f"), Sub = C("b9c6ee"), Dim = C("9fb0e0"), Blue = C("1d6fd6"), Line = C("2a4aa3");
        private static Color C(string hex) { Color c; ColorUtility.TryParseHtmlString("#" + hex, out c); return c; }

        private readonly Dictionary<string, GUIStyle> boxes = new Dictionary<string, GUIStyle>();
        private GUIStyle label, thumb, trackStyle;
        private Font bodyFont, headFont;
        private bool stylesReady;
        private Material glMat;

        private static Texture2D Round(Color col, int r)
        {
            int n = r * 2 + 4;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, r, n - r), cy = Mathf.Clamp(y + 0.5f, r, n - r);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    var c = col; c.a *= Mathf.Clamp01(r - d + 0.5f);
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            return t;
        }

        private GUIStyle Box(Color c, int r)
        {
            string k = ColorUtility.ToHtmlStringRGBA(c) + r;
            GUIStyle s;
            if (!boxes.TryGetValue(k, out s))
            {
                s = new GUIStyle { border = new RectOffset(r + 2, r + 2, r + 2, r + 2) };
                s.normal.background = Round(c, r);
                boxes[k] = s;
            }
            return s;
        }

        internal void Fill(Rect r, Color c, int radius = 10) { if (Event.current.type == EventType.Repaint) Box(c, radius).Draw(r, false, false, false, false); }

        private void Ready()
        {
            if (stylesReady) return;
            stylesReady = true;
            var fonts = Resources.FindObjectsOfTypeAll<Font>();
            Func<string[], Font> pick = ws => fonts.FirstOrDefault(f => ws.Any(w => f.name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0));
            headFont = pick(new[] { "BlackItalic", "HeavyItalic", "BoldItalic", "Black", "Heavy", "ExtraBold", "Bold" });
            bodyFont = pick(new[] { "SemiBold", "Medium", "Regular", "Bold" });
            ModMenuPlugin.Log.LogInfo("Mod menu fonts: " + (headFont != null ? headFont.name : "default") + " / " + (bodyFont != null ? bodyFont.name : "default") +
                " (available: " + string.Join(", ", fonts.Select(f => f.name).Distinct().Take(20).ToArray()) + ")");
            label = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0) };
            trackStyle = new GUIStyle();                                   // the track is drawn by Slider()
            thumb = new GUIStyle { fixedWidth = 22, fixedHeight = 22 };
            var tt = Round(Orange, 9);
            thumb.normal.background = tt; thumb.hover.background = tt; thumb.active.background = Round(Color.white, 9);
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader != null)
            {
                glMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                glMat.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
                glMat.SetInt("_ZWrite", 0);
            }
        }

        internal void Text(Rect r, string s, int size, Color col, bool head = false, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false)
        {
            label.font = head ? (headFont ?? bodyFont) : bodyFont;
            label.fontSize = size;
            label.fontStyle = head && (headFont == null || headFont.name.IndexOf("Italic", StringComparison.OrdinalIgnoreCase) < 0) ? FontStyle.BoldAndItalic : (head ? FontStyle.Normal : FontStyle.Bold);
            label.normal.textColor = col;
            label.alignment = a;
            label.wordWrap = wrap;
            GUI.Label(r, head ? s.ToUpperInvariant() : s, label);
        }

        // scrollbar in the menu's colours (a copy of the skin, so other mods' menus are untouched)
        private GUISkin skin;
        private GUISkin Skin()
        {
            if (skin != null) return skin;
            skin = Instantiate(GUI.skin);
            skin.hideFlags = HideFlags.HideAndDontSave;
            var bar = new GUIStyle(skin.verticalScrollbar) { fixedWidth = 10, border = new RectOffset(5, 5, 5, 5), margin = new RectOffset(8, 0, 0, 0), padding = new RectOffset(0, 0, 0, 0) };
            bar.normal.background = Round(Track, 5);
            var th = new GUIStyle(skin.verticalScrollbarThumb) { fixedWidth = 10, border = new RectOffset(5, 5, 5, 5) };
            th.normal.background = Round(Orange, 5); th.hover.background = th.normal.background; th.active.background = Round(Color.white, 5);
            skin.verticalScrollbar = bar;
            skin.verticalScrollbarThumb = th;
            skin.verticalScrollbarUpButton = new GUIStyle { fixedHeight = 0, fixedWidth = 0 };
            skin.verticalScrollbarDownButton = new GUIStyle { fixedHeight = 0, fixedWidth = 0 };
            skin.scrollView = new GUIStyle();
            return skin;
        }

        private bool Click(Rect r) { return GUI.Button(r, GUIContent.none, GUIStyle.none); }

        private int Slider(Rect r, int v, int min, int max, int step = 5)
        {
            Fill(new Rect(r.x, r.y + 7, r.width, 8), Track, 3);
            if (max > min) Fill(new Rect(r.x, r.y + 7, Mathf.Max(8f, (r.width - 11) * (v - min) / (float)(max - min) + 11), 8), GUI.enabled ? C("c96a1a") : Line, 3);
            float f = GUI.HorizontalSlider(new Rect(r.x, r.y, r.width, 22), v, min, max, trackStyle, thumb);
            int n = Mathf.RoundToInt(f / step) * step;
            return Mathf.Clamp(n, min, max);
        }

        internal void SliderCard(Rect r, string name, ConfigEntry<int> e, int min, int max, string shown, int step = 5, bool enabled = true)
        {
            Fill(r, Tile, 12);
            Text(new Rect(r.x + 16, r.y + 12, r.width - 110, 24), name, 15, Color.white);
            Text(new Rect(r.x + r.width - 110, r.y + 8, 94, 30), shown, 24, Orange, true, TextAnchor.MiddleRight);
            bool was = GUI.enabled; GUI.enabled = enabled;
            int v = Slider(new Rect(r.x + 16, r.y + 46, r.width - 32, 22), e.Value, min, max, step);
            GUI.enabled = was;
            if (v != e.Value) e.Value = v;
        }

        private void Pill(Rect r, bool on)
        {
            Fill(r, on ? Orange : Track, 14);
            Fill(new Rect(on ? r.xMax - 25 : r.x + 3, r.y + 3, 22, 22), Color.white, 11);
        }

        internal void ToggleCard(Rect r, string name, string note, ConfigEntry<bool> e, bool allowed = true)
        {
            Fill(r, Tile, 12);
            Text(new Rect(r.x + 16, r.y + 8, r.width - 90, 22), name, 15, allowed ? Color.white : Dim);
            Text(new Rect(r.x + 16, r.y + 29, r.width - 90, 18), allowed ? note : note + " · needs host", 12, Sub);
            Pill(new Rect(r.xMax - 64, r.y + (r.height - 28) / 2, 48, 28), e.Value);
            if (Click(r)) e.Value = !e.Value;
        }

        internal bool ActionCard(Rect r, string title, string sub, Color c, bool allowed)
        {
            Fill(r, allowed ? c : Side, 12);
            Text(new Rect(r.x + 16, r.y + 14, r.width - 32, 30), title, 22, allowed ? Color.white : Dim, true);
            Text(new Rect(r.x + 16, r.y + 46, r.width - 32, 20), allowed ? sub : "Only the host can do this", 13, allowed ? Color.white : Dim);
            return allowed && Click(r);
        }

        internal bool Btn(Rect r, string s, Color bg, Color fg, int size = 15)
        {
            Fill(r, bg, 10);
            Text(r, s, size, fg, false, TextAnchor.MiddleCenter);
            return Click(r);
        }

        private void OnGUI()
        {
            Ready();
            float s = Mathf.Max(0.5f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float W = Screen.width / s, H = Screen.height / s;
            GUI.depth = -1000;

            // corner readouts (also while closed)
            float ry = 8;
            if (ShowFps.Value) { Fill(new Rect(W - 128, ry, 120, 26), new Color(0, 0, 0, 0.55f), 6); Text(new Rect(W - 124, ry, 112, 26), "FPS " + Mathf.RoundToInt(fps), 14, C("9fe0b0"), false, TextAnchor.MiddleRight); ry += 30; }
            if (ShowPosition.Value && Local != null)
            {
                var pp = Local.transform.position;
                Fill(new Rect(W - 228, ry, 220, 26), new Color(0, 0, 0, 0.55f), 6);
                Text(new Rect(W - 224, ry, 212, 26), string.Format("POS {0:0.0}, {1:0.0}, {2:0.0}", pp.x, pp.y, pp.z), 14, C("9fe0b0"), false, TextAnchor.MiddleRight);
                ry += 30;
            }
            DrawHudExtras(W, H, ry);
            DrawHudFun(W, H);
            if (!capturing) MenuApi.RaiseHud(W, H);
            if (toast != null && Time.unscaledTime < toastUntil)
            {
                Fill(new Rect(W / 2 - 160, H - 90, 320, 40), Side, 10);
                Text(new Rect(W / 2 - 160, H - 90, 320, 40), toast, 16, Color.white, false, TextAnchor.MiddleCenter);
            }
            if (!open) return;

            float pw = 1120, ph = 744;
            var P = new Rect(Mathf.Round((W - pw) / 2), Mathf.Round((H - ph) / 2), pw, ph);
            Fill(new Rect(0, 0, W, H), new Color(0.05f, 0.07f, 0.1f, 0.55f), 0);
            Fill(new Rect(P.x - 6, P.y - 6, P.width + 12, P.height + 12), Orange, 22);
            Fill(P, Navy, 18);
            GUI.BeginGroup(P);

            // header
            Fill(new Rect(0, 0, pw, 68), Red, 16);
            Fill(new Rect(0, 40, pw, 28), Red, 0);
            Text(new Rect(28, 10, 300, 48), "Mod Menu", 40, Color.white, true);
            bool host = IsHost;
            int players = playerCount;
            string scene = SceneManager.GetActiveScene().name;
            string mapName = MenuApi.MapName(scene);
            Text(new Rect(260, 22, 520, 30), mapName + " · " + (host ? "Host" : "Guest") + " · " + Math.Max(1, players) + (players == 1 ? " player" : " players"), 14, Color.white);
            Fill(new Rect(pw - 196, 18, 118, 32), RedDark, 6);
            Text(new Rect(pw - 196, 18, 118, 32), Key.Value + " to close", 14, Color.white, false, TextAnchor.MiddleCenter);
            if (Btn(new Rect(pw - 68, 14, 40, 40), "X", RedDark, Color.white, 18)) SetOpen(false);

            // sidebar
            Fill(new Rect(0, 68, 220, ph - 68), Side, 0);
            var T = Tabs;
            if (tab >= T.Count) tab = 0;
            float th = Mathf.Min(60f, (ph - 190f) / T.Count);
            for (int i = 0; i < T.Count; i++)
            {
                var tr = new Rect(14, 80 + i * th, 192, th - 6);
                if (i == tab) { Fill(tr, TileHi, 10); Fill(new Rect(tr.x, tr.y, 4, tr.height), Orange, 0); }
                Text(new Rect(tr.x + 14, tr.y + 2, 170, 28), T[i].Name, 24, Color.white, true);
                Text(new Rect(tr.x + 14, tr.y + 29, 170, 18), T[i].Sub, 12, Sub);
                if (Click(tr)) tab = i;
            }
            Text(new Rect(14, ph - 90, 192, 76), "EmbrCustomMaps\nSettings marked host only work while you host (solo counts).", 12, Dim, false, TextAnchor.LowerLeft, true);

            var A = new Rect(248, 92, pw - 276, ph - 92 - 24);   // content area
            GUI.BeginGroup(A);
            float fy = A.height - 44;
            var view = new Rect(0, 0, A.width, fy - 14);
            var cur = T[tab];
            bool scrolls = cur.Height > view.height + 1;
            float w = scrolls ? A.width - 18 : A.width;
            var oldSkin = GUI.skin; GUI.skin = Skin();
            cur.Scroll = GUI.BeginScrollView(view, cur.Scroll, new Rect(0, 0, w, Mathf.Max(cur.Height, view.height)), false, false);
            float used = 0;
            try { used = cur.Draw(w, host); }
            catch (Exception e) { Text(new Rect(0, 0, w, 40), "This tab failed: " + e.Message, 14, Orange); }
            GUI.EndScrollView();
            GUI.skin = oldSkin;
            if (Event.current.type == EventType.Repaint) cur.Height = used;
            w = A.width;
            // footer
            if (Btn(new Rect(0, fy, 190, 44), "Reset to defaults", Track, Color.white))
                foreach (var e in all) if (e != Key) e.BoxedValue = e.DefaultValue;
            Text(new Rect(w - 440, fy, 430, 44), "Changes apply right away and are saved to the BepInEx config.", 13, Dim, false, TextAnchor.MiddleRight);
            GUI.EndGroup();
            GUI.EndGroup();
        }

        private static float GearBonus(PassiveEquipmentFunction f)
        {
            var p = Local;
            if (p == null || p.equipmentController == null || p.equipmentController.WearableEquipment == null) return 0f;
            float sum = 0f;
            foreach (var it in p.equipmentController.WearableEquipment)
                if (it != null && it.GearModifies != null)
                    foreach (var m in it.GearModifies) if (m.PassiveFunction == f) sum += m.value;
            return sum;
        }

        private float DrawPlayer(float w, bool host)
        {
            // air control
            var r = new Rect(0, 0, w, 124);
            Fill(r, Tile, 12);
            Text(new Rect(20, 12, 300, 34), "Air Control", 26, Color.white, true);
            Text(new Rect(w - 180, 8, 160, 40), AirControl.Value + "%", 34, Orange, true, TextAnchor.MiddleRight);
            int v = Slider(new Rect(20, 50, w - 40, 22), AirControl.Value, 0, 300, 5);
            if (v != AirControl.Value) AirControl.Value = v;
            float gear = GearBonus(PassiveEquipmentFunction.AIRCONTROL);
            float cx = 20;
            foreach (var chip in new[] { "Base " + AirControl.Value + "%", "Gear " + (gear >= 0 ? "+" : "") + gear + "%", "Total in air: " + (AirControl.Value + gear) + "%" })
            {
                float cw = chip.Length * 7.6f + 20;
                Fill(new Rect(cx, 86, cw, 26), chip.StartsWith("Total") ? Green : Side, 6);
                Text(new Rect(cx, 86, cw, 26), chip, 13, Color.white, false, TextAnchor.MiddleCenter);
                cx += cw + 10;
            }

            // movement sliders
            float cw3 = (w - 28) / 3;
            SliderCard(new Rect(0, 138, cw3, 84), "Move speed", MoveSpeed, 50, 250, MoveSpeed.Value + "%");
            SliderCard(new Rect(cw3 + 14, 138, cw3, 84), "Jump height", JumpHeight, 50, 250, JumpHeight.Value + "%");
            SliderCard(new Rect(2 * (cw3 + 14), 138, cw3, 84), "Client carry speed", CarrySpeed, 50, 250, CarrySpeed.Value + "%");

            // jump fatigue
            r = new Rect(0, 236, w, 112);
            Fill(r, Tile, 12);
            var cb = new Rect(20, 250, 26, 26);
            Fill(cb, FatigueOn.Value ? Orange : Track, 5);
            if (FatigueOn.Value)
            {
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(45f, new Vector2(cb.x + 13, cb.y + 12));
                Fill(new Rect(cb.x + 14, cb.y + 4, 4, 15), Color.white, 1);
                Fill(new Rect(cb.x + 8, cb.y + 16, 10, 4), Color.white, 1);
                GUI.matrix = m;
            }
            Text(new Rect(56, 247, 260, 32), "Jump fatigue", 22, Color.white, true);
            if (Click(new Rect(16, 246, 240, 34))) FatigueOn.Value = !FatigueOn.Value;
            string note = !FatigueOn.Value ? "Off: you are never slowed after a jump"
                : FatigueBuild.Value == 0 ? "Build-up 0%: no landing slowdown"
                : "Worst case 22% speed; back to full in " + (2.2f / (1.5f * FatigueRecovery.Value / 100f)).ToString("0.0") + " s";
            Text(new Rect(w - 420, 250, 400, 24), note, 13, Sub, false, TextAnchor.MiddleRight);
            float half = (w - 64) / 2;
            bool was = GUI.enabled; GUI.enabled = FatigueOn.Value;
            Color tc = FatigueOn.Value ? Color.white : Dim;
            Text(new Rect(20, 288, half - 80, 20), "Build-up while airborne", 15, tc);
            Text(new Rect(20 + half - 80, 284, 80, 26), FatigueBuild.Value + "%", 22, FatigueOn.Value ? Orange : Dim, true, TextAnchor.MiddleRight);
            v = Slider(new Rect(20, 314, half, 22), FatigueBuild.Value, 0, 200); if (v != FatigueBuild.Value) FatigueBuild.Value = v;
            Text(new Rect(44 + half, 288, half - 80, 20), "Recovery on the ground", 15, tc);
            Text(new Rect(44 + half + half - 80, 284, 80, 26), FatigueRecovery.Value + "%", 22, FatigueOn.Value ? Orange : Dim, true, TextAnchor.MiddleRight);
            v = Slider(new Rect(44 + half, 314, half, 22), FatigueRecovery.Value, 25, 400); if (v != FatigueRecovery.Value) FatigueRecovery.Value = v;
            GUI.enabled = was;

            // toggles
            float hw = (w - 12) / 2;
            ToggleCard(new Rect(0, 362, hw, 56), "Infinite water", "Your hose never runs dry", InfiniteWater, host);
            ToggleCard(new Rect(hw + 12, 362, hw, 56), "No damage", "Fire, gas, electricity, falls", NoDamage, host);
            ToggleCard(new Rect(0, 430, hw, 56), "Fly / noclip", "WASD, Space up, Ctrl down, Shift fast", Fly, host);
            ToggleCard(new Rect(hw + 12, 430, hw, 56), "Double jump", "Same as the gear perk", DoubleJump);
            return PlayerExtras(w, host, 500);
        }

        private float DrawWorld(float w, bool host)
        {
            float c3 = (w - 28) / 3;
            if (ActionCard(new Rect(0, 0, c3, 84), "Start fire", "Where you are looking", Red, host)) StartFire();
            if (ActionCard(new Rect(c3 + 14, 0, c3, 84), "Put out all fires", "Whole map", Blue, host)) PutOutAll();
            if (ActionCard(new Rect(2 * (c3 + 14), 0, c3, 84), "Clear smoke", "Removes all smoke", Tile, host)) ClearSmoke();
            float hw = (w - 14) / 2;
            SliderCard(new Rect(0, 98, hw, 84), "Sun: time of day", SunHour, 0, 23, (SunHour.Value < 10 ? "0" : "") + SunHour.Value + ":00", 1, SunOverride.Value);
            SliderCard(new Rect(hw + 14, 98, hw, 84), "Snowfall", Snowfall, 0, 300, Snowfall.Value + "%", 10, FallingSnow.Value);
            SliderCard(new Rect(0, 196, hw, 84), host ? "Fire spread rate" : "Fire spread rate (host)", FireSpread, 0, 300, FireSpread.Value + "%", 10, host);
            SliderCard(new Rect(hw + 14, 196, hw, 84), "Lamps and lights", Lights, 0, 200, Lights.Value + "%", 10);
            float tw = (w - 12) / 2;
            ToggleCard(new Rect(0, 294, tw, 56), "Move the sun", "Uses the time-of-day slider", SunOverride);
            ToggleCard(new Rect(tw + 12, 294, tw, 56), "Falling snow", "Maps with snow only", FallingSnow);
            ToggleCard(new Rect(0, 362, tw, 56), "Freeze fire", "Stops spreading; still put out by water", FreezeFire, host);
            ToggleCard(new Rect(tw + 12, 362, tw, 56), "Rainbow fire", "Every flame: floor, wall, ceiling, glow", RainbowFire);
            return WorldExtras(w, host, 432);
        }

        private static readonly KeyValuePair<string, Vector3>[] LodgeRooms =
        {
            new KeyValuePair<string, Vector3>("Foyer", new Vector3(12.5f, 5.2f, 7f)),
            new KeyValuePair<string, Vector3>("Great room", new Vector3(28f, 5.2f, 3f)),
            new KeyValuePair<string, Vector3>("Kitchen", new Vector3(24f, 5.2f, 12.5f)),
            new KeyValuePair<string, Vector3>("Library", new Vector3(14f, 5.2f, -1f)),
            new KeyValuePair<string, Vector3>("Upstairs hall", new Vector3(40.3f, 10f, 10f)),
            new KeyValuePair<string, Vector3>("Secret room", new Vector3(44.1f, 10f, 16.7f)),
            new KeyValuePair<string, Vector3>("Loft", new Vector3(30f, 19.6f, 6f)),
            new KeyValuePair<string, Vector3>("Front yard", new Vector3(2f, 6f, 7f)),
        };

        private float DrawDebug(float w, bool host)
        {
            float hw = (w - 12) / 2;
            ToggleCard(new Rect(0, 0, hw, 56), "FPS counter", "Top-right corner", ShowFps);
            ToggleCard(new Rect(hw + 12, 0, hw, 56), "Position readout", "World coordinates", ShowPosition);
            ToggleCard(new Rect(0, 68, hw, 56), "Fire-cell overlay", "Burning, wet, electrified cells near you", CellOverlay);
            ToggleCard(new Rect(hw + 12, 68, hw, 56), "Highlight wiring", "Switches, outlets, wire breaks", WireOverlay);
            Text(new Rect(0, 140, w, 30), host ? "Teleport to" : "Teleport to (host only)", 22, Dim, true);
            var rooms = new List<KeyValuePair<string, Vector3>>();
            if (haveSpawn) rooms.Add(new KeyValuePair<string, Vector3>("Where you started", spawn));
            if (SceneManager.GetActiveScene().name.IndexOf("Christmas", StringComparison.OrdinalIgnoreCase) >= 0) rooms.AddRange(LodgeRooms);
            float bw = (w - 30) / 4;
            for (int i = 0; i < rooms.Count && i < 12; i++)
            {
                var r = new Rect((i % 4) * (bw + 10), 178 + (i / 4) * 58, bw, 48);
                if (Btn(r, rooms[i].Key, host ? Side : Track, host ? Color.white : Dim, 14) && host) Teleport(rooms[i].Value);
            }
            float y = 178 + ((Math.Min(rooms.Count, 12) + 3) / 4) * 58 + 8;
            var g = Grid; var p = Local;
            string cell = "-";
            if (g != null && p != null && g.fireCells != null && g.fireCells.Count > 0)
            {
                Vector3 at = p.transform.position + Vector3.up;
                SimulationCell best = null; float bd = float.MaxValue;
                foreach (var c in g.fireCells) { float d = (c.position - at).sqrMagnitude; if (d < bd) { bd = d; best = c; } }
                if (best != null) cell = "wet " + best.wetness.ToString("0") + " · heat " + best.temperature.ToString("0") + (best.onFire ? " · burning" : "") + (best.electrified ? " · electrified" : "");
            }
            Fill(new Rect(0, y, w, 40), Track, 10);
            Text(new Rect(16, y, w - 32, 40), "FPS " + Mathf.RoundToInt(fps) + "     CELL " + cell + "     FIRES " + (g != null ? g.FireCount.ToString() : "-") + "     CELLS " + (g != null && g.fireCells != null ? g.fireCells.Count.ToString() : "-"), 13, C("9fe0b0"));
            return DebugExtras(w, host, y + 54);
        }

        private float DrawNetwork(float w, bool host)
        {
            // peers
            var rows = new List<string[]>();
            var gm = Muse.Multiplayer.GameManager.Instance;
            var local = NetworkedPlayerName();
            rows.Add(new[] { local + " (you)", host ? "Host" : "Guest", "-", "-" });
            if (gm != null)
            {
                try
                {
                    if (host)
                    {
                        var sd = Traverse.Create(gm).Field("serverData").GetValue();
                        var peers = sd != null ? Traverse.Create(sd).Field("peers").GetValue() as IDictionary : null;
                        if (peers != null)
                            foreach (var o in peers.Values)
                            {
                                var gp = o as Muse.Multiplayer.GamePeer; if (gp == null) continue;
                                rows.Add(new[] { gp.Player != null ? gp.Player.Name + " (" + gp.Player.Platform + ")" : "Joining...", Link(o), gp.Ping + " ms", (gp.ClientBytesPerSecond / 1024f).ToString("0.0") + " KB/s" });
                            }
                    }
                    else
                    {
                        var cd = Traverse.Create(gm).Field("clientData").GetValue();
                        var gp = cd != null ? Traverse.Create(cd).Field("peer").GetValue() as Muse.Multiplayer.GamePeer : null;
                        if (gp != null) rows.Add(new[] { "Host", Link(gp), gp.Ping + " ms", (gp.ClientBytesPerSecond / 1024f).ToString("0.0") + " KB/s" });
                    }
                }
                catch (Exception e) { rows.Add(new[] { "Couldn't read peers: " + e.GetType().Name, "", "", "" }); }
            }
            float[] cols = { 0, 0.46f, 0.68f, 0.84f };
            Fill(new Rect(0, 0, w, 38), Side, 10);
            string[] head = { "Player", "Connection", "Ping", "Data" };
            for (int c = 0; c < 4; c++) Text(new Rect(16 + cols[c] * (w - 32), 0, 200, 38), head[c], 14, Color.white);
            float y = 38;
            foreach (var row in rows.Take(8))
            {
                Fill(new Rect(0, y, w, 38), Tile, 0);
                Fill(new Rect(0, y, w, 1), Line, 0);
                for (int c = 0; c < 4; c++) Text(new Rect(16 + cols[c] * (w - 32), y, (c == 0 ? 0.44f : 0.2f) * (w - 32), 38), row[c], 14, c == 0 ? Color.white : Sub);
                y += 38;
            }
            y += 16;
            SliderCard(new Rect(0, y, w, 84), "Try a direct connection for", DirectSeconds, 3, 15, DirectSeconds.Value + " s", 1);
            Text(new Rect(16, y + 70, w - 32, 18), "Game default 3 s. After that the game uses a relay server, which adds lag. Applies to games you join or host from now on.", 12, Sub);
            y += 104;
            Fill(new Rect(0, y, w, 84), Track, 12);
            Text(new Rect(16, y + 10, w - 32, 64), "<b>Cross-play</b> is set in Embr's own Settings. Xbox and PC Game Pass always play together; Steam and PlayStation join each other when both have cross-play on. " +
                "Custom maps need EmbrCustomMaps, so only PC players with this mod can play them.", 13, C("d6def7"), false, TextAnchor.UpperLeft, true);
            return NetworkExtras(w, host, y + 98);
        }

        private static string Link(object peer)
        {
            string n = peer.GetType().Name;
            return n.IndexOf("Photon", StringComparison.OrdinalIgnoreCase) >= 0 ? "Relay" : "Direct";
        }

        private static string NetworkedPlayerName()
        {
            var lp = Muse.Multiplayer.Components.NetworkedPlayer.LocalPlayer;
            return lp != null && !string.IsNullOrEmpty(lp.PlayerName) ? lp.PlayerName : "You";
        }

        // ================================================================== overlays
        private void OnRenderObject()
        {
            if (glMat == null || Camera.current == null || Local == null) return;
            if (Camera.current != Local.PlayerCamera) return;
            if (!CellOverlay.Value && !WireOverlay.Value && !ExtraOverlays && !FunOverlays) return;
            glMat.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.LINES);
            if (CellOverlay.Value && Grid != null && Grid.fireCells != null)
            {
                Vector3 me = Local.transform.position;
                foreach (var c in Grid.fireCells)
                {
                    if ((c.position - me).sqrMagnitude > 225f) continue;
                    Color col;
                    if (c.electrified) col = Color.yellow;
                    else if (c.onFire) col = new Color(1f, 0.45f, 0.1f);
                    else if (c.wetness > 5f) col = new Color(0.3f, 0.6f, 1f);
                    else continue;
                    Cross(c.position, 0.25f, col);
                }
            }
            if (WireOverlay.Value)
                foreach (var w in wires)
                {
                    if (w == null) continue;
                    var gate = w as LogicGate;
                    bool on = gate != null ? gate.On : false;
                    var src = w as ElectricSource;
                    if (src != null && src.powerSource != null) { on = src.powerSource.On; Seg(w.transform.position, src.powerSource.transform.position, on ? Color.yellow : Color.gray); }
                    Cross(w.transform.position, 0.4f, on ? Color.yellow : Color.gray);
                }
            DrawExtraOverlays();
            DrawFunOverlays();
            GL.End();
            GL.PopMatrix();
        }

        private static void Seg(Vector3 a, Vector3 b, Color c) { GL.Color(c); GL.Vertex(a); GL.Vertex(b); }
        private static void Cross(Vector3 p, float s, Color c)
        {
            Seg(p - Vector3.right * s, p + Vector3.right * s, c);
            Seg(p - Vector3.up * s, p + Vector3.up * s, c);
            Seg(p - Vector3.forward * s, p + Vector3.forward * s, c);
        }
    }

    // ---- patches ---------------------------------------------------------------------------------

    // Gear-style bonuses for the local player: air control replaces the 100% base, the rest multiply.
    [HarmonyPatch(typeof(HeldEquipmentController), "GetPassiveModMultiplier")]
    internal static class PassiveModPatch
    {
        private static void Postfix(HeldEquipmentController __instance, PassiveEquipmentFunction function, ref float __result)
        {
            if (ModMenu.I == null || __instance.player == null || __instance.player != EmbrPlayer.LocalEmbrPlayer) return;
            switch (function)
            {
                case PassiveEquipmentFunction.AIRCONTROL: __result = __result - 1f + ModMenu.AirControl.Value / 100f; break;
                case PassiveEquipmentFunction.MOVESPEEDPLUS: __result *= ModMenu.MoveSpeed.Value / 100f; break;
                case PassiveEquipmentFunction.JUMPHEIGHTPLUS: __result *= ModMenu.JumpHeight.Value / 100f; break;
                case PassiveEquipmentFunction.INCREASECARRYSPEED: __result *= ModMenu.CarrySpeed.Value / 100f; break;
                case PassiveEquipmentFunction.LADDERCLIMBSPEED: __result *= ModMenu.LadderSpeed.Value / 100f; break;
                case PassiveEquipmentFunction.PHYSICSCARRYSPEED: __result *= ModMenu.HeavyCarry.Value / 100f; break;
            }
            // damage and reward scaling: host/solo only
            if (!ModMenu.IsHost) return;
            switch (function)
            {
                case PassiveEquipmentFunction.REDUCEDAMAGEFIRE:
                case PassiveEquipmentFunction.REDUCEINITIALDAMAGEFIRE: __result *= ModMenu.FireDamage.Value / 100f; break;
                case PassiveEquipmentFunction.REDUCEDAMAGEFALL: __result *= ModMenu.FallDamage.Value / 100f; break;
                case PassiveEquipmentFunction.REDUCEDAMAGEELEC:
                case PassiveEquipmentFunction.REDUCEINITIALDAMAGEELEC: __result *= ModMenu.ElecDamage.Value / 100f; break;
                case PassiveEquipmentFunction.REDUCEDAMAGEGAS:
                case PassiveEquipmentFunction.REDUCEINITIALDAMAGEGAS: __result *= ModMenu.GasDamage.Value / 100f; break;
                case PassiveEquipmentFunction.REDUCEDAMAGEEXPLOSION: __result *= ModMenu.BlastDamage.Value / 100f; break;
                case PassiveEquipmentFunction.REDUCEDAMAGEPHYSICS: __result *= ModMenu.ImpactDamage.Value / 100f; break;
                case PassiveEquipmentFunction.INCREASETIPS: __result *= ModMenu.TipBonus.Value / 100f; break;
            }
        }
    }

    // All damage: scales every drop in the local player's health, whatever caused it (host/solo only).
    [HarmonyPatch(typeof(EmbrPlayer), "Health", MethodType.Setter)]
    internal static class AllDamagePatch
    {
        private static void Prefix(EmbrPlayer __instance, ref float value)
        {
            if (ModMenu.I == null || ModMenu.AllDamage.Value == 100 || __instance != EmbrPlayer.LocalEmbrPlayer || !ModMenu.IsHost) return;
            float now = __instance.Health;
            if (value < now) value = now - (now - value) * ModMenu.AllDamage.Value / 100f;
        }
    }

    [HarmonyPatch(typeof(HeldEquipmentController), "HasPassiveMod")]
    internal static class HasPassiveModPatch
    {
        private static void Postfix(HeldEquipmentController __instance, PassiveEquipmentFunction function, ref bool __result)
        {
            if (ModMenu.I == null || __result || __instance.player == null || __instance.player != EmbrPlayer.LocalEmbrPlayer) return;
            switch (function)
            {
                case PassiveEquipmentFunction.DOUBLEJUMP: __result = ModMenu.DoubleJump.Value || (ModMenu.InfiniteJumps.Value && ModMenu.IsHost); break;
                case PassiveEquipmentFunction.HOLDCLIENTSFALL: __result = ModMenu.HoldClientsFalling.Value; break;
                case PassiveEquipmentFunction.PHYSICSCARRYSPEED: __result = ModMenu.HeavyCarry.Value != 100; break;
            }
        }
    }

    // Jump fatigue: the game keeps a 0..3 s timer that grows 1 s per second in the air and shrinks 1.5 s
    // per second on the ground; above 0.8 s a landing slows you (speed and jump divided by timer x 1.5).
    // Off: skip it entirely, as the Low/Micro Gravity mutators do. On: scale growth and recovery.
    [HarmonyPatch(typeof(RigidbodyFirstPersonController), "HandleJumpStall")]
    internal static class JumpStallPatch
    {
        private static bool Prefix(RigidbodyFirstPersonController __instance, out float __state)
        {
            __state = __instance.jumpStallTimer;
            var p = EmbrPlayer.LocalEmbrPlayer;
            if (ModMenu.I == null || p == null || __instance != p.movementController || ModMenu.FatigueOn.Value) return true;
            __instance.jumpStallTimer = 0f;
            if (__instance.WalkSpeedMultipliers != null) __instance.WalkSpeedMultipliers.Remove("JumpStall");
            __instance.JumpForceOverride = 0f;
            return false;
        }

        private static void Postfix(RigidbodyFirstPersonController __instance, float __state)
        {
            var p = EmbrPlayer.LocalEmbrPlayer;
            if (ModMenu.I == null || p == null || __instance != p.movementController || !ModMenu.FatigueOn.Value) return;
            float d = __instance.jumpStallTimer - __state;
            float k = d > 0f ? ModMenu.FatigueBuild.Value / 100f : ModMenu.FatigueRecovery.Value / 100f;
            __instance.jumpStallTimer = Mathf.Clamp(__state + d * k, 0f, 3f);
        }
    }

    [HarmonyPatch(typeof(RigidbodyFirstPersonController), "FixedUpdate")]
    internal static class FlyPatch
    {
        private static bool Prefix(RigidbodyFirstPersonController __instance) { return !ModMenu.DoFly(__instance); }
    }

    // Freeze fire: no heat moves between cells, so nothing new catches fire; water still works.
    [HarmonyPatch(typeof(FireGridManager), "UpdateHeat")]
    internal static class FreezeFirePatch
    {
        private static bool Prefix() { return ModMenu.I == null || !ModMenu.FreezeFire.Value || !ModMenu.IsHost; }
    }
}
