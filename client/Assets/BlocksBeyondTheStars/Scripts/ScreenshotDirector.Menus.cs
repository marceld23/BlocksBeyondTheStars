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
    /// Menu screenshots: launched with <c>-captureMenus -dataDir &lt;folder&gt;</c> (plus <c>-lang de|en</c>, <c>-shotOut</c>, optionally
    /// <c>-seed</c>, <c>-planet</c> and <c>-menuWorld "&lt;name&gt;"</c>), the director plays one world briefly and then walks the menus,
    /// writing <c>&lt;out&gt;/menus/&lt;name&gt;.png</c>: the console's eight main tabs aboard the ship, the on-foot HUD, the
    /// pause menu, My worlds (the world just played is preselected, with its "last played" picture), the three Multiplayer
    /// tabs, a few Settings categories and the editors menu. The main menu itself is not shot (it carries the version).
    /// <para>
    /// The world is KEPT (My worlds needs it) and a re-run deletes it first, so that it always starts fresh in the cockpit. The run
    /// therefore refuses to start without a data folder of its own: no world, setting or portal login of a real install is touched
    /// or photographed. The Host tab shows <see cref="SampleLanIp"/> instead of the computer's address.
    /// </para>
    /// </summary>
    public sealed partial class ScreenshotDirector
    {
        private const string DefaultMenuWorld = "Silver Valley";
        private const float MenuShotSettle = 2.5f;        // after a menu screen opens: the backdrop, the list arriving, fonts
        private const float MenuCaptureTimeout = 420f;    // the whole run

        /// <summary>The address the Host tab shows in a menu picture, so that no picture carries the one of the computer.</summary>
        internal const string SampleLanIp = "192.168.0.10";

        /// <summary>The console's eight main tabs (GameMenu tab indices): one page of each group.</summary>
        private static readonly (int Tab, string Name)[] ConsoleTabs =
        {
            (0, "inventory"), (1, "crafting"), (2, "blueprints"), (3, "ship"), (4, "map"), (5, "logbook"), (9, "knowledge"),
            (6, "me"),
        };

        /// <summary>The Settings categories shot (UiSettings category indices).</summary>
        private static readonly (int Category, string Name)[] SettingsShots =
        {
            (0, "graphics"), (2, "audio"), (3, "controls"), (6, "accessibility"),
        };

        /// <summary>True while <c>-captureMenus</c> photographs the menus. Always false in normal play and in the browser build.</summary>
        internal static bool CapturingMenus { get; private set; }

        private bool _menus;
        private string _menuWorld = DefaultMenuWorld;
        private string _menuDir;

        /// <summary>The <c>-captureMenus</c> switch and its <c>-menuWorld</c> name; never on in the browser build.</summary>
        private static bool MenuCaptureRequested(out string world)
        {
            world = DefaultMenuWorld;
#if UNITY_WEBGL
            return false;
#else
            var args = Environment.GetCommandLineArgs();
            bool on = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-captureMenus", StringComparison.OrdinalIgnoreCase))
                {
                    on = true;
                }
                else if (string.Equals(args[i], "-menuWorld", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    world = args[i + 1];
                }
            }

            return on;
#endif
        }

        /// <summary>The whole menu run. Quits.</summary>
        private IEnumerator CaptureMenus(AppShell shell)
        {
            if (!Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "-dataDir", StringComparison.OrdinalIgnoreCase)))
            {
                Debug.LogError("[Capture] -captureMenus needs -dataDir <folder>: the run deletes and writes a world and must not touch a real install.");
                Quit(1);
                yield break;
            }

            CapturingMenus = true;
            StartCoroutine(MenuCaptureWatchdog());
            yield return WaitForMenu(shell);
            shell.Settings.Language = _lang;
            shell.LoadLocalizer();
            shell.Settings.LastSeenVersion = AppShell.Version; // the release notes must not open over a shot

            _menuDir = Path.Combine(ResolveOutDir(), "menus");
            Directory.CreateDirectory(_menuDir);
            Debug.Log($"[Capture] Menus: lang={_lang} world='{_menuWorld}' seed={_seed} planet={_planet ?? "(default)"} out={_menuDir}");

            yield return PlayMenuWorld(shell);

            shell.StartSingleplayer();
            yield return MenuShot("my_worlds", MenuShotSettle + 1.5f);
            for (int tab = 0; tab < 3; tab++)
            {
                shell.GoTo(ShellPhase.MainMenu);
                yield return null;
                shell.OpenMultiplayer(tab);
                yield return MenuShot("multiplayer_" + tab, MenuShotSettle);
            }

            shell.GoTo(ShellPhase.MainMenu);
            yield return null;
            shell.OpenSettings();
            foreach (var (category, name) in SettingsShots)
            {
                UiSettings.CaptureSelectCategory(category);
                yield return MenuShot("settings_" + name, 1.2f);
            }

            shell.CloseSettings();
            yield return null;
            shell.GoTo(ShellPhase.Editors);
            yield return MenuShot("editors_menu", MenuShotSettle);

            Debug.Log("[Capture] Done (menus).");
            Quit(0);
        }

        /// <summary>Starts the capture world fresh, shoots the console tabs in the cockpit, steps out to the best view, shoots
        /// the HUD and the pause menu (which also takes the world's "last played" picture) and leaves to the main menu.</summary>
        private IEnumerator PlayMenuWorld(AppShell shell)
        {
            LocalServerLauncher.DeleteWorld(_menuWorld);
            var opts = StoryFree(new WorldCreationOptions());
            if (!string.IsNullOrEmpty(_planet))
            {
                opts.StartPlanetType = _planet;
            }

            shell.StartSingleplayerWorld(_menuWorld, _seed, creativeUnlockAll: true, creativeAllShips: true, creativeKit: true,
                sandbox: true, worldOptions: opts);
            yield return WaitForPhase(shell, ShellPhase.InGame, WorldLoadTimeout);
            var boot = shell.CurrentBoot;
            if (boot == null || boot.Network == null)
            {
                Debug.LogError("[Capture] Menus: the world did not start — skipping the in-game shots.");
                yield break;
            }

            yield return WaitUntil(() => boot.WorldReady, WorldLoadTimeout);
            var overlay = FindAnyObjectByType<WorldLoadingOverlay>();
            yield return WaitUntil(() => overlay == null || !overlay.VeilActive, WorldLoadTimeout);
            yield return new WaitForSecondsRealtime(ChunkSettle);

            yield return ConsoleShots();
            yield return StepOutToVista(boot);
            yield return MenuShot("ingame_hud", PoseSettle);

            // The "last played" picture is taken as the pause menu opens, but only after a few seconds of clear view
            // (WorldPreviewSchedule: the console counts as a blocker).
            yield return new WaitForSecondsRealtime(7f);
            shell.OpenPauseMenu();
            yield return MenuShot("pause_menu", 1.5f);
            shell.ReturnToMenu();
            yield return WaitForPhase(shell, ShellPhase.MainMenu, 60f);
            yield return new WaitForSecondsRealtime(1f);
        }

        /// <summary>The console (Tab menu) aboard, one shot per main tab.</summary>
        private IEnumerator ConsoleShots()
        {
            var menu = FindAnyObjectByType<GameMenu>();
            if (menu == null)
            {
                yield break;
            }

            menu.SetMenuOpen(true);
            yield return new WaitForSecondsRealtime(1f);
            for (int i = 0; i < ConsoleTabs.Length; i++)
            {
                menu.SwitchFromUi(ConsoleTabs[i].Tab);
                Cursor.visible = false; // the OS cursor is not in the capture anyway
                yield return MenuShot($"console_{i + 1}_{ConsoleTabs[i].Name}", 1.2f);
            }

            menu.SetMenuOpen(false);
            yield return new WaitForSecondsRealtime(0.5f);
        }

        /// <summary>Out of the hull to the best view around the ship in morning light, the way a surface clip steps out
        /// (<see cref="ClipDirector"/>): after the spawn settle, no take-off and landing round trip — its touchdown film would hide
        /// the HUD in the shot and keep the "last played" picture from being taken.</summary>
        private IEnumerator StepOutToVista(GameBootstrap boot)
        {
            var settling = FindAnyObjectByType<PlayerController>();
            yield return WaitUntil(() => settling == null || !settling.IsSettling, 20f);
            yield return new WaitForSecondsRealtime(0.6f); // a few position reports from the spawn first (#865)
            yield return WaitUntil(() => !GameBootstrap.CutsceneActive && !GameBootstrap.HudHidden, 30f);

            boot.Network.SendAdminCommand("set_time", stringArg: SurfaceTimeOfDay.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            boot.SetCaptureEnvironment(SurfaceTimeOfDay);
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
                    if (!placed || (sincePlace > 0.75f && !pc.IsCaptureGrounded))
                    {
                        placed = pc.Capture.PlaceForCapturePose("vista", anchor, pitch: 7f) || pc.Capture.PlaceForCaptureNear(anchor, pitch: 4f);
                        sincePlace = 0f;
                    }

                    sincePlace += Time.unscaledDeltaTime;
                    if (placed && pc.IsCaptureGrounded && !pc.IsHeadUnderwater())
                    {
                        break;
                    }

                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            boot.SetCaptureEnvironment(SurfaceTimeOfDay);
        }

        private IEnumerator WaitForMenu(AppShell shell)
        {
            bool AtMenu() => shell.ContentReady && shell.Settings != null
                && shell.Phase == ShellPhase.MainMenu;
            yield return WaitUntil(AtMenu, 60f);
            yield return new WaitForSecondsRealtime(MenuSettle);
        }

        private IEnumerator MenuShot(string name, float settle)
        {
            yield return new WaitForSecondsRealtime(settle);
            yield return Capture(Path.Combine(_menuDir, name + ".png"));
        }

        private IEnumerator MenuCaptureWatchdog()
        {
            yield return new WaitForSecondsRealtime(MenuCaptureTimeout);
            Debug.LogError($"[Capture] The menu run did not finish within {MenuCaptureTimeout} s — quitting.");
            Quit(1);
        }
    }
}
