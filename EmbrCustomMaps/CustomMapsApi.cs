using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using EmbrModMenu;

namespace EmbrCustomMaps
{
    // For other mods built on Custom Rescue Maps (L2EmbrSurf): load their own map bundles and give them
    // a set of districts behind their own button on the tablet's main menu.
    public static class CustomMapsApi
    {
        // Loads every AssetBundle in 'folder' (call from your plugin's Awake).
        public static void LoadBundlesFrom(string folder) { Plugin.LoadBundles(folder, false); }

        // districts: "Id|Display Name|Scene=StockLevel,Scene=StockLevel;Id|Display Name|..." (max 7 maps each);
        // names: "Scene=Display Name,..."; describe: tablet description for a scene, or null for the stock one.
        public static void AddDistrictSet(string buttonLabel, string districts, string names, Func<string, string> describe)
        {
            District.AddSet(buttonLabel, districts, names, describe);
        }

        public static bool IsInstalled(string scene) { return Plugin.CustomScenes.Contains(scene); }
        public static string MapName(string scene) { return District.MapName(scene); }
    }

    // The mod menu's Maps tab. Only touched when Embr Mod Menu is installed.
    internal static class MenuTab
    {
        internal static void Register()
        {
            MenuApi.MapName = District.MapName;
            MenuApi.AddTab("Maps", "Your custom maps", Draw);
        }

        private static readonly Color[] Tints = { new Color(0.79f, 0.29f, 0.23f), new Color(0.23f, 0.56f, 0.35f), new Color(0.48f, 0.29f, 0.72f), new Color(0.79f, 0.54f, 0.16f) };

        private static float Draw(float w, bool host)
        {
            float y = 0;
            MenuApi.Section(w, ref y, "Custom maps");
            string cur = SceneManager.GetActiveScene().name;
            int i = 0;
            foreach (var m in District.Maps)
            {
                MenuApi.Fill(new Rect(0, y, w, 76), MenuApi.Tile, 12);
                MenuApi.Fill(new Rect(18, y + 12, 84, 52), Tints[i++ % Tints.Length], 8);
                MenuApi.Text(new Rect(120, y + 10, w - 300, 30), District.MapName(m.Key), 24, Color.white, true);
                bool loaded = Plugin.CustomScenes.Contains(m.Key);
                MenuApi.Text(new Rect(120, y + 42, w - 300, 20), (loaded ? "Installed" : "Map file missing") + " · based on " + m.Value + " · " + District.DistrictNameOf(m.Key), 13, MenuApi.Muted);
                bool here = string.Equals(cur, m.Key, StringComparison.OrdinalIgnoreCase);
                MenuApi.Fill(new Rect(w - 150, y + 16, 132, 44), here ? MenuApi.Green : MenuApi.Dark, 10);
                MenuApi.Text(new Rect(w - 150, y + 16, 132, 44), here ? "Playing now" : "On the tablet", 14, Color.white, false, TextAnchor.MiddleCenter);
                y += 88;
            }
            if (District.Maps.Count == 0) { MenuApi.Text(new Rect(0, y, w, 24), "No custom maps configured.", 15, MenuApi.Muted); y += 36; }
            string buttons = District.Sets.Count > 0 ? ", or the " + string.Join(" / ", District.Sets.ConvertAll(s => s.Label).ToArray()) + " button" : "";
            MenuApi.Text(new Rect(0, y + 4, w, 44), "Start a custom map from the lobby tablet: Play" + buttons + ". Switching maps mid-game from this menu isn't supported: the game sets up each mission when it is chosen on the tablet.", 13, MenuApi.Muted, false, TextAnchor.UpperLeft, true);
            y += 60;
            float c3 = (w - 28) / 3;
            if (MenuApi.Button(new Rect(0, y, c3, 52), "Open maps folder"))
                Application.OpenURL("file:///" + Path.Combine(BepInEx.Paths.PluginPath, "EmbrCustomMaps/maps").Replace('\\', '/'));
            if (MenuApi.Button(new Rect(c3 + 14, y, c3, 52), "Open settings file"))
                Application.OpenURL("file:///" + BepInEx.Paths.ConfigPath.Replace('\\', '/'));
            if (MenuApi.Button(new Rect(2 * (c3 + 14), y, c3, 52), "Open log"))
                Application.OpenURL("file:///" + Path.Combine(BepInEx.Paths.BepInExRootPath, "LogOutput.log").Replace('\\', '/'));
            return y + 64;
        }
    }
}
