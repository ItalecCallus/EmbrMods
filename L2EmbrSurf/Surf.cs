using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace L2EmbrSurf
{
    // Surf, as in Counter-Strike surf maps: Source-engine style air movement in Embr.
    //
    // Physics (Surf movement): while you are in the air or on a slope too steep to stand on (normal.y
    // below 0.7, steeper than ~45 degrees), the game's own movement code is skipped and replaced by
    // Source's air move: wish direction from WASD and your view's yaw, air acceleration capped to a
    // small wish speed (so turning the mouse with A or D held curves you and gains speed), no
    // friction, and velocity clipped along the ramp face so gravity slides you along it. No speed
    // cap by default (MaxVelocity 0); continuous collision while surfing so high speed can't tunnel
    // through a ramp. On flat
    // ground Embr's own movement runs as normal. Always on in surf maps; a menu switch turns it on
    // anywhere. Only your own character is affected, so it works in anyone's lobby.
    //
    // Course (surf maps): a scene with a root object "SurfCourse" holding "Stage1".."StageN". Each
    // stage's transform is its spawn point; its children are markers without colliders, read from
    // position and scale: "Start" (start zone), "End" (finish zone, teleports to the next stage) and
    // "Floor" (falling below its height sends you back to the stage start). The plugin adds a stage
    // timer, splits, personal best, a speed readout, restart keys and a launch pad at the spawn.
    internal static class Surf
    {
        internal static ConfigEntry<bool> Anywhere;
        internal static ConfigEntry<int> AirAccel, MaxSpeed, Gravity;
        internal static ConfigEntry<bool> EndJob;
        internal static ConfigEntry<KeyCode> RestartKey, StageKey;
        private static ConfigEntry<string> bests;

        internal static void Init(ConfigFile cfg)
        {
            Anywhere = cfg.Bind("Surf", "SurfMovementEverywhere", false, "Use surf movement on every map, not only surf maps.");
            AirAccel = cfg.Bind("Surf", "AirAccelerate", 150, "Air acceleration, like sv_airaccelerate (CS surf servers use 150-800; 12 is normal CS).");
            // new key: the old MaxSpeed (60) is left behind in existing configs so the default is no cap
            MaxSpeed = cfg.Bind("Surf", "MaxVelocity", 0, "Speed limit while surfing, metres per second, like sv_maxvelocity. 0 = no limit (default).");
            Gravity = cfg.Bind("Surf", "SurfGravity", 100, "Gravity while surfing, percent of the game's (CS uses about 15 m/s2; raise it for a heavier, faster feel).");
            EndJob = cfg.Bind("Surf", "EndJobOnFinish", true, "On surf maps, the job is won when the host finishes the course.");
            RestartKey = cfg.Bind("Surf", "RestartCourseKey", KeyCode.F7, "Back to the start of the surf course; resets the timer.");
            StageKey = cfg.Bind("Surf", "RestartStageKey", KeyCode.F8, "Back to the start of the current stage.");
            bests = cfg.Bind("Surf", "PersonalBests", "", "Best course times, map=seconds, comma separated (written by the plugin).");
            SceneManager.sceneLoaded += (s, m) => OnScene();
        }

        // ================================================================== physics
        internal static bool Active { get { return Course != null || (Anywhere.Value && !MovementBlocked()); } }

        // never in the lobby: surf movement there would fight the tablet and the truck
        private static bool MovementBlocked() { return LevelLoadCallbackManager.InLobby; }
        internal static bool Surfing { get; private set; }
        private static PhysicMaterial slick;
        private static readonly Dictionary<int, PhysicMaterial> capsuleMat = new Dictionary<int, PhysicMaterial>();

        private const float WishSpeed = 8f;           // full wish speed, m/s (Source 250 u/s scaled to Embr)
        private const float AirCap = 0.96f;           // Source caps air wish speed at 30 of 250 u/s
        private const float StandNormal = 0.7f;       // Source: steeper than this is a surf ramp

        // called from the RigidbodyFirstPersonController.FixedUpdate prefix; true = handled, skip the game's
        internal static bool DoSurf(RigidbodyFirstPersonController rfpc)
        {
            var p = EmbrPlayer.LocalEmbrPlayer;
            if (p == null || rfpc != p.movementController || !Active || rfpc.ladder != null) { Release(p); return false; }
            var rb = p.rigidbody; var cap = rfpc.Capsule;
            if (rb == null || cap == null || rb.isKinematic || !rb.useGravity) { Release(p); return false; }   // no gravity: flying

            // what is under us?
            Vector3 centre = cap.transform.TransformPoint(cap.center);
            float scale = cap.transform.lossyScale.y;
            float r = cap.radius * scale * 0.92f, down = Mathf.Max(0.05f, cap.height * scale * 0.5f - cap.radius * scale) + 0.18f;
            RaycastHit best = default(RaycastHit); bool hit = false;
            foreach (var h in Physics.SphereCastAll(centre, r, Vector3.down, down, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.attachedRigidbody == rb || h.collider.GetComponentInParent<EmbrPlayer>() != null) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;          // started inside: ignore
                if (!hit || h.normal.y > best.normal.y) { best = h; hit = true; }
            }
            bool stand = hit && best.normal.y >= StandNormal;
            if (stand) { Release(p); return false; }   // flat ground: the game's movement

            // take over
            if (!Surfing)
            {
                Surfing = true;
                Traverse.Create(rfpc).Property("Grounded").SetValue(false);
                if (!capsuleMat.ContainsKey(cap.GetInstanceID())) capsuleMat[cap.GetInstanceID()] = cap.sharedMaterial;
                cap.sharedMaterial = Slick();
                oldCcd = rb.collisionDetectionMode;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }
            rb.drag = 0f;
            float dt = Time.fixedDeltaTime;
            var v = rb.velocity;

            // wish direction from WASD and the view's yaw (menu open: none)
            // wish direction from the game's own move input (keyboard or controller, whatever is bound)
            // and the view's yaw; nothing while the mod menu is open
            Vector3 wish = Vector3.zero;
            var cam = p.PlayerCamera != null ? p.PlayerCamera.transform : p.transform;
            Vector3 fwd = cam.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.001f ? fwd.normalized : p.transform.forward;
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            if (!SurfUi.InputBlocked && !rfpc.MovementLocked)
            {
                Vector2 move = MoveInput(rfpc);
                wish = fwd * move.y + right * move.x;
            }
            if (Gravity.Value != 100) rb.AddForce(Physics.gravity * (Gravity.Value / 100f - 1f), ForceMode.Acceleration);
            if (wish.sqrMagnitude > 0.001f)
            {
                wish.Normalize();
                // Source AirAccelerate: only the speed along wish below the cap can be added
                float current = Vector3.Dot(v, wish);
                float add = AirCap - current;
                if (add > 0f) v += wish * Mathf.Min(add, AirAccel.Value * WishSpeed * dt);
            }
            // on a ramp face: no speed into the surface, so gravity slides you along it
            if (hit)
            {
                float into = Vector3.Dot(v, best.normal);
                if (into < 0f) v -= best.normal * into;
            }
            if (MaxSpeed.Value > 0 && v.magnitude > MaxSpeed.Value) v = v.normalized * MaxSpeed.Value;
            rb.velocity = v;
            return true;
        }

        private static Vector2 MoveInput(RigidbodyFirstPersonController rfpc)
        {
            try
            {
                var ctrl = rfpc.controller;
                if (ctrl != null) return Vector2.ClampMagnitude(new Vector2(ctrl.GetAxisRaw("MovementX"), ctrl.GetAxisRaw("MovementY")), 1f);
            }
            catch { }
            float x = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float y = (Input.GetKey(KeyCode.W) ? 1f : 0f) - (Input.GetKey(KeyCode.S) ? 1f : 0f);
            return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
        }

        private static void Release(EmbrPlayer p)
        {
            if (!Surfing) return;
            Surfing = false;
            var cap = p != null && p.movementController != null ? p.movementController.Capsule : null;
            PhysicMaterial m;
            if (cap != null && capsuleMat.TryGetValue(cap.GetInstanceID(), out m)) { cap.sharedMaterial = m; capsuleMat.Remove(cap.GetInstanceID()); }
            if (p != null && p.rigidbody != null) p.rigidbody.collisionDetectionMode = oldCcd;
        }
        private static CollisionDetectionMode oldCcd = CollisionDetectionMode.Discrete;

        private static PhysicMaterial Slick()
        {
            if (slick == null)
                slick = new PhysicMaterial("SurfSlick") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicMaterialCombine.Minimum, bounciness = 0f, bounceCombine = PhysicMaterialCombine.Minimum };
            return slick;
        }

        // ================================================================== course
        internal class Stage { public Transform spawn; public Bounds start, end; public float floor; }
        internal static List<Stage> Course;
        internal static string MapName;
        private static int stage;                     // index into Course
        private static bool inCourse, running, placed;
        private static float t0, stageT0, finishTime = -1f;
        private static readonly List<string> splits = new List<string>();
        private static Vector3 spawn; private static bool haveSpawn;
        private static GameObject pad;
        private static float lastReset, firstSeen = -1f, nextDouse;

        private static void OnScene()
        {
            Surfing = false; capsuleMat.Clear();
            Course = null; inCourse = false; running = false; placed = false; haveSpawn = false; firstSeen = -1f; finishTime = -1f; splits.Clear(); pad = null;
            var root = GameObject.Find("SurfCourse");
            if (root == null) return;
            var list = new List<Stage>();
            for (int i = 1; i <= 32; i++)
            {
                var s = root.transform.Find("Stage" + i);
                if (s == null) break;
                var st = new Stage { spawn = s };
                var a = s.Find("Start"); var b = s.Find("End"); var f = s.Find("Floor");
                if (a != null) st.start = new Bounds(a.position, a.lossyScale);
                if (b != null) st.end = new Bounds(b.position, b.lossyScale);
                st.floor = f != null ? f.position.y : s.position.y - 60f;
                list.Add(st);
            }
            if (list.Count == 0) return;
            Course = list;
            MapName = SceneManager.GetActiveScene().name;
            FixLighting();
            SurfPlugin.Log.LogInfo("Surf: course with " + list.Count + " stages in " + MapName + ".");
        }

        // Surf map bundles built before 1.0.2 turned every directional light of the old level into a copy
        // of the sun (6 on Skyline, 4 on Summit, all at the same angle), which blew out the ramps. Keep
        // one sun at a normal strength, switch the rest off and calm the ambient light a little.
        private static void FixLighting()
        {
            var scene = SceneManager.GetActiveScene();
            Light sun = RenderSettings.sun; int off = 0;
            foreach (var l in Resources.FindObjectsOfTypeAll<Light>())
            {
                if (l == null || l.type != LightType.Directional || l.gameObject.scene != scene) continue;
                if (sun == null || sun.gameObject.scene != scene) sun = l;
                if (l == sun) continue;
                if (l.enabled) { l.enabled = false; off++; }
            }
            if (sun != null) { sun.enabled = true; sun.intensity = Mathf.Min(sun.intensity, 1f); }
            float lum = RenderSettings.ambientEquatorColor.maxColorComponent;
            if (lum > 0.6f)
            {
                float k = 0.6f / lum;
                RenderSettings.ambientSkyColor *= k; RenderSettings.ambientEquatorColor *= k; RenderSettings.ambientGroundColor *= k;
            }
            if (off > 0) SurfPlugin.Log.LogInfo("Surf: lighting fixed, " + off + " extra suns switched off.");
        }

        // every frame, from the menu's Update
        internal static void Update(bool menuOpen)
        {
            var p = EmbrPlayer.LocalEmbrPlayer;
            if (Course == null || p == null) return;
            // wait until the game has put us at the spawn and the job has started
            if (firstSeen < 0f) firstSeen = Time.time;
            if (!placed)
            {
                if (Time.time - firstSeen < 3f) return;
                spawn = p.transform.position; haveSpawn = true;
                placed = true; MakePad(p); Restart(); return;
            }
            if (!menuOpen)
            {
                if (Input.GetKeyDown(RestartKey.Value)) Restart();
                if (Input.GetKeyDown(StageKey.Value) && inCourse) ToStage(stage, "Stage restart");
            }
            // no fire on surf maps (the host runs the fire)
            if (SurfUi.IsHost && Time.time >= nextDouse) { nextDouse = Time.time + 1f; Douse(); }
            Vector3 pos = p.transform.position;
            if (pad != null && !inCourse && (pos - pad.transform.position).sqrMagnitude < 2.2f) { Restart(); return; }
            if (!inCourse) return;
            var st = Course[stage];
            // timer starts when you leave the first start zone
            if (!running && stage == 0 && !st.start.Contains(pos) && st.start.size != Vector3.zero) { running = true; t0 = Time.time; stageT0 = t0; }
            if (pos.y < st.floor && Time.time - lastReset > 0.3f) { ToStage(stage, null); return; }
            if (st.end.size != Vector3.zero && st.end.Contains(pos))
            {
                if (!running) { running = true; t0 = Time.time; stageT0 = t0; }
                splits.Add("Stage " + (stage + 1) + "   " + Clock(Time.time - stageT0));
                if (stage + 1 < Course.Count) { stage++; stageT0 = Time.time; ToStage(stage, "Stage " + (stage + 1)); }
                else Finish(p);
            }
        }

        internal static void Restart()
        {
            if (Course == null) return;
            stage = 0; running = false; inCourse = true; finishTime = -1f; splits.Clear();
            ToStage(0, "Surf! Leave the platform to start the clock.");
        }

        internal static void RestartStage() { if (Course != null && inCourse) ToStage(stage, "Stage restart"); }

        private static void ToStage(int i, string note)
        {
            var p = EmbrPlayer.LocalEmbrPlayer; if (p == null) return;
            var s = Course[i].spawn;
            Put(p, s.position, s.eulerAngles.y);
            lastReset = Time.time;
            if (note != null) SurfUi.Toast(note);
        }

        private static void Put(EmbrPlayer p, Vector3 at, float yaw)
        {
            p.transform.position = at;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            p.transform.rotation = rot;
            if (p.rigidbody != null) { p.rigidbody.position = at; p.rigidbody.velocity = Vector3.zero; }
            var mc = p.movementController;
            if (mc != null && mc.mouseLook != null) Traverse.Create(mc.mouseLook).Field("m_CharacterTargetRot").SetValue(rot);
        }

        private static void Finish(EmbrPlayer p)
        {
            finishTime = Time.time - t0;
            inCourse = false; running = false;
            float pb = Best();
            bool record = pb <= 0f || finishTime < pb;
            if (record) SetBest(finishTime);
            bool win = EndJob.Value && SurfUi.IsHost && Mission.Instance != null;
            SurfUi.Toast((record ? "NEW PERSONAL BEST! " : "Finished! ") + Clock(finishTime) + (win ? "" : "   Step on the pad to go again."));
            Put(p, spawn, p.transform.eulerAngles.y);
            if (win && SurfUi.I != null) SurfUi.I.StartCoroutine(Win());
        }

        // the game's own victory path (FireGameplayManager checks Mission.CheatVictory every update)
        private static System.Collections.IEnumerator Win()
        {
            yield return new WaitForSeconds(4f);
            if (Course != null && Mission.Instance != null) Mission.Instance.CheatVictory = true;
        }

        private static void Douse()
        {
            var g = Object.FindObjectOfType<FireGridManager>();
            if (g == null || g.fireCells == null) return;
            foreach (var c in g.fireCells)
                if (c.onFire || c.temperature > 0f || c.smoke > 0f) { c.onFire = false; c.temperature = 0f; c.smoke = 0f; }
        }

        internal static string Description(string scene)
        {
            var track = SurfMusic.TrackFor(scene);
            string music = track != null ? "CUSTOM MUSIC: " + track.Title + "\n" : "";
            return music + BaseDescription(scene);
        }

        private static string BaseDescription(string scene)
        {
            switch (scene)
            {
                case "SurfFirstAve": return "Tier 1 surf over First Ave. Five wide, forgiving stages: slide the steep ramps, hold A or D and turn to steer. No fire, no clients: just you and the ramps.";
                case "SurfCanyon": return "Tier 2 surf. Six stages with narrower ramps, bigger drops, a hook and a spiral. Air strafe to make the gaps.";
                case "SurfSummit": return "Tier 3 surf. Six tight stages: narrow ramps, long leaps, a corkscrew. Keep your speed or start again.";
                default: return "A surf course. Slide the steep ramps, air strafe between them, beat your best time.";
            }
        }

        private static float Best()
        {
            foreach (var kv in (bests.Value ?? "").Split(','))
            {
                var parts = kv.Split('=');
                float f;
                if (parts.Length == 2 && parts[0] == MapName && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out f)) return f;
            }
            return 0f;
        }

        private static void SetBest(float t)
        {
            var list = (bests.Value ?? "").Split(',').Where(s => s.Length > 0 && !s.StartsWith(MapName + "=")).ToList();
            list.Add(MapName + "=" + t.ToString("0.00", CultureInfo.InvariantCulture));
            bests.Value = string.Join(",", list.ToArray());
        }

        internal static string Clock(float t)
        {
            int m = (int)(t / 60f);
            return m + ":" + (t - m * 60f).ToString("00.00", CultureInfo.InvariantCulture);
        }

        // a glowing pad a few metres in front of the spawn: step on it to surf again
        private static void MakePad(EmbrPlayer p)
        {
            var fwd = p.transform.forward; fwd.y = 0; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;
            Vector3 at = spawn + fwd * 4f;
            RaycastHit h;
            if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out h, 6f, ~0, QueryTriggerInteraction.Ignore) && h.collider.GetComponentInParent<EmbrPlayer>() == null) at = h.point;
            pad = new GameObject("SurfLaunchPad");
            pad.transform.position = at + Vector3.up * 0.05f;
            pad.AddComponent<MeshFilter>().sharedMesh = EmbrCustomMaps.MeshKit.Cylinder(1.1f, 0.1f, 32);
            var sh = Shader.Find("Standard");
            var m = new Material(sh) { color = new Color(0.2f, 0.8f, 1f) };
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.2f, 0.8f, 1f) * 2f);
            pad.AddComponent<MeshRenderer>().sharedMaterial = m;
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(pad.transform, false); l.transform.localPosition = Vector3.up; l.color = new Color(0.3f, 0.85f, 1f); l.range = 6f; l.intensity = 2f;
        }

        // ================================================================== HUD
        internal static void DrawHud(SurfUi m, float W, float H)
        {
            var p = EmbrPlayer.LocalEmbrPlayer;
            if (p == null || (!Active)) return;
            // speed, bottom centre, like surf servers
            if (p.rigidbody != null && (Course != null || Surfing))
            {
                var v = p.rigidbody.velocity; v.y = 0;
                float ms = v.magnitude;
                m.HudText(new Rect(W / 2 - 150, H - 96, 300, 40), Mathf.RoundToInt(ms / 0.01905f) + " u/s", 30, Surfing ? new Color(0.45f, 0.9f, 1f) : Color.white);
                m.HudText(new Rect(W / 2 - 150, H - 64, 300, 22), ms.ToString("0.0") + " m/s", 14, new Color(0.8f, 0.85f, 0.95f));
            }
            if (Course == null) return;
            float pb = Best();
            string time = running ? Clock(Time.time - t0) : finishTime >= 0f ? Clock(finishTime) : "0:00.00";
            string line = inCourse ? "STAGE " + (stage + 1) + " / " + Course.Count : finishTime >= 0f ? "FINISHED" : "LAUNCH PAD TO SURF";
            m.HudPanel(new Rect(W / 2 - 170, 10, 340, 74));
            m.HudText(new Rect(W / 2 - 170, 12, 340, 24), line, 15, new Color(0.55f, 0.9f, 1f));
            m.HudText(new Rect(W / 2 - 170, 32, 340, 34), time, 28, finishTime >= 0f && !inCourse ? new Color(1f, 0.85f, 0.3f) : Color.white);
            m.HudText(new Rect(W / 2 - 170, 62, 340, 18), (pb > 0f ? "PB " + Clock(pb) : "No PB yet") + "   ·   " + RestartKey.Value + " restart   " + StageKey.Value + " stage", 11, new Color(0.75f, 0.8f, 0.9f));
            float y = 90;
            foreach (var s in splits.Skip(System.Math.Max(0, splits.Count - 5)))
            {
                m.HudText(new Rect(W / 2 - 170, y, 340, 18), s, 12, new Color(0.62f, 0.88f, 0.69f));
                y += 18;
            }
        }
    }

    [HarmonyPatch(typeof(RigidbodyFirstPersonController), "FixedUpdate")]
    internal static class SurfMovePatch
    {
        private static bool Prefix(RigidbodyFirstPersonController __instance) { return !Surf.DoSurf(__instance); }
    }

    // Surf maps have no fire: heat never moves between cells.
    [HarmonyPatch(typeof(FireGridManager), "UpdateHeat")]
    internal static class SurfNoFirePatch
    {
        private static bool Prefix() { return Surf.Course == null; }
    }

    // Surf maps: falls and hard landings are part of the game, so no fall damage on them.
    [HarmonyPatch(typeof(HeldEquipmentController), "GetPassiveModMultiplier")]
    internal static class SurfFallPatch
    {
        private static void Postfix(HeldEquipmentController __instance, PassiveEquipmentFunction function, ref float __result)
        {
            if (function == PassiveEquipmentFunction.REDUCEDAMAGEFALL && Surf.Course != null && __instance.player != null && __instance.player == EmbrPlayer.LocalEmbrPlayer) __result = 0f;
        }
    }
}
