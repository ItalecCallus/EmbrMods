using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace EmbrModMenu
{
    // Third batch of mod menu options: two new tabs.
    //   Fun   (10, in depth): jetpack, grappling hook, telekinesis, flamethrower, bullet time, speedrun timer,
    //                         breadcrumb trail, live stats, waypoints, the floor is lava
    //   Wacky (30)          : faces and heads, party effects, silly sounds, camera tricks, physics chaos, clients
    // Host rule as before: anything that moves the world, clients or other players, or is a cheat, needs host
    // (solo counts). Looks and sounds that only you see or hear work everywhere.
    internal partial class ModMenu
    {
        // ---- settings: Fun
        internal static ConfigEntry<bool> Jetpack, Grapple, Telekinesis, Flamethrower, BulletTime, SpeedrunTimer, Breadcrumbs, LiveStats, Waypoints, FloorIsLava;
        internal static ConfigEntry<int> TrailLength;
        internal static ConfigEntry<KeyCode> GrappleKey, GrabKey, FlameKey, BulletKey, PushKey, SaveSpotKey, ReturnSpotKey;
        // ---- settings: Wacky
        internal static ConfigEntry<int> HeadSize, PlayerSize, FlameSize;
        internal static ConfigEntry<bool> GooglyEyes, ClownNoses, PartyHats, BouncyBoots, DiscoLights, RainbowTrail, Confetti, Honk, Boing, Fireworks,
            Chatter, UpsideDown, DrunkCam, SpinningClients, HeliumClients, ZeroG, RubberWorld, IceRink, ForcePush, JunkMagnet, Ducklings, Earthquake,
            SidewaysGravity, RainbowHose, NightVision, Announcer;

        private static void InitFun(ConfigFile cfg)
        {
            Jetpack = B(cfg, "Jetpack", false, "Hold Space in the air to fly up; fuel refills on the ground (host/solo only).");
            Grapple = B(cfg, "GrapplingHook", false, "Press the grapple key to pull yourself to where you look (host/solo only).");
            Telekinesis = B(cfg, "Telekinesis", false, "Grab key picks up a loose object at a distance; press again to throw it (host/solo only).");
            Flamethrower = B(cfg, "Flamethrower", false, "Hold the flame key to set fire to what you look at (host/solo only).");
            BulletTime = B(cfg, "BulletTime", false, "Hold the bullet-time key to slow the game for a few seconds (solo only).");
            SpeedrunTimer = B(cfg, "SpeedrunTimer", false, "Timer from the start of the map, with a split for each client rescued.");
            Breadcrumbs = B(cfg, "BreadcrumbTrail", false, "Draw the path you have walked.");
            TrailLength = B(cfg, "BreadcrumbLength", 300, "How many breadcrumbs to keep (one every half metre).");
            LiveStats = B(cfg, "LiveStats", false, "Panel with distance, jumps, best airtime, top speed and rescues.");
            Waypoints = B(cfg, "WaypointKeys", false, "Save-spot and return-to-spot keys (return needs host/solo).");
            FloorIsLava = B(cfg, "FloorIsLava", false, "Fire keeps breaking out on the floor around you (host/solo only).");
            GrappleKey = B(cfg, "GrappleKey", KeyCode.G, "Key for the grappling hook.");
            GrabKey = B(cfg, "TelekinesisKey", KeyCode.T, "Key for telekinesis.");
            FlameKey = B(cfg, "FlamethrowerKey", KeyCode.V, "Key for the flamethrower (hold).");
            BulletKey = B(cfg, "BulletTimeKey", KeyCode.B, "Key for bullet time (hold).");
            PushKey = B(cfg, "ForcePushKey", KeyCode.Y, "Key for the force push.");
            SaveSpotKey = B(cfg, "SaveSpotKey", KeyCode.F5, "Key that saves a waypoint.");
            ReturnSpotKey = B(cfg, "ReturnSpotKey", KeyCode.F6, "Key that takes you back to the waypoint.");

            HeadSize = B(cfg, "ClientHeadSize", 100, "Size of clients' heads, percent.");
            GooglyEyes = B(cfg, "GooglyEyes", false, "Googly eyes on every client.");
            ClownNoses = B(cfg, "ClownNoses", false, "Red clown noses on every client.");
            PartyHats = B(cfg, "PartyHats", false, "Party hats on every client.");
            PlayerSize = B(cfg, "YourSize", 100, "Your own size, percent (host/solo only).");
            BouncyBoots = B(cfg, "BouncyBoots", false, "Bounce when you land from a fall.");
            DiscoLights = B(cfg, "DiscoLights", false, "Lamps cycle through the rainbow.");
            RainbowTrail = B(cfg, "RainbowTrail", false, "A rainbow streak follows you (only you see it).");
            Confetti = B(cfg, "RescueConfetti", false, "Confetti bursts when a client is rescued.");
            Honk = B(cfg, "HonkOnJump", false, "Honk every time you jump.");
            Boing = B(cfg, "BoingOnLanding", false, "Boing when you land from a fall.");
            Fireworks = B(cfg, "Fireworks", false, "Fireworks in the sky above you.");
            Chatter = B(cfg, "ClientChatter", false, "Clients say silly things in speech bubbles.");
            UpsideDown = B(cfg, "UpsideDownCamera", false, "Your view is upside down.");
            DrunkCam = B(cfg, "WobblyCamera", false, "Your view sways and wobbles.");
            SpinningClients = B(cfg, "SpinningClients", false, "Clients spin around (host/solo only).");
            HeliumClients = B(cfg, "HeliumClients", false, "Ragdolled clients float like balloons (host/solo only).");
            ZeroG = B(cfg, "ZeroGravityObjects", false, "Loose objects float (host/solo only).");
            RubberWorld = B(cfg, "RubberWorld", false, "Everything bounces (host/solo only).");
            IceRink = B(cfg, "IceRink", false, "No friction anywhere (host/solo only).");
            ForcePush = B(cfg, "ForcePush", false, "Push key blasts everything in front of you away (host/solo only).");
            JunkMagnet = B(cfg, "JunkMagnet", false, "Loose objects fly towards you (host/solo only).");
            Ducklings = B(cfg, "DucklingClients", false, "Waiting clients follow you in a line (host/solo only).");
            Earthquake = B(cfg, "Earthquake", false, "The ground shakes and everything rattles (host/solo only).");
            SidewaysGravity = B(cfg, "SidewaysGravity", false, "Gravity pulls at an angle (host/solo only).");
            FlameSize = B(cfg, "FlameSize", 100, "Size of the flames, percent (only you see it).");
            RainbowHose = B(cfg, "RainbowHose", false, "Your hose sprays rainbow water (only you see it).");
            NightVision = B(cfg, "NightVision", false, "Green night-vision look.");
            Announcer = B(cfg, "Announcer", false, "Big shouty text for airtime, rescues, speed and ouches.");
            FunCamera.Hook(CamPreCull, CamPostRender);
        }

        // ================================================================== state
        private RescueVictim[] funVictims = new RescueVictim[0];
        private readonly HashSet<RescueVictim> knownRescued = new HashSet<RescueVictim>();
        private float funScan;
        // movement tracking
        private bool wasGrounded = true; private float airStart, lastYVel, prevHealth = -1f, healthWindow;
        private Vector3 lastPos; private bool havePos;
        // jetpack / bullet time meters
        private float fuel = 1f, bulletMeter = 1f; private bool bulletOn;
        // grapple / telekinesis
        private bool grappling; private Vector3 grapplePoint; private float grappleUntil;
        private Rigidbody held; private float flameTimer;
        // speedrun / stats
        private float runStart = -1f, runEnd = -1f; private readonly List<string> splits = new List<string>();
        private float statDistance, statBestAir, statTopSpeed; private int statJumps, statRescues;
        private readonly List<Vector3> crumbs = new List<Vector3>();
        private Vector3 waypoint; private bool haveWaypoint;
        private float lavaTimer;
        // faces
        private class Face { public GameObject root; public Transform head; public Vector3 headScale; public List<Transform> pupils = new List<Transform>(); public string kind; public float nextTry; }
        private readonly Dictionary<RescueVictim, Face> faces = new Dictionary<RescueVictim, Face>();
        // party
        private readonly Dictionary<int, Color> lightColors = new Dictionary<int, Color>();
        private Light[] funLights = new Light[0];
        private TrailRenderer trail;
        private AudioSource sfx; private AudioClip honkClip, boingClip, popClip;
        private float fireworkTimer, chatterTimer;
        private readonly Dictionary<RescueVictim, KeyValuePair<string, float>> bubbles = new Dictionary<RescueVictim, KeyValuePair<string, float>>();
        private Material particleMat;
        // camera
        private float rollUntil = -1f, rollStart; private Quaternion camSaved; private float camFovSaved; private Camera camTouched;
        private float shake;
        // physics chaos
        private readonly Dictionary<Rigidbody, bool> gravitySavedRb = new Dictionary<Rigidbody, bool>();
        private readonly Dictionary<Collider, PhysicMaterial> colliderMats = new Dictionary<Collider, PhysicMaterial>();
        private PhysicMaterial chaosMat; private string chaosKey = ""; private float chaosSweep;
        private Vector3 sizeOrig; private bool sizeSaved; private EmbrPlayer sizedPlayer;
        private float quakeTimer, spinTimer;
        // flames and hose
        private readonly Dictionary<int, KeyValuePair<Transform, Vector3>> flameScaled = new Dictionary<int, KeyValuePair<Transform, Vector3>>();
        private readonly Dictionary<int, ParticleSystemScalingMode> flameModes = new Dictionary<int, ParticleSystemScalingMode>();
        private readonly Dictionary<int, KeyValuePair<ParticleSystem, ParticleSystem.MinMaxGradient>> hoseColors = new Dictionary<int, KeyValuePair<ParticleSystem, ParticleSystem.MinMaxGradient>>();
        // announcer
        private string shout; private float shoutAt = -10f; private Color shoutColor = Color.white;

        private static bool FunOverlays { get { return Breadcrumbs.Value || (Grapple.Value && I != null && I.grappling); } }
        internal float BulletFactor { get { return bulletOn ? 0.3f : 1f; } }

        private void FunSceneLoaded()
        {
            funVictims = new RescueVictim[0]; knownRescued.Clear(); faces.Clear(); lightColors.Clear(); funLights = new Light[0];
            gravitySavedRb.Clear(); colliderMats.Clear(); flameScaled.Clear(); flameModes.Clear(); hoseColors.Clear(); bubbles.Clear();
            runStart = -1f; runEnd = -1f; splits.Clear(); crumbs.Clear(); haveWaypoint = false; grappling = false; held = null;
            statDistance = 0; statBestAir = 0; statTopSpeed = 0; statJumps = 0; statRescues = 0; havePos = false; prevHealth = -1f;
            sizeSaved = false; sizedPlayer = null; trail = null; fuel = 1f; bulletMeter = 1f; bulletOn = false;
        }

        private static readonly string[] ChatterLines =
        {
            "Is it hot in here or is it just me?", "My cat is still inside! ...oh wait, I don't have a cat.", "I left the oven on. Probably.",
            "Do you validate parking?", "This is fine.", "I'd like to speak to the manager of fire.", "Can you carry me the scenic way?",
            "Five stars. Would burn again.", "I'm not panicking, YOU'RE panicking!", "Did anyone else smell toast?",
            "Hold on, let me finish this level first.", "Is this the ball pit?", "I was told there would be snacks.",
            "My horoscope said this would happen.", "Hot take: fire is bad.", "Please mind the houseplants.", "I can see my house from here!",
            "Monkey balunkey!", "Wait, I need to post this.", "Smells like a barbecue. My barbecue.", "Remind me to buy a smoke alarm.",
            "Do you have this in a less on-fire version?", "I'm just here for the tips. Wait, you get the tips.", "Funky stunky!",
            "Can I get a piggyback?", "Tell my goldfish I love him.", "Is the floor supposed to be lava?", "I've had worse Mondays.",
            "Don't drop me. Don't drop me. Don't drop me.", "Ooga booga!",
        };

        // ================================================================== every frame
        private void UpdateFun(EmbrPlayer p, bool host)
        {
            float dt = Time.unscaledDeltaTime;
            funScan -= dt;
            if (funScan <= 0f) { funScan = 0.5f; ScanFun(p, host); }
            if (p == null) return;
            var mc = p.movementController; var rb = p.rigidbody;
            bool keys = !open;

            // movement tracking: jumps, landings, airtime, distance, speed
            bool grounded = mc != null && mc.Grounded;
            float yv = rb != null ? rb.velocity.y : 0f;
            if (wasGrounded && !grounded) { airStart = Time.time; if (yv > 1.5f) { statJumps++; if (Honk.Value) Play(HonkClip(), 0.55f); } }
            if (!wasGrounded && grounded)
            {
                float air = Time.time - airStart;
                if (air > statBestAir) statBestAir = air;
                if (lastYVel < -4f)
                {
                    if (Boing.Value) Play(BoingClip(), 0.6f);
                    if (BouncyBoots.Value && rb != null) { var v = rb.velocity; v.y = -lastYVel * 0.85f; rb.velocity = v; }
                }
                if (air > 1.6f) Shout(air > 3f ? "MEGA AIR!" : "SICK AIR!");
            }
            wasGrounded = grounded; lastYVel = yv;
            Vector3 pos = p.transform.position;
            if (havePos) { var d = pos - lastPos; d.y = 0; if (d.magnitude < 5f) statDistance += d.magnitude; }
            lastPos = pos; havePos = true;
            if (rb != null)
            {
                var hv = rb.velocity; hv.y = 0;
                if (hv.magnitude > statTopSpeed && !flying) statTopSpeed = hv.magnitude;
                if (hv.magnitude > 16f && !flying && !MenuApi.IsSurfing) Shout("SPEEDY BOI!");
            }
            // ouch
            if (prevHealth < 0f) prevHealth = p.Health;
            healthWindow += dt;
            if (healthWindow >= 1f) { if (prevHealth - p.Health > p.startingHealth * 0.2f) Shout("OUCH!"); prevHealth = p.Health; healthWindow = 0f; }
            if (runStart < 0f) runStart = Time.time;

            // breadcrumbs
            if (Breadcrumbs.Value && (crumbs.Count == 0 || (crumbs[crumbs.Count - 1] - pos).sqrMagnitude > 0.25f))
            {
                crumbs.Add(pos + Vector3.up * 0.15f);
                while (crumbs.Count > TrailLength.Value) crumbs.RemoveAt(0);
            }

            // keys
            if (keys && Grapple.Value && host && Input.GetKeyDown(GrappleKey.Value)) ToggleGrapple(p);
            if (keys && Telekinesis.Value && host && Input.GetKeyDown(GrabKey.Value)) ToggleGrab(p);
            if (keys && ForcePush.Value && host && Input.GetKeyDown(PushKey.Value)) Push(p);
            if (keys && Waypoints.Value && Input.GetKeyDown(SaveSpotKey.Value)) SaveSpot();
            if (keys && Waypoints.Value && Input.GetKeyDown(ReturnSpotKey.Value)) ReturnToSpot();
            if (keys && Flamethrower.Value && host && Input.GetKey(FlameKey.Value))
            {
                flameTimer -= dt;
                if (flameTimer <= 0f) { flameTimer = 0.1f; FlameAt(p); }
            }
            // bullet time
            bool solo = host && playerCount <= 1;
            bulletOn = BulletTime.Value && solo && keys && Input.GetKey(BulletKey.Value) && bulletMeter > 0f;
            bulletMeter = Mathf.Clamp01(bulletMeter + (bulletOn ? -dt / 4f : dt / 8f));
            if (!Grapple.Value || !host) grappling = false;
            if (!Telekinesis.Value || !host) held = null;
            if (shake > 0f) shake = Mathf.Max(0f, shake - dt * 2f);
            if (Earthquake.Value && host) shake = Mathf.Max(shake, 0.35f);
        }

        private void FixedFun(EmbrPlayer p, bool host)
        {
            if (p == null || p.rigidbody == null) return;
            var rb = p.rigidbody; var mc = p.movementController;
            float dt = Time.fixedDeltaTime;
            // jetpack
            if (Jetpack.Value && host && !flying)
            {
                bool grounded = mc != null && mc.Grounded;
                if (!open && !grounded && Input.GetKey(KeyCode.Space) && fuel > 0f)
                {
                    rb.AddForce(-Physics.gravity * 2.1f, ForceMode.Acceleration);
                    if (rb.velocity.y > 9f) { var v = rb.velocity; v.y = 9f; rb.velocity = v; }
                    fuel = Mathf.Max(0f, fuel - dt / 3f);
                }
                else if (grounded) fuel = Mathf.Min(1f, fuel + dt / 2f);
            }
            // grapple
            if (grappling)
            {
                var to = grapplePoint - rb.position;
                if (to.magnitude < 2f || Time.time > grappleUntil) grappling = false;
                else rb.velocity = Vector3.Lerp(rb.velocity, to.normalized * 24f + Vector3.up * 1.5f, 0.2f);
            }
            // telekinesis
            if (held != null)
            {
                var cam = p.PlayerCamera != null ? p.PlayerCamera.transform : p.transform;
                var target = cam.position + cam.forward * 3.2f;
                held.velocity = (target - held.position) * 10f;
                held.angularVelocity *= 0.9f;
            }
            if (!host) return;
            // magnet
            if (JunkMagnet.Value)
                foreach (var o in Loose(p, 15f)) if (o.mass < 300f) o.AddForce((p.transform.position + Vector3.up * 1.5f - o.position).normalized * 25f, ForceMode.Acceleration);
            // helium clients
            if (HeliumClients.Value)
                foreach (var v in funVictims)
                {
                    if (v == null || v.isRescued || v.isHeld || v.ragdollRigidbodies == null) continue;
                    foreach (var r in v.ragdollRigidbodies) if (r != null && !r.isKinematic) r.AddForce(-Physics.gravity * 1.12f, ForceMode.Acceleration);
                }
            // ducklings
            if (Ducklings.Value)
            {
                var fwd = p.transform.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
                int i = 0;
                foreach (var v in funVictims)
                {
                    if (v == null || v.isRescued || v.isHeld || v.IsDead) continue;
                    var at = v.mainRigidbody != null ? v.mainRigidbody.position : v.transform.position;
                    var target = p.transform.position - fwd * (1.8f + i * 1.3f) + Vector3.up * 0.3f;
                    i++;
                    if ((at - target).magnitude > 1.0f) Belt.MoveVictim(v, Vector3.MoveTowards(at, target, 6f * dt));
                }
            }
        }

        private void LateFun()
        {
            LateParty();
            LateChaos();
            // heads and googly eyes
            float k = HeadSize.Value / 100f;
            foreach (var kv in faces)
            {
                var f = kv.Value; var v = kv.Key;
                if (v == null || f.head == null) continue;
                f.head.localScale = f.headScale * k;
                if (f.root != null) f.root.SetActive(!v.IsDead);
                foreach (var pu in f.pupils)
                    if (pu != null)
                    {
                        var j = new Vector3(Mathf.PerlinNoise(Time.time * 3f, pu.GetInstanceID()) - 0.5f, Mathf.PerlinNoise(pu.GetInstanceID(), Time.time * 3f) - 0.5f, 0f) * 0.05f;
                        pu.localPosition = new Vector3(j.x, j.y, pu.localPosition.z);
                    }
            }
        }

        // ================================================================== twice a second
        private void ScanFun(EmbrPlayer p, bool host)
        {
            funVictims = FindObjectsOfType<RescueVictim>();
            // rescues: splits, confetti, announcer
            foreach (var v in funVictims)
            {
                if (v == null || !v.isRescued || knownRescued.Contains(v)) continue;
                knownRescued.Add(v);
                statRescues++;
                if (runStart >= 0f && runEnd < 0f) splits.Add("Client " + statRescues + "  " + Clock(Time.time - runStart));
                if (Confetti.Value) Burst((v.mainRigidbody != null ? v.mainRigidbody.position : v.transform.position) + Vector3.up, 220, 9f, 0.6f, 0.09f, false);
                Shout("RESCUED!");
            }
            if (runStart >= 0f && runEnd < 0f && funVictims.Length > 0 && funVictims.All(v => v == null || v.isRescued || v.IsDead)) runEnd = Time.time;

            Faces();
            Party(p);
            if (host) Chaos(p); else UndoChaos();
            Flames();
            Hose(p);
            if (FloorIsLava.Value && host && p != null)
            {
                lavaTimer += 0.5f;
                if (lavaTimer >= 2.5f) { lavaTimer = 0f; Lava(p); }
            }
            // player size
            if (p != null && host && PlayerSize.Value != 100)
            {
                if (!sizeSaved || sizedPlayer != p) { sizeOrig = p.transform.localScale; sizeSaved = true; sizedPlayer = p; }
                p.transform.localScale = sizeOrig * PlayerSize.Value / 100f;
            }
            else if (sizeSaved) { if (sizedPlayer != null) sizedPlayer.transform.localScale = sizeOrig; sizeSaved = false; }
        }

        // ================================================================== Fun actions
        private bool Ray(EmbrPlayer p, float max, out RaycastHit hit)
        {
            hit = default(RaycastHit);
            if (p.PlayerCamera == null) return false;
            var cam = p.PlayerCamera.transform;
            foreach (var h in Physics.RaycastAll(cam.position, cam.forward, max, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (h.collider.GetComponentInParent<EmbrPlayer>() == null) { hit = h; return true; }
            return false;
        }

        private void ToggleGrapple(EmbrPlayer p)
        {
            if (grappling) { grappling = false; return; }
            RaycastHit h;
            if (!Ray(p, 60f, out h)) { Toast("Nothing to grapple to."); return; }
            grapplePoint = h.point; grappling = true; grappleUntil = Time.time + 3f;
        }

        private void ToggleGrab(EmbrPlayer p)
        {
            if (held != null)
            {
                var cam = p.PlayerCamera.transform;
                held.velocity = cam.forward * 28f + Vector3.up * 2f;
                held = null;
                Shout("YEET!");
                return;
            }
            RaycastHit h;
            if (!Ray(p, 30f, out h) || h.rigidbody == null || h.rigidbody.isKinematic) { Toast("Nothing loose to grab there."); return; }
            held = h.rigidbody;
        }

        private IEnumerable<Rigidbody> Loose(EmbrPlayer p, float radius)
        {
            foreach (var c in Physics.OverlapSphere(p.transform.position, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var r = c.attachedRigidbody;
                if (r == null || r.isKinematic || r == p.rigidbody || r.GetComponentInParent<EmbrPlayer>() != null) continue;
                yield return r;
            }
        }

        private void Push(EmbrPlayer p)
        {
            var cam = p.PlayerCamera != null ? p.PlayerCamera.transform : p.transform;
            var done = new HashSet<Rigidbody>();
            foreach (var r in Loose(p, 9f))
            {
                if (!done.Add(r)) continue;
                var d = r.position - cam.position;
                if (Vector3.Dot(d.normalized, cam.forward) < 0.3f) continue;
                r.AddForce(d.normalized * 22f + Vector3.up * 6f, ForceMode.VelocityChange);
            }
            shake = 0.6f;
            Shout("FUS RO NOPE!");
        }

        private void FlameAt(EmbrPlayer p)
        {
            var g = Grid; RaycastHit h;
            if (g == null || g.fireCells == null || !Ray(p, 15f, out h)) return;
            foreach (var c in g.fireCells)
                if ((c.position - h.point).sqrMagnitude < 1.2f && c.fuel > 0f) { c.temperature = 2000f; c.onFire = true; }
        }

        private void Lava(EmbrPlayer p)
        {
            var g = Grid; if (g == null || g.fireCells == null) return;
            var me = p.transform.position;
            var pick = g.fireCells.Where(c => c.fuel > 0f && !c.onFire && c.wetness < 1f && Mathf.Abs(c.position.y - me.y) < 1.2f)
                .Where(c => { var d = c.position - me; d.y = 0; float m = d.magnitude; return m > 2.5f && m < 7f; }).ToList();
            if (pick.Count == 0) return;
            var c0 = pick[UnityEngine.Random.Range(0, pick.Count)];
            c0.temperature = 2000f; c0.onFire = true;
        }

        private void SaveSpot()
        {
            var p = Local; if (p == null) return;
            waypoint = p.transform.position; haveWaypoint = true;
            Toast("Waypoint saved.");
        }

        private void ReturnToSpot()
        {
            if (!haveWaypoint) { Toast("No waypoint saved yet."); return; }
            if (!IsHost) { Toast("Only the host can teleport."); return; }
            Teleport(waypoint);
            Toast("Back at your waypoint.");
        }

        private static string Clock(float t)
        {
            int m = (int)(t / 60f);
            return m + ":" + (t - m * 60f).ToString("00.00");
        }

        // ================================================================== faces
        private static Mesh eyeMesh, pupilMesh, noseMesh, hatMesh, hatBall;

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var r = FindDeep(t.GetChild(i), name); if (r != null) return r; }
            return null;
        }

        private void Faces()
        {
            string want = (GooglyEyes.Value ? "E" : "") + (ClownNoses.Value ? "N" : "") + (PartyHats.Value ? "H" : "");
            bool any = want.Length > 0 || HeadSize.Value != 100;
            foreach (var v in funVictims)
            {
                if (v == null) continue;
                Face f;
                if (!faces.TryGetValue(v, out f))
                {
                    if (!any) continue;
                    var head = FindDeep(v.transform, "head_JNT1") ?? FindDeep(v.transform, "head1_head");
                    if (head == null) continue;
                    f = new Face { head = head, headScale = head.localScale, kind = "" };
                    faces[v] = f;
                }
                if (f.kind == want || Time.time < f.nextTry) continue;
                if (f.root != null) { Destroy(f.root); f.root = null; f.pupils.Clear(); }
                f.kind = "";
                if (want.Length == 0) continue;
                // build only while the client stands upright, so things sit straight
                Transform root = v.transform;
                float s = Mathf.Max(root.lossyScale.y, 0.01f);
                if (Vector3.Dot(root.up, Vector3.up) < 0.95f || (f.head.position - root.position).y < 1.9f * s) { f.nextTry = Time.time + 1f; continue; }
                BuildFace(v, f, want, s);
            }
            // forget clients that are gone, put head sizes back when 100%
            foreach (var dead in faces.Keys.Where(k => k == null).ToList()) faces.Remove(dead);
            if (HeadSize.Value == 100) foreach (var f in faces.Values) if (f.head != null) f.head.localScale = f.headScale;
        }

        private void BuildFace(RescueVictim v, Face f, string want, float s)
        {
            if (eyeMesh == null)
            {
                eyeMesh = MeshKit.Sphere(0.075f, 14, 10); pupilMesh = MeshKit.Sphere(0.036f, 10, 8);
                noseMesh = MeshKit.Sphere(0.06f, 12, 9); hatMesh = MeshKit.Cone(0.16f, 0.42f, 16); hatBall = MeshKit.Sphere(0.05f, 10, 8);
                foreach (var m in new[] { eyeMesh, pupilMesh, noseMesh, hatMesh, hatBall }) DontDestroyOnLoad(m);
            }
            var vm = v.GetComponentInChildren<VictimMeshRenderController>();
            Func<Color, Material> mat = c => AccessoryMaterial(vm, c);
            Transform root = v.transform;
            Vector3 up = root.up, fwd = root.forward, right = root.right;
            var face = new GameObject("ModFace");
            face.transform.SetParent(f.head, true);
            face.transform.position = f.head.position; face.transform.rotation = Quaternion.LookRotation(fwd, up);
            f.root = face;
            Func<string, Mesh, Material, Vector3, Transform, GameObject> part = (n, mesh, m, at, parent) =>
            {
                var go = new GameObject(n);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = at;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return go;
            };
            // local frame of 'face': z forward, y up, unscaled (head joint at 2.20 m, top of head ~2.55 m, radius ~0.29 m)
            float baseLossy = f.head.lossyScale.y * f.headScale.y / Mathf.Max(f.head.localScale.y, 0.0001f);   // head scale at 100%
            face.transform.localScale = Vector3.one * s / Mathf.Max(baseLossy, 0.0001f);
            if (want.Contains("E"))
            {
                var white = mat(Color.white); var black = mat(new Color(0.05f, 0.05f, 0.05f));
                foreach (float side in new[] { -1f, 1f })
                {
                    var eye = part("Eye", eyeMesh, white, new Vector3(0.1f * side, 0.13f, 0.25f), face.transform);
                    var pu = part("Pupil", pupilMesh, black, new Vector3(0f, 0f, 0.055f), eye.transform);
                    f.pupils.Add(pu.transform);
                }
            }
            if (want.Contains("N")) part("Nose", noseMesh, mat(new Color(0.9f, 0.08f, 0.08f)), new Vector3(0f, 0.04f, 0.3f), face.transform);
            if (want.Contains("H"))
            {
                Color[] cols = { new Color(0.95f, 0.3f, 0.6f), new Color(0.2f, 0.7f, 0.95f), new Color(0.98f, 0.8f, 0.15f), new Color(0.4f, 0.85f, 0.3f) };
                var hat = part("PartyHat", hatMesh, mat(cols[Mathf.Abs(v.GetInstanceID()) % cols.Length]), new Vector3(0f, 0.36f, -0.02f), face.transform);
                hat.transform.localRotation = Quaternion.Euler(-12f, 0f, 8f);
                part("Pompom", hatBall, mat(Color.white), new Vector3(0f, 0.43f, 0f), hat.transform);
            }
            f.kind = want;
        }

        // same toon shader as the client's body, skin layer only, coloured; Standard if there is none
        private static readonly Dictionary<Color, Texture2D> colorTex = new Dictionary<Color, Texture2D>();
        private static Texture2D clearTex;
        private static Material AccessoryMaterial(VictimMeshRenderController c, Color color)
        {
            var baseMat = c != null && c.victimMesh != null ? c.victimMesh.sharedMaterial : null;
            if (baseMat == null) return new Material(Shader.Find("Standard")) { color = color };
            Texture2D tex;
            if (!colorTex.TryGetValue(color, out tex) || tex == null) { tex = MeshKit.ColorTexture(color); colorTex[color] = tex; }
            var m = new Material(baseMat) { name = "ModAccessory" };
            m.SetTexture("_Albedo", tex);
            if (clearTex == null) clearTex = MeshKit.ColorTexture(new Color(0, 0, 0, 0));
            var clear = clearTex;
            if (m.HasProperty("_Albedo2")) m.SetTexture("_Albedo2", clear);
            if (m.HasProperty("_Albedo3")) m.SetTexture("_Albedo3", clear);
            return m;
        }

        // ================================================================== party
        private static Gradient rainbow;
        private static Gradient Rainbow()
        {
            if (rainbow != null) return rainbow;
            rainbow = new Gradient();
            rainbow.SetKeys(new[]
            {
                new GradientColorKey(Color.red, 0f), new GradientColorKey(new Color(1f, 0.55f, 0f), 0.17f), new GradientColorKey(Color.yellow, 0.33f),
                new GradientColorKey(Color.green, 0.5f), new GradientColorKey(Color.cyan, 0.67f), new GradientColorKey(Color.blue, 0.83f), new GradientColorKey(Color.magenta, 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return rainbow;
        }

        private Material ParticleMat()
        {
            if (particleMat != null) return particleMat;
            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Particles/Standard Unlit") ?? Shader.Find("UI/Default") ?? Shader.Find("Hidden/Internal-Colored");
            particleMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave, mainTexture = Round(Color.white, 14) };
            return particleMat;
        }

        // confetti and fireworks
        private void Burst(Vector3 at, int count, float speed, float gravity, float size, bool sphere)
        {
            var go = new GameObject(sphere ? "ModFirework" : "ModConfetti");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed); main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.gravityModifier = gravity; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(Rainbow()) { mode = ParticleSystemGradientMode.RandomColor };
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = count + 10;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape; sh.enabled = true;
            if (sphere) { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.2f; }
            else { sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.3f; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); }
            var col = ps.colorOverLifetime; col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = ParticleMat();
            ps.Play();
            Destroy(go, 4f);
        }

        private void Party(EmbrPlayer p)
        {
            // disco lights
            if (DiscoLights.Value)
            {
                funLights = FindObjectsOfType<Light>().Where(l => l.type != LightType.Directional && l.GetComponentInParent<EmbrPlayer>() == null).ToArray();
                foreach (var l in funLights) if (l != null && !lightColors.ContainsKey(l.GetInstanceID())) lightColors[l.GetInstanceID()] = l.color;
            }
            else if (lightColors.Count > 0)
            {
                foreach (var l in FindObjectsOfType<Light>()) { Color c; if (lightColors.TryGetValue(l.GetInstanceID(), out c)) l.color = c; }
                lightColors.Clear(); funLights = new Light[0];
            }
            // rainbow trail
            if (RainbowTrail.Value && p != null)
            {
                if (trail == null)
                {
                    var go = new GameObject("ModRainbowTrail");
                    go.transform.SetParent(p.transform, false);
                    go.transform.localPosition = Vector3.up * 0.4f;
                    trail = go.AddComponent<TrailRenderer>();
                    trail.time = 1.6f; trail.minVertexDistance = 0.15f; trail.widthMultiplier = 0.45f;
                    trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
                    var g = new Gradient(); g.SetKeys(Rainbow().colorKeys, new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
                    trail.colorGradient = g;
                    trail.sharedMaterial = ParticleMat();
                    trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else if (trail != null) { Destroy(trail.gameObject); trail = null; }
            // fireworks
            if (Fireworks.Value && p != null)
            {
                fireworkTimer -= 0.5f;
                if (fireworkTimer <= 0f)
                {
                    fireworkTimer = UnityEngine.Random.Range(1f, 2.5f);
                    var at = p.transform.position + new Vector3(UnityEngine.Random.Range(-15f, 15f), UnityEngine.Random.Range(14f, 24f), UnityEngine.Random.Range(-15f, 15f));
                    Burst(at, 180, 11f, 0.25f, 0.25f, true);
                    PlayAt(PopClip(), at, 0.8f);
                }
            }
            // chatter
            if (Chatter.Value && funVictims.Length > 0)
            {
                chatterTimer -= 0.5f;
                if (chatterTimer <= 0f)
                {
                    chatterTimer = UnityEngine.Random.Range(2f, 5f);
                    var choices = funVictims.Where(v => v != null && !v.isRescued && !v.IsDead).ToList();
                    if (choices.Count > 0) bubbles[choices[UnityEngine.Random.Range(0, choices.Count)]] = new KeyValuePair<string, float>(ChatterLines[UnityEngine.Random.Range(0, ChatterLines.Length)], Time.time + 4f);
                }
            }
            else bubbles.Clear();
        }

        private void LateParty()
        {
            if (!DiscoLights.Value) return;
            float t = Time.unscaledTime * 0.6f;
            for (int i = 0; i < funLights.Length; i++)
                if (funLights[i] != null) funLights[i].color = Color.HSVToRGB(Mathf.Repeat(t + i * 0.13f, 1f), 0.85f, 1f);
        }

        // ---- sounds, made on the fly
        private void Play(AudioClip c, float vol)
        {
            if (sfx == null) { sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0f; }
            sfx.PlayOneShot(c, vol);
        }

        private void PlayAt(AudioClip c, Vector3 at, float vol) { AudioSource.PlayClipAtPoint(c, at, vol); }

        private static AudioClip Synth(string name, float seconds, Func<float, float> wave)
        {
            int rate = 44100, n = (int)(rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(wave(i / (float)rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        private AudioClip HonkClip()
        {
            if (honkClip != null) return honkClip;
            honkClip = Synth("ModHonk", 0.42f, t =>
            {
                float f = t < 0.14f ? 370f : 300f;
                float sq = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.3f;
                float env = Mathf.Clamp01(t * 40f) * Mathf.Clamp01((0.42f - t) * 12f);
                return sq * env * 0.6f;
            });
            return honkClip;
        }

        private AudioClip BoingClip()
        {
            if (boingClip != null) return boingClip;
            boingClip = Synth("ModBoing", 0.6f, t =>
            {
                float ph = 2f * Mathf.PI * (140f * t + 260f / 7f * (1f - Mathf.Exp(-t * 7f)) - 25f / (2f * Mathf.PI * 18f) * Mathf.Cos(2f * Mathf.PI * 18f * t));
                return Mathf.Sin(ph) * Mathf.Exp(-t * 5f) * 0.8f;
            });
            return boingClip;
        }

        private AudioClip PopClip()
        {
            if (popClip != null) return popClip;
            var rng = new System.Random(7);
            popClip = Synth("ModPop", 0.7f, t => ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 9f) * 0.9f + Mathf.Sin(2f * Mathf.PI * 60f * t) * Mathf.Exp(-t * 6f) * 0.5f);
            return popClip;
        }

        // ================================================================== physics chaos (host)
        private void Chaos(EmbrPlayer p)
        {
            // zero gravity for loose objects
            if (ZeroG.Value)
            {
                foreach (var r in FindObjectsOfType<Rigidbody>())
                {
                    if (r.isKinematic || !r.useGravity || gravitySavedRb.ContainsKey(r) || r.GetComponentInParent<EmbrPlayer>() != null || r.GetComponentInParent<RescueVictim>() != null) continue;
                    gravitySavedRb[r] = true; r.useGravity = false;
                    r.AddForce(UnityEngine.Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f, ForceMode.VelocityChange);
                }
            }
            else UndoZeroG();
            // rubber and ice
            string key = (RubberWorld.Value ? "R" : "") + (IceRink.Value ? "I" : "");
            if (key.Length > 0)
            {
                if (key != chaosKey || chaosMat == null)
                {
                    chaosMat = new PhysicMaterial("ModChaos")
                    {
                        bounciness = RubberWorld.Value ? 0.92f : 0f, bounceCombine = RubberWorld.Value ? PhysicMaterialCombine.Maximum : PhysicMaterialCombine.Average,
                        dynamicFriction = IceRink.Value ? 0f : 0.5f, staticFriction = IceRink.Value ? 0f : 0.5f, frictionCombine = IceRink.Value ? PhysicMaterialCombine.Minimum : PhysicMaterialCombine.Average,
                    };
                    chaosKey = key;
                    foreach (var c in colliderMats.Keys) if (c != null) c.sharedMaterial = chaosMat;
                }
                // a full collider sweep is slow on big maps: do it when switched on, then every 5 s for new objects
                bool sweep = colliderMats.Count == 0 || (chaosSweep -= 0.5f) <= 0f;
                if (sweep) chaosSweep = 5f;
                if (sweep) foreach (var c in FindObjectsOfType<Collider>())
                {
                    if (c.isTrigger || colliderMats.ContainsKey(c) || c.GetType().Name == "TerrainCollider" || c.GetComponentInParent<EmbrPlayer>() != null) continue;
                    colliderMats[c] = c.sharedMaterial; c.sharedMaterial = chaosMat;
                }
            }
            else UndoMaterials();
            // spinning clients
            if (SpinningClients.Value)
                foreach (var v in funVictims)
                {
                    if (v == null || v.isRescued || v.isHeld) continue;
                    if (v.mainRigidbody != null && !v.mainRigidbody.isKinematic) v.mainRigidbody.AddTorque(Vector3.up * 40f, ForceMode.VelocityChange);
                }
            // earthquake
            if (Earthquake.Value && p != null)
            {
                foreach (var r in Loose(p, 25f)) r.AddForce(UnityEngine.Random.insideUnitSphere * 1.5f + Vector3.up * 0.8f, ForceMode.VelocityChange);
            }
        }

        private void LateChaos()
        {
            // standing clients have animated, kinematic bodies: spin them by turning their transform
            if (!SpinningClients.Value || !IsHost) return;
            foreach (var v in funVictims)
            {
                if (v == null || v.isRescued || v.isHeld || v.IsDead) continue;
                if (v.mainRigidbody == null || v.mainRigidbody.isKinematic) v.transform.Rotate(0f, 540f * Time.deltaTime, 0f, Space.World);
            }
        }

        private void UndoChaos() { UndoZeroG(); UndoMaterials(); }

        private void UndoZeroG()
        {
            if (gravitySavedRb.Count == 0) return;
            foreach (var r in gravitySavedRb.Keys) if (r != null) r.useGravity = true;
            gravitySavedRb.Clear();
        }

        private void UndoMaterials()
        {
            if (colliderMats.Count == 0) return;
            foreach (var kv in colliderMats) if (kv.Key != null) kv.Key.sharedMaterial = kv.Value;
            colliderMats.Clear(); chaosKey = "";
        }

        // ================================================================== flames and hose (local look)
        private IEnumerable<ParticleSystem> FlameRoots()
        {
            var pm = ObjectPoolManager.instance;
            if (pm != null)
                foreach (var f in new[] { "fireParticleSystemPool", "wallFireParticleSystemPool", "ceilingFireParticleSystemPool" })
                {
                    var pool = Traverse.Create(pm).Field(f).GetValue() as Array;
                    if (pool == null) continue;
                    foreach (var item in pool)
                    {
                        var ps = item != null ? Traverse.Create(item).Field("particles").GetValue<ParticleSystem>() : null;
                        if (ps != null) yield return ps;
                    }
                }
            foreach (var ps in EmbrModMenu.RainbowFire.Flames()) yield return ps;
        }

        private void Flames()
        {
            float k = FlameSize.Value / 100f;
            if (FlameSize.Value != 100)
            {
                foreach (var root in FlameRoots())
                {
                    int id = root.GetInstanceID();
                    if (!flameScaled.ContainsKey(id))
                    {
                        flameScaled[id] = new KeyValuePair<Transform, Vector3>(root.transform, root.transform.localScale);
                        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            var m = ps.main;
                            if (!flameModes.ContainsKey(ps.GetInstanceID())) flameModes[ps.GetInstanceID()] = m.scalingMode;
                            m.scalingMode = ParticleSystemScalingMode.Hierarchy;
                        }
                    }
                    root.transform.localScale = flameScaled[id].Value * k;
                }
            }
            else if (flameScaled.Count > 0)
            {
                foreach (var kv in flameScaled.Values) if (kv.Key != null) kv.Key.localScale = kv.Value;
                foreach (var root in FlameRoots())
                    foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ParticleSystemScalingMode m0;
                        if (flameModes.TryGetValue(ps.GetInstanceID(), out m0)) { var m = ps.main; m.scalingMode = m0; }
                    }
                flameScaled.Clear(); flameModes.Clear();
            }
        }

        private void Hose(EmbrPlayer p)
        {
            var hose = p != null ? Traverse.Create(p).Field("fireHose").GetValue<WaterJetController>() : null;
            if (RainbowHose.Value && hose != null)
            {
                foreach (var ps in hose.GetComponentsInChildren<ParticleSystem>(true))
                {
                    if (hoseColors.ContainsKey(ps.GetInstanceID())) continue;
                    var m = ps.main;
                    hoseColors[ps.GetInstanceID()] = new KeyValuePair<ParticleSystem, ParticleSystem.MinMaxGradient>(ps, m.startColor);
                    m.startColor = new ParticleSystem.MinMaxGradient(Rainbow()) { mode = ParticleSystemGradientMode.RandomColor };
                }
            }
            else if (hoseColors.Count > 0)
            {
                foreach (var kv in hoseColors.Values) if (kv.Key != null) { var m = kv.Key.main; m.startColor = kv.Value; }
                hoseColors.Clear();
            }
        }

        // ================================================================== camera tricks (only while rendering)
        private static void CamPreCull(Camera cam)
        {
            var me = I; var p = Local;
            if (me == null || p == null || cam != p.PlayerCamera) return;
            bool roll = Time.unscaledTime < me.rollUntil;
            if (!UpsideDown.Value && !DrunkCam.Value && !roll && me.shake <= 0f) return;
            me.camTouched = cam; me.camSaved = cam.transform.rotation; me.camFovSaved = cam.fieldOfView;
            float t = Time.unscaledTime;
            var extra = Quaternion.identity;
            if (UpsideDown.Value) extra *= Quaternion.Euler(0f, 0f, 180f);
            if (DrunkCam.Value)
            {
                extra *= Quaternion.Euler(Mathf.Sin(t * 0.9f) * 3f, Mathf.Sin(t * 0.6f) * 4f, Mathf.Sin(t * 1.3f) * 9f);
                cam.fieldOfView = me.camFovSaved + Mathf.Sin(t * 1.7f) * 6f;
            }
            if (roll) extra *= Quaternion.Euler(0f, 0f, Mathf.SmoothStep(0f, 360f, (t - me.rollStart) / 1.1f));
            if (me.shake > 0f) extra *= Quaternion.Euler(UnityEngine.Random.Range(-1f, 1f) * me.shake * 2.5f, UnityEngine.Random.Range(-1f, 1f) * me.shake * 2.5f, UnityEngine.Random.Range(-1f, 1f) * me.shake * 1.5f);
            cam.transform.rotation = me.camSaved * extra;
        }

        private static void CamPostRender(Camera cam)
        {
            var me = I;
            if (me == null || me.camTouched == null || cam != me.camTouched) return;
            cam.transform.rotation = me.camSaved; cam.fieldOfView = me.camFovSaved;
            me.camTouched = null;
        }

        private void BarrelRoll()
        {
            SetOpen(false);
            rollStart = Time.unscaledTime + 0.15f; rollUntil = rollStart + 1.1f;
            Shout("DO A BARREL ROLL!");
        }

        private void Shout(string s)
        {
            if (!Announcer.Value || (s == shout && Time.unscaledTime - shoutAt < 3f)) return;
            shout = s; shoutAt = Time.unscaledTime;
            shoutColor = Color.HSVToRGB(UnityEngine.Random.value, 0.75f, 1f);
        }

        // ================================================================== drawing: tabs
        private void Section(float w, ref float y, string title)
        {
            Text(new Rect(0, y, w, 28), title, 20, Dim, true); y += 34;
        }

        private float DrawFun(float w, bool host)
        {
            float y = 0, tw = (w - 12) / 2;
            bool solo = host && playerCount <= 1;
            Section(w, ref y, host ? "Gadgets" : "Gadgets (host only)");
            ToggleCard(new Rect(0, y, tw, 56), "Jetpack", "Hold Space in the air · fuel bar on screen", Jetpack, host);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Grappling hook", GrappleKey.Value + " to zip to where you look", Grapple, host);
            y += 68;
            ToggleCard(new Rect(0, y, tw, 56), "Telekinesis", GrabKey.Value + " grabs from 30 m · " + GrabKey.Value + " again throws", Telekinesis, host);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Flamethrower", "Hold " + FlameKey.Value + " · lights what you look at", Flamethrower, host);
            y += 68;
            ToggleCard(new Rect(0, y, tw, 56), "Bullet time", solo ? "Hold " + BulletKey.Value + " · 4 s, refills" : "Hold " + BulletKey.Value + " · solo only", BulletTime, solo);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "The floor is lava", "Fires keep starting around your feet", FloorIsLava, host);
            y += 74;
            Section(w, ref y, "Tracking");
            ToggleCard(new Rect(0, y, tw, 56), "Speedrun timer", "Splits for every rescue", SpeedrunTimer);
            ToggleCard(new Rect(tw + 12, y, tw, 56), "Live stats", "Distance, jumps, airtime, speed", LiveStats);
            y += 68;
            ToggleCard(new Rect(0, y, tw, 56), "Breadcrumb trail", "Shows the path you walked", Breadcrumbs);
            SliderCard(new Rect(tw + 12, y - 14, tw, 84), "Trail length", TrailLength, 50, 1000, TrailLength.Value + "", 50, Breadcrumbs.Value);
            y += 84;
            var r = new Rect(0, y, w, 110);
            Fill(r, Tile, 12);
            Text(new Rect(16, y + 10, 400, 26), "Waypoint", 22, Color.white, true);
            Text(new Rect(16, y + 38, w - 300, 20), haveWaypoint ? string.Format("Saved at {0:0.0}, {1:0.0}, {2:0.0}", waypoint.x, waypoint.y, waypoint.z) : "Nothing saved yet", 13, Sub);
            Text(new Rect(16, y + 60, w - 300, 40), "Keys " + SaveSpotKey.Value + " save and " + ReturnSpotKey.Value + " return (return needs host) when the switch is on.", 12, Sub, false, TextAnchor.UpperLeft, true);
            Pill(new Rect(w - 64, y + 12, 48, 28), Waypoints.Value);
            if (Click(new Rect(w - 72, y + 6, 64, 40))) Waypoints.Value = !Waypoints.Value;
            if (Btn(new Rect(w - 290, y + 56, 130, 40), "Save here", Side, Color.white)) SaveSpot();
            if (Btn(new Rect(w - 150, y + 56, 134, 40), "Go back", host ? Side : Track, host ? Color.white : Dim)) ReturnToSpot();
            y += 124;
            Text(new Rect(0, y, w, 36), "Keys only work while this menu is closed. Change them in the settings file (Maps tab > Open settings file).", 12, Sub, false, TextAnchor.UpperLeft, true);
            return y + 40;
        }

        private float DrawWacky(float w, bool host)
        {
            float y = 0, c3 = (w - 24) / 3;
            int col = 0;
            Action<string, string, ConfigEntry<bool>, bool> t3 = (n, note, e, ok) =>
            {
                ToggleCard(new Rect(col * (c3 + 12), y, c3, 56), n, note, e, ok);
                col++; if (col == 3) { col = 0; y += 68; }
            };
            Action end = () => { if (col != 0) { col = 0; y += 68; } y += 6; };

            Section(w, ref y, "Heads and faces");
            float hw = (w - 14) / 2;
            SliderCard(new Rect(0, y, hw, 84), "Client head size", HeadSize, 25, 400, HeadSize.Value + "%", 5);
            SliderCard(new Rect(hw + 14, y, hw, 84), host ? "Your size" : "Your size (host)", PlayerSize, 25, 300, PlayerSize.Value + "%", 5, host);
            y += 98;
            t3("Googly eyes", "They jiggle", GooglyEyes, true);
            t3("Clown noses", "Honk honk", ClownNoses, true);
            t3("Party hats", "Every client", PartyHats, true);
            end();

            Section(w, ref y, "Party");
            t3("Disco lights", "Rainbow lamps", DiscoLights, true);
            t3("Rainbow trail", "Streak behind you", RainbowTrail, true);
            t3("Rescue confetti", "Burst per rescue", Confetti, true);
            t3("Fireworks", "Sky above you", Fireworks, true);
            t3("Client chatter", "Speech bubbles", Chatter, true);
            t3("Announcer", "SICK AIR!", Announcer, true);
            t3("Honk on jump", "Every jump", Honk, true);
            t3("Boing on landing", "After a fall", Boing, true);
            t3("Bouncy boots", "Bounce off landings", BouncyBoots, true);
            t3("Rainbow hose", "Your spray only", RainbowHose, true);
            t3("Night vision", "Everything green", NightVision, true);
            end();
            SliderCard(new Rect(0, y, w, 84), "Flame size (only you see it)", FlameSize, 25, 400, FlameSize.Value + "%", 5);
            y += 98;

            Section(w, ref y, "Camera");
            t3("Upside down", "Australia mode", UpsideDown, true);
            t3("Wobbly camera", "Had a few", DrunkCam, true);
            col = 0;
            if (ActionCard(new Rect(2 * (c3 + 12), y - 0, c3, 56 + 0), "Barrel roll", "", C("7a4ab8"), true)) BarrelRoll();
            y += 74;

            Section(w, ref y, host ? "Physics chaos" : "Physics chaos (host only)");
            t3("Zero-g objects", "Loose stuff floats", ZeroG, host);
            t3("Rubber world", "Everything bounces", RubberWorld, host);
            t3("Ice rink", "No friction", IceRink, host);
            t3("Junk magnet", "Stuff flies to you", JunkMagnet, host);
            t3("Force push", PushKey.Value + " blasts stuff away", ForcePush, host);
            t3("Earthquake", "Rattle rattle", Earthquake, host);
            t3("Sideways gravity", "Down is that way", SidewaysGravity, host);
            end();

            Section(w, ref y, host ? "Clients" : "Clients (host only)");
            t3("Spinning clients", "Round and round", SpinningClients, host);
            t3("Helium clients", "Ragdolls float up", HeliumClients, host);
            t3("Duckling clients", "Follow you in a line", Ducklings, host);
            end();
            return y;
        }

        // ================================================================== drawing: on screen
        private void DrawHudFun(float W, float H)
        {
            if (capturing) return;
            var p = Local;
            var green = C("9fe0b0");
            float ly = 8;
            if (SpeedrunTimer.Value && runStart >= 0f)
            {
                float t = (runEnd >= 0f ? runEnd : Time.time) - runStart;
                Fill(new Rect(8, ly, 200, 40), new Color(0, 0, 0, 0.55f), 8);
                Text(new Rect(18, ly, 180, 40), Clock(t), 26, runEnd >= 0f ? new Color(1f, 0.85f, 0.3f) : Color.white, true);
                ly += 44;
                foreach (var s in splits.Skip(Math.Max(0, splits.Count - 4)))
                {
                    Fill(new Rect(8, ly, 200, 22), new Color(0, 0, 0, 0.45f), 5);
                    Text(new Rect(16, ly, 186, 22), s, 12, green);
                    ly += 25;
                }
                ly += 6;
            }
            if (LiveStats.Value)
            {
                string[] rows =
                {
                    "Distance  " + statDistance.ToString("0") + " m", "Jumps  " + statJumps, "Best airtime  " + statBestAir.ToString("0.0") + " s",
                    "Top speed  " + statTopSpeed.ToString("0.0") + " m/s", "Rescues  " + statRescues,
                };
                Fill(new Rect(8, ly, 200, 12 + rows.Length * 20), new Color(0, 0, 0, 0.55f), 8);
                for (int i = 0; i < rows.Length; i++) Text(new Rect(18, ly + 6 + i * 20, 184, 20), rows[i], 13, green);
                ly += 18 + rows.Length * 20;
            }
            // meters
            float my = H - 140;
            if (Jetpack.Value && IsHost && fuel < 0.999f) { Meter(W / 2 - 110, my, 220, "FUEL", fuel, Orange); my -= 30; }
            if (BulletTime.Value && bulletMeter < 0.999f) { Meter(W / 2 - 110, my, 220, "BULLET TIME", bulletMeter, C("5ab0ff")); my -= 30; }
            // speech bubbles
            if (p != null && p.PlayerCamera != null && !open)
            {
                float s = Mathf.Max(0.5f, Screen.height / 900f);
                foreach (var kv in bubbles.ToList())
                {
                    if (kv.Key == null || Time.time > kv.Value.Value) { bubbles.Remove(kv.Key); continue; }
                    var at = (kv.Key.mainRigidbody != null ? kv.Key.mainRigidbody.position : kv.Key.transform.position) + Vector3.up * 1.6f;
                    var sp = p.PlayerCamera.WorldToScreenPoint(at);
                    if (sp.z <= 0f || sp.z > 30f) continue;
                    string line = kv.Value.Key;
                    float bw = Mathf.Min(320, line.Length * 7.4f + 24);
                    var r = new Rect(sp.x / s - bw / 2, (Screen.height - sp.y) / s - 40, bw, 34);
                    Fill(r, new Color(1, 1, 1, 0.92f), 12);
                    Fill(new Rect(r.center.x - 5, r.yMax - 2, 10, 8), new Color(1, 1, 1, 0.92f), 2);
                    Text(r, line, 13, new Color(0.1f, 0.1f, 0.15f), false, TextAnchor.MiddleCenter);
                }
            }
            // announcer
            float age = Time.unscaledTime - shoutAt;
            if (Announcer.Value && shout != null && age < 1.6f)
            {
                float pop = age < 0.15f ? Mathf.Lerp(0.4f, 1.15f, age / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((age - 0.15f) / 0.2f));
                var c = shoutColor; c.a = Mathf.Clamp01((1.6f - age) * 3f);
                var m = GUI.matrix;
                GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), new Vector2(W / 2, H * 0.3f));
                var sh = new Color(0, 0, 0, c.a * 0.7f);
                Text(new Rect(W / 2 - 400 + 3, H * 0.3f - 40 + 3, 800, 80), shout, 60, sh, true, TextAnchor.MiddleCenter);
                Text(new Rect(W / 2 - 400, H * 0.3f - 40, 800, 80), shout, 60, c, true, TextAnchor.MiddleCenter);
                GUI.matrix = m;
            }
        }

        private void Meter(float x, float y, float w, string label, float v, Color c)
        {
            Fill(new Rect(x, y, w, 24), new Color(0, 0, 0, 0.55f), 8);
            Fill(new Rect(x + 3, y + 3, Mathf.Max(6f, (w - 6) * v), 18), c, 6);
            Text(new Rect(x, y, w, 24), label, 12, Color.white, false, TextAnchor.MiddleCenter);
        }

        private void DrawFunOverlays()
        {
            var p = Local; if (p == null) return;
            if (Breadcrumbs.Value && crumbs.Count > 1)
                for (int i = 1; i < crumbs.Count; i++)
                    Seg(crumbs[i - 1], crumbs[i], Color.HSVToRGB(Mathf.Repeat(i / 60f, 1f), 0.7f, 1f));
            if (grappling)
            {
                var from = p.transform.position + Vector3.up * 1.1f + p.transform.right * 0.3f;
                Seg(from, grapplePoint, Color.white);
                Cross(grapplePoint, 0.3f, Orange);
            }
        }
    }

    // The camera callbacks are static; hook them once.
    internal static class FunCamera
    {
        private static bool hooked;
        internal static void Hook(Camera.CameraCallback pre, Camera.CameraCallback post)
        {
            if (hooked) return;
            hooked = true;
            Camera.onPreCull += pre;
            Camera.onPostRender += post;
        }
    }
}
