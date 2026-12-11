using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Muse.Platforms;
using UnityEngine;
using UnityEngine.UI;

namespace EmbrCustomMaps
{
    // Custom districts on the lobby tablet's map, each holding up to seven custom maps. Nothing in the
    // game's files changes; everything is added at runtime.
    //
    // Sets of districts:
    //  - the main set (default: "Holiday District") appears next to Embr's own districts under Play;
    //  - other mods can add a set of their own (CustomMapsApi.AddDistrictSet; L2EmbrSurf adds "Surf
    //    Valley" and "Surf Summit"), shown on its own behind a new button on the tablet's main menu,
    //    so those maps never mix with the normal jobs.
    //
    // How the game's level select works (decompiled):
    //  - UITabletMap has a private serialized UITabletMap.DistrictData[] districtData. Each district has a
    //    map object (art + pins), a scroll position, a name and levels (LevelMetadata + UIMapLevelMarker).
    //    UITabletMap.Awake wires every marker; Activate builds the district tab bar from districtData
    //    (an unknown district name falls back to the first tab), SelectDistrict shows one map object.
    //  - UITabletMainMenu.playButton calls EnterMenuMap, which opens the map page.
    //  - LevelMetadata is a ScriptableObject found with Resources.Load<LevelMetadata>(name).
    //  - Starting a job sets UIDataMgr.SceneName = metadata.sceneName and loads that scene by name, which
    //    for a custom map is a scene inside our bundle.
    //  - On-screen text comes from LanguageManager[key]; labels use LocalizedTextComponent.textKey.
    internal static class District
    {
        internal const int MaxMaps = 7;

        internal class Def
        {
            public string Id, Name;
            public string Set;            // null: the main set (Play); otherwise the label of the set's button
            public List<KeyValuePair<string, string>> Maps = new List<KeyValuePair<string, string>>();
        }

        internal class SetInfo { public string Label; public Func<string, string> Describe; }

        internal static readonly List<Def> Defs = new List<Def>();
        internal static readonly List<SetInfo> Sets = new List<SetInfo>();
        internal static bool Enabled;
        // the set whose button opened the tablet map (null = Play)
        internal static string CurrentSet;

        // every custom map (all districts): scene -> stock level it borrows portrait, job types, description and audio from
        internal static readonly List<KeyValuePair<string, string>> Maps = new List<KeyValuePair<string, string>>();
        internal static readonly Dictionary<string, string> MapNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, LevelMetadata> Metadata = new Dictionary<string, LevelMetadata>(StringComparer.OrdinalIgnoreCase);

        // "Scene=Stock,Scene=Stock" for one district
        internal static void Configure(bool enabled, string id, string displayName, string maps, string names)
        {
            Enabled = enabled;
            if (!enabled) return;
            Add(new Def { Id = string.IsNullOrWhiteSpace(id) ? "Holiday" : id.Trim(), Name = string.IsNullOrWhiteSpace(displayName) ? "Holiday District" : displayName.Trim() }, maps);
            Names(names);
        }

        // "Id|Display Name|Scene=Stock,Scene=Stock;Id|Display Name|..." for a set behind its own button
        internal static void AddSet(string label, string districts, string names, Func<string, string> describe)
        {
            if (string.IsNullOrWhiteSpace(label) || Sets.Any(s => s.Label == label.Trim())) return;
            label = label.Trim();
            Sets.Add(new SetInfo { Label = label, Describe = describe });
            foreach (string d in (districts ?? "").Split(';'))
            {
                var parts = d.Split('|');
                if (parts.Length < 3 || parts[0].Trim().Length == 0) continue;
                Add(new Def { Id = parts[0].Trim(), Name = parts[1].Trim(), Set = label }, parts[2]);
            }
            Names(names);
        }

        private static void Add(Def def, string maps)
        {
            foreach (string pair in (maps ?? "").Split(','))
            {
                string[] parts = pair.Split('=');
                string scene = parts[0].Trim();
                if (scene.Length == 0 || IsDistrictMap(scene)) continue;
                string stock = parts.Length > 1 ? parts[1].Trim() : "RescueUniform";
                if (def.Maps.Count >= MaxMaps) { Plugin.Log.LogWarning("District " + def.Name + ": only " + MaxMaps + " maps fit; ignoring '" + scene + "'."); continue; }
                def.Maps.Add(new KeyValuePair<string, string>(scene, stock));
                Maps.Add(new KeyValuePair<string, string>(scene, stock));
                Plugin.CustomToStock[scene] = stock;   // audio and music come from the stock level
            }
            if (def.Maps.Count > 0 && !Defs.Any(x => x.Id == def.Id)) Defs.Add(def);
        }

        private static void Names(string names)
        {
            foreach (string pair in (names ?? "").Split(','))
            {
                string[] parts = pair.Split('=');
                if (parts.Length == 2 && parts[0].Trim().Length > 0) MapNames[parts[0].Trim()] = parts[1].Trim();
            }
        }

        internal static bool IsDistrictMap(string scene)
        {
            return Maps.Any(p => string.Equals(p.Key, scene, StringComparison.OrdinalIgnoreCase));
        }

        private static Def DefOf(string scene)
        {
            return Defs.FirstOrDefault(x => x.Maps.Any(m => string.Equals(m.Key, scene, StringComparison.OrdinalIgnoreCase)));
        }

        internal static string DistrictNameOf(string scene)
        {
            var d = DefOf(scene);
            return d != null ? (d.Set != null ? d.Set + " · " + d.Name : d.Name) : "";
        }

        internal static string MapName(string scene)
        {
            string n;
            return MapNames.TryGetValue(scene, out n) ? n : scene;
        }

        // A LevelMetadata for a custom map: a copy of the stock level's (portrait, job types, danger...),
        // renamed and unlocked from the start.
        internal static LevelMetadata GetMetadata(string scene)
        {
            LevelMetadata meta;
            if (Metadata.TryGetValue(scene, out meta) && meta != null) return meta;

            string stock = Maps.First(p => string.Equals(p.Key, scene, StringComparison.OrdinalIgnoreCase)).Value;
            LevelMetadata template = Resources.Load<LevelMetadata>(stock);
            if (template == null)
                Plugin.Log.LogWarning("District: stock level '" + stock + "' not found; '" + scene + "' gets default settings.");
            meta = template != null ? UnityEngine.Object.Instantiate(template) : ScriptableObject.CreateInstance<LevelMetadata>();
            meta.name = scene;
            meta.hideFlags = HideFlags.DontUnloadUnusedAsset;
            meta.sceneName = scene;
            meta.releaseReady = true;
            meta.beatenLevelsRequired = 0;
            meta.levelsPlayedRequired = 0;
            meta.starsToUnlock = 0;
            meta.levelsToBeat = new List<string>();
            meta.levelsToPlay = new List<string>();
            meta.isCampaign = false;
            meta.nextCampaignLevel = null;
            Metadata[scene] = meta;
            return meta;
        }

        internal const string ButtonKeyPrefix = "s_CustomMapsSet_";

        internal static string GetText(string key)
        {
            if (key.StartsWith(ButtonKeyPrefix)) return key.Substring(ButtonKeyPrefix.Length);
            foreach (var d in Defs)
                if (key == "s_DistrictData_" + d.Id) return d.Name;
            foreach (var map in Maps)
            {
                if (key == "s_LevelData_LevelName_" + map.Key) return MapName(map.Key);
                if (key == "s_LevelData_Description_" + map.Key)
                {
                    var d = DefOf(map.Key);
                    var set = d != null && d.Set != null ? Sets.FirstOrDefault(s => s.Label == d.Set) : null;
                    string own = set != null && set.Describe != null ? set.Describe(map.Key) : null;
                    return own ?? LanguageManager.Instance["s_LevelData_Description_" + map.Value];
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- tablet map

        private static UITabletMap.DistrictData[] allDistricts;
        private static readonly Dictionary<string, string> setOf = new Dictionary<string, string>();   // district id -> set label

        // Called just before UITabletMap.Awake: append our districts so Awake wires their markers like the others.
        internal static void AddToTabletMap(UITabletMap tablet)
        {
            if (Defs.Count == 0) return;
            var field = AccessTools.Field(typeof(UITabletMap), "districtData");
            var districts = (UITabletMap.DistrictData[])field.GetValue(tablet);
            if (districts == null || districts.Length == 0) return;
            var added = new List<UITabletMap.DistrictData>();
            foreach (var def in Defs)
            {
                if (districts.Any(d => d.districtName == def.Id)) continue;
                // a map only gets a pin once its bundle is installed (the mod also works with no maps of its own)
                var maps = def.Maps.Where(m => Plugin.CustomScenes.Contains(m.Key)).ToList();
                if (maps.Count == 0) { Plugin.Log.LogInfo("District " + def.Name + ": no map bundles installed yet."); continue; }
                var dd = MakeDistrict(districts, def, maps);
                if (dd == null) continue;
                added.Add(dd);
                setOf[def.Id] = def.Set;
            }
            if (added.Count == 0) return;
            allDistricts = districts.Concat(added).ToArray();
            field.SetValue(tablet, allDistricts);
        }

        private static UITabletMap.DistrictData MakeDistrict(UITabletMap.DistrictData[] districts, Def def, List<KeyValuePair<string, string>> maps)
        {
            // Borrow the art of the district that holds the first map's stock level.
            string firstStock = maps[0].Value;
            UITabletMap.DistrictData template = districts.FirstOrDefault(d => d.levels != null &&
                d.levels.Any(l => l.metadata != null && l.metadata.sceneName == firstStock)) ?? districts[0];

            Transform templateRoot = template.districtMap.transform;
            GameObject mapObject = UnityEngine.Object.Instantiate(template.districtMap, templateRoot.parent);
            mapObject.name = "District_" + def.Id;

            // The copy carries the template's level pins and locked pins; remove them.
            foreach (UIMapLevelMarker m in mapObject.GetComponentsInChildren<UIMapLevelMarker>(true))
                UnityEngine.Object.DestroyImmediate(m.gameObject);
            if (template.lockedPins != null)
                foreach (GameObject pin in template.lockedPins)
                {
                    if (pin == null) continue;
                    Transform copy = FindCopy(templateRoot, mapObject.transform, pin.transform);
                    if (copy != null) UnityEngine.Object.DestroyImmediate(copy.gameObject);
                }

            // One pin per custom map, at the positions of the template's pins (slots 1-7).
            var templateMarkers = template.levels.Where(l => l.levelMarker != null).Select(l => l.levelMarker).ToList();
            var levels = new List<UITabletMap.LevelData>();
            for (int i = 0; i < maps.Count && templateMarkers.Count > 0; i++)
            {
                UIMapLevelMarker source = templateMarkers[i % templateMarkers.Count];
                Transform parent = FindCopy(templateRoot, mapObject.transform, source.transform.parent) ?? source.transform.parent;
                GameObject pinObject = UnityEngine.Object.Instantiate(source.gameObject, parent);
                pinObject.transform.localPosition = source.transform.localPosition;
                pinObject.name = maps[i].Key;
                levels.Add(new UITabletMap.LevelData { metadata = GetMetadata(maps[i].Key), levelMarker = pinObject.GetComponent<UIMapLevelMarker>() });
            }

            mapObject.SetActive(false);
            Plugin.Log.LogInfo("District: added '" + def.Name + "'" + (def.Set != null ? " (" + def.Set + ")" : "") + " with " + levels.Count + " map(s), art from '" + template.districtName + "'.");
            return new UITabletMap.DistrictData
            {
                districtMap = mapObject,
                mapContainerPosition = template.mapContainerPosition,
                districtName = def.Id,
                levels = levels.ToArray(),
                lockedPins = new GameObject[0]
            };
        }

        // Before UITabletMap.Activate: show only the set that was asked for.
        internal static void FilterTabletMap(UITabletMap tablet)
        {
            if (allDistricts == null) return;
            var field = AccessTools.Field(typeof(UITabletMap), "districtData");
            foreach (var d in allDistricts) if (d != null && d.districtMap != null) d.districtMap.SetActive(false);
            System.Func<UITabletMap.DistrictData, string> set = d => { string s; return setOf.TryGetValue(d.districtName, out s) ? s : null; };
            var shown = allDistricts.Where(d => set(d) == CurrentSet).ToArray();
            if (shown.Length == 0) shown = allDistricts.Where(d => set(d) == null).ToArray();
            field.SetValue(tablet, shown);
            // open on a district of this set
            var last = Traverse.Create(tablet).Field("lastSelectedDistrict");
            string lastName = last.GetValue<string>();
            if (shown.Length > 0 && !shown.Any(d => d.districtName == lastName)) last.SetValue(shown[0].districtName);
        }

        // ---------------------------------------------------------------- tablet main menu button

        internal static void AddMenuButtons(UITabletMainMenu menu)
        {
            var labels = Sets.Select(s => s.Label).Where(l => Defs.Any(d => d.Set == l)).ToList();
            if (labels.Count == 0) return;
            var t = Traverse.Create(menu);
            var play = t.Field("playButton").GetValue<Button>();
            if (play == null) return;
            var enter = AccessTools.Method(typeof(UITabletMainMenu), "EnterMenuMap");
            // Play opens the normal districts...
            play.onClick.RemoveAllListeners();
            play.onClick.AddListener(() => { CurrentSet = null; enter.Invoke(menu, null); });
            // ...and each set's button, after Play, its own districts
            var pr = (RectTransform)play.transform;
            bool layout = play.transform.parent.GetComponent<LayoutGroup>() != null;
            float lowest = pr.anchoredPosition.y;
            if (!layout)
                foreach (Transform sib in play.transform.parent)
                {
                    var r = sib as RectTransform;
                    if (r == null || !sib.gameObject.activeSelf || sib.GetComponent<Button>() == null) continue;
                    if (Mathf.Abs(r.anchoredPosition.x - pr.anchoredPosition.x) < 5f) lowest = Mathf.Min(lowest, r.anchoredPosition.y);
                }
            var all = t.Field("allButtons").GetValue<Button[]>();
            var list = all != null ? all.ToList() : new List<Button>();
            int at = Math.Max(0, list.IndexOf(play));
            for (int i = 0; i < labels.Count; i++)
            {
                string label = labels[i];
                var go = UnityEngine.Object.Instantiate(play.gameObject, play.transform.parent);
                go.name = "SetButton_" + label;
                go.transform.SetSiblingIndex(play.transform.GetSiblingIndex() + 1 + i);
                if (!layout)   // no layout group: under the lowest button of Play's column
                    ((RectTransform)go.transform).anchoredPosition = new Vector2(pr.anchoredPosition.x, lowest - pr.rect.height * 1.15f * (i + 1));
                var btn = go.GetComponent<Button>();
                btn.onClick = new Button.ButtonClickedEvent();
                btn.onClick.AddListener(() => { CurrentSet = label; enter.Invoke(menu, null); });
                foreach (var loc in go.GetComponentsInChildren<LocalizedTextComponent>(true)) loc.textKey = ButtonKeyPrefix + label;
                foreach (var txt in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) txt.text = label;
                foreach (var txt in go.GetComponentsInChildren<Text>(true)) txt.text = label;
                list.Insert(Math.Min(list.Count, at + 1 + i), btn);   // keep pad/keyboard navigation working
                Plugin.Log.LogInfo("District: added the " + label + " button to the tablet menu.");
            }
            if (all != null) t.Field("allButtons").SetValue(list.ToArray());
        }

        // The object in `copyRoot` at the same path that `original` has under `originalRoot`, or null.
        private static Transform FindCopy(Transform originalRoot, Transform copyRoot, Transform original)
        {
            if (original == originalRoot) return copyRoot;
            var path = new List<string>();
            for (Transform t = original; t != null && t != originalRoot; t = t.parent)
            {
                path.Insert(0, t.name);
                if (t.parent == null) return null; // not under the template district at all
            }
            return copyRoot.Find(string.Join("/", path.ToArray()));
        }
    }

    [HarmonyPatch(typeof(UITabletMap), "Awake")]
    internal static class TabletMapAwakePatch
    {
        private static void Prefix(UITabletMap __instance)
        {
            try { District.AddToTabletMap(__instance); }
            catch (Exception e) { Plugin.Log.LogError("District: adding to the tablet map failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(UITabletMap), "Activate")]
    internal static class TabletMapActivatePatch
    {
        private static void Prefix(UITabletMap __instance)
        {
            try { District.FilterTabletMap(__instance); }
            catch (Exception e) { Plugin.Log.LogError("District: filtering the tablet map failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(UITabletMainMenu), "Awake")]
    internal static class TabletMainMenuPatch
    {
        private static void Postfix(UITabletMainMenu __instance)
        {
            try { District.AddMenuButtons(__instance); }
            catch (Exception e) { Plugin.Log.LogError("District: adding the tablet buttons failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(LevelMetadata), "FindByLevelName")]
    internal static class FindByLevelNamePatch
    {
        private static bool Prefix(string level, ref LevelMetadata __result)
        {
            if (level == null || !District.IsDistrictMap(level)) return true;
            __result = District.GetMetadata(level);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class LanguagePatch
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(LanguageManager), "get_Item", new[] { typeof(string) });
        }

        private static bool Prefix(string __0, ref string __result)
        {
            if (__0 == null) return true;
            string text = District.GetText(__0);
            if (text == null) return true;
            __result = text;
            return false;
        }
    }
}
