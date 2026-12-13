using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using EmbrCustomMaps;

namespace L2EmbrSurf
{
    // L2EmbrSurf: Counter-Strike style surf for Embr. Surf movement (Surf.cs), the surf maps in their own
    // districts behind an "L2EmbrSurf" button on the tablet, course rules and HUD, and no map boundaries
    // on surf maps. Needs Embr Custom Rescue Maps (map loading, districts); adds a Surf tab to Embr Mod
    // Menu when that is installed.
    [BepInPlugin(Guid, "L2EmbrSurf", "1.1.1")]
    [BepInDependency("com.embrmods.custommaps", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("com.embrmods.modmenu", BepInDependency.DependencyFlags.SoftDependency)]
    public class SurfPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.embrmods.l2embrsurf";
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            FromOldConfig(new[] { "Surf", "L2EmbrSurf" });
            Surf.Init(Config);
            SurfMusic.Init(Config, Path.GetDirectoryName(Info.Location));
            bool enabled = Config.Bind("L2EmbrSurf", "Enabled", true, "Add the L2EmbrSurf button to the tablet's main menu. It opens a separate set of districts holding the surf maps.").Value;
            string label = Config.Bind("L2EmbrSurf", "ButtonLabel", "L2EmbrSurf", "Text on the tablet button.").Value;
            string districts = Config.Bind("L2EmbrSurf", "Districts",
                "SurfValley|Surf Valley|SurfFirstAve=RescueKilo,SurfCanyon=RescueOscar;SurfSummit|Surf Summit|SurfSummit=RescueUniform",
                "Districts behind the L2EmbrSurf button: Id|Display Name|Scene=StockLevel,Scene=StockLevel, districts separated by ';'. " +
                "A map only gets a pin once its bundle is installed.").Value;
            string names = Config.Bind("L2EmbrSurf", "MapNames", "SurfFirstAve=Skyline,SurfCanyon=Canyon Run,SurfSummit=Summit",
                "Comma-separated CustomScene=Display Name pairs for the surf maps.").Value;

            CustomMapsApi.LoadBundlesFrom(Path.Combine(Path.GetDirectoryName(Info.Location), "maps"));
            if (enabled) CustomMapsApi.AddDistrictSet(label, districts, names, Surf.Description);
            SurfUi.I = gameObject.AddComponent<SurfUi>();
            SurfUi.I.StartCoroutine(SurfMusic.LoadAll());
            new Harmony(Guid).PatchAll();
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.embrmods.modmenu")) SurfMenuTab.Register();
            Log.LogInfo("L2EmbrSurf loaded.");
        }

        // settings used to live in the all-in-one plugin's config: copy them over the first time
        private void FromOldConfig(string[] sections)
        {
            try
            {
                if (File.Exists(Config.ConfigFilePath)) return;
                string old = Path.Combine(Paths.ConfigPath, "com.embrmods.custommaps.cfg");
                if (!File.Exists(old)) return;
                var sb = new StringBuilder(); bool keep = false;
                foreach (var line in File.ReadAllLines(old))
                {
                    var t = line.Trim();
                    if (t.StartsWith("[") && t.EndsWith("]")) keep = sections.Contains(t.Substring(1, t.Length - 2));
                    if (keep) sb.AppendLine(line);
                }
                if (sb.Length == 0) return;
                File.WriteAllText(Config.ConfigFilePath, sb.ToString());
                Config.Reload();
            }
            catch { }
        }
    }

    // HUD, toasts and a few game queries, without needing the mod menu.
    internal class SurfUi : MonoBehaviour
    {
        internal static SurfUi I;
        private string toast; private float toastUntil;
        private GUIStyle label; private Texture2D panel;

        internal static bool IsHost { get { var gm = Muse.Multiplayer.GameManager.Instance; return gm == null || gm.IsServer; } }
        // the tablet, pause menu and mod menu all free the cursor: no surf input then
        internal static bool InputBlocked { get { return Cursor.lockState != CursorLockMode.Locked; } }
        internal static void Toast(string s) { if (I != null) { I.toast = s; I.toastUntil = Time.unscaledTime + 3.5f; } }

        private void Update() { Surf.Update(InputBlocked); SurfBounds.Tick(); SurfMusic.Tick(); }

        private void OnGUI()
        {
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = false, clipping = TextClipping.Overflow };
                panel = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave }; panel.SetPixel(0, 0, new Color(0, 0, 0, 0.5f)); panel.Apply();
            }
            float s = Mathf.Max(0.5f, Screen.height / 900f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            GUI.depth = -900;
            float W = Screen.width / s, H = Screen.height / s;
            Surf.DrawHud(this, W, H);
            if (toast != null && Time.unscaledTime < toastUntil)
            {
                HudPanel(new Rect(W / 2 - 220, H - 150, 440, 40));
                HudText(new Rect(W / 2 - 220, H - 150, 440, 40), toast, 16, Color.white);
            }
        }

        internal void HudText(Rect r, string s, int size, Color c)
        {
            label.fontSize = size;
            label.normal.textColor = new Color(0, 0, 0, 0.65f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, label);
            label.normal.textColor = c;
            GUI.Label(r, s, label);
        }

        internal void HudPanel(Rect r) { GUI.DrawTexture(r, panel); }
    }

    // Surf maps have no boundaries: the course is far outside the stock level's walls and out-of-bounds triggers.
    internal static class SurfBounds
    {
        private static string scene;
        internal static bool Active { get { return Surf.Course != null; } }

        internal static void Tick()
        {
            if (!Active) return;
            string now = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (now == scene) return;
            scene = now;
            int n = 0;
            foreach (var c in FindWalls()) if (c.enabled) { c.enabled = false; n++; }
            SurfPlugin.Log.LogInfo("Surf: removed " + n + " boundary walls.");
        }

        // The walls around a stock level, found two ways (names differ per level: "Level Bounds" on First Ave,
        // "LevelBounds" on Oscar, "Level Boundary" on Uniform; walls are "collider wall", "Cube"...):
        //  - every object whose name contains "Bound" or "Invisible Wall";
        //  - the parent of every OutOfBoundsTeleport trigger, when that parent is a small group (the
        //    triggers sit next to the walls), never a big level root.
        internal static IEnumerable<Collider> FindWalls()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var groups = new HashSet<Transform>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (n.IndexOf("Bound", System.StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Invisible Wall", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || n.IndexOf("InvisibleWall", System.StringComparison.OrdinalIgnoreCase) >= 0) groups.Add(t);
                }
            foreach (var tp in Resources.FindObjectsOfTypeAll<OutOfBoundsTeleport>())
            {
                if (tp == null || tp.gameObject.scene != scene || tp.transform.parent == null) continue;
                var parent = tp.transform.parent;
                if (parent.GetComponentsInChildren<Collider>(true).Length <= 24) groups.Add(parent);
            }
            var seen = new HashSet<Collider>();
            foreach (var g in groups)
                foreach (var c in g.GetComponentsInChildren<Collider>(true))
                    if (!c.isTrigger && seen.Add(c)) yield return c;
        }
    }

    [HarmonyPatch(typeof(OutOfBoundsTeleport), "OnTriggerEnter")]
    internal static class SurfNoOutOfBoundsPatch { private static bool Prefix() { return !SurfBounds.Active; } }

    [HarmonyPatch(typeof(KillPit), "OnTriggerEnter")]
    internal static class SurfNoKillPitPatch { private static bool Prefix() { return !SurfBounds.Active; } }

    // The Surf tab in Embr Mod Menu. Only touched when the mod menu is installed.
    internal static class SurfMenuTab
    {
        internal static void Register()
        {
            EmbrModMenu.MenuApi.Surfing = () => Surf.Surfing;
            EmbrModMenu.MenuApi.AddTab("Surf", "L2EmbrSurf movement", Draw);
        }

        private static float Draw(float w, bool host)
        {
            float y = 0, tw = (w - 12) / 2;
            EmbrModMenu.MenuApi.Section(w, ref y, Surf.Course != null ? "Surf (this is a surf map)" : "Surf movement");
            EmbrModMenu.MenuApi.Toggle(new Rect(0, y, tw, 56), "Surf movement everywhere", Surf.Course != null ? "Always on in surf maps" : "Slide steep slopes, air strafe", Surf.Anywhere);
            if (Surf.Course != null)
            {
                float bw = (tw - 12) / 2;
                if (EmbrModMenu.MenuApi.Button(new Rect(tw + 12, y + 4, bw, 48), "Restart course", true)) { EmbrModMenu.MenuApi.Close(); Surf.Restart(); }
                if (EmbrModMenu.MenuApi.Button(new Rect(tw + 24 + bw, y + 4, bw, 48), "Restart stage")) { EmbrModMenu.MenuApi.Close(); Surf.RestartStage(); }
            }
            y += 68;
            float s3 = (w - 24) / 3;
            EmbrModMenu.MenuApi.Slider(new Rect(0, y, s3, 84), "Air accelerate", Surf.AirAccel, 10, 1000, Surf.AirAccel.Value.ToString(), 10);
            EmbrModMenu.MenuApi.Slider(new Rect(s3 + 12, y, s3, 84), "Speed limit", Surf.MaxSpeed, 0, 120, Surf.MaxSpeed.Value == 0 ? "None" : Surf.MaxSpeed.Value + " m/s", 5);
            EmbrModMenu.MenuApi.Slider(new Rect(2 * (s3 + 12), y, s3, 84), "Gravity (sv_gravity)", Surf.Gravity, 200, 1600, Surf.Gravity.Value.ToString(), 50);
            y += 98;
            EmbrModMenu.MenuApi.Slider(new Rect(0, y, s3, 84), "Tickrate", Surf.Tickrate, 33, 128, Surf.Tickrate.Value.ToString(), 1);
            EmbrModMenu.MenuApi.Toggle(new Rect(s3 + 12, y + 14, s3, 56), "Auto bunnyhop", "Hold jump to keep hopping", Surf.AutoBhop);
            EmbrModMenu.MenuApi.Toggle(new Rect(2 * (s3 + 12), y + 14, s3, 56), "CS ground movement", "Surf maps: CS walk and jump", Surf.SourceGround);
            y += 98;
            EmbrModMenu.MenuApi.Toggle(new Rect(0, y, tw, 56), "Finishing wins the job", "Surf maps, host only", Surf.EndJob, host);
            var track = SurfMusic.TrackFor(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            EmbrModMenu.MenuApi.Fill(new Rect(tw + 12, y, tw, 56), EmbrModMenu.MenuApi.Tile, 12);
            EmbrModMenu.MenuApi.Text(new Rect(tw + 28, y + 6, tw - 32, 24), "Music", 18, Color.white, true);
            EmbrModMenu.MenuApi.Text(new Rect(tw + 28, y + 30, tw - 32, 20), track != null ? "Custom: " + track.Title : "The level's own music", 13, track != null ? EmbrModMenu.MenuApi.Orange : EmbrModMenu.MenuApi.Muted);
            y += 68;
            EmbrModMenu.MenuApi.Text(new Rect(0, y, w, 60), "CS:S movement port: values are CS:S server settings (1 unit = player height / 72). Air accelerate 150 is a normal surf server, 800 is easy mode, 10 is plain CS; gravity 800 and tickrate 66 are CS:S defaults (100 feels like most surf servers). Hold A or D and turn the mouse the same way to curve and gain speed. Keys: " + Surf.RestartKey.Value + " restart course, " + Surf.StageKey.Value + " restart stage. Surf maps have no fire and no map boundaries.", 12, EmbrModMenu.MenuApi.Muted, false, TextAnchor.UpperLeft, true);
            return y + 64;
        }
    }
}
