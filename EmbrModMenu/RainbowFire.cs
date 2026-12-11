using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace EmbrModMenu
{
    // Rainbow fire for every kind of flame (Mod menu > World > Rainbow fire). Local look only.
    //
    // The game's own switch (FireGridManager.SetFireType) only swaps the particle prefab that new
    // fire objects would be built from and the volumetric colour gradient, without redrawing the
    // gradient texture. Burning cells take their flames from ObjectPoolManager's three pools
    // (floor, wall, ceiling), which the switch never touches, and its rainbow pool is never filled.
    // So with it on:
    //   * floor flames come from our own pool of the game's rainbow fire prefab;
    //   * wall and ceiling flames keep their shapes but get rainbow colours;
    //   * every volumetric flame (the glowing "sparkly" fire) gets the rainbow gradient, redrawn.
    // Turning it off puts everything back.
    internal static class RainbowFire
    {
        internal const ushort PoolType = 77;               // marks a FireObject that holds one of our flames
        private const int MaxFlames = 160;

        private static bool applied;                       // state currently on screen
        private static ParticleSystem prefab;
        private static readonly Stack<ParticleSystem> free = new Stack<ParticleSystem>();
        private static readonly Dictionary<FireObject, ParticleSystem> used = new Dictionary<FireObject, ParticleSystem>();
        private static readonly Dictionary<int, Saved> tinted = new Dictionary<int, Saved>();
        private static readonly HashSet<int> rampDone = new HashSet<int>();
        private static Gradient hues;
        private static bool warned;

        private class Saved
        {
            public ParticleSystem ps;
            public ParticleSystem.MinMaxGradient start;
            public bool lifeOn;
            public ParticleSystem.MinMaxGradient life;
        }

        internal static IEnumerable<ParticleSystem> Flames()
        {
            foreach (var ps in used.Values) if (ps != null) yield return ps;
            foreach (var ps in free) if (ps != null) yield return ps;
        }

        internal static bool On { get { return ModMenu.I != null && ModMenu.RainbowFire.Value; } }

        internal static void OnSceneLoaded()
        {
            free.Clear(); used.Clear(); tinted.Clear(); rampDone.Clear(); prefab = null; applied = false;
        }

        // called once a second from the menu
        internal static void Tick(FireGridManager g)
        {
            bool want = On;
            if (g != null && g.RainbowFire != want) g.SetFireType(want);
            Volumetric(want);
            Tint(want);
            // flames of fire objects that were destroyed
            foreach (var k in used.Keys.Where(k => k == null).ToList()) { Release(used[k]); used.Remove(k); }
            if (want == applied) return;
            applied = want;
            // swap the flames that are burning right now
            foreach (var fo in Object.FindObjectsOfType<FireObject>())
            {
                if (fo.fireEffect == null) continue;
                ushort type = Traverse.Create(fo).Field("fireParticlePoolType").GetValue<ushort>();
                if (want ? type == 0 : type == PoolType)
                {
                    fo.ReturnFireFXToPool();
                    fo.GetFireFXFromPool();
                }
            }
        }

        private static Gradient Hues()
        {
            if (hues != null) return hues;
            hues = new Gradient();
            hues.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.15f, 0.15f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.05f), 0.17f),
                new GradientColorKey(new Color(1f, 0.95f, 0.1f), 0.33f), new GradientColorKey(new Color(0.15f, 1f, 0.3f), 0.5f),
                new GradientColorKey(new Color(0.1f, 0.8f, 1f), 0.67f), new GradientColorKey(new Color(0.35f, 0.3f, 1f), 0.83f),
                new GradientColorKey(new Color(1f, 0.25f, 0.9f), 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return hues;
        }

        // ---- floor flames
        private static ParticleSystem Prefab()
        {
            if (prefab != null) return prefab;
            var g = Object.FindObjectOfType<FireGridManager>();
            if (g != null) prefab = g.rainbowParticleSystem;
            if (prefab == null && ObjectPoolManager.instance != null) prefab = ObjectPoolManager.instance.rainbowParticleSystem;
            if (prefab == null && !warned) { warned = true; ModMenuPlugin.Log.LogWarning("Rainbow fire: this map has no rainbow flame prefab; floor flames stay orange."); }
            return prefab;
        }

        // after the game picked a pooled flame for a fire object
        internal static void AfterGet(FireObject fo)
        {
            if (!On || fo == null || fo.fireEffect == null) return;
            var t = Traverse.Create(fo).Field("fireParticlePoolType");
            if (t.GetValue<ushort>() != 0 || used.Count >= MaxFlames) return;   // walls and ceilings are tinted instead
            var ps = Take();
            if (ps == null) return;
            if (ObjectPoolManager.instance != null) ObjectPoolManager.instance.StopDefualtFire(fo.position);
            ps.transform.position = fo.position;
            ps.gameObject.SetActive(true);
            ps.Play(true);
            fo.fireEffect = ps;
            t.SetValue(PoolType);
            used[fo] = ps;
        }

        // before the game returns a flame; true = it was ours and is handled
        internal static bool BeforeReturn(FireObject fo)
        {
            var t = Traverse.Create(fo).Field("fireParticlePoolType");
            if (t.GetValue<ushort>() != PoolType) return false;
            ParticleSystem ps;
            if (used.TryGetValue(fo, out ps)) { used.Remove(fo); Release(ps); }
            else if (fo.fireEffect != null) Release(fo.fireEffect);
            fo.fireEffect = null;
            t.SetValue((ushort)0);
            return true;
        }

        private static ParticleSystem Take()
        {
            while (free.Count > 0) { var f = free.Pop(); if (f != null) return f; }
            var pre = Prefab();
            if (pre == null) return null;
            var ps = Object.Instantiate(pre);
            ps.name = "Rainbow Fire (mod)";
            return ps;
        }

        private static void Release(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            ps.gameObject.SetActive(false);
            free.Push(ps);
        }

        // ---- wall and ceiling flames: same shapes, rainbow colours
        private static void Tint(bool on)
        {
            var pm = ObjectPoolManager.instance;
            if (pm == null) return;
            if (on)
            {
                foreach (var f in new[] { "wallFireParticleSystemPool", "ceilingFireParticleSystemPool" })
                {
                    var pool = Traverse.Create(pm).Field(f).GetValue() as System.Array;
                    if (pool == null) continue;
                    foreach (var item in pool)
                    {
                        var root = item != null ? Traverse.Create(item).Field("particles").GetValue<ParticleSystem>() : null;
                        if (root == null) continue;
                        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) TintOne(ps);
                    }
                }
            }
            else if (tinted.Count > 0)
            {
                foreach (var s in tinted.Values)
                {
                    if (s.ps == null) continue;
                    var main = s.ps.main; main.startColor = s.start;
                    var col = s.ps.colorOverLifetime; col.enabled = s.lifeOn; col.color = s.life;
                }
                tinted.Clear();
            }
        }

        private static void TintOne(ParticleSystem ps)
        {
            int id = ps.GetInstanceID();
            if (tinted.ContainsKey(id)) return;
            var main = ps.main;
            var col = ps.colorOverLifetime;
            tinted[id] = new Saved { ps = ps, start = main.startColor, lifeOn = col.enabled, life = col.color };
            var rain = new ParticleSystem.MinMaxGradient(Hues()) { mode = ParticleSystemGradientMode.RandomColor };
            main.startColor = rain;
            if (col.enabled)
            {
                // keep the fade in and out, drop the orange tint
                var g = col.color.gradient;
                if (g != null)
                {
                    var white = new Gradient();
                    white.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, g.alphaKeys);
                    col.color = new ParticleSystem.MinMaxGradient(white);
                }
            }
        }

        // ---- volumetric flames
        private static void Volumetric(bool on)
        {
            foreach (var v in Object.FindObjectsOfType<VolumetricFlameEffect>())
            {
                var want = on ? v.rainbowIncandescence : v.defaultIncandescence;
                if (want == null) continue;
                int id = v.GetInstanceID();
                bool isOn = rampDone.Contains(id);
                if (v.incandescence == want && isOn == on) continue;
                v.incandescence = want;
                try
                {
                    if (Traverse.Create(v).Field("incandescenceRamp").GetValue() != null) v.UpdateIncandescenceRampTexture();
                    var m = v as MultiVolumertricFlameEffect;
                    if (m != null && Traverse.Create(m).Field("incandescenceSecondaryRamp").GetValue() != null) m.UpdateIncandescenceSecondaryRampTexture();
                }
                catch (System.Exception e) { ModMenuPlugin.Log.LogWarning("Rainbow fire: " + e.Message); }
                if (on) rampDone.Add(id); else rampDone.Remove(id);
            }
        }
    }

    [HarmonyPatch(typeof(FireObject), "GetFireFXFromPool")]
    internal static class RainbowGetPatch
    {
        private static void Postfix(FireObject __instance) { RainbowFire.AfterGet(__instance); }
    }

    [HarmonyPatch(typeof(FireObject), "ReturnFireFXToPool")]
    internal static class RainbowReturnPatch
    {
        private static bool Prefix(FireObject __instance) { return !RainbowFire.BeforeReturn(__instance); }
    }
}
