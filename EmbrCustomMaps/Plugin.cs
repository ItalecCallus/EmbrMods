using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EmbrCustomMaps
{
    // Loads Unity scene AssetBundles from BepInEx/plugins/EmbrCustomMaps/maps/
    // and swaps a stock mission scene for a custom one when the game loads it.
    //
    // Why this works: EmbrGameManager.DoLoadScene calls
    // SceneManager.LoadSceneAsync(sceneName) by name. Unity can load any scene
    // that lives in an AssetBundle that is already loaded, so we load the bundles
    // at startup and just change the name the game asks for.
    [BepInPlugin("com.embrmods.custommaps", "Embr Custom Rescue Maps", "1.0.0")]
    [BepInDependency("com.embrmods.modmenu", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static readonly Dictionary<string, string> Replacements =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal static readonly Dictionary<string, string> CustomToStock =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        internal static readonly HashSet<string> CustomScenes =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private ConfigEntry<string> replaceConfig;

        private static readonly string[] StockScenes =
        {
            "Title", "DummyMenu3", "Lobby", "Transition", "BossGingerbread", "BossIndiaNew",
            "EscapeHoneycomb", "EscapeLollipop", "FareTutorial", "NEWescapeHotel", "NEWescapeJuliett",
            "RescueAppleCrumble", "RescueCupcake", "RescueDonut", "RescueDonutGas", "RescueEcho2",
            "RescueFroyo", "RescueGamma4", "RescueHamster2", "RescueIceCream", "RescueJamba4",
            "RescueKilo", "RescueKiloGas", "RescueKitKat3", "RescueNovember", "RescueNovemberBox",
            "RescueOscar", "RescuePapa", "RescuePapaBox", "RescueUniform", "RescueVictor",
            "RescueWhiskey", "RescueWhiskeyGas", "RescueYankee", "WarrenTestOffice3",
            "WarrenTestOffice3Box", "RescueMarshmallow2"
        };

        private void Awake()
        {
            Log = Logger;

            replaceConfig = Config.Bind(
                "Maps", "Replace", "",
                "Optional. Comma-separated StockScene=CustomScene pairs: when the game loads the stock scene, " +
                "the custom scene is loaded instead. Empty (default) = stock levels are never replaced; " +
                "custom maps are only reached through the custom district.");

            foreach (string pair in replaceConfig.Value.Split(new[] { ',' }))
            {
                string[] parts = pair.Split(new[] { '=' });
                if (parts.Length == 2 && parts[0].Trim().Length > 0 && parts[1].Trim().Length > 0)
                {
                    Replacements[parts[0].Trim()] = parts[1].Trim();
                    CustomToStock[parts[1].Trim()] = parts[0].Trim();
                }
            }

            fixShaders = Config.Bind(
                "Maps", "FixShaders", true,
                "After a custom scene loads, swap each material's shader for the game's own shader " +
                "with the same name, if the game has it loaded. Fixes pink/invisible materials caused by " +
                "placeholder shaders from an AssetRipper export.");

            District.Configure(
                Config.Bind("District", "Enabled", true,
                    "Add a district to the lobby tablet's map holding the custom maps below.").Value,
                Config.Bind("District", "Id", "Holiday",
                    "Internal district name (no spaces). Used for the text key s_DistrictData_<Id>.").Value,
                Config.Bind("District", "Name", "Holiday District", "District name shown on the tablet.").Value,
                Config.Bind("District", "Maps", "FirstAveChristmas=RescueKilo",
                    "Up to 7 comma-separated CustomScene=StockLevel pairs, in pin order. The stock level supplies " +
                    "the portrait, job types, description, sounds and music.").Value,
                Config.Bind("District", "MapNames", "FirstAveChristmas=First Ave: Christmas",
                    "Comma-separated CustomScene=Display Name pairs shown on the tablet.").Value);
            Holiday.Configure(
                Config.Bind("Holiday", "Scenes", "FirstAveChristmas",
                    "Comma-separated custom scenes where rescued clients wear holiday outfits.").Value,
                Config.Bind("Holiday", "Sweaters", true,
                    "Dress clients in ugly Christmas sweaters in those scenes.").Value,
                Config.Bind("Holiday", "HatsAndScarves", true,
                    "Give clients Santa hats, elf hats, bobble beanies and scarves in those scenes.").Value);

            wireWidth = Config.Bind(
                "Maps", "WireWidthScale", 0.35f,
                "On custom maps, multiply the width of electrical wires (Embr/ElectricityWire lines) by this. " +
                "Live wires otherwise show as wide yellow bands. 1 = unchanged.");

            hideUnfixable = Config.Bind(
                "Maps", "HideUnfixable", true,
                "Hide objects on a custom map whose real shader can't be found in the game (they would " +
                "otherwise draw as flat white/red/yellow shapes).");

            LoadBundles(Path.Combine(Path.GetDirectoryName(Info.Location), "maps"), true);

            SceneManager.sceneLoaded += OnSceneLoaded;
            HarvestGameShaders();
            new Harmony("com.embrmods.custommaps").PatchAll();
            if (BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("com.embrmods.modmenu")) MenuTab.Register();
            Log.LogInfo("Embr Custom Maps loaded. Replacements: " + replaceConfig.Value);
        }

        private ConfigEntry<bool> fixShaders;

        // ---- Shader fix -------------------------------------------------------------------
        // The map bundle's materials use placeholder shaders (AssetRipper can't export Embr's real
        // shaders). The game's real shaders have the same names, so we swap them in. Real shaders are
        // only in memory while some game scene uses them, so we collect them from every stock scene
        // the player passes through (title, lobby, ...) and keep references so they stay loaded.
        private static readonly Dictionary<string, Shader> GameShaders = new Dictionary<string, Shader>();
        private static readonly HashSet<int> GameShaderIds = new HashSet<int>();
        private static readonly HashSet<int> PlaceholderIds = new HashSet<int>(); // shaders from map bundles
        private static bool inCustomScene;

        internal static void HarvestGameShaders()
        {
            if (inCustomScene) return; // anything new now could be one of the map's placeholders
            int before = GameShaders.Count;
            foreach (Shader s in Resources.FindObjectsOfTypeAll<Shader>())
            {
                if (s == null || !s.isSupported || PlaceholderIds.Contains(s.GetInstanceID())) continue;
                GameShaderIds.Add(s.GetInstanceID());
                if (!GameShaders.ContainsKey(s.name)) GameShaders[s.name] = s;
            }
            if (GameShaders.Count != before)
                Log.LogInfo("Collected game shaders: " + GameShaders.Count + " (+" + (GameShaders.Count - before) + ")");
        }

        // Some shaders (wires, holograms, water pools, projector lights) are only loaded by the game in
        // certain levels, but copies also live in the game's own Addressables bundles. Pull the shaders out
        // of those bundles once, so the map doesn't depend on which levels were played first.
        private static bool addressablesHarvested;
        private static readonly string[] ShaderSourceBundles = { "maingame_assets_all.bundle", "patch_assets_all.bundle" };

        // Shaders in these bundles are unnamed dependencies, so LoadAllAssets<Shader>() returns nothing.
        // Loading a named asset that uses them (found with UnityPy: the asset with the fewest dependencies)
        // brings the shader into memory. Loading a prefab asset does not instantiate it or run its scripts.
        private static readonly Dictionary<string, string[]> ShaderCarrierAssets = new Dictionary<string, string[]>
        {
            { "maingame_assets_all.bundle", new[] {
                "Assets/Prefabs/Networked Resources/Hazards/Cart.prefab",            // Embr/ElectricityWire
                "Assets/Prefabs/Networked Resources/Hazards/Power Outlet.prefab",    // Projector/Light
                "Assets/Prefabs/Networked Resources/Interactables/River.prefab",     // Embr/WaterPool
                "Assets/Prefabs/Networked Resources/Props/Physics/BoxCampaignDeliveryBox.prefab" } }, // Embr/HologramSimple
        };

        internal static void HarvestAddressablesShaders()
        {
            if (addressablesHarvested) return;
            addressablesHarvested = true;
            string dir = Path.Combine(Application.streamingAssetsPath, "aa/StandaloneWindows64");
            int added = 0;
            foreach (string file in ShaderSourceBundles)
            {
                try
                {
                    // If Addressables already has the bundle open, reuse it; opening it twice fails.
                    AssetBundle bundle = null;
                    bool openedHere = false;
                    foreach (AssetBundle b in AssetBundle.GetAllLoadedAssetBundles())
                        if (b != null && b.name != null && b.name.EndsWith(file, StringComparison.OrdinalIgnoreCase)) { bundle = b; break; }
                    if (bundle == null)
                    {
                        string path = Path.Combine(dir, file);
                        if (!File.Exists(path)) { Log.LogWarning("Shader source bundle not found: " + path); continue; }
                        bundle = AssetBundle.LoadFromFile(path);
                        openedHere = bundle != null;
                    }
                    if (bundle == null) { Log.LogWarning("Could not open " + file + " for shaders."); continue; }

                    string[] carriers;
                    if (ShaderCarrierAssets.TryGetValue(file, out carriers))
                        foreach (string asset in carriers)
                        {
                            UnityEngine.Object loaded = bundle.LoadAsset(asset);
                            if (loaded == null) Log.LogWarning("Shader carrier asset not found in " + file + ": " + asset);
                        }
                    // Everything those assets depend on is in memory now, including the shaders.
                    foreach (Shader s in Resources.FindObjectsOfTypeAll<Shader>())
                    {
                        if (s == null || !s.isSupported || PlaceholderIds.Contains(s.GetInstanceID())) continue;
                        GameShaderIds.Add(s.GetInstanceID());
                        if (!GameShaders.ContainsKey(s.name)) { GameShaders[s.name] = s; added++; }
                    }
                    // Unload(false) closes the file but keeps the loaded shaders alive (we hold references),
                    // so Addressables can still open the bundle normally later.
                    if (openedHere) bundle.Unload(false);
                }
                catch (Exception e)
                {
                    Log.LogWarning("Reading shaders from " + file + " failed: " + e.Message);
                }
            }
            Log.LogInfo("Shaders from game bundles: +" + added + " (total " + GameShaders.Count + ")");
        }

        // Effects whose real shader can't be found anywhere would draw as flat colour blobs; hide them.
        private static readonly HashSet<string> Unfixable = new HashSet<string>();
        private ConfigEntry<bool> hideUnfixable;

        private System.Collections.IEnumerator HideUnfixableRenderers(string sceneName)
        {
            var reported = new HashSet<string>();
            while (SceneManager.GetActiveScene().name == sceneName)
            {
                if (Unfixable.Count > 0)
                {
                    foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
                    {
                        if (!r.enabled) continue;
                        foreach (Material m in r.sharedMaterials)
                        {
                            if (m == null || m.shader == null || !PlaceholderIds.Contains(m.shader.GetInstanceID()) ||
                                !Unfixable.Contains(m.shader.name)) continue;
                            r.enabled = false;
                            if (reported.Add(m.shader.name))
                                Log.LogInfo("Hiding objects that use '" + m.shader.name + "' (no real shader available), e.g. '" + r.gameObject.name + "'.");
                            break;
                        }
                    }
                }
                yield return new WaitForSeconds(2f);
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!CustomScenes.Contains(scene.name))
            {
                if (scene.name != "Transition") inCustomScene = false;
                HarvestGameShaders();
                return;
            }
            inCustomScene = true;
            Log.LogInfo("Custom scene '" + scene.name + "' is now active.");
            if (fixShaders.Value) StartCoroutine(FixShadersRepeatedly(scene.name));
            if (fixShaders.Value && hideUnfixable.Value) StartCoroutine(HideUnfixableRenderers(scene.name));
            if (Mathf.Abs(wireWidth.Value - 1f) > 0.001f) StartCoroutine(ThinWires(scene.name));
        }

        private ConfigEntry<float> wireWidth;

        // Wires are LineRenderers drawn by the game's Embr/ElectricityWire shader; on custom maps a live
        // wire shows as a solid yellow band, so draw them as thin cords. Runs a few times because some
        // wires are created after load.
        private System.Collections.IEnumerator ThinWires(string sceneName)
        {
            var done = new HashSet<int>();
            float[] delays = { 0.5f, 3f, 10f };
            float waited = 0f;
            int total = 0;
            foreach (float at in delays)
            {
                yield return new WaitForSeconds(at - waited);
                waited = at;
                if (SceneManager.GetActiveScene().name != sceneName) yield break;
                foreach (var lr in UnityEngine.Object.FindObjectsOfType<LineRenderer>())
                {
                    var m = lr.sharedMaterial;
                    if (m == null || m.shader == null || m.shader.name.IndexOf("ElectricityWire", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (!done.Add(lr.GetInstanceID())) continue;
                    lr.widthMultiplier *= wireWidth.Value;
                    total++;
                }
            }
            Log.LogInfo("Wires: thinned " + total + " electrical wires (x" + wireWidth.Value + ").");
        }

        // Fire, smoke and other effects are spawned after the level loads, and the sky material isn't
        // on any object, so instead of walking scene objects we fix every loaded material, several times.
        private System.Collections.IEnumerator FixShadersRepeatedly(string sceneName)
        {
            float[] delays = { 0f, 1f, 4f, 10f, 30f };
            float waited = 0f;
            foreach (float at in delays)
            {
                if (at > waited) { yield return new WaitForSeconds(at - waited); waited = at; }
                if (SceneManager.GetActiveScene().name != sceneName) yield break;
                FixAllMaterials(at == delays[delays.Length - 1]);
            }
        }

        // ---- Diagnostics: press F9 in any level to write every in-use material to a text file -----
        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F9)) DumpMaterials();
        }

        private static string ShaderKind(Shader s)
        {
            if (s == null) return "none";
            if (GameShaderIds.Contains(s.GetInstanceID())) return "game";
            if (PlaceholderIds.Contains(s.GetInstanceID())) return "PLACEHOLDER";
            return "unknown";
        }

        private void DumpMaterials()
        {
            try
            {
                string sceneName = SceneManager.GetActiveScene().name;
                var users = new Dictionary<Material, string>();
                var order = new List<Material>();
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene sc = SceneManager.GetSceneAt(i);
                    if (!sc.isLoaded) continue;
                    foreach (GameObject root in sc.GetRootGameObjects())
                        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                        {
                            var mats = new List<Material>(r.sharedMaterials);
                            var psr = r as ParticleSystemRenderer;
                            if (psr != null && psr.trailMaterial != null) mats.Add(psr.trailMaterial);
                            foreach (Material m in mats)
                            {
                                if (m == null || users.ContainsKey(m)) continue;
                                users[m] = r.GetType().Name + " on '" + r.gameObject.name + "'";
                                order.Add(m);
                            }
                        }
                }
                if (RenderSettings.skybox != null && !users.ContainsKey(RenderSettings.skybox))
                {
                    users[RenderSettings.skybox] = "RenderSettings.skybox";
                    order.Add(RenderSettings.skybox);
                }

                var sb = new System.Text.StringBuilder();
                sb.AppendLine("Scene: " + sceneName + "   materials: " + order.Count + "   custom: " + CustomScenes.Contains(sceneName));
                foreach (Material m in order)
                {
                    Shader s = m.shader;
                    sb.AppendLine("MAT '" + m.name + "' | shader '" + (s != null ? s.name : "null") + "' [" + ShaderKind(s) +
                                  "] | queue " + m.renderQueue + " | used by " + users[m]);
                    if (m.shaderKeywords.Length > 0) sb.AppendLine("    keywords: " + string.Join(" ", m.shaderKeywords));
                    if (s == null) continue;
                    for (int p = 0; p < s.GetPropertyCount(); p++)
                    {
                        if (s.GetPropertyType(p) != UnityEngine.Rendering.ShaderPropertyType.Texture) continue;
                        string prop = s.GetPropertyName(p);
                        Texture t = m.GetTexture(prop);
                        if (t == null) continue;
                        var t2 = t as Texture2D;
                        sb.AppendLine("    " + prop + " = '" + t.name + "' " + t.width + "x" + t.height +
                                      (t2 != null ? " " + t2.format : " " + t.GetType().Name));
                    }
                }
                string dir = Path.Combine(BepInEx.Paths.BepInExRootPath, "EmbrMaterialDumps");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, sceneName + "_" + DateTime.Now.ToString("HHmmss") + ".txt");
                File.WriteAllText(file, sb.ToString());
                Log.LogInfo("F9: wrote " + order.Count + " materials to " + file);
            }
            catch (Exception e)
            {
                Log.LogError("F9 material dump failed: " + e);
            }
        }

        // Material.rawRenderQueue is the queue set on the material itself (-1 = "use the shader's").
        // Read through reflection so the plugin still loads if this Unity build lacks the property.
        private static readonly System.Reflection.PropertyInfo RawQueueProp =
            typeof(Material).GetProperty("rawRenderQueue");
        private static readonly Dictionary<int, int> RecordedQueue = new Dictionary<int, int>();

        private static int RawRenderQueue(Material m)
        {
            int id = m.GetInstanceID();
            int q;
            if (RecordedQueue.TryGetValue(id, out q)) return q;
            if (RawQueueProp != null) q = (int)RawQueueProp.GetValue(m, null);
            else q = m.renderQueue != m.shader.renderQueue ? m.renderQueue : -1; // fallback: only clearly custom values
            RecordedQueue[id] = q;
            return q;
        }

        // Stand-ins for shaders that exist only inside the game's level data (not loadable by a plugin).
        // "Particles/ExplosionNormalDissolve" (the long smoke after explosions) uses a cloud texture in _Mask
        // (grey shading in RGB, cloud outline in alpha), which a standard alpha-blended particle shader draws well.
        private static bool TryApplyFallback(Material m, Shader current)
        {
            if (current.name != "Particles/ExplosionNormalDissolve") return false;
            Shader target;
            if (!GameShaders.TryGetValue("Legacy Shaders/Particles/Alpha Blended", out target) || target == null)
                target = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (target == null) return false;
            Texture mask = m.HasProperty("_Mask") ? m.GetTexture("_Mask") : null;
            m.shader = target;
            if (mask != null) m.SetTexture("_MainTex", mask);
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.renderQueue = 3000;
            Log.LogInfo("Fallback shader for '" + m.name + "': " + current.name + " -> " + target.name);
            return true;
        }

        private static void FixAllMaterials(bool reportMissing)
        {
            int fixedCount = 0, queueKept = 0;
            var missing = new SortedSet<string>();
            foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (m == null || m.shader == null) continue;
                Shader current = m.shader;
                if (GameShaderIds.Contains(current.GetInstanceID())) continue; // already a real game shader
                PlaceholderIds.Add(current.GetInstanceID());

                Shader real;
                if (!GameShaders.ContainsKey(current.name) && TryApplyFallback(m, current))
                {
                    fixedCount++;
                    continue;
                }
                if (GameShaders.TryGetValue(current.name, out real) && real != null && real != current)
                {
                    // Assigning a shader resets the material's render queue to the shader's default.
                    // Many effect materials (smoke, steam, glow, glass shards) set their own queue,
                    // e.g. 3000 = transparent; without it they draw as solid. Keep the material's own value.
                    int ownQueue = RawRenderQueue(m);
                    m.shader = real;
                    if (ownQueue >= 0 && m.renderQueue != ownQueue) { m.renderQueue = ownQueue; queueKept++; }
                    fixedCount++;
                }
                else
                {
                    missing.Add(current.name);
                    if (current.name != "Hidden/InternalErrorShader") Unfixable.Add(current.name);
                }
            }
            if (fixedCount > 0)
            {
                DynamicGI.UpdateEnvironment(); // the skybox may have changed; refresh ambient light
                Log.LogInfo("Shader fix: replaced " + fixedCount + " material shaders (kept own render queue on " +
                            queueKept + ", raw queue API " + (RawQueueProp != null ? "available" : "missing") + ").");
            }
            if (reportMissing && missing.Count > 0)
                Log.LogWarning("Shaders with no game version collected yet (they may still render wrong): " +
                               string.Join(", ", missing));
        }

        // also used by other mods (CustomMapsApi.LoadBundlesFrom) for their own maps folders
        internal static void LoadBundles(string mapsDir, bool create)
        {
            if (!Directory.Exists(mapsDir))
            {
                if (!create) return;
                Directory.CreateDirectory(mapsDir);
                Log.LogInfo("Created " + mapsDir + " - put your map AssetBundles there.");
                return;
            }

            foreach (string file in Directory.GetFiles(mapsDir))
            {
                if (file.EndsWith(".manifest", StringComparison.OrdinalIgnoreCase)) continue;

                AssetBundle bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null)
                {
                    Log.LogWarning("Not an AssetBundle (or built with the wrong Unity version): " + file);
                    continue;
                }

                // Asset bundles must stay loaded for their scenes to be loadable.
                foreach (string scenePath in bundle.GetAllScenePaths())
                {
                    string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                    if (Array.Exists(StockScenes, s => s.Equals(sceneName, StringComparison.OrdinalIgnoreCase)))
                        Log.LogWarning("Custom scene '" + sceneName + "' has the same name as a stock scene. Rename it.");
                    if (!CustomScenes.Add(sceneName)) { Log.LogWarning("Custom scene '" + sceneName + "' is in two bundles; using the first."); continue; }
                    Log.LogInfo("Custom scene available: " + sceneName + " (from " + Path.GetFileName(file) + ")");
                }
            }
        }
    }

    // AudioManager.LevelLoaded looks up the level's ambience/music with
    //   levelSounds.FirstOrDefault(x => x.levelName.Contains(scene.name))
    // and then uses the result without a null check. A custom scene name matches nothing, so the
    // method throws before it switches the mixer to the mission snapshot: no sound effects, and the
    // menu music keeps playing. Before it runs, add the custom name to the replaced level's entry
    // so the custom map gets that level's sounds and music.
    [HarmonyPatch(typeof(AudioManager), "LevelLoaded")]
    internal static class AudioLevelLoadedPatch
    {
        private static void Prefix(AudioManager __instance, Scene scene)
        {
            string stock;
            if (!Plugin.CustomToStock.TryGetValue(scene.name, out stock) || __instance.levelSounds == null) return;

            foreach (LevelAmbSounds s in __instance.levelSounds)
                if (s != null && s.levelName != null && s.levelName.Contains(scene.name)) return; // already linked

            foreach (LevelAmbSounds s in __instance.levelSounds)
            {
                if (s == null || s.levelName == null || !s.levelName.Contains(stock)) continue;
                s.levelName = s.levelName + " " + scene.name;
                Plugin.Log.LogInfo("Audio: '" + scene.name + "' uses the sounds and music of '" + stock + "'.");
                return;
            }
            Plugin.Log.LogWarning("Audio: no sound entry for '" + stock + "'; '" + scene.name + "' will have no level audio.");
        }
    }

    // EmbrGameManager.DoLoadScene calls LoadRoomRandomization(scene) with no try/catch. If a custom
    // map still holds a LevelRandomizer whose room variants were removed in the editor,
    // SetupLevelRandomization throws, the load coroutine dies and the loading screen never closes.
    // For custom scenes, log the error and carry on, so the map still loads.
    [HarmonyPatch(typeof(EmbrGameManager), "LoadRoomRandomization")]
    internal static class LoadRoomRandomizationPatch
    {
        private static Exception Finalizer(Exception __exception, string scene)
        {
            if (__exception == null) return null;
            if (scene != null && Plugin.CustomScenes.Contains(scene))
            {
                Plugin.Log.LogWarning("Room randomization failed in custom scene '" + scene + "' and was skipped: " + __exception.GetType().Name + ": " + __exception.Message);
                return null;
            }
            return __exception;
        }
    }

    // protected internal override void LoadScene(string scene, Action<IEnumerable<GameObject>> loadedCallback)
    [HarmonyPatch(typeof(EmbrGameManager), "LoadScene")]
    internal static class LoadScenePatch
    {
        private static void Prefix(ref string scene)
        {
            if (scene == null) return;
            string custom;
            if (Plugin.Replacements.TryGetValue(scene, out custom))
            {
                if (!Plugin.CustomScenes.Contains(custom))
                {
                    Plugin.Log.LogError("Replacement scene '" + custom + "' is not in any loaded bundle; loading stock '" + scene + "'.");
                    return;
                }
                Plugin.Log.LogInfo("Loading custom scene '" + custom + "' instead of '" + scene + "'.");
                scene = custom;
            }
            else if (!Plugin.CustomScenes.Contains(scene))
            {
                if (District.IsDistrictMap(scene))
                    Plugin.Log.LogError("District map '" + scene + "' has no bundle in the maps folder; the load will fail.");
                return;
            }
            else Plugin.Log.LogInfo("Loading custom scene '" + scene + "'.");

            Plugin.HarvestGameShaders(); // grab the lobby's shaders before it unloads
            Plugin.HarvestAddressablesShaders();
        }
    }
}
