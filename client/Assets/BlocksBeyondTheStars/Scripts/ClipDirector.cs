// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Automated short-clip (video + audio) capture — the moving-picture sibling of
    /// <see cref="ScreenshotDirector"/>. Launched with the <c>-captureClip</c> command-line flag (a built
    /// player run), this self-installs, drives the client into a scene, then renders a deterministic offline
    /// clip: it fixes <see cref="Time.captureFramerate"/> and, via <see cref="ClipFrameWriter"/>, writes one
    /// PNG per frame plus a frame-synced WAV of the game audio. An external FFmpeg step (capture-clips.ps1)
    /// muxes <c>frame_%05d.png</c> + <c>audio.wav</c> into an MP4 afterwards.
    ///
    /// ONE clip per run, selected from a JSON manifest (<c>-clipManifest &lt;path&gt; -clipName &lt;name&gt;</c>),
    /// which keeps each run a single proven world start; capture-clips.ps1 loops the player over every clip.
    /// With no manifest, a built-in default ("space_pan") is captured — the original P1 proof clip. Each clip
    /// chooses its scene (space / surface / cockpit), HUD on/off, length/fps and a simple camera move; the
    /// richer parametric camera moves and the server-lockstep for action clips come in later phases.
    ///
    /// Capture must run HEADED (a real audio device) — under <c>-batchmode -nographics</c> the audio is silent.
    /// </summary>
    public sealed partial class ClipDirector : MonoBehaviour
    {
        private const string WorldName = "ClipShots";
        private string _worldName; // the run's throwaway world, deleted on quit (#2417)
        private const long DefaultSeed = 424242L;
        private const int ClipWidth = 1920;
        private const int ClipHeight = 1080;
        private const float WorldLoadTimeout = 90f;
        private const float ChunkSettle = 5f;          // let chunks mesh / the veil lower before rolling
        private const float CaptureReadyTimeout = 14f; // surface: time to settle on solid, dry, alive ground

        private string _lang = "en";
        private long _seed = DefaultSeed;
        private string _outDir;
        private bool _headless;
        private string _manifestPath;
        private string _clipName;
        private string _preset;                  // -preset Potato|Low|Medium|High: capture under that quality preset (#2405)
        private QualityPreset _presetBefore;     // … restored before quitting, so the run never rewrites the player's settings
        private bool _presetAutoBefore;
        private bool _presetApplied;
        private string _atmosphere;              // -atmosphere Off|Some|All|Custom: capture under that atmosphere mode (#2404)
        private AtmosphereMode _atmoBefore;      // … restored before quitting, switches included
        private bool[] _atmoSwitchesBefore;
        private bool _atmoApplied;
        private float _cosiness = -1f;           // -cosiness 0..1: capture at that cosiness (#2820); -1 = the player's own
        private float _cosinessBefore;           // … restored before quitting
        private bool _cosinessApplied;
        private float _lookStyle = -1f;          // -lookStyle 0..1: capture at that look (0 realistic … 1 candy); -1 = the player's own
        private float _lookStyleBefore = -1f;    // … restored before quitting
        private bool _readbackCheck;             // -clipReadbackCheck: one extra frame through GpuReadback's async path
        private GameBootstrap _boot;             // the run's world (the still cameras read the player and the creatures)
        private PlayerController _pc;
        private Vector3? _sunDir;                // toward the sun once the time is pinned (vista pose + subject framing)
        private string _subjectId;               // the creature a "subject" still frames (#2765)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ClipRequested(out var cfg))
            {
                return;
            }

            var go = new GameObject("ClipDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<ClipDirector>();
            d._lang = cfg.lang;
            d._outDir = cfg.outDir;
            d._seed = cfg.seed;
            d._headless = cfg.headless;
            d._manifestPath = cfg.manifest;
            d._clipName = cfg.clipName;
            d._preset = cfg.preset;
            d._atmosphere = cfg.atmosphere;
            d._highDetails = cfg.highDetails;
            d._cosiness = cfg.cosiness;
            d._lookStyle = cfg.lookStyle;
            d._readbackCheck = cfg.readbackCheck;
        }

        private struct Config
        {
            public string lang;
            public string outDir;
            public long seed;
            public bool headless;
            public string manifest;
            public string clipName;
            public string preset;
            public string atmosphere;
            public string highDetails;
            public float cosiness;
            public float lookStyle;
            public bool readbackCheck;
        }

        private static bool ClipRequested(out Config cfg)
        {
            cfg = new Config { lang = "en", seed = DefaultSeed, cosiness = -1f, lookStyle = -1f };

            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "-captureClip", StringComparison.OrdinalIgnoreCase))
                {
                    cfg.headless = true;
                }
                else if (string.Equals(a, "-lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.lang = args[i + 1];
                }
                else if (string.Equals(a, "-clipOut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.outDir = args[i + 1];
                }
                else if (string.Equals(a, "-clipManifest", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.manifest = args[i + 1];
                }
                else if (string.Equals(a, "-clipName", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.clipName = args[i + 1];
                }
                else if (string.Equals(a, "-preset", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.preset = args[i + 1];
                }
                else if (string.Equals(a, "-atmosphere", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.atmosphere = args[i + 1];
                }
                else if (string.Equals(a, "-highDetails", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    cfg.highDetails = args[i + 1]; // #3061: Off|All — the High details' before/after on one build
                }
                else if (string.Equals(a, "-cosiness", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                         && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var cozy))
                {
                    cfg.cosiness = Mathf.Clamp01(cozy); // #2820: 0 against 0.5/1 on the same build is the cozy before/after pair
                }
                else if (string.Equals(a, "-lookStyle", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                         && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var look))
                {
                    cfg.lookStyle = Mathf.Clamp01(look);
                }
                else if (string.Equals(a, "-atmoDebug", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                         && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dbg))
                {
                    // Diagnostics view (#2405): the block shader shows its atmosphere inputs instead of the lit colour
                    // (1 = wet/snow/on, 2 = skylight/up/cloud shade, 3 = haze/mist/exposure) — says whether a global
                    // reached the GPU at all. Global, this process only; a capture run never saves settings.
                    Shader.SetGlobalFloat("_Sc_AtmoDebug", dbg);
                }
                else if (string.Equals(a, "-clipReadbackCheck", StringComparison.OrdinalIgnoreCase))
                {
                    // Dev check for #2390: after the clip, write one extra frame through the ASYNC readback path
                    // (readback_check.png) so its orientation/colour can be compared with the ReadPixels frames.
                    GpuReadback.ForceAsync = true;
                    cfg.readbackCheck = true;
                }
                else if (string.Equals(a, "-seed", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                         && long.TryParse(args[i + 1], out var s))
                {
                    cfg.seed = s;
                }
            }

            bool on = cfg.headless;
#if UNITY_EDITOR
            if (!on && UnityEditor.EditorPrefs.GetBool("bbs_clip", false))
            {
                on = true;
                cfg.lang = UnityEditor.EditorPrefs.GetString("bbs_clip_lang", "en");
                UnityEditor.EditorPrefs.SetBool("bbs_clip", false); // consume it
            }
#endif
            cfg.lang = cfg.lang == "de" ? "de" : "en";
            return on;
        }

        /// <summary>The built-in clip when no manifest is supplied: the original P1 proof — a slow yaw pan in space.</summary>
        private static ClipSpec DefaultClip() => new ClipSpec
        {
            name = "space_pan",
            scene = "space",
            lengthSeconds = 8f,
            fps = 30,
            hud = false,
            camera = "yaw_sweep",
            yawStart = -20f,
            yawEnd = 20f,
        };

        private ClipSpec ResolveClip()
        {
            if (string.IsNullOrEmpty(_manifestPath))
            {
                return DefaultClip();
            }

            var manifest = ClipManifest.Load(_manifestPath);
            if (manifest == null)
            {
                return null;
            }

            // No -clipName → the first clip in the manifest.
            return string.IsNullOrEmpty(_clipName) ? manifest.clips[0] : manifest.Find(_clipName);
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            Application.runInBackground = true; // keep rendering even if the window loses focus mid-capture
            Screen.SetResolution(ClipWidth, ClipHeight, false);

            var shell = FindAnyObjectByType<AppShell>();
            if (shell == null)
            {
                Debug.LogError("[Clip] No AppShell in the scene.");
                Quit(1);
                yield break;
            }

            shell.Settings.Language = _lang;
            shell.LoadLocalizer();

            // Capture under a requested quality preset (Low vs High look checks), without touching the player's saved
            // settings: the original preset is restored in Quit(), before any save-on-exit.
            if (!string.IsNullOrEmpty(_preset) && Enum.TryParse(_preset, true, out QualityPreset preset))
            {
                _presetBefore = shell.Settings.Preset;
                _presetAutoBefore = shell.Settings.PresetAuto;
                _presetApplied = true;
                shell.Settings.Preset = preset;
                shell.Settings.PresetAuto = false;
                shell.Settings.Apply();
                Debug.Log($"[Clip] preset={preset} (restored on exit)");
            }

            // Capture under an atmosphere mode (#2404) — "Off" against "All" on the same build is the before/after pair
            // for every effect of the package. The mode and the twelve switches are restored in Quit().
            if (!string.IsNullOrEmpty(_atmosphere) && Enum.TryParse(_atmosphere, true, out AtmosphereMode atmo))
            {
                _atmoBefore = shell.Settings.Atmosphere;
                _atmoSwitchesBefore = AtmosphereSwitches(shell.Settings);
                _atmoApplied = true;
                shell.Settings.ApplyAtmosphereMode(atmo);
                shell.Settings.Apply();
                Debug.Log($"[Clip] atmosphere={atmo} (restored on exit)");
            }

            ApplyHighDetailsCapture(shell.Settings);
            string lookOff = LookProbe.SwitchOffFromCommandLine(); // -lookOff a,b: a before/after pair of one part on one build
            if (lookOff.Length > 0)
            {
                Debug.Log($"[Clip] look parts off: {lookOff}");
            }

            // Capture at a cosiness (#2820) — WorldRig hands it to the post volume when the world builds.
            if (_cosiness >= 0f)
            {
                _cosinessBefore = shell.Settings.Cosiness;
                _cosinessApplied = true;
                shell.Settings.Cosiness = _cosiness;
                Debug.Log($"[Clip] cosiness={_cosiness:F2} (restored on exit)");
            }

            if (_lookStyle >= 0f)
            {
                _lookStyleBefore = shell.Settings.LookStyle;
                shell.Settings.LookStyle = _lookStyle; // WorldRig hands it to the look when the world builds
                Debug.Log($"[Clip] lookStyle={_lookStyle:F2} (restored on exit)");
            }

            ClipSpec clip = ResolveClip();
            if (clip == null)
            {
                Debug.LogError($"[Clip] clip '{_clipName}' not found in manifest '{_manifestPath}'. Aborting.");
                Quit(1);
                yield break;
            }

            string clipDir = Path.Combine(ResolveOutDir(), clip.name);
            Debug.Log($"[Clip] lang={_lang} seed={_seed} clip={clip.name} scene={clip.scene} hud={clip.hud} out={clipDir}");

            // Intro clip: film the boot chain itself (studio → splash → menu → New Game → loading), so it must
            // record from the very first frame, BEFORE the menu — and it starts the world itself.
            if (string.Equals(clip.scene, "intro", StringComparison.OrdinalIgnoreCase))
            {
                yield return RecordIntroClip(clip, clipDir, shell);
                Debug.Log("[Clip] Done.");
                Quit(0);
                yield break;
            }

            // ONE world per run (proven path). Surface clips pin the world to a planet type. Enemies are forced
            // off for every capture world so a clip never gets interrupted (or fast-forwarded) by hostiles —
            // but world options only apply at CREATION, so delete any existing save first to force a fresh,
            // peaceful world (otherwise a leftover save from an earlier run keeps its old, hostile settings).
            yield return WaitForPhase(shell, ShellPhase.MainMenu, 30f);
            string worldName = WorldName + "_" + clip.name;
            DeleteLeftoverClipWorlds(); // #2417: whatever an earlier (or killed) run left behind
            _worldName = worldName;
            LocalServerLauncher.DeleteWorld(worldName);
            shell.StartSingleplayerWorld(worldName, _seed,
                creativeUnlockAll: true, creativeAllShips: true, creativeKit: true,
                worldOptions: CaptureWorldOptions(clip));

            yield return WaitForPhase(shell, ShellPhase.InGame, WorldLoadTimeout);
            var boot = shell.CurrentBoot;
            if (boot == null || boot.Network == null)
            {
                Debug.LogError("[Clip] World did not start (bundled server missing?). Aborting.");
                Quit(1);
                yield break;
            }

            yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
            yield return new WaitForSecondsRealtime(ChunkSettle);
            _boot = boot;
            // A HUD-free clip films the world: no first-person hand, no block selection frame in front of it (#2765).
            boot.CaptureCleanView = !clip.hud && !ShowsHeldItems(clip);
            boot.CaptureLens = null; // the last clip's camera no longer decides where the air is probed

            // A fresh world queues VEGA's prologue at the join, and its staged cinematic (#760) takes the camera over
            // the moment the veil drops — every "surface" clip then films the orbit around the ship instead of the
            // pose. Drop the speech before the pose is taken, and again right before rolling (a later milestone line
            // would otherwise pop up mid-clip). The same hook the screenshot run uses.
            DismissVegaForCapture();

            // Reach the requested scene.
            SpaceView space = null;
            switch (clip.scene)
            {
                case "space":
                case "land":
                    boot.Network.SendEnterSpace();
                    yield return WaitUntil(() => boot.InSpace, 25f);
                    yield return new WaitForSecondsRealtime(ChunkSettle);
                    space = FindAnyObjectByType<SpaceView>();
                    break;

                case "surface":
                    yield return PrepareSurface(boot, clip);
                    bool ready = false;
                    yield return PlaceOnSurface(boot, clip, r => ready = r);
                    if (!ready)
                    {
                        Debug.LogWarning($"[Clip] {clip.name}: no safe footing — recording the spawn view anyway.");
                    }

                    // The server derives "aboard" from the reported position (its environment tick), and the client's
                    // interior fill, sky exposure and haze all key off that flag — a clip rolled while it still reads
                    // aboard shows a cabin-lit, haze-free, weather-free world. Give the round trip a moment.
                    yield return WaitUntil(() => !boot.Aboard, 6f);
                    if (boot.Aboard)
                    {
                        var pcState = FindAnyObjectByType<PlayerController>()?.CaptureDebugState();
                        Debug.LogWarning($"[Clip] {clip.name}: still flagged aboard after the pose — the frame will miss the outdoor haze and weather. {pcState}");
                    }

                    yield return DressSurface(boot, clip); // ClipDirector.WaterStage.cs
                    if (clip.astronaut)
                    {
                        FindAnyObjectByType<PlayerController>()?.Capture.SetCaptureThirdPerson(true); // the avatar in the frame, for scale
                    }

                    break;

                // "cockpit" (and any unknown scene): a fresh world spawns the player INSIDE the ship cockpit on
                // the surface, so the spawn view IS the cockpit — just settle, optionally open the menu, and record.
                default:
                    yield return new WaitForSecondsRealtime(ChunkSettle);
                    if (clip.openMenu)
                    {
                        var menu = FindAnyObjectByType<GameMenu>();
                        if (menu != null)
                        {
                            menu.SetMenuOpen(true);
                            Cursor.visible = false; // the OS cursor isn't in the capture anyway
                            yield return new WaitForSecondsRealtime(1f);
                        }
                    }

                    break;
            }

            // Pin the time of day and/or the weather when the clip asks for it (#2405), then snap every smoothed look
            // (weather easing, adaptation, wet ground …) so the first frame is already settled and a re-run of the same
            // seed comes out identical.
            if (clip.timeOfDay >= 0f || !string.IsNullOrEmpty(clip.weather))
            {
                boot.SetCaptureEnvironment(clip.timeOfDay >= 0f ? clip.timeOfDay : (float?)null, clip.weather ?? string.Empty);
                yield return new WaitForSecondsRealtime(1f);
            }

            // Still extras (#2765): admin intents (a summoned giant, a begging herd …), a wait for the spawn ring to fill,
            // and — for a creature still — the pick of the creature to frame.
            yield return SendAdminCommands(boot, clip);
            if (clip.settleSeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(clip.settleSeconds);
            }

            if (string.Equals(clip.camera, "subject", StringComparison.OrdinalIgnoreCase))
            {
                yield return WaitForSubject(clip);
            }

            boot.ShowMessage(string.Empty); // the admin answers ("time set", "teleported") would linger in a HUD clip's toast
            DismissVegaForCapture();
            if (string.Equals(clip.camera, "rig", StringComparison.OrdinalIgnoreCase))
            {
                _pc = FindAnyObjectByType<PlayerController>();
                ComputeRigPose(clip, out _, out _); // the air and the eye settle where the camera will hang
                yield return new WaitForSecondsRealtime(0.5f);
            }

            boot.RequestCaptureSnap();
            yield return null;

            // A cutscene clip (#2468): the director plays the scene locally (no server, no ledger) and the recording films it.
            if (!string.IsNullOrEmpty(clip.cutscene))
            {
                int slash = clip.cutscene.IndexOf('/');
                var director = _boot != null ? _boot.Views.Director : null;
                if (slash > 0 && director != null
                    && director.PlayLocal(clip.cutscene.Substring(0, slash), clip.cutscene.Substring(slash + 1)))
                {
                    yield return WaitUntil(() => director.Playing, 10f);
                }
                else
                {
                    Debug.LogWarning($"[Clip] {clip.name}: cutscene '{clip.cutscene}' could not be played (format <pack>/<id>, director present, id known).");
                }
            }

            if (string.Equals(clip.scene, "land", StringComparison.OrdinalIgnoreCase) && space != null)
            {
                yield return RecordLandingClip(clip, clipDir, boot, space);
            }
            else
            {
                yield return RecordClip(clip, clipDir, space);
            }

            Debug.Log("[Clip] Done.");
            Quit(0);
        }

        /// <summary>Drops queued VEGA speech, the panel and the staged prologue cinematic (its camera override) — an
        /// unattended clip must film the pose, not the onboarding. No-op before the panel exists.</summary>
        private static void DismissVegaForCapture() => FindAnyObjectByType<VegaPanel>()?.DismissSpeechForCapture();

        /// <summary>Step the on-foot player out of the spawn hull to the clip's pose (#2405): open, dry ground near the
        /// ship by default (terrain-aware, like <see cref="ScreenshotDirector"/>), or a cave / under water / a forest /
        /// a shore / a ridge when the manifest asks for one — falling back to the spawn pose when no such spot is
        /// streamed in. Reports whether a safe pose was reached. The snap is repeated every ¾ s until the player is
        /// settled, because a grid-chosen spot can sit on a chunk whose collider is still cooking.</summary>
        private IEnumerator PlaceOnSurface(GameBootstrap boot, ClipSpec clip, Action<bool> done)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null)
            {
                done(false);
                yield break;
            }

            // The settle freeze after the spawn snap pins the body to the spawn every frame until the floor chunk is in
            // or its grace runs out — a pose taken inside it is undone the next frame, the player stays in the hull,
            // and the server keeps counting them aboard (no haze, no weather, interior fill). Wait it out first.
            yield return WaitUntil(() => !pc.IsSettling, 20f);
            if (pc.IsSettling)
            {
                Debug.LogWarning($"[Clip] {clip.name}: the spawn settle freeze did not release — the pose may not take.");
            }

            // Then let a few position reports go out FROM the spawn: the server drops every report farther than 64 m
            // from the spawn until one arrives near it (#865, the spawn-adoption gate) — a cave pose 50 m down taken on
            // the first free frame would be refused for the whole clip, and the server would keep us aboard.
            yield return new WaitForSecondsRealtime(0.6f);

            // And wait for the chunks: the freeze also lifts on its 8 s grace with nothing streamed yet (a loaded
            // machine), and a pose search over zero cells falls back to the spawn pose on the far-terrain mesh. The
            // world counts as here once the spawn cell itself is known and the stream has gone quiet.
            yield return WaitUntil(() =>
            {
                var at = boot.PlayerPosition;
                return boot.World != null
                       && boot.World.TryGetBlock(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y), Mathf.FloorToInt(at.z), out _)
                       && boot.TimeSinceLastChunk >= 0.6f && boot.PendingMeshCount <= 6;
            }, 30f);

            var p = boot.PlayerPosition;
            var anchor = new Vector3(p.x, p.y, p.z);
            string pose = (clip.pose ?? string.Empty).Trim().ToLowerInvariant();
            bool underwater = pose == "underwater";
            bool placed = false;
            float t = 0f;
            float sincePlace = float.MaxValue;
            while (t < CaptureReadyTimeout)
            {
                if (!placed || sincePlace > 0.75f)
                {
                    placed = pc.Capture.PlaceForCapturePose(pose, anchor, pitch: underwater ? 0f : 4f);
                    sincePlace = 0f;
                    Debug.Log($"[Clip] pose '{pose}' placed={placed}: {pc.CaptureDebugState()}");
                    if (!placed && pose.Length > 0 && pose != "spawn")
                    {
                        Debug.LogWarning($"[Clip] {clip.name}: no '{pose}' spot near the spawn — using the spawn pose.");
                        pose = "spawn";
                        underwater = false;
                        continue;
                    }
                }

                bool alive = !boot.AwaitingRespawnConfirm && boot.Health > 0f;
                bool settled = underwater
                    ? pc.IsHeadUnderwater()
                    : pc.IsCaptureGrounded && !pc.IsHeadUnderwater();
                if (placed && settled && alive)
                {
                    yield return new WaitForSecondsRealtime(ChunkSettle);
                    done(true);
                    yield break;
                }

                t += Time.unscaledDeltaTime;
                sincePlace += Time.unscaledDeltaTime;
                yield return null;
            }

            done(false);
        }

        /// <summary>The capture loop: fix the frame clock, then write exactly one frame + one slice of audio per
        /// iteration. Per frame it applies the diegetic motion (ship cruise / character walk — all client-side,
        /// so deterministic under captureFramerate) and the recording-camera move, before the frame is rendered.</summary>
        private IEnumerator RecordClip(ClipSpec clip, string clipDir, SpaceView space)
        {
            string framesDir = Path.Combine(clipDir, "frames");
            Directory.CreateDirectory(framesDir);

            var pc = FindAnyObjectByType<PlayerController>();
            _pc = pc;
            Camera viewCam = pc != null ? pc.Camera : Camera.main;
            string cam = (clip.camera ?? "static").ToLowerInvariant();
            ClipLiveLens live = TakeLiveLens(clip, cam, viewCam); // -clipLiveView: the game's own picture (ClipDirector.LiveView.cs)
            Camera hudFreeSource = (clip.hud || live != null) ? null : viewCam;
            if (hudFreeSource == null && live == null && !clip.hud)
            {
                Debug.LogWarning("[Clip] No view camera found — falling back to full-frame (HUD) capture.");
            }

            int fps = clip.fps > 0 ? clip.fps : 30;
            int totalFrames = ViewFrames(clip, ParadeFrames(clip, viewCam, Mathf.Max(1, Mathf.RoundToInt(clip.lengthSeconds * fps)))); // ClipDirector.Parade.cs
            MeasureSite(clip); // ClipDirector.Views.cs
            string wavPath = Path.Combine(clipDir, "audio.wav");
            yield return SettleLiveLens(live, clip, cam, viewCam);

            // Cockpit menu navigation: step through the requested tabs over the clip so the menu reads as
            // interactive (the OS cursor isn't captured, but the panel changes ARE visible).
            bool cycleTabs = clip.openMenu && clip.menuTabs != null && clip.menuTabs.Length > 0;
            GameMenu menu = cycleTabs ? FindAnyObjectByType<GameMenu>() : null;
            int lastSeg = -1;

            using (var twin = LiveTwin(live, clip, clipDir, viewCam))
            using (var writer = new ClipFrameWriter(framesDir, ClipWidth, ClipHeight, hudFreeSource))
            {
                writer.RendererIndex = FindAnyObjectByType<AppShell>()?.Settings?.RendererIndex ?? -1; // the preset's SSAO tier
                writer.FieldOfView = clip.fov; // a still's own lens (#2765); 0 = the view camera's
                Time.captureFramerate = (live != null && totalFrames == 1) || StandsForViews(clip) ? LiveStillFps : fps;
                writer.StartAudio();

                for (int f = 0; f < totalFrames; f++)
                {
                    float u = totalFrames > 1 ? f / (float)(totalFrames - 1) : 0f;
                    yield return NextSpecies(clip, live, f); // ClipDirector.Species.cs
                    yield return NextInParade(live, f); // ClipDirector.Parade.cs
                    yield return NextView(clip, live, viewCam, cam, f); // ClipDirector.Views.cs
                    yield return SayVegaLine(clip, f); // ClipDirector.Vega.cs

                    if (menu != null)
                    {
                        int seg = Mathf.Clamp(Mathf.FloorToInt(u * clip.menuTabs.Length), 0, clip.menuTabs.Length - 1);
                        if (seg != lastSeg)
                        {
                            menu.SwitchFromUi(clip.menuTabs[seg]);
                            lastSeg = seg;
                        }
                    }

                    ApplyDiegeticMotion(clip, cam, space, pc, u);
                    FireCue(clip, viewCam, f, fps); // ClipDirector.Cues.cs
                    ShowHeldItem(clip, viewCam, f); // ClipDirector.HeldItems.cs

                    Vector3 cpos = default;
                    Quaternion crot = Quaternion.identity;
                    bool overridePose = (hudFreeSource != null || live != null)
                        && ComputeCameraPose(cam, clip, viewCam, u, out cpos, out crot);
                    live?.Hold(overridePose, cpos, crot);

                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame(overridePose, cpos, crot);
                    twin?.CaptureFrame(overridePose, cpos, crot);
                }

                Time.captureFramerate = 0;
                EndParade();
                space?.SetFlightThrottle(-1f); // release the forced controls
                pc?.ClearWalkInput();

                string wrote = writer.FinishAudio(wavPath);
                Debug.Log($"[Clip] {clip.name}: wrote {writer.FrameCount} frames to {framesDir}; audio={(wrote ?? "(none)")}");
            }

            if (live != null)
            {
                Destroy(live.gameObject);
            }

            if (_readbackCheck)
            {
                yield return new WaitForEndOfFrame();
                Texture2D check = null;
                yield return GpuReadback.CaptureScreen(0, TextureFormat.RGB24, t => check = t);
                if (check != null)
                {
                    File.WriteAllBytes(Path.Combine(clipDir, "readback_check.png"), check.EncodeToPNG());
                    Destroy(check);
                    Debug.Log("[Clip] readback_check.png written through the async readback path.");
                }
                else
                {
                    Debug.LogWarning("[Clip] readback check failed — no texture came back.");
                }
            }
        }

        /// <summary>Records the "land" scene as a small captured state machine: cruise toward the body, open the
        /// landing-pad chooser (the "pick a spot" beat), hold on the map, then commit a touchdown and film the
        /// descent until the ship leaves space. Always full-frame (the pad map + HUD are part of the shot), so the
        /// nebula/stars come through too. Phase lengths are framed in frames so they stay deterministic under
        /// captureFramerate.</summary>
        private IEnumerator RecordLandingClip(ClipSpec clip, string clipDir, GameBootstrap boot, SpaceView space)
        {
            string framesDir = Path.Combine(clipDir, "frames");
            Directory.CreateDirectory(framesDir);

            int fps = clip.fps > 0 ? clip.fps : 30;
            int reachCap = Mathf.RoundToInt(16f * fps);   // max time to cruise toward the planet
            int padWaitCap = Mathf.RoundToInt(6f * fps);  // max wait for the pad map to render
            int descentCap = Mathf.RoundToInt(6f * fps);  // max descent (fly-down) film time
            int surfaceTail = Mathf.RoundToInt(6f * fps); // arrival on the surface after leaving space
            string wavPath = Path.Combine(clipDir, "audio.wav");

            // Always HUD/full-frame: the landing-pad map + descent HUD are screen-space and must be in the shot.
            using (var writer = new ClipFrameWriter(framesDir, ClipWidth, ClipHeight, null))
            {
                Time.captureFramerate = fps;
                writer.StartAudio();

                // 1) Gentle approach: steer at the nearest PLANET but throttle DOWN before landing range so the
                //    planet grows in view and the ship STAYS in space (a full-speed dive auto-leaves space — the
                //    bug that killed the descent). Stop once we're ~1.6× the landing range away.
                for (int i = 0; i < reachCap; i++)
                {
                    float ratio = space.CaptureSteerToNearestBody(0.6f);
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                    if (ratio >= 0f && ratio <= 1.6f)
                    {
                        break;
                    }
                }

                space.SetFlightThrottle(0f);

                // 2) Open the planet/pad map and wait for it to render.
                bool opened = space.CaptureOpenLandMap();
                for (int i = 0; i < padWaitCap && !space.CaptureLandMapShowing; i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                }

                Debug.Log($"[Clip] land: opened={opened} mapShowing={space.CaptureLandMapShowing}");

                // 3) A short beat on the map, then a synthetic cursor glides onto a free pad and "clicks" it.
                for (int i = 0; i < Mathf.RoundToInt(0.7f * fps); i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                }

                if (space.CaptureBeginPadClick())
                {
                    int moveF = Mathf.RoundToInt(1.3f * fps);
                    for (int i = 0; i < moveF; i++)
                    {
                        space.CaptureCursorProgress(moveF > 1 ? i / (float)(moveF - 1) : 1f);
                        yield return new WaitForEndOfFrame();
                        writer.CaptureFrame();
                    }

                    for (int i = 0; i < Mathf.RoundToInt(0.4f * fps); i++) // press beat
                    {
                        yield return new WaitForEndOfFrame();
                        writer.CaptureFrame();
                    }

                    space.CaptureCommitPadClick();
                }
                else
                {
                    space.CaptureLandOnPad(0);
                }

                // 4) Film straight through the touchdown: the leave-space transition, the loading, and the arrival
                //    ON the planet surface. boot.InSpace flips almost instantly (the fly-down isn't gated by it),
                //    so we capture a FIXED window rather than polling — that's what reads as "the landing".
                int postLand = descentCap + surfaceTail;
                for (int i = 0; i < postLand; i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                }

                Debug.Log($"[Clip] land: post-land {postLand} frames captured, inSpace={boot.InSpace}");

                Time.captureFramerate = 0;
                space.SetFlightThrottle(-1f);
                string wrote = writer.FinishAudio(wavPath);
                Debug.Log($"[Clip] {clip.name}: wrote {writer.FrameCount} frames to {framesDir}; audio={(wrote ?? "(none)")}");
            }
        }

        /// <summary>Apply the clip's in-world motion for frame fraction <paramref name="u"/> (0..1): ship heading /
        /// pitch / throttle in space, or walk + look on the surface. All of this is client-side.</summary>
        private static void ApplyDiegeticMotion(ClipSpec clip, string cam, SpaceView space, PlayerController pc, float u)
        {
            if (space != null)
            {
                if (clip.starDistances != null && clip.starDistances.Length > 0)
                {
                    space.CaptureAtStar(clip.starDistances[Mathf.RoundToInt(u * (clip.starDistances.Length - 1))], clip.starSide, clip.starLook);
                }

                if (cam == "yaw_sweep")
                {
                    space.SetFlightYaw(Mathf.Lerp(clip.yawStart, clip.yawEnd, u));
                }

                if (Mathf.Abs(clip.shipPitch) > 0.001f)
                {
                    space.SetFlightPitch(clip.shipPitch);
                }

                if (clip.shipThrottle > 0f)
                {
                    space.SetFlightThrottle(clip.shipThrottle);
                }
            }

            if (pc != null && string.Equals(clip.scene, "surface", StringComparison.OrdinalIgnoreCase))
            {
                if (Mathf.Abs(clip.walkForward) > 0.001f || Mathf.Abs(clip.walkStrafe) > 0.001f)
                {
                    pc.SetWalkInput(clip.walkStrafe, clip.walkForward);
                }

                if (Mathf.Abs(clip.lookYawStart - clip.lookYawEnd) > 0.001f || Mathf.Abs(clip.lookPitch) > 0.001f)
                {
                    pc.SetLookAngles(Mathf.Lerp(clip.lookYawStart, clip.lookYawEnd, u), clip.lookPitch);
                }
            }
        }

        /// <summary>Compute the recording camera's pose for a cinematic move (orbit / dolly / pan) relative to the
        /// live view camera at frame fraction <paramref name="u"/>, or for a still camera (rig / subject, #2765). Returns
        /// false for static / yaw_sweep (the clone just mirrors the live view) and when a subject cannot be framed.</summary>
        private bool ComputeCameraPose(string cam, ClipSpec clip, Camera viewCam, float u,
            out Vector3 pos, out Quaternion rot)
        {
            if (ParadePose(out pos, out rot))
            {
                return true;
            }

            rot = default;
            if (viewCam == null)
            {
                return false;
            }

            Transform vt = viewCam.transform;
            switch (cam)
            {
                case "orbit":
                    OrbitPose(clip, vt, u, out pos, out rot);
                    return true;

                case "dolly":
                {
                    pos = vt.position + vt.forward * (clip.dollyDistance * u);
                    rot = vt.rotation;
                    return true;
                }

                case "pan":
                {
                    pos = vt.position;
                    rot = vt.rotation * Quaternion.Euler(
                        Mathf.Lerp(clip.pitchStart, clip.pitchEnd, u),
                        Mathf.Lerp(clip.yawStart, clip.yawEnd, u),
                        0f);
                    return true;
                }

                case "rig":
                    return ComputeRigPose(clip, out pos, out rot);

                case "site":
                    return ComputeSitePose(clip, viewCam, out pos, out rot); // ClipDirector.Views.cs

                case "subject":
                    return TryFrameSubject(clip, out pos, out rot);

                case "cabin":
                    return ComputeCabinPose(clip, out pos, out rot); // ClipDirector.Cabin.cs

                default:
                    return false; // static / yaw_sweep
            }
        }

        private static void OrbitPose(ClipSpec clip, Transform view, float u, out Vector3 pos, out Quaternion rot)
        {
            Vector3 focus = view.position + view.forward * clip.orbitRadius;
            float ang = Mathf.Lerp(clip.yawStart, clip.yawEnd, u) * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * clip.orbitRadius
                             + Vector3.up * clip.orbitHeight;
            pos = focus + offset;
            rot = Quaternion.LookRotation((focus - pos).normalized, Vector3.up);
        }

        /// <summary>World options for a capture world: the full Peaceful preset (PlanetEnemies + UFOs + SpaceNpcs
        /// off AND SpaceCombat=false — so nothing shoots the ship in space either), planet-pinned for surface
        /// clips. This is why a clip is never interrupted or fast-forwarded by hostiles.</summary>
        private static WorldCreationOptions CaptureWorldOptions(ClipSpec clip)
        {
            var opts = WorldCreationOptions.Peaceful();
            if (clip != null && string.Equals(clip.scene, "surface", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(clip.planet))
            {
                opts.StartPlanetType = clip.planet;
            }

            if (clip != null && clip.creatures >= 0)
            {
                opts.Creatures = Mathf.Clamp(clip.creatures, 0, 4); // a creature still asks for Extreme (#2765)
            }

            if (clip != null && clip.giantWrecks >= 0)
            {
                opts.GiantWrecks = Mathf.Clamp(clip.giantWrecks, 0, WorldCreationOptions.Freq.Length - 1);
            }

            if (clip != null && clip.planetEnemies >= 0)
            {
                opts.PlanetEnemies = Mathf.Clamp(clip.planetEnemies, 0, 3); // a guardian giant wakes only where machines are active
            }

            // No main story and no tutorial (#2765): since the story packs (#2468) the server starts the prologue cutscene a
            // few seconds into a fresh world — after VEGA was dismissed — and its camera takes over the live view, so every
            // "static" clip filmed the flight around the ship. A cutscene clip keeps the story (it plays its scene locally).
            if (clip != null && string.IsNullOrEmpty(clip.cutscene))
            {
                opts.Stories.StoryId = BlocksBeyondTheStars.Shared.Story.StoryRegistry.NoneStoryId;
                opts.Stories.Tutorial = Array.IndexOf(WorldStoryOptions.TutorialCliWords, "off");
            }

            return opts;
        }

        /// <summary>Before the pose (#2765): send the player to the clip's site (<c>/tp &lt;kind&gt;</c>), pin the clock on the
        /// server and the sky on the client — so the day-active animals are awake and the sun already stands where the frame
        /// will see it — and hand the sun's direction to the vista pose. The sky is pinned again after the pose, from the
        /// final longitude, as before.</summary>
        private IEnumerator PrepareSurface(GameBootstrap boot, ClipSpec clip)
        {
            var pc = FindAnyObjectByType<PlayerController>();
            if (!string.IsNullOrEmpty(clip.poi))
            {
                Vector3 before = boot.PlayerPosition;
                boot.Network.SendAdminCommand("teleport_to_named", stringArg: clip.poi.Trim());
                yield return WaitUntil(() => (boot.PlayerPosition - before).sqrMagnitude > 64f, 10f);
                if ((boot.PlayerPosition - before).sqrMagnitude > 64f)
                {
                    Debug.Log($"[Clip] {clip.name}: /tp {clip.poi} → ({boot.PlayerPosition.x:F0}, {boot.PlayerPosition.y:F0}, {boot.PlayerPosition.z:F0})");
                    if (pc != null)
                    {
                        pc.Capture.CaptureVistaFavorsBuilt = true;
                    }
                }
                else
                {
                    Debug.LogWarning($"[Clip] {clip.name}: /tp {clip.poi} did not move the player — no such site on this world; shooting near the spawn.");
                    if (string.Equals(clip.pose, "here", StringComparison.OrdinalIgnoreCase))
                    {
                        clip.pose = "vista"; // "here" would keep the player in the hull
                    }
                }
            }

            if (clip.timeOfDay >= 0f)
            {
                boot.Network.SendAdminCommand("set_time",
                    stringArg: clip.timeOfDay.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }

            if (!string.IsNullOrEmpty(clip.weather))
            {
                boot.Network.SendAdminCommand("set_weather", stringArg: clip.weather); // a precipitation form is refused there — harmless
            }

            if (clip.timeOfDay >= 0f || !string.IsNullOrEmpty(clip.weather))
            {
                boot.SetCaptureEnvironment(clip.timeOfDay >= 0f ? clip.timeOfDay : (float?)null, clip.weather ?? string.Empty);
                yield return new WaitForSecondsRealtime(1f);
            }

            _sunDir = SunDirection();
            if (pc != null)
            {
                pc.Capture.CaptureSunDirection = _sunDir;
            }
        }

        /// <summary>The direction toward the brightest lit directional light — the sun by day — or null when none is lit.</summary>
        internal static Vector3? SunDirection()
        {
            Light best = null;
            foreach (var l in FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional && l.isActiveAndEnabled && (best == null || l.intensity > best.intensity))
                {
                    best = l;
                }
            }

            return best != null && best.intensity > 0.05f ? -best.transform.forward : (Vector3?)null;
        }

        /// <summary>Sends the clip's admin intents (#2765), each <c>"&lt;command&gt; [argument]"</c> as the chat would send it
        /// (e.g. <c>summon_giant sandworm</c>, <c>summon_biped</c>). The singleplayer host is the world's admin.</summary>
        private static IEnumerator SendAdminCommands(GameBootstrap boot, ClipSpec clip)
        {
            if (clip.adminCommands == null)
            {
                yield break;
            }

            foreach (string line in clip.adminCommands)
            {
                string text = (line ?? string.Empty).Trim();
                if (text.Length == 0)
                {
                    continue;
                }

                int space = text.IndexOf(' ');
                string command = space > 0 ? text.Substring(0, space) : text;
                string arg = space > 0 ? text.Substring(space + 1).Trim() : null;
                boot.Network.SendAdminCommand(command, stringArg: arg);
                Debug.Log($"[Clip] {clip.name}: admin {command} {arg}");
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        private AtmosphereProbe _lensProbe;

        /// <summary>A camera away from the player's eye does not focus on what the player looks at, nor adapt to the shade the
        /// player stands in: both would blur and brighten a picture taken from above a roof.</summary>
        private void FreeLens()
        {
            LookProbe.FocusBlurOff = true;
            if (_lensProbe == null)
            {
                _lensProbe = FindAnyObjectByType<AtmosphereProbe>();
            }

            if (_lensProbe != null)
            {
                _lensProbe.AdaptationEnabled = false;
            }
        }

        /// <summary>The "rig" still camera (#2765): camHeight above the player's eye, camBack behind and camSide to the right
        /// of it, looking along the player's heading and camPitch below the horizon. A spot inside a block is pulled back
        /// toward the eye until it is open.</summary>
        private bool ComputeRigPose(ClipSpec clip, out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = Quaternion.identity;
            if (_pc == null)
            {
                return false;
            }

            FreeLens();
            Vector3 eye = _pc.Capture.CaptureEyePosition;
            float yaw = _pc.transform.eulerAngles.y;
            var heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 target = eye + Vector3.up * clip.camHeight - heading * Vector3.forward * clip.camBack + heading * Vector3.right * clip.camSide;
            pos = target;
            for (float t = 1f; t > 0f && !_pc.Capture.IsCaptureCellOpen(pos); t -= 0.1f)
            {
                pos = Vector3.Lerp(eye, target, t - 0.1f);
            }

            rot = Quaternion.Euler(clip.camPitch, yaw, 0f);
            if (_boot != null)
            {
                _boot.CaptureLens = pos;
            }

            return true;
        }

        /// <summary>Yaw and pitch offsets (degrees) toward the four edges of a subject still's frame — what must be clear in
        /// front of the lens.</summary>
        private static readonly (float Yaw, float Pitch)[] LensEdges = { (-28f, 0f), (28f, 0f), (0f, -14f), (0f, 14f) };

        /// <summary>Waits (up to 45 s) until <see cref="TryFrameSubject"/> finds a creature to frame — the server fills the
        /// spawn ring around the player over the first seconds — and remembers it, so the recorded frame frames that one.</summary>
        private IEnumerator WaitForSubject(ClipSpec clip)
        {
            _pc = FindAnyObjectByType<PlayerController>();
            for (float t = 0f; t < 45f; t += 0.5f)
            {
                _subjectId = null;
                if (TryFrameSubject(clip, out _, out _))
                {
                    Debug.Log($"[Clip] {clip.name}: subject {_subjectId} after {t:F1} s ({_boot?.Creatures.Length ?? 0} creatures around)");
                    yield break;
                }

                yield return new WaitForSecondsRealtime(0.5f);
            }

            Debug.LogWarning($"[Clip] {clip.name}: no {clip.subject} to frame within 45 s — recording the view. {SubjectCensus(clip)}");
        }

        /// <summary>Why no creature could be framed (#2765): how many were around and what ruled each out, for the log.</summary>
        private string SubjectCensus(ClipSpec clip)
        {
            if (_boot == null || _pc == null)
            {
                return "(no world)";
            }

            bool wantGiant = string.Equals(clip.subject, "giant", StringComparison.OrdinalIgnoreCase);
            bool underwater = _pc.IsHeadUnderwater();
            Vector3 eye = _pc.Capture.CaptureEyePosition;
            int total = 0, asleep = 0, owned = 0, kind = 0, habitat = 0, undrawn = 0, far = 0, near = 0;
            foreach (var c in _boot.Creatures)
            {
                if (c == null)
                {
                    continue;
                }

                total++;
                bool giant = c.GiantHeight > 0f;
                if (c.Asleep || c.Frozen)
                {
                    asleep++;
                }
                else if (!string.IsNullOrEmpty(c.OwnerId))
                {
                    owned++;
                }
                else if (giant != wantGiant)
                {
                    kind++;
                }
                else if (c.Habitat == "Cave" || ((c.Habitat == "Water") != underwater && c.Habitat != "Amphibian"))
                {
                    habitat++;
                }
                else if (!CreatureView.TryBounds(c.Id, out var b))
                {
                    undrawn++;
                }
                else if (Vector3.Distance(eye, b.center) > (giant ? 260f : 55f))
                {
                    far++;
                }
                else
                {
                    near++; // a candidate — every camera spot around it failed (blocked, closed in, no clear lens)
                }
            }

            return $"creatures={total} asleep={asleep} owned={owned} otherKind={kind} habitat={habitat} undrawn={undrawn} far={far} candidates={near}";
        }

        /// <summary>The "subject" still camera (#2765): frames a creature (or, for subject "giant", a giant). Candidates are
        /// awake, wild, drawn and near the player — the one picked by <see cref="WaitForSubject"/> when it still qualifies.
        /// Sixteen camera spots around each, at the distance that makes it fill subjectFill of the frame height, are tried:
        /// the spot must be open with ground below, see the creature, and have land behind it. Scored by a long background,
        /// size, the creature's face toward the camera and the sun behind the camera. The camera then turns so the creature
        /// sits on a third line and looks into the frame.</summary>
        private bool TryFrameSubject(ClipSpec clip, out Vector3 pos, out Quaternion rot)
        {
            pos = default;
            rot = Quaternion.identity;
            if (_boot == null || _pc == null)
            {
                return false;
            }

            bool wantGiant = string.Equals(clip.subject, "giant", StringComparison.OrdinalIgnoreCase);
            float vFov = clip.fov > 0f ? clip.fov : (_pc.Camera != null ? _pc.Camera.fieldOfView : 70f);
            float tanHalf = Mathf.Tan(vFov * 0.5f * Mathf.Deg2Rad);
            float thirdYaw = Mathf.Atan(tanHalf * ((float)ClipWidth / ClipHeight) / 3f) * Mathf.Rad2Deg;
            Vector3 eye = _pc.Capture.CaptureEyePosition;
            bool underwater = _pc.IsHeadUnderwater();
            float bestScore = float.NegativeInfinity;
            string bestId = null;
            Vector3 bestPos = default, bestLook = Vector3.forward, bestFacing = Vector3.zero;

            // A second pass only when the first one looked for the picked creature alone.
            bool picked = _subjectId != null;
            for (int pass = 0; pass < (picked ? 2 : 1) && bestId == null; pass++)
            {
                foreach (var c in _boot.Creatures)
                {
                    // First pass: the creature already picked, while it still qualifies; then anyone.
                    if (c == null || (pass == 0 && _subjectId != null && c.Id != _subjectId) || _shownSpecies.Contains(c.SpeciesId))
                    {
                        continue;
                    }

                    bool giant = c.GiantHeight > 0f;
                    if (c.Asleep || c.Frozen || !string.IsNullOrEmpty(c.OwnerId) || giant != wantGiant
                        || c.Habitat == "Cave" || ((c.Habitat == "Water") != underwater && c.Habitat != "Amphibian")
                        || !CreatureView.TryBounds(c.Id, out var b))
                    {
                        continue;
                    }

                    float fromPlayer = Vector3.Distance(eye, b.center);
                    if (fromPlayer > (giant ? 260f : 55f))
                    {
                        continue;
                    }

                    float h = Mathf.Max(b.size.y, 0.3f), w = Mathf.Max(b.size.x, b.size.z);
                    float extent = Mathf.Max(h, w * 0.55f);
                    float dist = Mathf.Clamp(extent / Mathf.Clamp(clip.subjectFill, 0.1f, 0.9f) / (2f * tanHalf), 1.8f, giant ? 140f : 30f);
                    bool faces = CreatureView.TryFacing(c.Id, out var facing);
                    // Camera spots: sixteen around the creature at the framing distance — or, for a giant, which walks out
                    // where no chunks are streamed (130–210 m away), nine beside the player looking out at it; its size in the
                    // frame then comes from the still's lens (a long one, a small fov).
                    int spots = giant ? 9 : 16;
                    for (int i = 0; i < spots; i++)
                    {
                        Vector3 cam;
                        if (giant)
                        {
                            float ga = i * 45f * Mathf.Deg2Rad;
                            cam = eye + Vector3.up * 2.5f + (i == 0 ? Vector3.zero : new Vector3(Mathf.Sin(ga), 0f, Mathf.Cos(ga)) * 5f);
                        }
                        else
                        {
                            float ang = i * 22.5f * Mathf.Deg2Rad;
                            // About the creature's own height: the horizon runs behind it and the land beyond shows.
                            cam = b.center + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * dist + Vector3.up * (h * 0.05f + 0.15f);
                        }

                        if (!_pc.Capture.IsCaptureCellOpen(cam, underwater))
                        {
                            continue;
                        }

                        Vector3 to = b.center - cam;
                        float len = to.magnitude;
                        Vector3 look = to / len;
                        // The body is no voxel, so a clear view stops just short of it.
                        if (_pc.Capture.CaptureSightDistance(cam, look, len, underwater) < len - (w * 0.5f + 0.2f))
                        {
                            continue;
                        }

                        // Nothing right in front of the lens at the frame's edges either (a trunk, a rock, a cave wall).
                        int blockedEdges = 0;
                        foreach (var (ey, ep) in LensEdges)
                        {
                            var edge = Quaternion.AngleAxis(ey, Vector3.up) * Quaternion.AngleAxis(ep, Vector3.Cross(Vector3.up, look)) * look;
                            if (_pc.Capture.CaptureSightDistance(cam, edge, 4f, underwater) < 3.5f)
                            {
                                blockedEdges++;
                            }
                        }

                        if (blockedEdges >= 2)
                        {
                            continue;
                        }

                        var flat = new Vector3(look.x, 0f, look.z).normalized;
                        float behind = _pc.Capture.CaptureSightDistance(b.center + look * (w * 0.6f + 0.3f), look, 80f, underwater);
                        float ground = _pc.Capture.CaptureSightDistance(cam, Vector3.down, 12f, underwater);
                        float score = Mathf.Log(1f + behind) * 3f + Mathf.Min(extent, 6f) * 1.5f - Mathf.Abs(fromPlayer - 18f) * 0.03f
                                      - (ground >= 12f && !underwater ? 6f : 0f) - blockedEdges * 4f;
                        if (faces)
                        {
                            score += Vector3.Dot(facing, -flat) * 6f; // its face, not its back
                        }

                        if (_sunDir is Vector3 sun)
                        {
                            var s = new Vector3(sun.x, 0f, sun.z);
                            if (s.sqrMagnitude > 1e-4f)
                            {
                                float into = Vector3.Dot(flat, s.normalized);
                                score += into > 0.6f ? -8f : into < 0f ? 3f : 0f;
                            }
                        }

                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestId = c.Id;
                            bestPos = cam;
                            bestLook = look;
                            bestFacing = faces ? facing : Vector3.zero;
                        }
                    }
                }

                if (bestId == null)
                {
                    _subjectId = null; // the picked one walked off or behind a tree — the second pass takes anyone
                }
            }

            if (bestId == null)
            {
                return false;
            }

            _subjectId = bestId;
            var view = Quaternion.LookRotation(bestLook, Vector3.up);
            // Rule of thirds: turning the camera right moves the creature to the left third — do that when it faces right,
            // so it looks into the frame.
            float side = Vector3.Dot(bestFacing, view * Vector3.right) < 0f ? -1f : 1f;
            rot = Quaternion.AngleAxis(side * thirdYaw, Vector3.up) * view;
            pos = bestPos;
            return true;
        }

        /// <summary>Records the boot chain itself: from the first frame through the studio splash → title splash →
        /// main menu, then "clicks" New Game (starts a world) and films the loading screen until the world is
        /// ready. Always full-frame (it is all screen-space UI). The splash chain advances on scaled time
        /// (Time.deltaTime), so captureFramerate keeps it at natural pace.</summary>
        private IEnumerator RecordIntroClip(ClipSpec clip, string clipDir, AppShell shell)
        {
            string framesDir = Path.Combine(clipDir, "frames");
            Directory.CreateDirectory(framesDir);

            int fps = clip.fps > 0 ? clip.fps : 30;
            int menuWaitCap = Mathf.RoundToInt(15f * fps); // max wait for the splash chain to reach the menu
            int menuHold = Mathf.RoundToInt(2.5f * fps);   // dwell on the menu before "clicking" New Game
            int loadCap = Mathf.RoundToInt(12f * fps);     // max wait for the world to load
            int tail = Mathf.RoundToInt(1.5f * fps);       // a moment of the loaded world
            string wavPath = Path.Combine(clipDir, "audio.wav");

            using (var writer = new ClipFrameWriter(framesDir, ClipWidth, ClipHeight, null))
            {
                Time.captureFramerate = fps;
                writer.StartAudio();

                // 1) Studio + splash chain → main menu.
                for (int i = 0; i < menuWaitCap && shell.Phase != ShellPhase.MainMenu; i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                }

                // 2) Dwell on the menu.
                for (int i = 0; i < menuHold; i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                }

                // 3) "Click" New Game — start a fresh (peaceful) world.
                DeleteLeftoverClipWorlds(); // #2417
                _worldName = WorldName + "_intro";
                LocalServerLauncher.DeleteWorld(WorldName + "_intro");
                shell.StartSingleplayerWorld(WorldName + "_intro", _seed,
                    creativeUnlockAll: true, creativeAllShips: true, creativeKit: true,
                    worldOptions: CaptureWorldOptions(clip));

                // 4) Film the loading screen until the world is ready (then a short tail of the world).
                for (int i = 0; i < loadCap; i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                    var boot = shell.CurrentBoot;
                    if (shell.Phase == ShellPhase.InGame && boot != null && boot.WorldReady)
                    {
                        break;
                    }
                }

                for (int i = 0; i < tail; i++)
                {
                    yield return new WaitForEndOfFrame();
                    writer.CaptureFrame();
                }

                Time.captureFramerate = 0;
                string wrote = writer.FinishAudio(wavPath);
                Debug.Log($"[Clip] {clip.name}: wrote {writer.FrameCount} frames to {framesDir}; audio={(wrote ?? "(none)")}");
            }
        }

        /// <summary>Output root: explicit -clipOut, else <c>&lt;repo&gt;/marketing/clips</c> in the editor, else
        /// <c>persistentDataPath/clips</c> in a player build (the ps1 passes -clipOut).</summary>
        private string ResolveOutDir()
        {
            if (!string.IsNullOrEmpty(_outDir))
            {
                return _outDir;
            }

#if UNITY_EDITOR
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")); // dataPath = <repo>/client/Assets
            return Path.Combine(repo, "marketing", "clips");
#else
            return Path.Combine(AppPaths.Root, "clips");
#endif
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

        /// <summary>The fifteen per-effect switches of the atmosphere group, in a fixed order, so a capture run can
        /// put them back exactly (a Custom selection included).</summary>
        private static bool[] AtmosphereSwitches(ClientSettings s) => new[]
        {
            s.HeightFog, s.CloudShadows, s.EyeAdaptation, s.TorchFlicker, s.WindSway, s.WetSurfaces,
            s.WeatherParticles, s.ShootingStars, s.Underwater, s.LightShafts, s.EmitterLight, s.SoftParticles,
            s.FogWisps, s.CloudFog, s.FogBanks, // #3271–#3273
        };

        private static void RestoreAtmosphereSwitches(ClientSettings s, bool[] v)
        {
            if (v == null || v.Length < 15)
            {
                return;
            }

            s.FogWisps = v[12];
            s.CloudFog = v[13];
            s.FogBanks = v[14];

            s.HeightFog = v[0];
            s.CloudShadows = v[1];
            s.EyeAdaptation = v[2];
            s.TorchFlicker = v[3];
            s.WindSway = v[4];
            s.WetSurfaces = v[5];
            s.WeatherParticles = v[6];
            s.ShootingStars = v[7];
            s.Underwater = v[8];
            s.LightShafts = v[9];
            s.EmitterLight = v[10];
            s.SoftParticles = v[11];
        }

        /// <summary>#2417: deletes every <c>ClipShots_*</c> world an earlier run left behind (a run that was killed never
        /// reached its own cleanup). Called at the main menu, before any server holds a world.</summary>
        private static void DeleteLeftoverClipWorlds()
        {
            foreach (string name in LocalServerLauncher.ListWorlds())
            {
                if (name.StartsWith(WorldName + "_", StringComparison.Ordinal))
                {
                    LocalServerLauncher.DeleteWorld(name);
                }
            }
        }

        private void Quit(int code)
        {
            Time.captureFramerate = 0;
            var shell = FindAnyObjectByType<AppShell>();
            RestoreHighDetailsCapture(shell != null ? shell.Settings : null);
            if (_lookStyleBefore >= 0f && shell != null && shell.Settings != null)
            {
                shell.Settings.LookStyle = _lookStyleBefore;
                _lookStyleBefore = -1f;
            }

            if ((_presetApplied || _atmoApplied || _cosinessApplied) && shell != null && shell.Settings != null)
            {
                if (_presetApplied)
                {
                    shell.Settings.Preset = _presetBefore;
                    shell.Settings.PresetAuto = _presetAutoBefore;
                }

                if (_atmoApplied)
                {
                    shell.Settings.Atmosphere = _atmoBefore;
                    RestoreAtmosphereSwitches(shell.Settings, _atmoSwitchesBefore);
                }

                if (_cosinessApplied)
                {
                    shell.Settings.Cosiness = _cosinessBefore;
                }
            }

            _presetApplied = false;
            _atmoApplied = false;
            _cosinessApplied = false;

            // #2417: the capture world is a throwaway. Stop the bundled server first (its graceful stop waits for the
            // save to finish, so the folder is free), then delete it — the singleplayer list never fills with
            // ClipShots_* worlds.
            if (shell != null && !string.IsNullOrEmpty(_worldName))
            {
                shell.StopLocalServer();
                LocalServerLauncher.DeleteWorld(_worldName);
                _worldName = null;
            }

#if UNITY_EDITOR
            if (_headless)
            {
                UnityEditor.EditorApplication.Exit(code);
            }
            else
            {
                UnityEditor.EditorApplication.isPlaying = false;
            }
#else
            Application.Quit(code);
#endif
        }
    }
}
