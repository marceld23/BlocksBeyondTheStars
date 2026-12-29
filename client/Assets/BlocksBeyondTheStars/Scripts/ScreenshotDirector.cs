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
    /// Automated marketing-screenshot capture. When the game is launched with the <c>-captureShots</c>
    /// command-line flag (a built player run, the canonical path) — or triggered from the editor
    /// "BlocksBeyondTheStars → Capture Screenshots" menu — this self-installs, drives the real client
    /// through a fixed sequence of scenes and writes a PNG of each to <c>marketing/screenshots/&lt;lang&gt;/</c>:
    /// <list type="number">
    ///   <item>start_screen — the main menu</item>
    ///   <item>planet_surface — the player on foot on the home world</item>
    ///   <item>cockpit_hud — the ship cockpit HUD</item>
    ///   <item>space_flight_1..3 — three in-flight vantage points in space (HUD + ship + a planet behind)</item>
    /// </list>
    /// ONE language per run (set with <c>-lang de|en</c>): the in-game HUD language is fixed when the world
    /// starts (WorldRig sets <c>boot.Locale</c> from <c>Settings.Language</c>), so a clean DE/EN set is two runs.
    ///
    /// Poses are reached with ordinary gameplay intents (SendExitShip / SendEnterShip / SendEnterSpace /
    /// SendShipMove) — no admin/cheat commands. Capture reuses the proven full-frame recipe
    /// (<see cref="ScreenCapture.CaptureScreenshotAsTexture"/>, which includes the ScreenSpaceOverlay HUD,
    /// like the /bump screenshot). The timings and the three flight framings are the parts most likely to
    /// need tuning on a real run — adjust the constants below.
    /// <para>
    /// <c>-captureEditors</c> (#3687, <c>ScreenshotDirector.Editors.cs</c>) instead opens every creative editor in turn
    /// from the editors menu, writes <c>editors/NN-&lt;editor&gt;[-&lt;view&gt;].png</c> and quits — no world is started.
    /// <c>-capturePoster</c> (#3706, <c>ScreenshotDirector.Poster.cs</c>) photographs the menu backdrop with the official logo for
    /// the launchers, the installer and the browser page, and quits.
    /// <c>-captureMenus</c> (<c>ScreenshotDirector.Menus.cs</c>) plays one world briefly and photographs the console, the pause menu, My
    /// worlds, Multiplayer and Settings, and quits.
    /// </para>
    /// </summary>
    public sealed partial class ScreenshotDirector : MonoBehaviour
    {
        // --- tunables ---
        private const string WorldName = "MarketingShots";
        private const long DefaultSeed = 424242L;     // a fixed, reproducible world; override with -seed
        private const int ShotWidth = 1920;            // web resolution (Full HD)
        private const int ShotHeight = 1080;
        private const float MenuSettle = 2.0f;         // after the menu appears, before the start_screen shot
        private const float WorldLoadTimeout = 90f;    // give up waiting for the world to load
        private const float ChunkSettle = 5.0f;        // after WorldReady, let chunks mesh / the veil fully lower
        private const float PoseSettle = 2.5f;         // after a pose change, before the shot
        private const float FlightHeading = 0f; // flight heading that frames the asteroids/planet behind the ship
        private const float CaptureReadyTimeout = 14f; // give the player this long to settle on solid, dry ground
        private const float SurfaceTimeOfDay = 0.33f;  // planet_surface: morning light — a low sun models the terrain (#2765)

        private string _lang = "en";
        private long _seed = DefaultSeed;
        private string _outDir;
        private bool _headless; // true = launched via the -captureShots command line (exit the process when done)
        private string _planet; // when set (-planet <key>), capture ONLY that planet's surface (surface_<key>.png)
        private bool _credits;  // when true (-captureCredits), capture ONLY the credits screen (credits.png) and quit
        private bool _editors;  // when true (-captureEditors, #3687), capture ONLY the editors (editors/*.png) and quit

        /// <summary>Self-install at startup when capture is requested. Reload-safe: reads config fresh from the
        /// command line (player/headless) or EditorPrefs (editor menu) rather than relying on static state.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            bool editors = EditorCaptureRequested(); // ScreenshotDirector.Editors.cs
            bool poster = PosterCaptureRequested();  // ScreenshotDirector.Poster.cs
            bool testPilot = TestPilotCaptureRequested(); // ScreenshotDirector.TestPilot.cs
            bool menus = MenuCaptureRequested(out string menuWorld); // ScreenshotDirector.Menus.cs
            if (!CaptureRequested(out string lang, out string outDir, out long seed, out bool headless, out string planet, out bool credits)
                && !editors && !poster && !testPilot && !menus)
            {
                return;
            }

            if (poster)
            {
                MenuBackground.PosterFraming = true; // before the backdrop's first Start: the poster framing from the first frame
            }

            var go = new GameObject("ScreenshotDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<ScreenshotDirector>();
            d._lang = lang;
            d._outDir = outDir;
            d._seed = seed;
            d._headless = headless || editors || poster || testPilot || menus;
            d._planet = planet;
            d._credits = credits;
            d._editors = editors;
            d._poster = poster;
            d._testPilot = testPilot;
            d._menus = menus;
            d._menuWorld = menuWorld;
        }

        private static bool CaptureRequested(out string lang, out string outDir, out long seed, out bool headless, out string planet, out bool credits)
        {
            lang = "en";
            outDir = null;
            seed = DefaultSeed;
            headless = false;
            planet = null;
            credits = false;

            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "-captureShots", StringComparison.OrdinalIgnoreCase))
                {
                    headless = true;
                }
                else if (string.Equals(a, "-captureCredits", StringComparison.OrdinalIgnoreCase))
                {
                    headless = true;
                    credits = true;
                }
                else if (string.Equals(a, "-lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    lang = args[i + 1];
                }
                else if (string.Equals(a, "-shotOut", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    outDir = args[i + 1];
                }
                else if (string.Equals(a, "-seed", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length
                         && long.TryParse(args[i + 1], out var s))
                {
                    seed = s;
                }
                else if (string.Equals(a, "-planet", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    planet = args[i + 1];
                }
            }

            bool on = headless;
#if UNITY_EDITOR
            // Editor menu-item runs (no command-line flag): fall back to a one-shot EditorPrefs trigger.
            if (!on && UnityEditor.EditorPrefs.GetBool("bbs_capture", false))
            {
                on = true;
                lang = UnityEditor.EditorPrefs.GetString("bbs_capture_lang", "en");
                UnityEditor.EditorPrefs.SetBool("bbs_capture", false); // consume it
            }
#endif
            lang = lang == "de" ? "de" : "en";
            return on;
        }

        private void Start() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            Screen.SetResolution(ShotWidth, ShotHeight, false);

            var shell = FindAnyObjectByType<AppShell>();
            if (shell == null)
            {
                Debug.LogError("[Capture] No AppShell in the scene.");
                Quit(1);
                yield break;
            }

            // Editors-only mode (-captureEditors, #3687): it sets the language itself, on its way out of the main menu, and quits.
            if (_editors)
            {
                yield return CaptureEditors(shell);
                yield break;
            }

            // Test Pilot mode (-captureTestPilot): the page's screens with the tasks the inbox serves; no world; quits.
            if (_testPilot)
            {
                yield return CaptureTestPilot(shell);
                yield break;
            }

            // Poster mode (-capturePoster, #3706): the menu backdrop with the official logo — no text, so no language; quits.
            if (_poster)
            {
                yield return CapturePoster(shell);
                yield break;
            }

            // Menus mode (-captureMenus): a short world, then the menu screens; sets the language itself; quits.
            if (_menus)
            {
                yield return CaptureMenus(shell);
                yield break;
            }

            // Force the capture language before anything localized is built (menu + HUD both follow this).
            shell.Settings.Language = _lang;
            shell.LoadLocalizer();
            // The release notes open once by themselves after an update (#543) — over the start_screen shot of the first run
            // on a new build. Stamp this version as seen, exactly what opening them would do.
            shell.Settings.LastSeenVersion = AppShell.Version;

            string dir = ResolveOutDir();
            Directory.CreateDirectory(dir);
            Debug.Log($"[Capture] lang={_lang} seed={_seed} planet={_planet ?? "(none)"} credits={_credits} out={dir}");

            // Credits-only mode (-captureCredits): from the main menu, open the credits screen, let it build,
            // capture it, and quit. Used to verify the credits layout without a full marketing run.
            if (_credits)
            {
                yield return WaitForPhase(shell, ShellPhase.MainMenu, 30f);
                yield return new WaitForSecondsRealtime(MenuSettle);
                Debug.Log($"[Capture] phase before GoTo = {shell.Phase}");
                // Force credits and HOLD it there for a few seconds — defeats any late splash/menu transition
                // that would otherwise bounce the phase back to MainMenu before the shot.
                float held = 0f;
                while (held < 3f)
                {
                    if (shell.Phase != ShellPhase.Credits)
                    {
                        shell.GoTo(ShellPhase.Credits);
                    }

                    held += Time.unscaledDeltaTime;
                    yield return null;
                }

                Debug.Log($"[Capture] phase at shot = {shell.Phase}");
                yield return Capture(Path.Combine(dir, "credits.png"));
                Debug.Log("[Capture] Done (credits).");
                Quit(0);
                yield break;
            }

            // Planet-variety mode: when -planet <key> is given, shoot ONLY that planet's surface and quit.
            // The menu/cockpit/flight shots are planet-agnostic, so they're skipped — the ps1 loops this over a
            // curated list of planet types to build a "many worlds" gallery.
            if (!string.IsNullOrEmpty(_planet))
            {
                yield return CapturePlanetSurface(shell, dir);
                Debug.Log("[Capture] Done (planet surface).");
                Quit(0);
                yield break;
            }

            // 1) Start screen — wait for the studio/title splash chain to auto-advance to the main menu.
            yield return WaitForPhase(shell, ShellPhase.MainMenu, 30f);
            yield return new WaitForSecondsRealtime(MenuSettle);
            yield return Capture(Path.Combine(dir, "start_screen.png"));

            // 2) Start a fixed singleplayer world. Needs the bundled local server in StreamingAssets
            //    (publish-local-server.ps1 / a full build); otherwise the world never connects.
            // Sandbox worlds keep enemies, bandit turrets and the temperature hazard off (they all gate on
            // Survival), so no "Taking damage!" warning or attack fx can land in a frame — the HUD itself
            // (bars, minimap, hotbar) looks the same as in Survival.
            shell.StartSingleplayerWorld(WorldName, _seed, creativeUnlockAll: true, creativeAllShips: true, creativeKit: true,
                sandbox: true, worldOptions: StoryFree(new WorldCreationOptions()));

            yield return WaitForPhase(shell, ShellPhase.InGame, WorldLoadTimeout);
            var boot = shell.CurrentBoot;
            if (boot == null || boot.Network == null)
            {
                Debug.LogError("[Capture] World did not start (bundled server missing?). Aborting.");
                Quit(1);
                yield break;
            }

            // Wait until the world has FULLY revealed — the loading curtain has faded — not merely WorldReady, which
            // defaults true and can pass this instant before the load flips it false, catching the cockpit shot on
            // the black "Loading world" veil. Gating on the veil implicitly waits for WorldReady (the veil needs it
            // to fade), and is robust to that default-true race.
            yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
            var overlay = FindAnyObjectByType<WorldLoadingOverlay>();
            yield return WaitUntil(() => overlay == null || !overlay.VeilActive, WorldLoadTimeout);
            yield return new WaitForSecondsRealtime(ChunkSettle);

            // 3) Cockpit HUD — a fresh world starts the player INSIDE the ship (the onboarding cockpit), so just
            //    capture the spawn view. No intent: ExitShip/EnterShip are space-only here and only pop a toast.
            yield return Capture(Path.Combine(dir, "cockpit_hud.png"));

            // 3b) In-game menu (the Tab menu) over the cockpit — open it exactly as Tab does, capture, close again
            //     so the following shots aren't covered by the menu. (The OS cursor isn't in a ScreenCapture RT.)
            var menu = FindAnyObjectByType<GameMenu>();
            if (menu != null)
            {
                menu.SetMenuOpen(true);
                yield return new WaitForSecondsRealtime(PoseSettle);
                Cursor.visible = false;
                yield return Capture(Path.Combine(dir, "cockpit_menu.png"));
                menu.SetMenuOpen(false);
            }

            // 4) Space flight — take off while still cleanly ABOARD (right after spawn, BEFORE stepping outside).
            //    Stepping out of the hull clears the server's aboard state, after which EnterSpace is refused and
            //    you'd stay on the planet — so flight must come first. One shot. SpaceView re-sends ShipMove at
            //    12 Hz from its own _yaw, so we set _yaw (SetFlightYaw) to choose the heading.
            boot.Network.SendEnterSpace();
            yield return WaitUntil(() => boot.InSpace, 25f);
            yield return new WaitForSecondsRealtime(ChunkSettle);

            // Aim at the nearest landable body (normally the home planet below) so the shot shows ship +
            // planet instead of empty starfield; the fixed heading is only the no-bodies fallback.
            var space = FindAnyObjectByType<SpaceView>();
            if (space != null && !space.CaptureAimAtNearestBody())
            {
                space.SetFlightYaw(FlightHeading);
            }

            yield return new WaitForSecondsRealtime(PoseSettle);
            yield return Capture(Path.Combine(dir, "space_flight.png"));

            // 5) Planet surface — land back on the home world, then step the on-foot player OUT of the ship onto
            //    open terrain WELL AWAY from the hull. No-arg LeaveSpace lands but keeps you inside the hull in the
            //    PLANET world, so the capture-pose step works (no input → the on-foot player can't move otherwise).
            boot.Network.SendLeaveSpace();
            yield return WaitUntil(() => !boot.InSpace, 25f);
            yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
            yield return new WaitForSecondsRealtime(ChunkSettle);

            // Terrain-aware placement — the best view around the ship (the vista pose, which keeps the ship out of the frame)
            // or the first open spot of the ring — and shoot only once the player has actually settled on the surface.
            // Falls back to a blind offset if nothing is ready in time, so we still write a frame.
            // #2765: morning light (a low sun models the terrain; noon flattens it) on the server clock too, so the animals
            // that are about are awake; the sun's direction steers the vista pick; the selection frame stays out of the shot.
            boot.Network.SendAdminCommand("set_time", stringArg: SurfaceTimeOfDay.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            boot.SetCaptureEnvironment(SurfaceTimeOfDay);
            boot.CaptureCleanView = true;
            yield return new WaitForSecondsRealtime(1f);

            var pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                pc.Capture.CaptureSunDirection = ClipDirector.SunDirection();
                var p = boot.PlayerPosition;
                var anchor = new Vector3(p.x, p.y, p.z);
                bool placed = false;
                float t = 0f, sincePlace = 0f;
                while (t < CaptureReadyTimeout)
                {
                    // The vista spot is chosen from the block data and may sit on a chunk whose collider is still cooking —
                    // the player then drops through it — so re-snap every ¾ s until grounded (the pose caches its pick).
                    if (!placed || (sincePlace > 0.75f && !pc.IsCaptureGrounded))
                    {
                        // The best view around (#2765), else the first open spot of the ring.
                        placed = pc.Capture.PlaceForCapturePose("vista", anchor, pitch: 7f) || pc.Capture.PlaceForCaptureNear(anchor, pitch: 4f);
                        sincePlace = 0f;
                    }

                    sincePlace += Time.unscaledDeltaTime;

                    bool alive = !boot.AwaitingRespawnConfirm && boot.Health > 0f;
                    if (placed && pc.IsCaptureGrounded && !pc.IsHeadUnderwater() && alive)
                    {
                        break;
                    }

                    t += Time.unscaledDeltaTime;
                    yield return null;
                }

                if (!placed)
                {
                    // Blind fallback: step out diagonally and look AWAY from the ship (yaw 45° = toward +x/+z, the
                    // same corner we stepped to) so we still write a frame if no chunk collider was ready in time.
                    Debug.LogWarning("[Capture] planet_surface: terrain-aware placement failed — using blind fallback pose.");
                    pc.SetCapturePose(new Vector3(p.x + 16f, p.y + 1f, p.z + 16f), 45f, 4f);
                }
            }

            // Pin clear weather at the shot's time again, now from the placed player's longitude (final).
            boot.SetCaptureEnvironment(SurfaceTimeOfDay);

            yield return new WaitForSecondsRealtime(PoseSettle);
            yield return Capture(Path.Combine(dir, "planet_surface.png"));

            Debug.Log("[Capture] Done.");
            Quit(0);
        }

        /// <summary>Surface-only capture for one forced planet type (<c>-planet &lt;key&gt;</c>): start a fresh world
        /// pinned to that planet type, take off and land straight back on it (to get out of the onboarding cockpit
        /// seat), then step the on-foot player out of the hull onto open terrain and shoot <c>surface_&lt;key&gt;.png</c>.
        /// The fresh world spawns the player SEATED at the helm, whose pilot view re-locks the camera to the cockpit
        /// every frame — so a bare placement can't leave it. The short EnterSpace→LeaveSpace round-trip (same as the
        /// main planet_surface shot) drops the player "inside the hull" on the surface, out of the seat.</summary>
        private IEnumerator CapturePlanetSurface(AppShell shell, string dir)
        {
            // A distinct world name per planet so each run is its own fresh save (no leftover state between types).
            string worldName = WorldName + "_" + _planet;
            var opts = StoryFree(new WorldCreationOptions { StartPlanetType = _planet });
            shell.StartSingleplayerWorld(worldName, _seed, creativeUnlockAll: true, creativeAllShips: true,
                creativeKit: true, sandbox: true, worldOptions: opts);

            yield return WaitForPhase(shell, ShellPhase.InGame, WorldLoadTimeout);
            var boot = shell.CurrentBoot;
            if (boot == null || boot.Network == null)
            {
                Debug.LogError($"[Capture] World '{worldName}' did not start (bundled server missing?). Skipping {_planet}.");
                yield break;
            }

            yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
            yield return new WaitForSecondsRealtime(ChunkSettle);

            // Get out of the onboarding cockpit seat: take off and land straight back on THIS planet, exactly like the
            // main planet_surface shot. Without this the pilot view keeps the camera locked to the helm and the shot
            // comes out as the cockpit interior even though placement moved the transform. LeaveSpace drops the player
            // "inside the hull" on the surface, out of the seat, so the terrain-aware placement below can step out.
            // Only needed when we actually spawned aboard: a REUSED save resumes wherever the previous run left the
            // player — on foot outside since #401 (quit saves the live position) — and EnterSpace is refused on foot
            // (the "board your ship first" toast), so the round-trip must be skipped there. The Aboard flag arrives
            // with a later PlayerState packet, so give it a moment rather than sampling it once — a fresh world read
            // false here and skipped the round-trip, leaving the camera seat-locked (the ocean cockpit frame).
            yield return WaitUntil(() => boot.Aboard, 8f);
            if (boot.Aboard)
            {
                boot.Network.SendEnterSpace();
                yield return WaitUntil(() => boot.InSpace, 25f);
                yield return new WaitForSecondsRealtime(ChunkSettle);
                boot.Network.SendLeaveSpace();
                yield return WaitUntil(() => !boot.InSpace, 25f);
                yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
                yield return new WaitForSecondsRealtime(ChunkSettle);
            }
            else
            {
                Debug.Log($"[Capture] {_planet}: resumed on foot (not aboard) — skipping the take-off round-trip.");
            }

            // Step the on-foot player out of the hull onto REAL terrain near the ship, facing back at it. The
            // terrain-aware placement raycasts down to the actual surface (no blind offset), so the player isn't
            // dropped through the floor / off a floating island / into water — the exact failures that wrecked the
            // fungal/skylands/ocean shots on the first run. Then we wait until the player has actually settled on
            // solid, DRY ground while ALIVE; if that never happens (tiny island / all-water world), we SKIP the
            // shot rather than write a broken frame.
            var pc = FindAnyObjectByType<PlayerController>();
            if (pc == null)
            {
                Debug.LogWarning($"[Capture] {_planet}: no PlayerController — skipping shot.");
                yield break;
            }

            // Anchor on the SHIP, not the player: on a reused save the player resumes wherever the previous run
            // placed them (out on the terrain), and anchoring there would drift the shot another ring further out
            // every regeneration. ShipPosition comes from the landed-ship placement; player position is the
            // fallback for a fresh world where it hasn't arrived yet (the player is inside the hull there anyway).
            var p = boot.PlayerPosition;
            var anchor = boot.ShipPosition ?? new Vector3(p.x, p.y, p.z);

            bool placed = false;
            bool ready = false;
            float t = 0f;
            while (t < CaptureReadyTimeout)
            {
                // Retry placement until a near chunk's collider exists (raycast hits); once placed, stop moving
                // the player so gravity can settle it and isGrounded can latch.
                if (!placed)
                {
                    placed = pc.Capture.PlaceForCaptureNear(anchor, pitch: 4f);
                }

                bool alive = !boot.AwaitingRespawnConfirm && boot.Health > 0f;
                if (placed && pc.IsCaptureGrounded && !pc.IsHeadUnderwater() && alive)
                {
                    ready = true;
                    break;
                }

                t += Time.unscaledDeltaTime;
                yield return null;
            }

            Debug.Log($"[Capture] {_planet}: ready={ready} placed={placed} aboard={boot.Aboard} grounded={pc.IsCaptureGrounded}");
            if (!ready)
            {
                Debug.LogWarning($"[Capture] {_planet}: no safe dry footing near the ship (placed={placed}) — skipping shot.");
                yield break;
            }

            // Pin clear-weather noon so the gallery is consistently bright regardless of this world's spawn
            // time-of-day (some land on the night side) or weather roll (rain/overcast). Capture-only; no effect
            // on normal play. The player is already placed, so its longitude offset is final.
            boot.SetCaptureEnvironment(0.5f);

            yield return new WaitForSecondsRealtime(PoseSettle);
            yield return Capture(Path.Combine(dir, "surface_" + _planet + ".png"));
        }

        /// <summary>A capture world without a main story and without the tutorial (#2765): since the story packs the server
        /// starts the prologue cutscene a few seconds into a fresh world, and its camera (and the tutorial's panels) would
        /// land in the cockpit and surface shots.</summary>
        private static WorldCreationOptions StoryFree(WorldCreationOptions opts)
        {
            opts.Stories.StoryId = BlocksBeyondTheStars.Shared.Story.StoryRegistry.NoneStoryId;
            opts.Stories.Tutorial = Array.IndexOf(WorldStoryOptions.TutorialCliWords, "off");
            return opts;
        }

        /// <summary>Output folder: an explicit -shotOut, else <c>&lt;repo&gt;/docs/screenshots/&lt;lang&gt;</c> in the
        /// editor, else <c>persistentDataPath/docs/screenshots/&lt;lang&gt;</c> in a player build (the ps1 passes -shotOut).</summary>
        private string ResolveOutDir()
        {
            if (!string.IsNullOrEmpty(_outDir))
            {
                return _outDir;
            }

#if UNITY_EDITOR
            string repo = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")); // dataPath = <repo>/client/Assets
            return Path.Combine(repo, "docs", "screenshots", _lang);
#else
            return Path.Combine(AppPaths.Root, "docs", "screenshots", _lang);
#endif
        }

        private IEnumerator Capture(string path)
        {
            // Settle every smoothed look first (#2765): the eye adaptation in particular still carries the bright loading
            // veil a few seconds into the world — the cockpit came out over-exposed. (No-op on the menu.)
            var snapBoot = FindAnyObjectByType<GameBootstrap>();
            if (snapBoot != null)
            {
                snapBoot.RequestCaptureSnap();
                yield return null;
            }

            // Never catch the VEGA onboarding/greeting dialog in a frame — a fresh world queues her intro
            // lines right at spawn. (No-op on the menu, where no panel exists yet.)
            FindAnyObjectByType<VegaPanel>()?.DismissSpeechForCapture();
            // Likewise the single-line HUD toast: whatever arrived last ("DataQube recovered!",
            // "Mode: … · PvP: …", space-return notices) would linger into the shot — LastMessage never
            // auto-expires. HudUi copies LastMessage → label only on its 10 Hz Refresh tick
            // (RefreshInterval 0.1 s), so outwait one full interval before reading the frame back.
            FindAnyObjectByType<GameBootstrap>()?.ShowMessage(string.Empty);
            yield return new WaitForSecondsRealtime(0.25f);
            yield return new WaitForEndOfFrame(); // let the pipeline finish the frame before reading it back
            Texture2D tex = null;
            try
            {
                tex = ScreenCapture.CaptureScreenshotAsTexture(); // full composited frame, incl. the overlay HUD
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Debug.Log($"[Capture] wrote {path}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Capture] failed {path}: {e.Message}");
            }
            finally
            {
                if (tex != null)
                {
                    Destroy(tex);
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

        private void Quit(int code)
        {
#if UNITY_EDITOR
            if (_headless)
            {
                UnityEditor.EditorApplication.Exit(code); // batch/headless editor run
            }
            else
            {
                UnityEditor.EditorApplication.isPlaying = false; // menu run — just leave play mode, keep the editor open
            }
#else
            Application.Quit(code);
#endif
        }
    }
}
