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
    // Physics (Surf movement): a port of Source's CGameMovement (see the physics section): in the air
    // and on slopes too steep to stand on (normal.y below 0.7) Source's AirMove replaces Embr's movement,
    // at CS:S's 66 ticks, sv_airaccelerate, sv_gravity and no speed cap; on surf maps Source's ground
    // movement (friction, accelerate, CS jump, auto bunnyhop) runs too. Always on in surf maps; a menu
    // switch turns it on anywhere (flat ground there stays Embr's). Only your own character is
    // affected, so it works in anyone's lobby.
    //
    // Course (surf maps): a scene with a root object "SurfCourse" holding "Stage1".."StageN". Each
    // stage's transform is its spawn point; its children are markers without colliders, read from
    // position and scale: "Start" (start zone), "End" (finish zone, teleports to the next stage) and
    // "Floor" (falling below its height sends you back to the stage start). The plugin adds a stage
    // timer, splits, personal best, a speed readout, restart keys and a launch pad at the spawn.
    internal static class Surf
    {
        internal static ConfigEntry<bool> Anywhere;
        internal static ConfigEntry<int> AirAccel, MaxSpeed, Gravity, Tickrate;
        internal static ConfigEntry<bool> EndJob, AutoBhop, SourceGround;
        internal static ConfigEntry<KeyCode> RestartKey, StageKey;
        private static ConfigEntry<string> bests;

        internal static void Init(ConfigFile cfg)
        {
            Anywhere = cfg.Bind("Surf", "SurfMovementEverywhere", false, "Use surf movement on every map, not only surf maps.");
            AirAccel = cfg.Bind("Surf", "AirAccelerate", 150, "Air acceleration, like sv_airaccelerate (CS surf servers use 150-800; 12 is normal CS).");
            // new key: the old MaxSpeed (60) is left behind in existing configs so the default is no cap
            MaxSpeed = cfg.Bind("Surf", "MaxVelocity", 0, "Speed limit while surfing, metres per second, like sv_maxvelocity. 0 = no limit (default).");
            // new key: the old SurfGravity (percent of Embr's) is left behind in existing configs
            Gravity = cfg.Bind("Surf", "Gravity", 800, "sv_gravity in Hammer units/s2 while surf movement runs (CS:S 800; 1 unit = player height / 72).");
            Tickrate = cfg.Bind("Surf", "Tickrate", 66, "Source ticks per second the movement runs at (CS:S 66; many surf servers 100). Air strafing gains per tick.");
            AutoBhop = cfg.Bind("Surf", "AutoBunnyhop", true, "Holding jump re-jumps on landing with no ground friction (surf maps).");
            SourceGround = cfg.Bind("Surf", "SourceGroundMovement", true, "On surf maps, walking and jumping use CS:S ground movement too (friction 4, accelerate 5, 57 unit jump).");
            EndJob = cfg.Bind("Surf", "EndJobOnFinish", true, "On surf maps, the job is won when the host finishes the course.");
            RestartKey = cfg.Bind("Surf", "RestartCourseKey", KeyCode.F7, "Back to the start of the surf course; resets the timer.");
            StageKey = cfg.Bind("Surf", "RestartStageKey", KeyCode.F8, "Back to the start of the current stage.");
            bests = cfg.Bind("Surf", "PersonalBests", "", "Best course times, map=seconds, comma separated (written by the plugin).");
            SceneManager.sceneLoaded += (s, m) => OnScene();
        }

        // ================================================================== physics
        // A port of Source's CGameMovement (Source SDK 2013, game/shared/gamemovement.cpp), the movement
        // CS:S runs. The maths is done in Hammer units and converted at the edges: 1 unit = the player's
        // standing capsule height / 72 (the CS:S standing hull), so Embr's player is a CS player's size.
        //   Ticks          runs at Tickrate (66, CS:S default) by sub-stepping each Unity physics step,
        //                  with the view's yaw interpolated across the sub-ticks. Air strafing gains a
        //                  little every tick, so the tick rate matters as much as sv_airaccelerate.
        //   Categorize     on ground only when moving up slower than 140 u/s (NON_JUMP_VELOCITY) and
        //                  within 2 units of a plane with normal.y >= 0.7; anything steeper is air, so
        //                  a surf ramp is always air.
        //   AirMove        wish velocity from fmove/smove 450 scaled to sv_maxspeed (250); AirAccelerate
        //                  caps the speed along the wish direction at 30 u/s and adds at most
        //                  sv_airaccelerate * wishspeed * tick.
        //   TryPlayerMove  velocity clipped (ClipVelocity, overbounce 1) on every touched plane, with the
        //                  two-plane crease rule. A rampbug guard gives back speed lost on a ramp seam
        //                  when nothing real is in the way.
        //   Gravity        sv_gravity (800 u/s2) applied here, Unity's gravity cancelled while this runs.
        //   Ground         on surf maps Source's ground movement replaces Embr's: Friction (sv_friction 4,
        //                  sv_stopspeed 75), Accelerate (sv_accelerate 5), the CS:S jump (sqrt(2*800*57)
        //                  u/s, 57 unit jump) and auto bunnyhop when on (no friction on the jump tick, no
        //                  1.1x speed clamp, as surf servers run). Elsewhere flat ground is Embr's own.
        internal static bool Active { get { return Course != null || (Anywhere.Value && !MovementBlocked()); } }

        // never in the lobby: surf movement there would fight the tablet and the truck
        private static bool MovementBlocked() { return LevelLoadCallbackManager.InLobby; }
        internal static bool Surfing { get; private set; }      // our movement is running this tick
        internal static bool Airborne { get; private set; }     // ...and we are in the air or on a ramp
        internal static float Unit = 0.025f;                    // metres per Hammer unit (set from the player)
        private static PhysicMaterial slick;
        private static readonly Dictionary<int, PhysicMaterial> capsuleMat = new Dictionary<int, PhysicMaterial>();

        private const float StandNormal = 0.7f;        // sv_standable_normal
        private const float NonJumpVelocity = 140f;    // u/s up: never on ground
        private const float AirSpeedCap = 30f;         // u/s, CGameMovement::GetAirSpeedCap
        private const float MoveSpeed = 450f;          // cl_forwardspeed / cl_sidespeed
        private const float RunSpeed = 250f;           // sv_maxspeed with the knife out
        private const float GroundAccel = 5f;          // CS:S sv_accelerate
        private const float GroundFriction = 4f;       // sv_friction
        private const float StopSpeed = 75f;           // CS:S sv_stopspeed
        private const float JumpHeight = 57f;          // CS:S jump: v = sqrt(2 * gravity * 57)
        private const float GroundGap = 2f;            // units, CategorizePosition's trace
        private const float PlayerHull = 72f;          // CS:S standing hull height, units

        private static float tickAcc, lastYaw;
        private static bool jumpHeldBefore, lastRamp;
        private static Vector3 lastSet, lastRampNormal;
        private static CollisionDetectionMode oldCcd = CollisionDetectionMode.Discrete;
        private static readonly List<Vector3> planes = new List<Vector3>();

        // called from the RigidbodyFirstPersonController.FixedUpdate prefix; true = handled, skip the game's
        internal static bool DoSurf(RigidbodyFirstPersonController rfpc)
        {
            var p = EmbrPlayer.LocalEmbrPlayer;
            if (p == null || rfpc != p.movementController || !Active || rfpc.ladder != null) { Release(p); return false; }
            var rb = p.rigidbody; var cap = rfpc.Capsule;
            if (rb == null || cap == null || rb.isKinematic || !rb.useGravity) { Release(p); return false; }   // no gravity: flying
            bool sourceGround = Course != null && SourceGround.Value;

            // unit scale from the standing capsule (not the crouched one)
            float scale = cap.transform.lossyScale.y;
            float standH = rfpc.DefaultCapsuleHeight > 0.1f ? rfpc.DefaultCapsuleHeight : cap.height;
            Unit = Mathf.Clamp(standH * scale / PlayerHull, 0.01f, 0.06f);

            // CategorizePosition: what is under and beside us?
            Vector3 centre = cap.transform.TransformPoint(cap.center);
            float rFull = cap.radius * scale, r = rFull * 0.92f;
            float halfH = Mathf.Max(rFull, cap.height * scale * 0.5f);
            float reach = (halfH - rFull) + 0.25f;
            planes.Clear();
            RaycastHit best = default(RaycastHit); bool hit = false; float bestGap = 99f;
            foreach (var h in Physics.SphereCastAll(centre, r, Vector3.down, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.attachedRigidbody == rb || h.collider.GetComponentInParent<EmbrPlayer>() != null) continue;
                if (h.distance <= 0f && h.point == Vector3.zero) continue;          // started inside: ignore
                if (h.normal.y < -0.1f) continue;                                    // a ceiling, not under us
                float ny = Mathf.Max(0.05f, h.normal.y);
                float gap = h.distance - ((halfH - rFull) + (rFull - r) / ny);      // 0 when the capsule rests on it
                if (gap > 0.06f) continue;                                           // not touching
                if (!planes.Any(n => Vector3.Dot(n, h.normal) > 0.999f)) planes.Add(h.normal);
                if (!hit || h.normal.y > best.normal.y) { best = h; hit = true; bestGap = gap; }
            }
            var v = rb.velocity;
            float g = Gravity.Value;
            bool ground = hit && best.normal.y >= StandNormal && bestGap <= GroundGap * Unit + 0.02f && v.y / Unit <= NonJumpVelocity;
            bool jumpHeld = JumpHeld(rfpc);
            bool jumpOk = !SurfUi.InputBlocked && !rfpc.MovementLocked && jumpHeld && (AutoBhop.Value || !jumpHeldBefore);
            jumpHeldBefore = jumpHeld;

            // flat ground off surf maps: the game's own movement
            if (ground && !sourceGround) { Release(p); return false; }

            bool wasOurs = Surfing, wasAir = Airborne;
            if (!Surfing)
            {
                Surfing = true;
                if (!capsuleMat.ContainsKey(cap.GetInstanceID())) capsuleMat[cap.GetInstanceID()] = cap.sharedMaterial;
                cap.sharedMaterial = Slick();
                oldCcd = rb.collisionDetectionMode;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                tickAcc = 0f; lastRamp = false;
                // the game just jumped us off its ground: give the jump CS's height under CS gravity
                if (!ground && rfpc.Jumping && v.y > 0.5f) v.y = Mathf.Sqrt(2f * g * JumpHeight) * Unit;
            }
            rb.drag = 0f;

            // rampbug guard: last tick we were sliding a ramp and set a velocity along it; if the physics
            // step took a big bite out of it while we are still on the same ramp and nothing is ahead, it
            // was a seam between ramp triangles, not a wall, so give the speed back
            Vector3 rampN = Vector3.zero; bool onRamp = false;
            foreach (var n in planes) if (n.y < StandNormal && n.y > 0.01f) { rampN = n; onRamp = true; break; }
            if (wasOurs && lastRamp && onRamp && !ground && Vector3.Dot(rampN, lastRampNormal) > 0.97f)
            {
                float want = lastSet.magnitude, got = v.magnitude;
                if (want - got > Mathf.Max(1f, want * 0.15f) && !Blocked(rb, centre, r, lastSet, rampN))
                    v = ClipVelocity(lastSet, rampN);
            }

            // view yaw, interpolated over the sub-ticks
            var cam = p.PlayerCamera != null ? p.PlayerCamera.transform : p.transform;
            Vector3 f = cam.forward;
            float yaw = (f.x * f.x + f.z * f.z) > 1e-6f ? Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg : p.transform.eulerAngles.y;
            if (!wasOurs) lastYaw = yaw;
            Vector2 move = (!SurfUi.InputBlocked && !rfpc.MovementLocked) ? MoveInput(rfpc) : Vector2.zero;

            // Source ticks inside this physics step
            float tick = 1f / Mathf.Clamp(Tickrate.Value, 20, 200);
            tickAcc += Time.fixedDeltaTime;
            int ticks = Mathf.Min(8, Mathf.FloorToInt(tickAcc / tick));
            tickAcc -= ticks * tick;

            Vector3 u = v / Unit;               // velocity in units/s
            bool jumped = false;
            for (int i = 0; i < ticks; i++)
            {
                float a = Mathf.LerpAngle(lastYaw, yaw, (i + 1f) / ticks) * Mathf.Deg2Rad;
                Vector3 fwd = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), right = new Vector3(fwd.z, 0f, -fwd.x);
                // CheckParameters: scale fmove/smove down to maxspeed
                float fm = move.y * MoveSpeed, sm = move.x * MoveSpeed, spd = Mathf.Sqrt(fm * fm + sm * sm);
                if (spd > RunSpeed) { fm *= RunSpeed / spd; sm *= RunSpeed / spd; }
                Vector3 wishvel = fwd * fm + right * sm;
                float wishspeed = Mathf.Min(wishvel.magnitude, RunSpeed);
                Vector3 wishdir = wishspeed > 0.001f ? wishvel.normalized : Vector3.zero;

                if (ground && jumpOk && !jumped)
                {
                    // CheckJumpButton: leave the ground, no friction this tick
                    ground = false; jumped = true;
                    u.y = Mathf.Sqrt(2f * g * JumpHeight);
                }
                if (ground)
                {
                    u.y = 0f;
                    Friction(ref u, tick);
                    Accelerate(ref u, wishdir, wishspeed, GroundAccel, tick);
                    u = ClipVelocity(u, best.normal);              // along the ground plane
                }
                else
                {
                    u.y -= g * tick;
                    if (wishspeed > 0.001f) AirAccelerate(ref u, wishdir, wishspeed, AirAccel.Value, tick);
                    if (!jumped) u = ClipPlanes(u, planes);
                }
            }
            if (ticks > 0) lastYaw = yaw;
            v = u * Unit;
            if (MaxSpeed.Value > 0 && v.magnitude > MaxSpeed.Value) v = v.normalized * MaxSpeed.Value;   // sv_maxvelocity

            // StayOnGround: snap down the small gap so walking down a gentle slope doesn't float
            if (ground && bestGap > 0.004f) rb.position += Vector3.down * Mathf.Min(bestGap, GroundGap * Unit);

            rb.velocity = v;
            rb.AddForce(-Physics.gravity, ForceMode.Acceleration);   // our gravity replaces Unity's
            lastSet = v; lastRamp = onRamp && !ground && !jumped; lastRampNormal = rampN;

            // tell the game (and its animations) where we are
            Airborne = !ground;
            try
            {
                var tr = Traverse.Create(rfpc);
                tr.Property("Grounded").SetValue(ground);
                tr.Property("Jumping").SetValue(jumped || (Airborne && rfpc.Jumping));
                if (p.animationController != null)
                {
                    if (jumped) p.animationController.Jump();
                    else if (wasOurs && wasAir && ground) p.animationController.Land();
                    else if (wasOurs && !wasAir && Airborne) p.animationController.Fall();
                }
            }
            catch { }
            return true;
        }

        // ---- Source maths (all in units and units/s)
        private static Vector3 ClipVelocity(Vector3 vin, Vector3 n)
        {
            float backoff = Vector3.Dot(vin, n);          // overbounce 1 (sv_bounce 0)
            Vector3 o = vin - n * backoff;
            float adjust = Vector3.Dot(o, n);             // make sure we aren't still moving through the plane
            if (adjust < 0f) o -= n * adjust;
            return o;
        }

        // TryPlayerMove's plane loop: clip against the planes we move into; two planes make a crease
        private static Vector3 ClipPlanes(Vector3 vin, List<Vector3> all)
        {
            var into = all.Where(n => Vector3.Dot(vin, n) < 0f).ToList();
            if (into.Count == 0) return vin;
            for (int i = 0; i < into.Count; i++)
            {
                Vector3 o = ClipVelocity(vin, into[i]);
                bool ok = true;
                for (int j = 0; j < into.Count && ok; j++) if (j != i && Vector3.Dot(o, into[j]) < 0f) ok = false;
                if (ok) return o;
            }
            if (into.Count == 2)
            {
                Vector3 dir = Vector3.Cross(into[0], into[1]).normalized;
                return dir * Vector3.Dot(dir, vin);
            }
            return Vector3.zero;                          // wedged in a corner, as in Source
        }

        private static void AirAccelerate(ref Vector3 vel, Vector3 wishdir, float wishspeed, float accel, float dt)
        {
            float wishspd = Mathf.Min(wishspeed, AirSpeedCap);
            float addspeed = wishspd - Vector3.Dot(vel, wishdir);
            if (addspeed <= 0f) return;
            float accelspeed = Mathf.Min(accel * wishspeed * dt, addspeed);   // surfaceFriction 1
            vel += wishdir * accelspeed;
        }

        private static void Accelerate(ref Vector3 vel, Vector3 wishdir, float wishspeed, float accel, float dt)
        {
            if (wishspeed <= 0f) return;
            float addspeed = wishspeed - Vector3.Dot(vel, wishdir);
            if (addspeed <= 0f) return;
            float accelspeed = Mathf.Min(accel * dt * wishspeed, addspeed);
            vel += wishdir * accelspeed;
        }

        private static void Friction(ref Vector3 vel, float dt)
        {
            float speed = vel.magnitude;
            if (speed < 0.1f) return;
            float control = speed < StopSpeed ? StopSpeed : speed;
            float newspeed = Mathf.Max(0f, speed - control * GroundFriction * dt);
            vel *= newspeed / speed;
        }

        // is something other than the ramp we're on in the way of this velocity?
        private static bool Blocked(Rigidbody rb, Vector3 centre, float r, Vector3 vel, Vector3 rampN)
        {
            float dist = vel.magnitude * Time.fixedDeltaTime * 2f + 0.1f;
            if (vel.sqrMagnitude < 0.01f) return false;
            foreach (var h in Physics.SphereCastAll(centre, r, vel.normalized, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider == null || h.collider.attachedRigidbody == rb || h.collider.GetComponentInParent<EmbrPlayer>() != null) continue;
                if (Vector3.Dot(h.normal, rampN) > 0.97f) continue;      // the ramp itself
                return true;
            }
            return false;
        }

        private static bool JumpHeld(RigidbodyFirstPersonController rfpc)
        {
            try { if (rfpc.controller != null) return rfpc.controller.GetButton("Jump"); } catch { }
            return Input.GetKey(KeyCode.Space);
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
            Surfing = false; Airborne = false;
            var cap = p != null && p.movementController != null ? p.movementController.Capsule : null;
            PhysicMaterial m;
            if (cap != null && capsuleMat.TryGetValue(cap.GetInstanceID(), out m)) { cap.sharedMaterial = m; capsuleMat.Remove(cap.GetInstanceID()); }
            if (p != null && p.rigidbody != null) p.rigidbody.collisionDetectionMode = oldCcd;
        }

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
                m.HudText(new Rect(W / 2 - 150, H - 96, 300, 40), Mathf.RoundToInt(ms / Unit) + " u/s", 30, Surfing ? new Color(0.45f, 0.9f, 1f) : Color.white);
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
