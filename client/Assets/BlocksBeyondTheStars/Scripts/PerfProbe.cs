// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Automated performance baseline capture (issue #353). When the player is launched with
    /// <c>-perfProbe</c>, this self-installs (same pattern as <see cref="ScreenshotDirector"/>), starts a
    /// fixed-seed singleplayer world and records frame-time / GC statistics over these phases:
    /// <list type="number">
    ///   <item><b>idle</b> — standing still after the spawn area has fully meshed (steady-state cost)</item>
    ///   <item><b>walk</b> — scripted straight-line traversal via <see cref="InputMap.ScriptedMove"/>, so
    ///   chunk streaming + meshing churn continuously (the historical stutter scenario)</item>
    ///   <item><b>outdoor</b> (only with <c>-perfOutdoor</c>) — standing on open ground a fixed way from the spawn: the
    ///   still outdoor picture a <c>-perfFeature</c> sweep compares (#4050; idle is aboard the starter ship)</item>
    ///   <item><b>dense</b> (only with <c>-perfDense</c>) — Extreme creature abundance at forced visual midnight,
    ///   so the glowing-entity point-light cost (#361) is exercised instead of the sparse baseline walk</item>
    /// </list>
    /// Results go to <c>&lt;out&gt;/perf_baseline_&lt;platform&gt;.json</c> plus a human-readable .txt and the
    /// log; the process exits when done, so a script can run this end-to-end. Flags: <c>-perfProbe</c>,
    /// <c>-perfOut &lt;dir&gt;</c>, <c>-seed &lt;n&gt;</c>, <c>-perfIdle &lt;sec&gt;</c>, <c>-perfWalk &lt;sec&gt;</c>,
    /// <c>-perfOutdoor &lt;sec&gt;</c> (a third phase standing on open ground, PerfProbe.Outdoor.cs), <c>-perfAt x,y,z,yaw,pitch</c>
    /// (at a chosen place instead, PerfProbe.Spot.cs), <c>-perfSweep [list]</c>
    /// and <c>-perfSweepRounds &lt;n&gt;</c> (at that spot, each cost-bearing part off and on again in one run, PerfProbe.Sweep.cs),
    /// <c>-lookOff a,b</c> (the whole run without these parts of the look, <see cref="LookProbe"/>),
    /// <c>-perfPreset &lt;name&gt;</c>, <c>-perfVd &lt;n&gt;</c>, <c>-perfSize 1920x1080</c> (the window, <see cref="ProbeWindow"/>), and <c>-perfFeature "ssao=off|half|full,depth=off,
    /// smaa=off,scatter=off,softdist=off,shadowmap=2048,shadowdist=40"</c> (isolate one preset feature's cost — see #374;
    /// <c>softdist=off</c> drops the soft-distance blur of #3462).
    /// The numbers are a coarse CPU/GC baseline (wall-clock frame times), not a GPU profile — for the deep
    /// dive attach the Unity Profiler to a development build. When the preset is GPU-bound (the Medium cliff
    /// in #374), the wall-clock frame time still moves with each feature toggle, so a <c>-perfFeature</c>
    /// sweep at fixed preset/VD gives a usable first-order cost split without a GPU capture.
    /// </summary>
    public sealed partial class PerfProbe : MonoBehaviour
    {
        private const string WorldName = "PerfProbe";
        private const long DefaultSeed = 424242L;      // same reproducible world the marketing shots use
        private const float WorldLoadTimeout = 120f;
        private const float ChunkSettle = 12f;         // post-WorldReady settle so 'idle' measures steady state
        private const float HitchMs33 = 1000f / 30f;   // frame longer than a 30 FPS frame
        private const float HitchMs100 = 100f;         // a visible stall

        private long _seed = DefaultSeed;
        private string _outDir;
        private float _idleSeconds = 30f;
        private float _walkSeconds = 60f;
        private string _presetOverride;   // -perfPreset Potato|Low|Medium|High; null = keep the player's settings
        private int _vdOverride = -1;     // -perfVd 1..16; -1 = keep

        // -perfFeature "ssao=off,depth=off,smaa=off,scatter=off,shadowmap=2048,shadowdist=40": after the preset
        // is applied, force individual cost-bearing features off (or to a value) so a run isolates ONE feature's
        // frame-time contribution. This is how the Medium-preset cost split (#374) gets itemized: hold the preset
        // at Medium and toggle one feature per run. Null/empty = no per-feature override.
        private string _featureSpec;
        private string _featureTag;       // sanitized summary of what the override actually changed (for the filename)
        private List<string> _earlyTags = new List<string>(); // the tokens applied before the world started (#4045)
        private List<string> _lookOff = new List<string>(); // the look parts -lookOff took away for the whole run

        // -perfDense: adds a third "dense" phase (settlement/creature-pack-at-night stand-in for #361). The world
        // is created with Extreme creature abundance on a breathable planet so fauna auto-spawns in the 18–45 block
        // ring around the player; the phase then forces visual midnight (SetCaptureEnvironment) so the glowing
        // entities' point lights dominate a dark frame. Caveat: this pins the CLIENT visual clock only — the server
        // clock stays daytime, so strictly nocturnal glow species may be under-represented; cathemeral/passive
        // species and the raw entity-view density still populate the scene. A first dense probe, refine later.
        private bool _dense;

        // #1537: -perfProfile <file> — in a Development player, write a Unity Profiler capture (binary log with
        // allocation call stacks) of the idle + walk phases so the allocations can be attributed headless
        // (Editor: ProfilerCaptureReport). Ignored in a release player (Profiler.enabled is a no-op there).
        private string _profilePath;
        private const float DenseSettle = 12f; // extra settle so the creature ring fills toward its cap before sampling
        private const string DensePlanet = "jungle"; // breathable + vegetated ⇒ dense fauna (incl. glowers)

        // The player's real settings file, snapshotted before any override — AppShell paths call
        // Settings.Save(), so an in-memory override could otherwise clobber the user's persisted settings.
        private byte[] _settingsBackup;
        private bool _settingsExisted;
        private bool _didBackup; // restore only when a backup was actually taken (i.e. an override ran)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            var args = Environment.GetCommandLineArgs();
            bool on = false;
            long seed = DefaultSeed;
            string outDir = null;
            float idle = 30f, walk = 60f;
            string preset = null;
            int vd = -1;
            string feature = null;
            bool dense = false;
            string profilePath = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "-perfProbe", StringComparison.OrdinalIgnoreCase))
                {
                    on = true;
                }
                else if (string.Equals(a, "-perfPreset", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    preset = args[i + 1];
                }
                else if (string.Equals(a, "-perfVd", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && int.TryParse(args[i + 1], out var v))
                {
                    vd = Mathf.Clamp(v, 1, 16); // as far as the settings row goes; a browser tab below stays at 8
                }
                else if (string.Equals(a, "-perfOut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    outDir = args[i + 1];
                }
                else if (string.Equals(a, "-seed", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && long.TryParse(args[i + 1], out var s))
                {
                    seed = s;
                }
                else if (string.Equals(a, "-perfIdle", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && float.TryParse(args[i + 1], out var fi))
                {
                    idle = Mathf.Clamp(fi, 5f, 600f);
                }
                else if (string.Equals(a, "-perfWalk", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && float.TryParse(args[i + 1], out var fw))
                {
                    walk = Mathf.Clamp(fw, 5f, 600f);
                }
                else if (string.Equals(a, "-perfFeature", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    feature = args[i + 1];
                }
                else if (string.Equals(a, "-perfDense", StringComparison.OrdinalIgnoreCase))
                {
                    dense = true;
                }
                else if (string.Equals(a, "-perfProfile", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    profilePath = args[i + 1];
                }
            }

            // Browser runs cannot pass command-line args — the same knobs come from the page URL
            // instead (#1442: the desktop A/B guard for the wasm-size settings runs this probe against
            // a served build): /play/?perfProbe=1&seed=42&perfIdle=20&perfWalk=40&perfPreset=Medium&perfVd=4
            string url = Application.absoluteURL;
            if (!on && !string.IsNullOrEmpty(url) && url.IndexOf("perfProbe=", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string Query(string key)
                {
                    int i = url.IndexOf(key + "=", StringComparison.OrdinalIgnoreCase);
                    if (i < 0)
                    {
                        return null;
                    }

                    int start = i + key.Length + 1;
                    int end = url.IndexOfAny(new[] { '&', '#' }, start);
                    return end < 0 ? url.Substring(start) : url.Substring(start, end - start);
                }

                on = true;
                if (long.TryParse(Query("seed"), out var qs)) { seed = qs; }
                if (float.TryParse(Query("perfIdle"), out var qi)) { idle = Mathf.Clamp(qi, 5f, 600f); }
                if (float.TryParse(Query("perfWalk"), out var qw)) { walk = Mathf.Clamp(qw, 5f, 600f); }
                if (int.TryParse(Query("perfVd"), out var qv)) { vd = Mathf.Clamp(qv, 1, 8); }
                preset = Query("perfPreset") ?? preset;
                dense = Query("perfDense") == "1";
            }

            if (!on)
            {
                return;
            }

            var go = new GameObject("PerfProbe");
            DontDestroyOnLoad(go);
            var p = go.AddComponent<PerfProbe>();
            p._seed = seed;
            p._outDir = outDir;
            p._idleSeconds = idle;
            p._walkSeconds = walk;
            p._presetOverride = preset;
            p._vdOverride = vd;
            p._featureSpec = feature;
            p._dense = dense;
            p._profilePath = profilePath;
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            var shell = FindAnyObjectByType<AppShell>();
            if (shell == null)
            {
                Debug.LogError("[PerfProbe] No AppShell in the scene.");
                Quit(1);
                yield break;
            }

            yield return WaitForPhase(shell, ShellPhase.MainMenu, 30f);

            // Optional settings overrides for comparable runs. Snapshot the real settings file first and
            // restore it on exit — AppShell may persist settings mid-run, and the probe must never change
            // what the player actually configured.
            var size = ProbeWindow.SizeFrom(Environment.GetCommandLineArgs(), out bool sizeGiven);
            if (sizeGiven && size == null)
            {
                Debug.LogWarning($"[PerfProbe] {ProbeWindow.Flag} needs a size like 1920x1080 — ignored.");
            }

            if (!string.IsNullOrEmpty(_presetOverride) || _vdOverride > 0 || size != null)
            {
                BackupSettingsFile();
                if (size != null)
                {
                    (shell.Settings.WindowedWidth, shell.Settings.WindowedHeight) = size.Value;
                    shell.Settings.Window = WindowMode.Windowed;
                }

                if (!string.IsNullOrEmpty(_presetOverride)
                    && Enum.TryParse<QualityPreset>(_presetOverride, ignoreCase: true, out var qp))
                {
                    // The calibration is off on probe runs (AutoQualityCalibrator.Enabled); a preset above the platform's
                    // limit (perfPreset=High in the browser's URL) is lowered to it (#3946).
                    shell.Settings.Preset = ClientSettings.AllowedPreset(qp);
                }

                if (_vdOverride > 0)
                {
                    shell.Settings.ViewDistanceChunks = _vdOverride;
                }

                shell.Settings.Apply();
            }

            // Dense scene (#361): Extreme creature abundance on a breathable, vegetated planet so a heavy
            // creature pack (incl. glowers) auto-spawns around the player. Baseline runs pass no options.
            WorldCreationOptions worldOptions = _dense
                ? new WorldCreationOptions { Creatures = 4 /* Extreme */, StartPlanetType = DensePlanet }
                : null;

            _earlyTags = ApplyEarlyFeatures(); // #4045: what must hold from the world's first frame on
            _lookOff = LookOffParts(LookProbe.SwitchOffFromCommandLine()); // before the world: some parts are read when a thing is built
            Debug.Log($"[PerfProbe] Starting world (seed {_seed}, preset {shell.Settings.Preset}, view distance {shell.Settings.ViewDistanceChunks}{(_dense ? ", dense scene" : "")}).");
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                // The browser cannot spawn the bundled server process — go through the in-process host
                // (#1442). Its world is the one persistent browser world, so probe runs must start on a
                // fresh browser profile; the seed override makes that fresh world deterministic. The
                // dense phase's WorldCreationOptions are a desktop-only probe feature.
                shell.BrowserSeedOverride = _seed;
                shell.StartBrowserSingleplayer();
            }
            else
            {
                shell.StartSingleplayerWorld(WorldName, _seed, creativeUnlockAll: false, creativeAllShips: false, creativeKit: false, worldOptions: worldOptions);
            }

            yield return WaitForPhase(shell, ShellPhase.InGame, WorldLoadTimeout);
            var boot = shell.CurrentBoot;
            if (boot == null || boot.Network == null)
            {
                Debug.LogError("[PerfProbe] World did not start (bundled server missing?).");
                Quit(1);
                yield break;
            }

            StartCoroutine(WatchFill(boot)); // #4044: the time until the view has settled, and the backlog
            yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
            yield return new WaitForSecondsRealtime(ChunkSettle);

            yield return ClearIntro();

            // Per-feature overrides run AFTER the preset is applied and the gameplay camera exists (so the SSAO
            // renderer / SMAA choice on ActiveCameraData is live), isolating one feature's cost for #374.
            _featureTag = WithLookOff(ApplyFeatureOverrides());
            if (_featureTag != null)
            {
                Debug.Log($"[PerfProbe] Feature overrides applied: {_featureTag}");
            }

            var phases = new List<PhaseResult>();

            // Phase 1: idle — steady-state cost with the spawn area fully streamed.
            PhaseResult r = null;
            if (!string.IsNullOrEmpty(_profilePath))
            {
                // #1537: capture idle + walk. Debug.isDebugBuild = a Development player; the release player has
                // no profiler, so the flag is a documented no-op there.
                if (Debug.isDebugBuild)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_profilePath)));
                    UnityEngine.Profiling.Profiler.logFile = _profilePath;
                    UnityEngine.Profiling.Profiler.enableBinaryLog = true;
                    UnityEngine.Profiling.Profiler.enableAllocationCallstacks = true;
                    UnityEngine.Profiling.Profiler.maxUsedMemory = 512 * 1024 * 1024;
                    UnityEngine.Profiling.Profiler.enabled = true;
                    Debug.Log($"[PerfProbe] Profiler capture → {_profilePath}.raw");
                }
                else
                {
                    Debug.LogWarning("[PerfProbe] -perfProfile needs a Development player (BBS_DEV_BUILD=1) — ignored.");
                }
            }

            yield return Sample("idle", _idleSeconds, x => r = x);
            phases.Add(r);

            // Phase 2: walk — scripted forward traversal; fresh chunks stream/mesh the whole time.
            // The spawn is aboard the starter ship, so a blind forward push used to measure a cockpit
            // wall — and /fly alone does not fix that: the toggle is server-side state, the local
            // controller kept walking and snagged on obstacles (the 2026-09-01 A/B runs needed manual
            // jumps). The traversal is therefore driven by authoritative teleport hops (the solo player
            // is the WorldAdmin, #642): a fixed step forward every couple of seconds at a fixed height
            // above the spawn, immune to terrain, ships and physics — the same route every run. The
            // scripted forward input stays on so the camera/controller behave like a moving player.
            var hoverStart = boot.PlayerPosition;
            var hop = StartCoroutine(HopForward(boot, hoverStart.x, hoverStart.y + 30f, hoverStart.z));
            yield return new WaitForSecondsRealtime(2f);
            InputMap.ScriptedMove = new Vector2(0f, 1f);
            yield return Sample("walk", _walkSeconds, x => r = x);
            InputMap.ScriptedMove = Vector2.zero;
            StopCoroutine(hop);
            phases.Add(r);

            // Phase 3 (-perfOutdoor): standing on open ground — the still outdoor picture a feature sweep compares (#4050).
            float outdoorSeconds = OutdoorSeconds();
            if (outdoorSeconds > 0f)
            {
                yield return StandOutdoors(boot, hoverStart);
                yield return Sample("outdoor", outdoorSeconds, x => r = x);
                phases.Add(r);
                yield return CompareInstancePaths(); // #4046 part b: buffers and arrays draw the same picture
                yield return Sweep(boot, shell, phases); // -perfSweep: what each part costs here (PerfProbe.Sweep.cs)
            }

            if (!string.IsNullOrEmpty(_profilePath) && Debug.isDebugBuild)
            {
                UnityEngine.Profiling.Profiler.enabled = false;
                UnityEngine.Profiling.Profiler.enableBinaryLog = false;
                UnityEngine.Profiling.Profiler.logFile = string.Empty;
                Debug.Log("[PerfProbe] Profiler capture closed.");
            }

            // Phase 4 (optional): dense — force visual midnight and stand among the Extreme creature pack so the
            // glowing entities' point lights dominate the frame (#361). Walking first left a filled ring; a short
            // extra settle lets it top up before sampling.
            if (_dense)
            {
                boot.SetCaptureEnvironment(0f); // midnight — see the DensePlanet/caveat note on the field above
                yield return new WaitForSecondsRealtime(DenseSettle);
                yield return Sample("dense", _idleSeconds, x => r = x);
                phases.Add(r);
            }

            WriteResults(shell, phases);
            RestoreSettingsFile();
            Quit(0);
        }

        /// <summary>Drives the walk phase along a fixed line: every 2 s an authoritative hop 16 blocks
        /// forward at a constant height above the spawn (~8 m/s). The player free-falls a little between
        /// hops and may briefly touch ground on rising terrain — irrelevant, the route and pace stay
        /// identical across runs, which is all the A/B comparison needs.</summary>
        private IEnumerator HopForward(GameBootstrap boot, float x, float y, float z)
        {
            for (float dist = 0f; ; dist += 16f)
            {
                boot.Network.SendAdminCommand("teleport_to_location", x: x, y: y, z: z + dist);
                yield return new WaitForSecondsRealtime(2f);
            }
        }

        private static string SettingsPath => Path.Combine(AppPaths.Root, "client_settings.json");

        private void BackupSettingsFile()
        {
            try
            {
                _settingsExisted = File.Exists(SettingsPath);
                _settingsBackup = _settingsExisted ? File.ReadAllBytes(SettingsPath) : null;
                _didBackup = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PerfProbe] Could not snapshot settings: {ex.Message}");
            }
        }

        private void RestoreSettingsFile()
        {
            if (!_didBackup)
            {
                return; // no override ran — never touch the player's settings file
            }

            try
            {
                if (_settingsExisted && _settingsBackup != null)
                {
                    File.WriteAllBytes(SettingsPath, _settingsBackup);
                }
                else if (!_settingsExisted && File.Exists(SettingsPath))
                {
                    File.Delete(SettingsPath); // fresh install: leave no trace of the override
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PerfProbe] Could not restore settings: {ex.Message}");
            }
        }

        private void OnApplicationQuit() => RestoreSettingsFile(); // belt & braces if the run is aborted

        /// <summary>Applies the <c>-perfFeature</c> overrides on top of the active preset, mutating the same
        /// runtime knobs <see cref="ClientSettings.Apply"/> owns (URP asset + the gameplay camera's URP data +
        /// the ground-scatter gate). Returns a short sanitized tag of what actually changed (for the output
        /// filename), or null when nothing was overridden. The process exits after the run, so this leaves no
        /// lasting state — no restore needed.</summary>
        private string ApplyFeatureOverrides()
        {
            if (string.IsNullOrEmpty(_featureSpec))
            {
                return null;
            }

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var cam = ClientSettings.ActiveCameraData;
            var tags = new List<string>();

            foreach (var raw in _featureSpec.Split(','))
            {
                var token = raw.Trim();
                if (token.Length == 0)
                {
                    continue;
                }

                var parts = token.Split('=');
                string key = parts[0].Trim().ToLowerInvariant();
                string val = parts.Length > 1 ? parts[1].Trim() : "off";

                switch (key)
                {
                    case "ssao":
                        // Force a specific SSAO tier by renderer index so full/half/off can be compared in ONE
                        // thermal session (the SSAO cost split for #374): 0 = full-res, 2 = half-res, 1 = off.
                        if (cam != null)
                        {
                            switch (val)
                            {
                                case "full": cam.SetRenderer(0); SsaoResolution.Follow(0); tags.Add("ssaoFull"); break;
                                case "half": cam.SetRenderer(2); SsaoResolution.Follow(2); tags.Add("ssaoHalf"); break;
                                default: cam.SetRenderer(1); tags.Add("ssaoOff"); break;
                            }
                        }
                        break;
                    case "depth":
                    case "depthopaque":
                        // Drop the depth prepass + opaque colour copy (and tell the shaders they're gone, so
                        // water/fog fall back cleanly instead of sampling unbound textures).
                        if (urp != null) { urp.supportsCameraDepthTexture = false; urp.supportsCameraOpaqueTexture = false; }
                        Shader.SetGlobalFloat("_Sc_ScreenFx", 0f);
                        tags.Add("depthOff");
                        break;
                    case "smaa":
                        if (cam != null) { cam.antialiasing = AntialiasingMode.None; tags.Add("smaaOff"); }
                        break;
                    case "scatter":
                        GroundScatter.Enabled = false;
                        tags.Add("scatterOff");
                        break;
                    case "softdist":
                        // #3462: the soft-distance blur off (the texture softening stays — it is part of the block shader).
                        var softSky = FindAnyObjectByType<Sky>();
                        if (softSky != null) { softSky.DistanceSoftEnabled = false; tags.Add("softdistOff"); }
                        break;
                    case "shadowmap":
                        if (urp != null && int.TryParse(val, out var sm) && sm > 0) { urp.mainLightShadowmapResolution = sm; tags.Add($"sm{sm}"); }
                        break;
                    case "shadowdist":
                        if (urp != null && float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sd) && sd >= 0f) { urp.shadowDistance = sd; tags.Add($"sd{sd:0}"); }
                        break;
                    default:
                        if (!ApplyMoreFeature(key, val, tags)) // PerfProbe.Features.cs
                        {
                            Debug.LogWarning($"[PerfProbe] Unknown -perfFeature token '{token}' ignored.");
                        }

                        break;
                }
            }

            tags.InsertRange(0, _earlyTags);
            return tags.Count > 0 ? string.Join("-", tags) : null;
        }

        [Serializable]
        private sealed class PhaseResult
        {
            public string name;
            public int frames;
            public float seconds;
            public float avgMs;
            public float p50Ms;
            public float p95Ms;
            public float p99Ms;
            public float maxMs;
            // #3280/#3283: FrameTimingManager breakdown, p50/p90 in ms (0 = the platform reports none): the GPU time,
            // the main thread's wait for Present (VSync slack), the main and the render thread.
            public float gpuP50Ms, gpuP90Ms, presentWaitP50Ms, presentWaitP90Ms;
            public float cpuMainP50Ms, cpuMainP90Ms, cpuRenderP50Ms, cpuRenderP90Ms;
            public int framesOver33Ms;
            public int framesOver100Ms;
            public int gcGen0;
            public int gcGen1;
            public int gcGen2;
            public long managedMemDeltaBytes;
            public int meshBuilds;
            // #4044: the chunk work of the phase (PerfProbe.ChunkWork.cs). Times in ms; a "Total" is the sum over the phase.
            public int buildsFinished, uploads, chunksReceived, backlogMax, inFlightMax;
            public float buildTotalMs, buildP50Ms, buildP90Ms, buildMaxMs;
            public float dispatchTotalMs, dispatchP90Ms, uploadTotalMs, uploadP90Ms, uploadMaxMs;
            public float chunkPassTotalMs, chunkPassP50Ms, chunkPassP90Ms, chunkPassMaxMs;
            public float receiveTotalMs, receiveP90Ms, receiveMaxMs, storeTotalMs;
            public float detailPassTotalMs, detailPassP50Ms, detailPassP90Ms, detailPassMaxMs; // #4046
            public CrownWorkStats.Window crowns; // the tree crowns: what was submitted, how far, and what building it took
            public float detailChunksAvg; // chunks inside a drawer's reach, per frame
            public float meshLatencyP50Ms, meshLatencyP90Ms, meshLatencyMaxMs; // from a chunk's arrival to its first mesh
        }

        [Serializable]
        private sealed class ProbeResult
        {
            public string capturedUtc;
            public string appVersion;
            public string unity;
            public string platform;
            public string qualityPreset;
            public int viewDistanceChunks;
            public long seed;
            public string device;
            public string featureOverride; // null unless -perfFeature changed something (the itemization run)
            public float fillSeconds, farViewSeconds; // #4044: -1 = not reached within the run
            public float worldReadySeconds, streamEndSeconds, fillCoresBusy, fillUploadMs;
            public int fillBuilds;
            public int fillBacklogMax, fillInFlightMax, logicalCores, buildsInFlightCap;
            public string screen;
            public PhaseResult[] phases;
            public SweepCostRow[] sweepCosts; // -perfSweep: what each part costs (PerfProbe.SweepScene.cs)
        }

        private IEnumerator Sample(string name, float seconds, Action<PhaseResult> done)
        {
            Debug.Log($"[PerfProbe] Phase '{name}' — sampling {seconds:0}s...");
            var samples = new List<float>(Mathf.CeilToInt(seconds) * 300); // generous: fits 300 FPS without regrowth
            var timing = new GpuFrameTime.Recorder();
            int gc0 = GC.CollectionCount(0), gc1 = GC.CollectionCount(1), gc2 = GC.CollectionCount(2);
            long mem = GC.GetTotalMemory(false);
            int builds0 = GameBootstrap.MeshBuildsDispatched;
            BeginChunkWork();

            var census = new TextChangeCensus();
            float t = 0f;
            yield return null; // don't count the setup frame
            while (t < seconds)
            {
                float dt = Time.unscaledDeltaTime;
                samples.Add(dt * 1000f);
                timing.Add();
                t += dt;
                census.Tick();
                yield return null;
            }

            census.Report(name, t);

            var r = new PhaseResult
            {
                name = name,
                frames = samples.Count,
                seconds = t,
                gcGen0 = GC.CollectionCount(0) - gc0,
                gcGen1 = GC.CollectionCount(1) - gc1,
                gcGen2 = GC.CollectionCount(2) - gc2,
                managedMemDeltaBytes = GC.GetTotalMemory(false) - mem,
                meshBuilds = GameBootstrap.MeshBuildsDispatched - builds0,
            };

            float sum = 0f, max = 0f;
            foreach (float ms in samples)
            {
                sum += ms;
                if (ms > max) max = ms;
                if (ms > HitchMs33) r.framesOver33Ms++;
                if (ms > HitchMs100) r.framesOver100Ms++;
            }

            samples.Sort();
            r.avgMs = samples.Count > 0 ? sum / samples.Count : 0f;
            r.p50Ms = Percentile(samples, 0.50f);
            r.p95Ms = Percentile(samples, 0.95f);
            r.p99Ms = Percentile(samples, 0.99f);
            r.maxMs = max;
            float[] ft = timing.Percentiles();
            (r.gpuP50Ms, r.gpuP90Ms, r.presentWaitP50Ms, r.presentWaitP90Ms) = (ft[0], ft[1], ft[2], ft[3]);
            (r.cpuMainP50Ms, r.cpuMainP90Ms, r.cpuRenderP50Ms, r.cpuRenderP90Ms) = (ft[4], ft[5], ft[6], ft[7]);
            EndChunkWork(r);
            done(r);
        }

        /// <summary>
        /// #1552: which uGUI texts change (and therefore rebuild their mesh) during a phase. A text with an
        /// <see cref="Outline"/> costs five vertex copies per rebuild, so the census names every text that changed,
        /// with its change count, average length and whether it is outlined — the profiler capture only shows
        /// <c>Outline.ModifyMesh</c> without the object. Once a second the scene is re-scanned for new texts.
        /// </summary>
        private sealed class TextChangeCensus
        {
            private sealed class Entry
            {
                public string Last;
                public int Changes;
                public long Chars;
                public bool Outlined;
                public string Path;
            }

            private readonly Dictionary<Text, Entry> _entries = new Dictionary<Text, Entry>();
            private Text[] _texts = Array.Empty<Text>();
            private float _rescanAt;

            public void Tick()
            {
                if (Time.unscaledTime >= _rescanAt)
                {
                    _rescanAt = Time.unscaledTime + 1f;
                    _texts = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude); // Unity 6.6: the sort-mode overload is obsolete (unsorted is the default)
                }

                foreach (var text in _texts)
                {
                    if (text == null)
                    {
                        continue;
                    }

                    string now = text.text;
                    if (!_entries.TryGetValue(text, out var e))
                    {
                        e = new Entry { Last = now, Outlined = text.GetComponent<BaseMeshEffect>() != null, Path = PathOf(text.transform) };
                        _entries[text] = e;
                        continue;
                    }

                    if (!ReferenceEquals(now, e.Last) && !string.Equals(now, e.Last, StringComparison.Ordinal))
                    {
                        e.Changes++;
                        e.Chars += now?.Length ?? 0;
                        e.Last = now;
                    }
                }
            }

            public void Report(string phase, float seconds)
            {
                var changed = new List<Entry>();
                foreach (var e in _entries.Values)
                {
                    if (e.Changes > 0)
                    {
                        changed.Add(e);
                    }
                }

                changed.Sort((a, b) => (b.Changes * (b.Outlined ? 5L : 1L) * Math.Max(1, b.Chars / Math.Max(1, b.Changes)))
                    .CompareTo(a.Changes * (a.Outlined ? 5L : 1L) * Math.Max(1, a.Chars / Math.Max(1, a.Changes))));
                var sb = new StringBuilder();
                sb.Append($"[PerfProbe] text-rebuilds '{phase}': {changed.Count} of {_entries.Count} texts changed in {seconds:0.0}s");
                int shown = 0;
                foreach (var e in changed)
                {
                    if (shown++ >= 12)
                    {
                        break;
                    }

                    sb.Append('\n').Append($"  {e.Changes / Math.Max(0.001f, seconds),6:0.0}/s  avg {e.Chars / Math.Max(1, e.Changes),4} chars  {(e.Outlined ? "OUTLINE" : "plain  ")}  {e.Path}");
                }

                Debug.Log(sb.ToString());
            }

            private static string PathOf(Transform tr)
            {
                string path = tr.name;
                for (var p = tr.parent; p != null && path.Length < 120; p = p.parent)
                {
                    path = p.name + "/" + path;
                }

                return path;
            }
        }

        private static float Percentile(List<float> sorted, float p)
        {
            if (sorted.Count == 0) return 0f;
            int i = Mathf.Clamp(Mathf.RoundToInt(p * (sorted.Count - 1)), 0, sorted.Count - 1);
            return sorted[i];
        }

        private void WriteResults(AppShell shell, List<PhaseResult> phases)
        {
            var result = new ProbeResult
            {
                capturedUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                appVersion = Application.version,
                unity = Application.unityVersion,
                platform = Application.platform.ToString(),
                qualityPreset = shell.Settings.Preset.ToString(),
                viewDistanceChunks = shell.Settings.ViewDistanceChunks,
                seed = _seed,
                device = $"{SystemInfo.processorType} / {SystemInfo.graphicsDeviceName} / {SystemInfo.systemMemorySize} MB",
                featureOverride = _featureTag,
                phases = phases.ToArray(),
            };
            StampFill(result); // #4044: the fill times, the screen and the machine (PerfProbe.ChunkWork.cs)

            var txt = new StringBuilder();
            txt.AppendLine($"Perf baseline — {result.capturedUtc} UTC — v{result.appVersion} — {result.platform}");
            txt.AppendLine($"Preset {result.qualityPreset}, view distance {result.viewDistanceChunks}, seed {result.seed}");
            if (!string.IsNullOrEmpty(result.featureOverride))
            {
                txt.AppendLine($"Feature override: {result.featureOverride}");
            }
            txt.AppendLine(result.device);
            AppendFill(txt);
            foreach (var ph in result.phases)
            {
                txt.AppendLine($"[{ph.name}] {ph.frames} frames / {ph.seconds:0.0}s — avg {ph.avgMs:0.00} ms ({1000f / Mathf.Max(0.001f, ph.avgMs):0} FPS), "
                             + $"p50 {ph.p50Ms:0.00}, p95 {ph.p95Ms:0.00}, p99 {ph.p99Ms:0.00}, max {ph.maxMs:0.0} ms; GPU p50/p90 {ph.gpuP50Ms:0.00}/{ph.gpuP90Ms:0.00}, present wait {ph.presentWaitP50Ms:0.00}/{ph.presentWaitP90Ms:0.00}, main {ph.cpuMainP50Ms:0.00}/{ph.cpuMainP90Ms:0.00}, render {ph.cpuRenderP50Ms:0.00}/{ph.cpuRenderP90Ms:0.00} ms; "
                             + $">33ms: {ph.framesOver33Ms}, >100ms: {ph.framesOver100Ms}; "
                             + $"GC {ph.gcGen0}/{ph.gcGen1}/{ph.gcGen2}, managed Δ {ph.managedMemDeltaBytes / (1024f * 1024f):0.0} MB, mesh builds {ph.meshBuilds}");
                AppendChunkWork(txt, ph);
            }

            ReportSweep(result, txt);

            // The summary always goes to the log FIRST: in the browser the console (captured over the
            // DevTools protocol) is the only reliable output channel — file writes land in IDBFS at
            // best, and must never be the reason a finished measurement is lost (#1442).
            Debug.Log($"[PerfProbe] RESULT\n{txt}");

            try
            {
                string dir = !string.IsNullOrEmpty(_outDir) ? _outDir : Path.Combine(AppPaths.Root, "perf");
                Directory.CreateDirectory(dir);
                string featureSuffix = string.IsNullOrEmpty(_featureTag) ? "" : $"_{_featureTag}";
                string denseSuffix = _dense ? "_dense" : "";
                string baseName = $"perf_baseline_{Application.platform}_{result.qualityPreset}_vd{result.viewDistanceChunks}{denseSuffix}{featureSuffix}";
                string jsonPath = Path.Combine(dir, baseName + ".json");
                File.WriteAllText(jsonPath, JsonUtility.ToJson(result, prettyPrint: true));
                File.WriteAllText(Path.Combine(dir, baseName + ".txt"), txt.ToString());
                Debug.Log($"[PerfProbe] Results written to {jsonPath}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PerfProbe] Could not write result files: {ex.Message}");
            }
        }

        /// <summary>A fresh world plays the prologue cinematic and queues the welcome card, and since #1011 VEGA's lines wait
        /// for an explicit continue. The probe must measure the game, not the scripted camera (#3954), so every scene the
        /// director plays is skipped at once and VEGA's lines are dismissed the way a player would (the touch NEXT button's
        /// injection hook, #1041), until neither has shown for a few quiet seconds.</summary>
        private static IEnumerator ClearIntro()
        {
            const float QuietNeeded = 5f, Guard = 90f;
            var vega = FindAnyObjectByType<VegaPanel>();
            CutsceneDirector director = null;
            float quiet = 0f, elapsed = 0f;
            while (quiet < QuietNeeded && elapsed < Guard)
            {
                if (director == null)
                {
                    director = FindAnyObjectByType<CutsceneDirector>();
                }

                if (director != null && director.Playing)
                {
                    quiet = 0f;
                    Debug.Log($"[PerfProbe] Skipped cutscene {director.SkipForTooling()}.");
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }
                else if (vega != null && vega.LineShowing)
                {
                    quiet = 0f;
                    elapsed += 0.6f;
                    InputMap.InjectNextFrame(InputAction.VegaContinue);
                    yield return new WaitForSecondsRealtime(0.6f);
                }
                else
                {
                    quiet += Time.unscaledDeltaTime;
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
        }

        private static IEnumerator WaitForPhase(AppShell shell, ShellPhase phase, float timeout)
        {
            float t = 0f;
            while (shell.Phase != phase && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static IEnumerator WaitUntil(Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (!cond() && t < timeout)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        private static void Quit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }
    }
}
