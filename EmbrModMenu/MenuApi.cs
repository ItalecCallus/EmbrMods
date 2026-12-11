using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace EmbrModMenu
{
    // For other mods (Custom Rescue Maps, L2EmbrSurf): add a tab to the mod menu and draw it in the
    // menu's style, show a toast, ask whether we host. Draw callbacks get (width, isHost) and return the
    // height they used, so the tab scrolls. The UI helpers only work inside a draw callback.
    public static class MenuApi
    {
        public class TabInfo { public string Name, Sub; public Func<float, bool, float> Draw; }
        internal static readonly List<TabInfo> Tabs = new List<TabInfo>();
        private static readonly List<Action<float, float>> huds = new List<Action<float, float>>();

        public static void AddTab(string name, string subtitle, Func<float, bool, float> draw)
        {
            Tabs.Add(new TabInfo { Name = name, Sub = subtitle, Draw = draw });
        }

        // drawn every frame in screen units of 900 px height (width, height), also while the menu is closed
        public static void AddHud(Action<float, float> draw) { huds.Add(draw); }
        internal static void RaiseHud(float w, float h)
        {
            foreach (var d in huds) { try { d(w, h); } catch (Exception e) { ModMenuPlugin.Log.LogWarning("HUD: " + e.Message); } }
        }

        public static Func<string, string> MapName = s => s;
        public static Func<bool> Surfing = () => false;
        internal static bool IsSurfing { get { try { return Surfing(); } catch { return false; } } }

        public static bool IsHost { get { return ModMenu.IsHost; } }
        public static bool MenuOpen { get { return ModMenu.MenuOpen; } }
        public static void Notify(string s) { ModMenu.Notify(s); }
        public static void Close() { if (ModMenu.I != null) ModMenu.I.SetOpen(false); }

        public static readonly Color Orange = ModMenu.Orange, Muted = ModMenu.Sub, Dim = ModMenu.Dim, Green = ModMenu.Green, Tile = ModMenu.Tile, Dark = ModMenu.Side;

        public static void Text(Rect r, string s, int size, Color c, bool heading = false, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false)
        { if (ModMenu.I != null) ModMenu.I.Text(r, s, size, c, heading, a, wrap); }
        public static void Fill(Rect r, Color c, int radius = 10) { if (ModMenu.I != null) ModMenu.I.Fill(r, c, radius); }
        public static void Section(float w, ref float y, string title) { Text(new Rect(0, y, w, 28), title, 20, Dim, true); y += 34; }
        public static void Toggle(Rect r, string name, string note, ConfigEntry<bool> e, bool allowed = true)
        { if (ModMenu.I != null) ModMenu.I.ToggleCard(r, name, note, e, allowed); }
        public static void Slider(Rect r, string name, ConfigEntry<int> e, int min, int max, string shown, int step = 5, bool enabled = true)
        { if (ModMenu.I != null) ModMenu.I.SliderCard(r, name, e, min, max, shown, step, enabled); }
        public static bool Button(Rect r, string label, bool primary = false)
        { return ModMenu.I != null && ModMenu.I.Btn(r, label, primary ? Green : Dark, Color.white); }
    }
}
