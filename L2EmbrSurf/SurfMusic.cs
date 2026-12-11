using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

namespace L2EmbrSurf
{
    // Custom music for surf maps. Tracks are .ogg files in BepInEx/plugins/L2EmbrSurf/music, assigned per
    // map in [Music] Tracks. They play through the game's own Music mixer group (the output of
    // MusicManager.musicPrefab), so the Music slider in Embr's settings, the mixer snapshots (menu, mission,
    // death, win) and muting all apply exactly as for Embr's music.
    //
    // How Embr plays level music (decompiled): AudioManager.LevelLoaded finds the level's LevelAmbSounds and
    // runs MusicManagerLeadIn, which calls MusicManager.LeadIn(musicContent) -> LoadLevelContent +
    // StartLevelMusic (intro, then AdvanceToMainLoop); LeadOut plays the outro at the end of a job.
    // On a map with a custom track, LeadIn and AdvanceToMainLoop are skipped and our track loops instead;
    // LeadOut fades it out so the game's win/lose stingers still play.
    internal static class SurfMusic
    {
        internal class Track { public string File, Title; public AudioClip Clip; public bool Failed; }

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<int> Volume;
        private static ConfigEntry<string> tracks;
        internal static readonly Dictionary<string, Track> ByScene = new Dictionary<string, Track>(System.StringComparer.OrdinalIgnoreCase);
        private static AudioSource source;
        private static string folder;
        private static Coroutine fade;

        internal static void Init(ConfigFile cfg, string pluginDir)
        {
            Enabled = cfg.Bind("Music", "Enabled", true, "Play custom music on surf maps that have a track.");
            Volume = cfg.Bind("Music", "Volume", 100, "Custom music volume in percent, on top of the game's Music slider.");
            tracks = cfg.Bind("Music", "Tracks", "SurfFirstAve=song1.ogg|Low Rider,SurfCanyon=song2.ogg|Song 2",
                "Scene=File|Title pairs, comma separated. Files are .ogg (Ogg Vorbis) in BepInEx/plugins/L2EmbrSurf/music.");
            folder = Path.Combine(pluginDir, "music");
            foreach (var pair in tracks.Value.Split(','))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2 || kv[0].Trim().Length == 0) continue;
                var ft = kv[1].Split('|');
                string file = ft[0].Trim();
                ByScene[kv[0].Trim()] = new Track { File = file, Title = ft.Length > 1 ? ft[1].Trim() : Path.GetFileNameWithoutExtension(file) };
            }
            SceneManager.sceneLoaded += (s, m) => OnScene(s);
        }

        internal static Track TrackFor(string scene) { return For(scene); }

        internal static Track For(string scene)
        {
            Track t;
            return Enabled.Value && scene != null && ByScene.TryGetValue(scene, out t) && File.Exists(Path.Combine(folder, t.File)) ? t : null;
        }

        // load every track once, in the background, as soon as the plugin starts
        internal static IEnumerator LoadAll()
        {
            foreach (var t in ByScene.Values)
            {
                string path = Path.Combine(folder, t.File);
                if (!File.Exists(path)) { SurfPlugin.Log.LogWarning("Music: " + path + " not found."); t.Failed = true; continue; }
                using (var req = UnityWebRequestMultimedia.GetAudioClip("file:///" + path.Replace('\\', '/'), AudioType.OGGVORBIS))
                {
                    yield return req.SendWebRequest();
                    if (req.isNetworkError || req.isHttpError) { SurfPlugin.Log.LogWarning("Music: could not load " + t.File + ": " + req.error); t.Failed = true; continue; }
                    t.Clip = DownloadHandlerAudioClip.GetContent(req);
                    if (t.Clip != null) { t.Clip.name = t.Title; Object.DontDestroyOnLoad(t.Clip); SurfPlugin.Log.LogInfo("Music: loaded " + t.File + " (" + t.Clip.length.ToString("0") + " s)."); }
                    else t.Failed = true;
                }
            }
        }

        private static void OnScene(Scene s)
        {
            var t = For(SceneManager.GetActiveScene().name);
            if (t == null) { Stop(0.5f); return; }
            if (SurfUi.I != null) SurfUi.I.StartCoroutine(StartWhenReady(t));
        }

        // the level's music normally starts once the local player has loaded; start ours then, whatever
        // the game's own music did
        private static IEnumerator StartWhenReady(Track t)
        {
            float until = Time.realtimeSinceStartup + 60f;
            while ((t.Clip == null && !t.Failed) || EmbrPlayer.LocalEmbrPlayer == null)
            {
                if (Time.realtimeSinceStartup > until) yield break;
                yield return null;
            }
            if (t.Clip == null) yield break;
            yield return new WaitForSeconds(0.5f);
            Play(t);
        }

        internal static bool Playing { get { return source != null && source.isPlaying; } }
        internal static bool Owns(string scene) { var t = For(scene); return t != null && t.Clip != null; }

        private static void Play(Track t)
        {
            var mm = AudioManager.instance != null ? AudioManager.instance.musicManager : null;
            if (mm != null) mm.StopAll(1f);
            if (source == null)
            {
                var go = new GameObject("L2EmbrSurf Music");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f; source.priority = 0;
            }
            // the game's Music group: the Music slider and the mixer snapshots apply
            var prefab = mm != null ? Traverse.Create(mm).Field("musicPrefab").GetValue<AudioSource>() : null;
            if (prefab != null) { source.outputAudioMixerGroup = prefab.outputAudioMixerGroup; source.bypassReverbZones = true; }
            else SurfPlugin.Log.LogWarning("Music: the game's music mixer group was not found; the Music slider won't affect this track.");
            if (source.clip == t.Clip && source.isPlaying) return;
            source.clip = t.Clip;
            source.volume = 0f;
            source.Play();
            FadeTo(Volume.Value / 100f, 2f);
            SurfPlugin.Log.LogInfo("Music: playing " + t.Title + ".");
        }

        internal static void Stop(float time)
        {
            if (source == null || !source.isPlaying) return;
            FadeTo(0f, time, true);
        }

        private static void FadeTo(float to, float time, bool stopAfter = false)
        {
            if (SurfUi.I == null) { source.volume = to; if (stopAfter) source.Stop(); return; }
            if (fade != null) SurfUi.I.StopCoroutine(fade);
            fade = SurfUi.I.StartCoroutine(Fade(to, time, stopAfter));
        }

        private static IEnumerator Fade(float to, float time, bool stopAfter)
        {
            float from = source.volume, t = 0f;
            while (t < time) { t += Time.unscaledDeltaTime; source.volume = Mathf.Lerp(from, to, t / time); yield return null; }
            source.volume = to;
            if (stopAfter) source.Stop();
            fade = null;
        }

        // keep the volume setting live
        internal static void Tick()
        {
            if (source != null && source.isPlaying && fade == null) source.volume = Volume.Value / 100f;
        }
    }

    // the game's own level music does not start on maps with a custom track
    [HarmonyPatch(typeof(MusicManager), "LeadIn")]
    internal static class MusicLeadInPatch
    {
        private static bool Prefix() { return !SurfMusic.Owns(SceneManager.GetActiveScene().name); }
    }

    [HarmonyPatch(typeof(MusicManager), "AdvanceToMainLoop")]
    internal static class MusicMainLoopPatch
    {
        private static bool Prefix() { return !SurfMusic.Owns(SceneManager.GetActiveScene().name); }
    }

    // end of the job (win or lose): fade our track out; the game plays its outro and stingers
    [HarmonyPatch(typeof(MusicManager), "LeadOut")]
    internal static class MusicLeadOutPatch
    {
        private static void Postfix() { SurfMusic.Stop(2f); }
    }
}
