using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Muse.Platforms;

namespace EmbrModMenu
{
    // Embr Mod Menu: the F1 menu (player, world, visual, fun, wacky, debug, network), rainbow fire, map
    // boundaries switch, and the Rescue Belt in the loadout's belt slot. Works on its own; Custom Rescue
    // Maps and L2EmbrSurf add their own tabs through MenuApi when they are installed.
    [BepInPlugin(Guid, "Embr Mod Menu", "1.0.1")]
    public class ModMenuPlugin : BaseUnityPlugin
    {
        public const string Guid = "com.embrmods.modmenu";
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            Migrate.FromOldConfig(Config, new[] { "ModMenu", "Belt" });
            Belt.Init(Config);
            MapBounds.Init(Config);
            ModMenu.Init(Config, gameObject);
            new Harmony(Guid).PatchAll();
            Log.LogInfo("Embr Mod Menu loaded. Press " + ModMenu.Key.Value + " in game.");
        }
    }

    // Settings used to live in the all-in-one plugin's config (com.embrmods.custommaps.cfg). The first
    // time this mod runs, its sections are copied over so nothing is lost.
    internal static class Migrate
    {
        internal static void FromOldConfig(BepInEx.Configuration.ConfigFile cfg, string[] sections)
        {
            try
            {
                if (File.Exists(cfg.ConfigFilePath)) return;
                string old = Path.Combine(Paths.ConfigPath, "com.embrmods.custommaps.cfg");
                if (!File.Exists(old)) return;
                var sb = new StringBuilder();
                bool keep = false;
                foreach (var line in File.ReadAllLines(old))
                {
                    var t = line.Trim();
                    if (t.StartsWith("[") && t.EndsWith("]")) keep = sections.Contains(t.Substring(1, t.Length - 2));
                    if (keep) sb.AppendLine(line);
                }
                if (sb.Length == 0) return;
                Directory.CreateDirectory(Path.GetDirectoryName(cfg.ConfigFilePath));
                File.WriteAllText(cfg.ConfigFilePath, sb.ToString());
                cfg.Reload();
            }
            catch { }
        }
    }

    // On-screen text for the Rescue Belt.
    [HarmonyPatch]
    internal static class BeltLanguagePatch
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(LanguageManager), "get_Item", new[] { typeof(string) });
        }

        private static bool Prefix(string __0, ref string __result)
        {
            string text = __0 != null ? Belt.GetText(__0) : null;
            if (text == null) return true;
            __result = text;
            return false;
        }
    }
}
