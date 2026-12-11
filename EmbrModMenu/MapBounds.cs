using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace EmbrModMenu
{
    // No map boundaries (World tab, host). Embr keeps you in a level three ways (found in the stock scenes):
    //   - "Level Bounds" / "LevelBounds": invisible mesh-collider walls around the playable area, plus
    //     OutOfBoundsTeleport triggers ("TeleportRespawn*", "SpawnReset*") that put you back at your spawn;
    //   - stray "Invisible Wall" box colliders;
    //   - KillPit triggers that hurt you and respawn you.
    // With the switch on, the walls' colliders are turned off and both triggers do nothing. A safety net
    // brings you back to the spawn if you fall 300 m below it.
    internal static class MapBounds
    {
        internal static ConfigEntry<bool> Off;
        private static readonly List<Collider> disabled = new List<Collider>();
        private static string scene;
        private static List<Collider> walls;

        internal static void Init(ConfigFile cfg)
        {
            Off = cfg.Bind("ModMenu", "NoMapBoundaries", false, "Remove invisible walls, out-of-bounds teleports and kill pits (host/solo only).");
        }

        internal static bool Active { get { return Off != null && Off.Value && ModMenu.IsHost; } }

        // once a second from the menu
        internal static void Tick()
        {
            string now = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (now != scene) { scene = now; disabled.Clear(); walls = null; }
            if (Active)
            {
                if (walls == null) walls = new List<Collider>(Walls());   // one sweep per scene
                foreach (var c in walls) if (c != null && c.enabled) { c.enabled = false; disabled.Add(c); }
                var p = ModMenu.Local;
                if (p != null && p.transform.position.y < ModMenu.Spawn.y - 300f)
                {
                    p.transform.position = ModMenu.Spawn; if (p.rigidbody != null) { p.rigidbody.position = ModMenu.Spawn; p.rigidbody.velocity = Vector3.zero; }
                    ModMenu.Notify("Fell off the world: back to the start.");
                }
            }
            else if (disabled.Count > 0)
            {
                foreach (var c in disabled) if (c != null) c.enabled = true;
                disabled.Clear();
            }
        }

        internal static IEnumerable<Collider> Walls()
        {
            foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name;
                    if (n.IndexOf("Bounds", System.StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Invisible Wall", System.StringComparison.OrdinalIgnoreCase) < 0
                        && n.IndexOf("InvisibleWall", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    foreach (var c in t.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) yield return c;
                }
        }
    }

    [HarmonyPatch(typeof(OutOfBoundsTeleport), "OnTriggerEnter")]
    internal static class NoOutOfBoundsPatch
    {
        private static bool Prefix() { return !MapBounds.Active; }
    }

    [HarmonyPatch(typeof(KillPit), "OnTriggerEnter")]
    internal static class NoKillPitPatch
    {
        private static bool Prefix() { return !MapBounds.Active; }
    }
}
