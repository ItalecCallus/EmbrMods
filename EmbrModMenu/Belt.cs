using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace EmbrModMenu
{
    // The loadout screen's fifth gear slot (shown with caution tape) is the game's unfinished belt slot:
    // btn_Loadout_Belt, ItemType.Other. The game never stores, lists or names an "Other" item, so this
    // file finishes it and adds one item for it:
    //
    //   Rescue Belt (owned and worn by default): when you pick up a client or bonus cash/gold/diamonds,
    //   it is sent straight to the rescue zone (or to where you started, on a map without a zone).
    //
    // Pieces:
    //   * the belt is an ItemMetadata made at runtime and appended to ProgressionData.items (taken out
    //     again around every save, so the save file never contains an item an unmodded game doesn't know);
    //   * InventoryContainer.Equip / Unequip / GetItemByItemType handle ItemType.Other; which loadouts wear
    //     it is kept in the config ([Belt] OffInLoadouts), by loadout number;
    //   * the item list gets a "Belt" category (typeMapping, text key) and the slot loses its caution tape;
    //   * pickups: EmbrPlayer.PickupRescueObject / HandlePhysicsPickup postfixes start the teleport.
    //     Rescues are decided by the host, so the belt only acts while you host (solo counts).
    internal static class Belt
    {
        internal const string Id = "RescueBelt";
        internal static ItemMetadata Item;
        private static ConfigEntry<string> offIn;
        private static ConfigEntry<bool> enabled;
        private static Type equipConfigType;

        internal static void Init(ConfigFile cfg)
        {
            enabled = cfg.Bind("Belt", "Enabled", true, "Add the Rescue Belt to the loadout's belt slot (the slot with caution tape).");
            offIn = cfg.Bind("Belt", "OffInLoadouts", "", "Loadout numbers (0-based, comma-separated) where the belt has been taken off. Managed by the game's loadout screen.");
        }

        internal static bool On { get { return enabled != null && enabled.Value; } }

        // ---- the item
        internal static void Ensure()
        {
            if (!On) return;
            var pd = ProgressionData.Instance;
            if (pd == null || pd.items == null) return;
            if (Item == null) Item = Make();
            if (Array.IndexOf(pd.items, Item) < 0) pd.items = pd.items.Concat(new[] { Item }).ToArray();
            if (equipConfigType == null)
            {
                equipConfigType = AccessTools.TypeByName("UITabletItemList+EquipItemConfiguration");
                var map = equipConfigType != null ? AccessTools.Field(equipConfigType, "typeMapping")?.GetValue(null) as IDictionary : null;
                if (map != null && !map.Contains(ItemMetadata.ItemType.Other))
                {
                    var major = AccessTools.TypeByName("UITabletItemList+MajorCategory");
                    if (major != null) map[ItemMetadata.ItemType.Other] = Enum.ToObject(major, 1);   // Gear
                }
            }
        }

        private static ItemMetadata Make()
        {
            var it = ScriptableObject.CreateInstance<ItemMetadata>();
            it.name = Id;
            it.hideFlags = HideFlags.DontUnloadUnusedAsset;
            it.SaveDataIdentifier = Id;
            it.type = ItemMetadata.ItemType.Other;
            it.price = 0f;
            it.owned = true;
            it.image = Icon();
            // every list the game might walk over must exist
            foreach (var f in new[] { "upgrades", "upgradesData", "GearModifies", "effectiveAgainst", "secondaryWearableTextures" })
            {
                var fi = AccessTools.Field(typeof(ItemMetadata), f);
                if (fi != null && fi.GetValue(it) == null) fi.SetValue(it, Activator.CreateInstance(fi.FieldType));
            }
            var hp = AccessTools.Field(typeof(ItemMetadata), "hideInPlatform");
            if (hp != null && hp.GetValue(it) == null) hp.SetValue(it, Array.CreateInstance(hp.FieldType.GetElementType(), 0));
            return it;
        }

        // a leather belt with a gold buckle and a teal bolt, drawn in code
        private static Sprite Icon()
        {
            const int N = 256;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "RescueBeltIcon", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            Color32 clear = new Color32(0, 0, 0, 0), leather = new Color32(122, 74, 40, 255), dark = new Color32(84, 48, 24, 255),
                stitch = new Color32(232, 196, 140, 255), gold = new Color32(244, 186, 52, 255), goldDark = new Color32(176, 120, 22, 255), teal = new Color32(46, 214, 196, 255);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            for (int y = 0; y < N; y++)
                for (int x = 6; x < N - 6; x++)
                {
                    float c = 128f - 16f * Mathf.Cos((x - 128) / 90f);      // strap centre line, a gentle sag
                    float d = Mathf.Abs(y - c);
                    if (d < 30f) px[y * N + x] = d > 26f ? dark : leather;
                    if (Mathf.Abs(d - 20f) < 1.5f && (x / 6) % 2 == 0) px[y * N + x] = stitch;
                    if (x > 186 && ((x - 196) * (x - 196) + (y - c) * (y - c) < 20 || (x - 220) * (x - 220) + (y - c) * (y - c) < 20)) px[y * N + x] = dark;   // holes
                }
            // buckle: gold square frame with a teal lightning bolt in the middle
            int bx0 = 80, bx1 = 152, by0 = 88, by1 = 164;
            for (int y = by0; y < by1; y++)
                for (int x = bx0; x < bx1; x++)
                {
                    bool edge = x < bx0 + 12 || x >= bx1 - 12 || y < by0 + 12 || y >= by1 - 12;
                    if (edge) px[y * N + x] = (x < bx0 + 3 || x >= bx1 - 3 || y < by0 + 3 || y >= by1 - 3) ? goldDark : gold;
                }
            Vector2[] bolt = { new Vector2(122, 150), new Vector2(102, 124), new Vector2(116, 124), new Vector2(108, 100), new Vector2(130, 130), new Vector2(116, 130) };
            for (int y = by0 + 12; y < by1 - 12; y++)
                for (int x = bx0 + 12; x < bx1 - 12; x++)
                    if (InPoly(new Vector2(x, y), bolt)) px[y * N + x] = teal;
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        }

        private static bool InPoly(Vector2 p, Vector2[] v)
        {
            bool c = false;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
                if (((v[i].y > p.y) != (v[j].y > p.y)) && (p.x < (v[j].x - v[i].x) * (p.y - v[i].y) / (v[j].y - v[i].y) + v[i].x)) c = !c;
            return c;
        }

        internal static string GetText(string key)
        {
            if (!On) return null;
            switch (key)
            {
                case "s_GearType_Belt": return "Belt";
                case "item_" + Id + "_name": return "Rescue Belt";
                case "item_" + Id + "_description": return "Teleporter belt from Embr R&D. Pick up a client or bonus cash and it goes straight to the rescue zone (or back to where you started, on a map without one). Works while you host.";
            }
            return null;
        }

        // ---- which loadouts wear it
        private static HashSet<int> Off()
        {
            var s = new HashSet<int>();
            foreach (var p in (offIn.Value ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { int i; if (int.TryParse(p.Trim(), out i)) s.Add(i); }
            return s;
        }

        private static int IndexOf(InventoryContainer c)
        {
            var dm = UIDataMgr.Instance;
            return dm != null && dm.LoadoutLst != null ? dm.LoadoutLst.IndexOf(c) : -1;
        }

        internal static bool Worn(InventoryContainer c)
        {
            if (!On || c == null) return false;
            int i = IndexOf(c);
            return !Off().Contains(i < 0 ? 0 : i);
        }

        internal static void SetWorn(InventoryContainer c, bool worn)
        {
            int i = Math.Max(0, IndexOf(c));
            var s = Off();
            if (worn) s.Remove(i); else s.Add(i);
            offIn.Value = string.Join(",", s.OrderBy(x => x).Select(x => x.ToString()).ToArray());
        }

        internal static bool WornNow
        {
            get
            {
                var dm = UIDataMgr.Instance;
                if (dm == null) return On;
                var c = dm.currentSelectLoadout;
                if (c == null && dm.LoadoutLst != null && dm.currentLoadoutIdx >= 0 && dm.currentLoadoutIdx < dm.LoadoutLst.Count) c = dm.LoadoutLst[dm.currentLoadoutIdx];
                return c == null ? On : Worn(c);
            }
        }

        // ---- teleporting what you pick up
        internal static void OnPickup(EmbrPlayer p, Component what)
        {
            if (!On || p == null || p != EmbrPlayer.LocalEmbrPlayer || !ModMenu.IsHost || !WornNow || ModMenu.I == null) return;
            ModMenu.I.StartCoroutine(Send(p, what));
        }

        private static IEnumerator Send(EmbrPlayer p, Component what)
        {
            yield return new WaitForSeconds(0.35f);
            if (p == null || what == null) yield break;
            var victim = what as RescueVictim;
            var phys = what as PhysicsDestructible;
            Vector3 to;
            bool zone = Target(victim, out to);
            if (victim != null)
            {
                if (victim.isRescued) yield break;
                if (p.heldVictim == victim) p.ReleaseRescueObject(false, 1f);
                yield return new WaitForFixedUpdate();
                MoveVictim(victim, to);
            }
            else if (phys != null)
            {
                if (Traverse.Create(p).Field("heldPhysObj").GetValue() as PhysicsDestructible == phys) Traverse.Create(p).Method("DropPhysicsObject").GetValue();
                yield return new WaitForFixedUpdate();
                var rb = phys.rigidbody;
                if (rb != null) { rb.position = to; rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                phys.transform.position = to;
            }
            ModMenu.Notify(zone ? "Rescue Belt: sent to the rescue zone" : "Rescue Belt: sent back to where you started");
        }

        // moves a client's whole ragdoll so its main body lands at 'to'
        internal static void MoveVictim(RescueVictim victim, Vector3 to)
        {
            var main = victim.mainRigidbody;
            Vector3 delta = to - (main != null ? main.position : victim.transform.position);
            if (victim.ragdollRigidbodies != null)
                foreach (var rb in victim.ragdollRigidbodies) if (rb != null) { rb.position += delta; rb.velocity = Vector3.zero; }
            if (main != null && (victim.ragdollRigidbodies == null || !victim.ragdollRigidbodies.Contains(main))) { main.position += delta; main.velocity = Vector3.zero; }
            victim.transform.position += delta;
        }

        // victims are rescued inside their rescueBoxes; bonus cash inside the RescueZone trigger
        internal static bool Target(RescueVictim victim, out Vector3 to)
        {
            Collider box = null;
            if (victim != null && victim.rescueBoxes != null) box = victim.rescueBoxes.FirstOrDefault(c => c != null);
            if (box == null)
            {
                var rz = UnityEngine.Object.FindObjectOfType<RescueZone>();
                if (rz != null) box = rz.GetComponentsInChildren<Collider>().FirstOrDefault(c => c.isTrigger) ?? rz.GetComponentInChildren<Collider>();
            }
            if (box == null)
            {
                var any = UnityEngine.Object.FindObjectsOfType<RescueVictim>().Where(v => v.rescueBoxes != null).SelectMany(v => v.rescueBoxes).FirstOrDefault(c => c != null);
                box = any;
            }
            if (box != null) { var b = box.bounds; to = new Vector3(b.center.x, Mathf.Min(b.center.y, b.min.y + 1f), b.center.z); return true; }
            to = ModMenu.Spawn + Vector3.up * 0.5f;
            return false;
        }
    }

    // ---- patches ---------------------------------------------------------------------------------

    [HarmonyPatch(typeof(InventoryContainer), "GetItemByItemType")]
    internal static class BeltGetPatch
    {
        private static bool Prefix(InventoryContainer __instance, ItemMetadata.ItemType itemType, ref IEnumerable<ItemMetadata> __result)
        {
            if (itemType != ItemMetadata.ItemType.Other || !Belt.On) return true;
            Belt.Ensure();
            __result = Belt.Item != null && Belt.Worn(__instance) ? new[] { Belt.Item } : new ItemMetadata[0];
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryContainer), "Equip")]
    internal static class BeltEquipPatch
    {
        private static bool Prefix(InventoryContainer __instance, ItemMetadata item, ItemMetadata.ItemType slotType, ref bool __result)
        {
            if (slotType != ItemMetadata.ItemType.Other || !Belt.On) return true;
            if (item != null && item != Belt.Item) { __result = false; return false; }
            Belt.SetWorn(__instance, item != null);
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryContainer), "Unequip")]
    internal static class BeltUnequipPatch
    {
        private static bool Prefix(InventoryContainer __instance, ItemMetadata item, ref bool __result)
        {
            if (item == null || item != Belt.Item) return true;
            Belt.SetWorn(__instance, false);
            __result = true;
            return false;
        }
    }

    // keep the belt out of the save file: an unmodded game must never meet an item it doesn't know
    [HarmonyPatch(typeof(ProgressionData), "SaveAllData")]
    internal static class BeltSavePatch
    {
        private static void Prefix(ProgressionData __instance)
        {
            if (Belt.Item != null && __instance.items != null) __instance.items = __instance.items.Where(i => i != Belt.Item).ToArray();
        }
        private static void Postfix() { Belt.Ensure(); }
        private static Exception Finalizer(Exception __exception) { Belt.Ensure(); return __exception; }
    }

    // the slot: remove the caution tape ("Image" child of btn_Loadout_Belt)
    [HarmonyPatch(typeof(UITabletLoadouts), "SetSlots")]
    internal static class BeltSlotPatch
    {
        private static void Prefix() { Belt.Ensure(); }
        private static void Postfix(UITabletLoadouts __instance)
        {
            if (!Belt.On) return;
            var slots = Traverse.Create(__instance).Field("allSlots").GetValue<UITabletLoadoutSlot[]>();
            if (slots == null) return;
            foreach (var s in slots)
                if (s != null && s.itemType == ItemMetadata.ItemType.Other)
                {
                    var tape = s.transform.Find("Image");
                    if (tape != null && tape.gameObject.activeSelf) tape.gameObject.SetActive(false);
                }
        }
    }

    // the item list's category name for the belt slot
    [HarmonyPatch]
    internal static class BeltCategoryPatch
    {
        private static System.Reflection.MethodBase TargetMethod()
        {
            var t = AccessTools.TypeByName("UITabletItemList+ItemCategory");
            return t != null ? AccessTools.GetDeclaredConstructors(t).FirstOrDefault() : null;
        }
        private static bool Prepare() { return TargetMethod() != null; }
        private static void Postfix(object __instance)
        {
            var tr = Traverse.Create(__instance);
            if (tr.Field("itemType").GetValue<ItemMetadata.ItemType>() == ItemMetadata.ItemType.Other) tr.Field("textKey").SetValue("s_GearType_Belt");
        }
    }

    [HarmonyPatch(typeof(EmbrPlayer), "PickupRescueObject")]
    internal static class BeltVictimPickupPatch
    {
        private static void Postfix(EmbrPlayer __instance, RescueVictim rescueObj, bool __result)
        {
            if (__result && rescueObj != null) Belt.OnPickup(__instance, rescueObj);
        }
    }

    [HarmonyPatch(typeof(EmbrPlayer), "HandlePhysicsPickup")]
    internal static class BeltCashPickupPatch
    {
        private static void Postfix(EmbrPlayer __instance, PhysicsDestructible phys, bool __result)
        {
            if (__result && phys != null && (phys.bonusCash || phys.bonusGold || phys.bonusDiamond)) Belt.OnPickup(__instance, phys);
        }
    }
}
