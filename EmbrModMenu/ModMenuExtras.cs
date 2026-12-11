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
    // The second batch of mod menu options (37 of them), spread over every tab:
    //   Player  11  sprint, ladders, heavy carry, gravity, regen, infinite jumps, hold clients when falling,
    //               fall / fire / hazard damage, tips
    //   World    8  explosion, soak everything, power cut, heat decay, smoke, world gravity, slow motion, random fires
    //   Visual   8  field of view (on + slider), hide HUD, fullbright, no fog, crosshair, speedometer, screenshot
    //   Debug    6  clients and bonus cash through walls, bring / rescue / heal all clients, copy position
    //   Network  3  ping on screen, network tick, disconnect timeout
    //   Maps     1  map info card
    // Same rule as the first batch: anything that changes the game for others, or is a cheat, needs host.
    internal partial class ModMenu
    {
        // ---- settings
        internal static ConfigEntry<int> SprintSpeed, LadderSpeed, HeavyCarry, Gravity, Regen, FallDamage, FireDamage, TipBonus;
        internal static ConfigEntry<int> AllDamage, ElecDamage, GasDamage, BlastDamage, ImpactDamage;
        internal static ConfigEntry<bool> InfiniteJumps, HoldClientsFalling;
        internal static ConfigEntry<int> HeatDecay, SmokeAmount, WorldGravity, SlowMotion;
        internal static ConfigEntry<bool> RandomFires;
        internal static ConfigEntry<bool> CustomFov, HideHud, Fullbright, NoFog, Crosshair, Speedometer;
        internal static ConfigEntry<int> Fov;
        internal static ConfigEntry<bool> ShowClients, ShowCash, ShowPing;
        internal static ConfigEntry<int> NetTick, DisconnectSec;

        private static void InitExtras(ConfigFile cfg)
        {
            SprintSpeed = B(cfg, "SprintSpeed", 100, "Sprint speed in percent of normal.");
            LadderSpeed = B(cfg, "LadderClimbSpeed", 100, "Ladder climbing speed in percent of normal.");
            HeavyCarry = B(cfg, "HeavyCarrySpeed", 100, "Speed while carrying heavy objects (bonus cash, furniture), percent.");
            Gravity = B(cfg, "PersonalGravity", 100, "Gravity on your own character, percent.");
            Regen = B(cfg, "HealthRegen", 0, "Health regained per second, percent of full health (host/solo only).");
            InfiniteJumps = B(cfg, "InfiniteAirJumps", false, "Jump again and again in mid-air (host/solo only).");
            HoldClientsFalling = B(cfg, "HoldClientsWhenFalling", false, "Keep hold of clients when you fall, like the gear perk.");
            FallDamage = B(cfg, "FallDamage", 100, "Fall damage, percent (host/solo only).");
            FireDamage = B(cfg, "FireDamage", 100, "Fire damage, percent (host/solo only).");
            AllDamage = B(cfg, "AllDamage", 100, "All damage you take, from any source, percent; applied on top of the sliders below (host/solo only).");
            ElecDamage = B(cfg, "ElectricityDamage", 100, "Electric shock damage, percent (host/solo only).");
            GasDamage = B(cfg, "GasDamage", 100, "Gas damage, percent (host/solo only).");
            BlastDamage = B(cfg, "ExplosionDamage", 100, "Explosion damage, percent (host/solo only).");
            ImpactDamage = B(cfg, "ImpactDamage", 100, "Damage from being hit by flying or falling objects, percent (host/solo only)."); 
            TipBonus = B(cfg, "TipBonus", 100, "Tips you earn, percent (host/solo only).");
            HeatDecay = B(cfg, "HeatDecay", 100, "How fast heat fades from cells, percent (host only).");
            SmokeAmount = B(cfg, "SmokeAmount", 100, "Smoke made by fire, percent (host only).");
            WorldGravity = B(cfg, "WorldGravity", 100, "Gravity for objects in the world, percent (host only).");
            SlowMotion = B(cfg, "GameSpeed", 100, "Game speed in percent; below 100 is slow motion (solo only).");
            RandomFires = B(cfg, "RandomFires", false, "A new fire breaks out somewhere every 30 seconds (host only).");
            CustomFov = B(cfg, "CustomFieldOfView", false, "Use the field of view below instead of the game's.");
            Fov = B(cfg, "FieldOfView", 90, "Field of view in degrees when CustomFieldOfView is on.");
            HideHud = B(cfg, "HideHud", false, "Hide the game's on-screen HUD (for screenshots and videos).");
            Fullbright = B(cfg, "Fullbright", false, "Flat bright ambient light everywhere.");
            NoFog = B(cfg, "NoFog", false, "Turn off distance fog.");
            Crosshair = B(cfg, "Crosshair", false, "Small dot in the middle of the screen.");
            Speedometer = B(cfg, "Speedometer", false, "Your speed in metres per second, top right.");
            ShowClients = B(cfg, "ShowClients", false, "Mark clients through walls (host/solo only).");
            ShowCash = B(cfg, "ShowBonusCash", false, "Mark bonus cash through walls (host/solo only).");
            ShowPing = B(cfg, "ShowPing", false, "Your ping, top right.");
            NetTick = B(cfg, "NetworkTickMs", 15, "How often the network code runs, in ms (game default 15). Lower = snappier, more CPU.");
            DisconnectSec = B(cfg, "DisconnectTimeoutSeconds", 5, "Seconds without packets before a player is dropped (default 5).");
        }

        // ---- state
        private readonly Dictionary<int, float> runOrig = new Dictionary<int, float>();
        private float decayOrig = -1f, smokeOrig = -1f;
        private Vector3 gravityOrig; private bool gravitySaved, gravityWritten;
        private float fixedOrig = -1f; private bool timeWritten;
        private readonly List<Switch> powerCut = new List<Switch>();
        private Camera fovCam; private float fovOrig = -1f;
        private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        private bool brightSaved; private UnityEngine.Rendering.AmbientMode ambMode; private Color ambLight, fogColor; private float ambInt;
        private bool fogSaved, fogOrig;
        private float randomTimer;
        private bool tickWritten, timeoutWritten;
        private bool capturing;
        private RescueVictim[] victims = new RescueVictim[0];

        private static bool ExtraOverlays { get { return (ShowClients.Value || ShowCash.Value) && IsHost; } }

        private void ExtrasSceneLoaded()
        {
            runOrig.Clear(); decayOrig = -1f; smokeOrig = -1f; powerCut.Clear(); hiddenCanvases.Clear();
            fovCam = null; fovOrig = -1f; brightSaved = false; fogSaved = false; randomTimer = 0f; victims = new RescueVictim[0];
        }

        // every frame
        private void UpdateExtras(EmbrPlayer p, bool host)
        {
            var mc = p != null ? p.movementController : null;
            if (mc != null)
            {
                int id = mc.GetInstanceID();
                float o;
                if (!runOrig.TryGetValue(id, out o)) { o = mc.RunMultiplier; runOrig[id] = o; }
                mc.RunMultiplier = o * SprintSpeed.Value / 100f;
                if (InfiniteJumps.Value && host && mc.DoubleJumpUsed) mc.DoubleJumpUsed = false;
            }
            if (p != null && host && Regen.Value > 0 && !p.isDown && p.Health > 0f && p.Health < p.startingHealth)
                p.Health = Mathf.Min(p.startingHealth, p.Health + p.startingHealth * Regen.Value / 100f * Time.deltaTime);

            // game speed: solo only, and never while the game itself is paused
            bool solo = host && playerCount <= 1;
            if (fixedOrig < 0f) fixedOrig = Time.fixedDeltaTime;
            float speed = SlowMotion.Value / 100f * BulletFactor;
            if (speed < 0.999f && solo)
            {
                if (Time.timeScale > 0f)
                {
                    Time.timeScale = speed;
                    Time.fixedDeltaTime = fixedOrig * Time.timeScale;
                    timeWritten = true;
                }
            }
            else if (timeWritten)
            {
                if (Time.timeScale > 0f) Time.timeScale = 1f;
                Time.fixedDeltaTime = fixedOrig;
                timeWritten = false;
            }
        }

        private void FixedUpdate()
        {
            var p = Local;
            FixedFun(p, IsHost);
            if (p == null || p.rigidbody == null || flying || Gravity.Value == 100 || !p.rigidbody.useGravity) return;
            p.rigidbody.AddForce(Physics.gravity * (Gravity.Value / 100f - 1f), ForceMode.Acceleration);
        }

        private void LateExtras()
        {
            var p = Local;
            var cam = p != null ? p.PlayerCamera : null;
            if (cam != fovCam) { fovCam = cam; fovOrig = -1f; }
            if (cam == null) return;
            if (CustomFov.Value)
            {
                if (fovOrig < 0f) fovOrig = cam.fieldOfView;
                cam.fieldOfView = Fov.Value;
            }
            else if (fovOrig > 0f) { cam.fieldOfView = fovOrig; fovOrig = -1f; }
        }

        // once a second
        private void ApplyExtrasSlow(bool host)
        {
            var g = Grid;
            if (g != null && host)
            {
                if (decayOrig < 0f) decayOrig = g.temperatureDecayRate;
                if (smokeOrig < 0f) smokeOrig = g.fireSmokeGeneration;
                g.temperatureDecayRate = decayOrig * HeatDecay.Value / 100f;
                g.fireSmokeGeneration = smokeOrig * SmokeAmount.Value / 100f;
            }
            // world gravity
            if (!gravitySaved) { gravityOrig = Physics.gravity; gravitySaved = true; }
            if (host && (WorldGravity.Value != 100 || SidewaysGravity.Value))
            {
                var gv = gravityOrig * WorldGravity.Value / 100f;
                if (SidewaysGravity.Value) gv = Quaternion.AngleAxis(35f, Vector3.forward) * gv;
                Physics.gravity = gv; gravityWritten = true;
            }
            else if (gravityWritten) { Physics.gravity = gravityOrig; gravityWritten = false; }
            // random fires
            if (RandomFires.Value && host && g != null && g.fireCells != null)
            {
                randomTimer += 1f;
                if (randomTimer >= 30f)
                {
                    randomTimer = 0f;
                    var pick = g.fireCells.Where(c => c.fuel > 0f && !c.onFire && c.wetness < 1f).ToList();
                    if (pick.Count > 0)
                    {
                        var c0 = pick[UnityEngine.Random.Range(0, pick.Count)];
                        foreach (var c in g.fireCells.Where(c => (c.position - c0.position).sqrMagnitude < 2.25f).Take(3)) { c.temperature = 2000f; c.onFire = true; }
                        Toast("A fire broke out somewhere!");
                    }
                }
            }
            else randomTimer = 0f;
            // HUD
            if (HideHud.Value)
            {
                foreach (var cv in FindObjectsOfType<Canvas>())
                    if (cv.enabled && cv.isRootCanvas && cv.renderMode != RenderMode.WorldSpace) { cv.enabled = false; hiddenCanvases.Add(cv); }
            }
            else if (hiddenCanvases.Count > 0)
            {
                foreach (var cv in hiddenCanvases) if (cv != null) cv.enabled = true;
                hiddenCanvases.Clear();
            }
            // lighting
            if (Fullbright.Value || NightVision.Value)
            {
                if (!brightSaved) { ambMode = RenderSettings.ambientMode; ambLight = RenderSettings.ambientLight; ambInt = RenderSettings.ambientIntensity; fogColor = RenderSettings.fogColor; brightSaved = true; }
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = NightVision.Value ? new Color(0.25f, 1f, 0.3f) : new Color(0.8f, 0.8f, 0.8f);
                RenderSettings.ambientIntensity = 1f;
                RenderSettings.fogColor = NightVision.Value ? new Color(0.05f, 0.35f, 0.08f) : fogColor;
            }
            else if (brightSaved)
            {
                RenderSettings.ambientMode = ambMode; RenderSettings.ambientLight = ambLight; RenderSettings.ambientIntensity = ambInt; RenderSettings.fogColor = fogColor;
                brightSaved = false;
            }
            if (NoFog.Value)
            {
                if (!fogSaved) { fogOrig = RenderSettings.fog; fogSaved = true; }
                RenderSettings.fog = false;
            }
            else if (fogSaved) { RenderSettings.fog = fogOrig; fogSaved = false; }
            // network
            var gm = Muse.Multiplayer.GameManager.Instance;
            var nm = gm != null ? Traverse.Create(gm).Field("netManager").GetValue() as LiteNetLib.NetManager : null;
            if (nm != null)
            {
                if (NetTick.Value != 15 || tickWritten) { nm.UpdateTime = NetTick.Value; tickWritten = NetTick.Value != 15; }
                if (DisconnectSec.Value != 5 || timeoutWritten) { nm.DisconnectTimeout = DisconnectSec.Value * 1000; timeoutWritten = DisconnectSec.Value != 5; }
            }
            if (ShowClients.Value || ShowCash.Value) victims = FindObjectsOfType<RescueVictim>();
        }

        // ---- actions
        private Vector3 Aim(float max = 40f)
        {
            var p = Local;
            var cam = p.PlayerCamera.transform;
            foreach (var h in Physics.RaycastAll(cam.position, cam.forward, max, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (h.collider.GetComponentInParent<EmbrPlayer>() == null) return h.point;
            return cam.position + cam.forward * 8f;
        }

        private void Explosion()
        {
            var g = Grid; var p = Local;
            if (g == null || p == null || p.PlayerCamera == null) { Toast("Can't explode anything here."); return; }
            Vector3 at = Aim();
            if ((at - p.transform.position).magnitude < 6f) { Toast("Too close! Aim further away."); return; }
            g.Explode(at, 5f);
            Toast("Boom.");
        }

        private void SoakAll()
        {
            var g = Grid; if (g == null) { Toast("No fire grid on this map."); return; }
            int n = 0;
            foreach (var c in g.fireCells)
                if (c.material != null && c.material.waterCapacity > 0f) { c.wetness = Mathf.Max(c.wetness, c.material.waterCapacity); n++; }
            Toast("Soaked " + n + " cells.");
        }

        private void TogglePower()
        {
            if (powerCut.Count == 0)
            {
                foreach (var s in FindObjectsOfType<Switch>())
                    if (s.onSelf && !s.destroyed && !s.isMasterSwitch) { s.Flip(false, false); powerCut.Add(s); }
                Toast(powerCut.Count > 0 ? "Power cut: " + powerCut.Count + " switches off." : "No switches to turn off.");
            }
            else
            {
                foreach (var s in powerCut) if (s != null && !s.destroyed) s.Flip(true, false);
                Toast("Power restored.");
                powerCut.Clear();
            }
        }

        private IEnumerable<RescueVictim> Waiting()
        {
            return FindObjectsOfType<RescueVictim>().Where(v => v != null && !v.isRescued && !v.isHeld && !v.IsDead);
        }

        private void BringClients()
        {
            var p = Local; if (p == null) return;
            var list = Waiting().ToList();
            var fwd = p.PlayerCamera != null ? p.PlayerCamera.transform.forward : p.transform.forward;
            fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            for (int i = 0; i < list.Count; i++)
            {
                var off = Quaternion.Euler(0, (i - (list.Count - 1) / 2f) * 25f, 0) * fwd * 1.8f;
                Belt.MoveVictim(list[i], p.transform.position + off + Vector3.up * 0.6f);
            }
            Toast(list.Count > 0 ? "Brought " + list.Count + (list.Count == 1 ? " client." : " clients.") : "No clients waiting.");
        }

        private void RescueEverything()
        {
            int n = 0;
            foreach (var v in Waiting().ToList()) { Vector3 to; Belt.Target(v, out to); Belt.MoveVictim(v, to); n++; }
            if (PhysicsDestructible.AllBonusObjectives != null)
                foreach (var o in PhysicsDestructible.AllBonusObjectives.ToList())
                {
                    var pd = o as PhysicsDestructible;
                    if (pd == null || pd.rescued) continue;
                    Vector3 to; Belt.Target(null, out to);
                    if (pd.rigidbody != null) { pd.rigidbody.position = to; pd.rigidbody.velocity = Vector3.zero; }
                    pd.transform.position = to; n++;
                }
            Toast(n > 0 ? "Sent " + n + " to the rescue zone." : "Nothing left to rescue.");
        }

        private void HealClients()
        {
            int n = 0;
            foreach (var v in FindObjectsOfType<RescueVictim>())
                if (v != null && !v.IsDead && v.Health < v.startingHealth) { v.Health = v.startingHealth; n++; }
            Toast(n > 0 ? "Healed " + n + (n == 1 ? " client." : " clients.") : "Everyone is already healthy.");
        }

        private void CopyPosition()
        {
            var p = Local; if (p == null) return;
            var v = p.transform.position;
            GUIUtility.systemCopyBuffer = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.00}, {1:0.00}, {2:0.00}", v.x, v.y, v.z);
            Toast("Copied " + GUIUtility.systemCopyBuffer);
        }

        private IEnumerator Screenshot()
        {
            SetOpen(false);
            capturing = true;
            yield return null;
            yield return new WaitForEndOfFrame();
            string dir = Path.Combine(Paths.GameRootPath, "Screenshots");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "Embr_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
            ScreenCapture.CaptureScreenshot(file);
            yield return null;
            yield return null;
            capturing = false;
            Toast("Saved Screenshots/" + Path.GetFileName(file));
        }

        // ---- drawing: tabs
        private float PlayerExtras(float w, bool host, float y)
        {
            Text(new Rect(0, y, w, 28), "More movement", 20, Dim, true); y += 34;
            float c3 = (w - 28) / 3;
            SliderCard(new Rect(0, y, c3, 84), "Sprint speed", SprintSpeed, 50, 300, SprintSpeed.Value + "%");
            SliderCard(new Rect(c3 + 14, y, c3, 84), "Ladder climbing", LadderSpeed, 50, 400, LadderSpeed.Value + "%");
            SliderCard(new Rect(2 * (c3 + 14), y, c3, 84), "Heavy-object carry", HeavyCarry, 50, 300, HeavyCarry.Value + "%");
            y += 98;
            float hw = (w - 14) / 2;
            SliderCard(new Rect(0, y, hw, 84), "Your gravity", Gravity, 20, 300, Gravity.Value + "%");
            SliderCard(new Rect(hw + 14, y, hw, 84), host ? "Health regen per second" : "Health regen (host)", Regen, 0, 20, Regen.Value == 0 ? "Off" : Regen.Value + "%", 1, host);
            y += 98;
            float tw = (w - 12) / 2;
            ToggleCard(new Rect(0, y, tw, 56), "Infinite air jumps", "Jump again and again in mid-air", InfiniteJumps, host);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Hold clients when falling", "Same as the gear perk", HoldClientsFalling);
            y += 70;
            Text(new Rect(0, y, w, 28), host ? "Damage and rewards" : "Damage and rewards (host only)", 20, Dim, true); y += 34;
            // all damage: wide card on its own row
            SliderCard(new Rect(0, y, w, 84), "All damage (any source, on top of the rest)", AllDamage, 0, 300, AllDamage.Value + "%", 10, host);
            y += 98;
            var dmg = new[] { new KeyValuePair<string, ConfigEntry<int>>("Fire", FireDamage), new KeyValuePair<string, ConfigEntry<int>>("Falls", FallDamage),
                new KeyValuePair<string, ConfigEntry<int>>("Electricity", ElecDamage), new KeyValuePair<string, ConfigEntry<int>>("Gas", GasDamage),
                new KeyValuePair<string, ConfigEntry<int>>("Explosions", BlastDamage), new KeyValuePair<string, ConfigEntry<int>>("Flying objects", ImpactDamage) };
            for (int i = 0; i < dmg.Length; i++)
            {
                var e = dmg[i].Value;
                SliderCard(new Rect((i % 3) * (c3 + 14), y + (i / 3) * 98, c3, 84), dmg[i].Key, e, 0, 300, e.Value == 0 ? "None" : e.Value + "%", 10, host);
            }
            y += 2 * 98;
            SliderCard(new Rect(0, y, hw, 84), "Tips you earn", TipBonus, 0, 500, TipBonus.Value + "%", 10, host);
            if (Btn(new Rect(hw + 14, y + 18, hw, 48), "Reset damage to 100%", Side, host ? Color.white : Dim) && host)
                foreach (var e in new[] { AllDamage, FireDamage, FallDamage, ElecDamage, GasDamage, BlastDamage, ImpactDamage }) e.Value = 100;
            return y + 98;
        }

        private float WorldExtras(float w, bool host, float y)
        {
            Text(new Rect(0, y, w, 28), "Chaos", 20, Dim, true); y += 34;
            float c3 = (w - 28) / 3;
            if (ActionCard(new Rect(0, y, c3, 84), "Explosion", "Where you are looking", C("b8461a"), host)) Explosion();
            if (ActionCard(new Rect(c3 + 14, y, c3, 84), "Soak everything", "Every surface wet", C("1f7fa8"), host)) SoakAll();
            if (ActionCard(new Rect(2 * (c3 + 14), y, c3, 84), powerCut.Count == 0 ? "Cut the power" : "Restore power", powerCut.Count == 0 ? "Every switch off" : powerCut.Count + " switches are off", C("6b4ab0"), host)) TogglePower();
            y += 98;
            float hw = (w - 14) / 2;
            SliderCard(new Rect(0, y, hw, 84), host ? "Heat fades" : "Heat fades (host)", HeatDecay, 0, 300, HeatDecay.Value + "%", 10, host);
            SliderCard(new Rect(hw + 14, y, hw, 84), host ? "Smoke from fire" : "Smoke from fire (host)", SmokeAmount, 0, 300, SmokeAmount.Value + "%", 10, host);
            y += 98;
            bool solo = host && playerCount <= 1;
            SliderCard(new Rect(0, y, hw, 84), host ? "World gravity" : "World gravity (host)", WorldGravity, 10, 300, WorldGravity.Value + "%", 10, host);
            SliderCard(new Rect(hw + 14, y, hw, 84), solo ? "Game speed" : "Game speed (solo only)", SlowMotion, 10, 100, SlowMotion.Value == 100 ? "Normal" : SlowMotion.Value + "%", 5, solo);
            y += 98;
            ToggleCard(new Rect(0, y, (w - 12) / 2, 56), "Random fires", "A new fire every 30 seconds", RandomFires, host);
            ToggleCard(new Rect((w - 12) / 2 + 12, y, (w - 12) / 2, 56), "No map boundaries", "No invisible walls, kill pits or out-of-bounds", MapBounds.Off, host);
            return y + 70;
        }

        private float DrawVisual(float w, bool host)
        {
            float y = 0;
            var r = new Rect(0, y, w, 112);
            Fill(r, Tile, 12);
            Text(new Rect(20, 12, 300, 34), "Field of view", 26, Color.white, true);
            Text(new Rect(w - 260, 8, 160, 40), CustomFov.Value ? Fov.Value + "°" : "Game", 34, CustomFov.Value ? Orange : Dim, true, TextAnchor.MiddleRight);
            Pill(new Rect(w - 84, 14, 64, 34), CustomFov.Value);
            if (Click(new Rect(w - 90, 8, 76, 46))) CustomFov.Value = !CustomFov.Value;
            bool was = GUI.enabled; GUI.enabled = CustomFov.Value;
            int v = Slider(new Rect(20, 62, w - 40, 22), Fov.Value, 50, 130, 1); if (v != Fov.Value) Fov.Value = v;
            GUI.enabled = was;
            Text(new Rect(20, 86, w - 40, 18), "Turn on to override the game's camera. 50° zoomed in, 130° very wide.", 12, Sub);
            y += 126;
            float tw = (w - 12) / 2;
            ToggleCard(new Rect(0, y, tw, 56), "Hide HUD", "For clean screenshots and videos", HideHud);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Fullbright", "Flat bright light everywhere", Fullbright);
            y += 68;
            ToggleCard(new Rect(0, y, tw, 56), "No fog", "See to the end of the map", NoFog);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Crosshair", "Dot in the middle of the screen", Crosshair);
            y += 68;
            ToggleCard(new Rect(0, y, tw, 56), "Speedometer", "Your speed, top right", Speedometer);
            y += 70;
            if (ActionCard(new Rect(0, y, w, 84), "Take a screenshot", "Closes the menu, saves to Embr/Screenshots", Green, true)) StartCoroutine(Screenshot());
            y += 98;
            Text(new Rect(0, y, w, 40), "Hide HUD also hides the game's screen menus; turn it off here (" + Key.Value + ") when you need them.", 12, Sub, false, TextAnchor.UpperLeft, true);
            return y + 44;
        }

        private float MapsExtras(float w, float y)
        {
            Text(new Rect(0, y, w, 28), "This map", 20, Dim, true); y += 34;
            var all = FindObjectsOfType<RescueVictim>();
            int rescued = all.Count(v => v.isRescued), dead = all.Count(v => v.IsDead);
            var bonus = PhysicsDestructible.AllBonusObjectives != null ? PhysicsDestructible.AllBonusObjectives.OfType<PhysicsDestructible>().Where(b => b != null).ToList() : new List<PhysicsDestructible>();
            var g = Grid;
            int burning = g != null && g.fireCells != null ? g.fireCells.Count(c => c.onFire) : 0;
            int cells = g != null && g.fireCells != null ? g.fireCells.Count : 0;
            int switches = FindObjectsOfType<Switch>().Length;
            string[,] stats =
            {
                { "Clients", all.Length == 0 ? "-" : rescued + " / " + all.Length + (dead > 0 ? "  (" + dead + " lost)" : "") },
                { "Bonus cash", bonus.Count == 0 ? "-" : bonus.Count(b => b.rescued) + " / " + bonus.Count },
                { "Burning", cells == 0 ? "-" : burning + " of " + cells + " cells" },
                { "Switches", switches.ToString() },
            };
            float c4 = (w - 42) / 4;
            for (int i = 0; i < 4; i++)
            {
                var r = new Rect(i * (c4 + 14), y, c4, 84);
                Fill(r, Tile, 12);
                Text(new Rect(r.x + 16, r.y + 10, r.width - 32, 22), stats[i, 0], 14, Sub);
                Text(new Rect(r.x + 16, r.y + 34, r.width - 32, 40), stats[i, 1], 22, Orange, true);
            }
            return y + 98;
        }

        private float DebugExtras(float w, bool host, float y)
        {
            Text(new Rect(0, y, w, 28), host ? "Clients and cash" : "Clients and cash (host only)", 20, Dim, true); y += 34;
            float tw = (w - 12) / 2;
            ToggleCard(new Rect(0, y, tw, 56), "Show clients", "Green boxes through walls", ShowClients, host);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Show bonus cash", "Gold boxes through walls", ShowCash, host);
            y += 68;
            float c3 = (w - 28) / 3;
            if (ActionCard(new Rect(0, y, c3, 84), "Bring clients", "All waiting clients to you", Tile, host)) BringClients();
            if (ActionCard(new Rect(c3 + 14, y, c3, 84), "Rescue all", "Clients and cash to the zone", Green, host)) RescueEverything();
            if (ActionCard(new Rect(2 * (c3 + 14), y, c3, 84), "Heal clients", "Back to full health", C("b83a6a"), host)) HealClients();
            y += 98;
            if (Btn(new Rect(0, y, c3, 48), "Copy my position", Side, Color.white)) CopyPosition();
            return y + 60;
        }

        private float NetworkExtras(float w, bool host, float y)
        {
            ToggleCard(new Rect(0, y, (w - 12) / 2, 56), "Ping on screen", "Top right, also while playing", ShowPing);
            y += 70;
            float hw = (w - 14) / 2;
            SliderCard(new Rect(0, y, hw, 84), "Network tick", NetTick, 5, 30, NetTick.Value + " ms", 1);
            SliderCard(new Rect(hw + 14, y, hw, 84), "Drop players after", DisconnectSec, 5, 60, DisconnectSec.Value + " s", 1);
            y += 88;
            Text(new Rect(0, y, w, 36), "Tick: game default 15 ms; lower sends updates sooner but uses more CPU. Drop: game default 5 s; raise it if friends on shaky connections keep getting kicked.", 12, Sub, false, TextAnchor.UpperLeft, true);
            return y + 40;
        }

        // ---- drawing: on screen while playing
        private float Ping()
        {
            var gm = Muse.Multiplayer.GameManager.Instance;
            if (gm == null || IsHost) return -1f;
            try
            {
                var cd = Traverse.Create(gm).Field("clientData").GetValue();
                var gp = cd != null ? Traverse.Create(cd).Field("peer").GetValue() as Muse.Multiplayer.GamePeer : null;
                return gp != null ? gp.Ping : -1f;
            }
            catch { return -1f; }
        }

        private void DrawHudExtras(float W, float H, float ry)
        {
            if (capturing) return;
            var p = Local;
            var green = C("9fe0b0");
            if (Speedometer.Value && p != null && p.rigidbody != null)
            {
                var v = p.rigidbody.velocity; v.y = 0;
                Fill(new Rect(W - 168, ry, 160, 26), new Color(0, 0, 0, 0.55f), 6);
                Text(new Rect(W - 164, ry, 152, 26), "SPEED " + v.magnitude.ToString("0.0") + " m/s", 14, green, false, TextAnchor.MiddleRight);
                ry += 30;
            }
            if (ShowPing.Value)
            {
                float ping = Ping();
                Fill(new Rect(W - 168, ry, 160, 26), new Color(0, 0, 0, 0.55f), 6);
                Text(new Rect(W - 164, ry, 152, 26), ping < 0 ? (IsHost ? "PING host" : "PING -") : "PING " + Mathf.RoundToInt(ping) + " ms", 14, ping > 150 ? Orange : green, false, TextAnchor.MiddleRight);
                ry += 30;
            }
            if (Crosshair.Value && !open)
            {
                Fill(new Rect(W / 2 - 4, H / 2 - 4, 8, 8), new Color(0, 0, 0, 0.6f), 4);
                Fill(new Rect(W / 2 - 2.5f, H / 2 - 2.5f, 5, 5), Color.white, 2);
            }
            // labels next to the through-wall boxes
            if (ExtraOverlays && p != null && p.PlayerCamera != null && !open)
            {
                float s = Mathf.Max(0.5f, Screen.height / 900f);
                foreach (var t in Targets())
                {
                    var sp = p.PlayerCamera.WorldToScreenPoint(t.Key + Vector3.up * 0.6f);
                    if (sp.z <= 0f) continue;
                    float d = Vector3.Distance(p.transform.position, t.Key);
                    var r = new Rect(sp.x / s - 60, (Screen.height - sp.y) / s - 26, 120, 22);
                    Fill(r, new Color(0, 0, 0, 0.5f), 6);
                    Text(r, t.Value + " " + Mathf.RoundToInt(d) + " m", 12, t.Value == "Cash" ? new Color(1f, 0.85f, 0.3f) : green, false, TextAnchor.MiddleCenter);
                }
            }
        }

        private IEnumerable<KeyValuePair<Vector3, string>> Targets()
        {
            if (ShowClients.Value)
                foreach (var v in victims)
                    if (v != null && !v.isRescued)
                        yield return new KeyValuePair<Vector3, string>(v.mainRigidbody != null ? v.mainRigidbody.position : v.transform.position, v.IsDead ? "Lost" : "Client");
            if (ShowCash.Value && PhysicsDestructible.AllBonusObjectives != null)
                foreach (var o in PhysicsDestructible.AllBonusObjectives)
                {
                    var pd = o as PhysicsDestructible;
                    if (pd != null && !pd.rescued) yield return new KeyValuePair<Vector3, string>(pd.transform.position, "Cash");
                }
        }

        private void DrawExtraOverlays()
        {
            if (!ExtraOverlays) return;
            foreach (var t in Targets())
                Box(t.Key, t.Value == "Cash" ? new Vector3(0.6f, 0.6f, 0.6f) : new Vector3(0.7f, 1.6f, 0.7f),
                    t.Value == "Cash" ? new Color(1f, 0.8f, 0.2f) : t.Value == "Lost" ? Color.gray : new Color(0.3f, 1f, 0.45f));
        }

        private static void Box(Vector3 c, Vector3 size, Color col)
        {
            var h = size / 2f;
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = c + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
            int[] e = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };
            for (int i = 0; i < e.Length; i += 2) Seg(v[e[i]], v[e[i + 1]], col);
        }
    }
}
