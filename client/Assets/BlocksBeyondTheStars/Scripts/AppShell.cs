// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Localization;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The shell phases: splash, main menu, settings, credits, loading, in-game.</summary>
    public enum ShellPhase { Splash, MainMenu, Settings, Credits, Loading, InGame, ShipEditor, AvatarEditor, StructureEditor, ContentEditor, MaterialEditor, Editors, SaveSelect, Studio, Intro, TextureEditor, FormEditor, ToolLookEditor, Multiplayer, TestPilot }

    /// <summary>
    /// Client front-end state machine (M20 / `anf_textures.md`): drives splash → main menu →
    /// settings → loading → in-game, owns the local <see cref="ClientSettings"/> and the
    /// bilingual <see cref="Localizer"/>, and hands off to <see cref="GameBootstrap"/> to start
    /// playing. Presentation only — the .NET server stays authoritative.
    ///
    /// Scaffold note: IMGUI (matching the existing HUD); real uGUI/UI-Toolkit art comes later.
    /// Attach this single component to a GameObject in the launcher scene.
    /// </summary>
    public sealed partial class AppShell : MonoBehaviour
    {
        /// <summary>The build version shown in the UI. Single source of truth = <see cref="Application.version"/>
        /// (PlayerSettings.bundleVersion), which the release CI sets from the git tag at build time
        /// (via GameCI's versioning). Local/dev builds show the committed bundleVersion
        /// (e.g. <c>0.1.0-dev</c>).</summary>
        public static string Version => Application.version;

        public ShellPhase Phase { get; private set; } = ShellPhase.Studio; // studio splash → title splash → menu
        public ClientSettings Settings { get; private set; }

        /// <summary>EditMode-test seam: an AppShell that never ran Awake has no settings; the menu builders read them. Never called by game code.</summary>
        public void SetSettingsForTest(ClientSettings settings) => Settings = settings;

        public GameContent Content { get; private set; }

        /// <summary>The data directory <see cref="Content"/> was parsed from — GameBootstrap reuses the
        /// snapshot for a world entry from the same directory instead of parsing it again (#1522).</summary>
        public string ContentDataDir { get; private set; }
        public Localizer Localizer { get; private set; }

        /// <summary>The live in-game world (its <see cref="GameBootstrap"/>), or null in the shell screens.
        /// Read by the persistent <see cref="ClientMusic"/> director to pick context music.</summary>
        public GameBootstrap CurrentBoot { get; private set; }

        /// <summary>Default port of official/dedicated servers. Named in the join dialog's hint, but NOT its
        /// prefill: official worlds bring their own host + port from the portal, so the only thing typed into
        /// that dialog by hand is a friend's "Host Game" world, which listens on
        /// <see cref="LocalServerLauncher.DefaultPort"/> (#978).</summary>
        public const int DefaultServerPort = 31415;

        // Live join target — whatever the next StartJoin dials. Written by ALL join routes: the connect
        // dialog, the portal (official worlds), the WebGL/arcade defaults and in-game hosting.
        // PlayerName is loaded from / persisted to ClientSettings (Awake / the connect dialog);
        // Password is session-only.
        public string Host = "127.0.0.1";
        public string Port = "31415"; // kept as a string (it is edited in the connect dialog)

        /// <summary>What the connect dialog prefills — deliberately NOT <see cref="Host"/>/<see cref="Port"/>
        /// (#978). Those are the live join target and get overwritten by the portal join and by in-game
        /// hosting, so after one visit to an official world the dialog would offer that world's address back
        /// as the "default". Only the connect dialog writes these, and the port starts on the value the
        /// dialog is actually used for: a friend's hosted world on the LAN.</summary>
        public string ManualJoinHost = "127.0.0.1";
        public string ManualJoinPort = LocalServerLauncher.DefaultPort.ToString();
        public string PlayerName = ""; // empty until chosen — the menu gates play actions on it (#221)
        public string Password = "";

        /// <summary>Join grant for an OFFICIAL hosted world (set by the Official-Worlds menu right before
        /// StartJoin; short-lived). Must stay empty for singleplayer/LAN/self-host joins.</summary>
        public string HostedToken = "";

        /// <summary>Id of the joined OFFICIAL hosted world (set together with <see cref="HostedToken"/>);
        /// attached to in-game player reports. Must stay empty for singleplayer/LAN/self-host joins.</summary>
        public string HostedWorldId = "";

        /// <summary>Name-claim token for a glitch.fun arcade session (install-derived, from the session
        /// gateway). Overrides the browser-local <see cref="ClientSettings.PlayerToken"/> for the join,
        /// because that storage resets with every Glitch deployment and would lock returning guests out
        /// of their own claimed name. Must stay empty for every non-arcade join.</summary>
        public string ArcadeNameToken = "";

        /// <summary>One-shot notice shown on the main menu (e.g. why the last join was refused).</summary>
        public string MenuNotice = "";

        /// <summary>Browser builds cannot launch the bundled native server, but they can join a hosted WebSocket server.</summary>
        public static bool BrowserLocalServerBlocked
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        private SplashScreen _splash;
        private StudioSplash _studio;
        private LoadingScreen _loading;
        private IntroCinematic _intro;

        private readonly LocalServerLauncher _localServer = new LocalServerLauncher();
        private bool _hostLocal;

        /// <summary>The bundled server this shell is starting for the world being entered, or null when the
        /// target is a remote host. GameBootstrap's connect loop keeps knocking while it comes up
        /// (<see cref="ConnectRetryPolicy"/>) instead of applying the remote-host retry budget.</summary>
        public LocalServerLauncher LocalServer => _hostLocal ? _localServer : null;

        /// <summary>The in-process singleplayer host (browser builds; usable in the editor for testing).
        /// Null until the first browser-singleplayer start; survives returns to the menu stopped.</summary>
        public BrowserLocalServer BrowserServer { get; private set; }

        /// <summary>Placeholder host for the in-process browser world: it is never resolved or dialed —
        /// the rig recognises it and takes the in-memory wire instead. Nothing listens on this name.</summary>
        public const string BrowserLoopbackHost = "loopback";

        /// <summary>True while <see cref="BootBrowserSingleplayer"/> is still bringing the in-process world
        /// up. The loading screen must not hand off to <see cref="LaunchGame"/> before this clears: the rig
        /// captures the loopback wire once, and a launch that beats the boot ends up with no wire at all,
        /// dialing the "loopback" placeholder host over WebSocket until it gives up (#771).</summary>
        public bool BrowserWorldBooting { get; private set; }
        private bool _serverPending;                          // prepared, waiting to spawn once the screen is up
        private System.Threading.Tasks.Task<bool> _serverLaunch; // the off-thread spawn (so Process.Start can't freeze us)

        /// <summary>The desktop twin of <see cref="BrowserWorldBooting"/>: true while the bundled server this
        /// shell spawned for the world being entered has not yet reported that it listens (its "started on
        /// port" line, relayed by <see cref="LocalServerLauncher.Ready"/>). A fresh world generates for
        /// 10–20 s first. The loading screen holds its hand-off on this (<see cref="LoadingHandoffPolicy"/>),
        /// so the progress bar — not the rig's nameless "Loading world…" curtain — covers the boot (#1800).
        /// False when no bundled server was launched (remote join, or the manual-server fallback).</summary>
        public bool LocalServerBooting => _hostLocal && (_serverPending || _serverLaunch != null) && !_localServer.Ready;

        /// <summary>How far that boot has come, 0..1 — negative while the server has reported no pass yet
        /// (#1988). The loading bar follows this instead of the clock, so it moves with the world build.</summary>
        public float LocalServerBootProgress => _hostLocal ? _localServer.BootProgress : -1f;

        /// <summary>#3260/#3261: the loading screen's status row — the stage the bundled server announced last ("Searching
        /// for landing sites…"), "Connecting…" once it is ready, "Building the world…" in the hand-off frame, and the old
        /// flavour line when no stage is known (a remote join, the browser host, an older server).</summary>
        public string LoadingStatusKey => BootStageText.StatusKey(_loading != null && _loading.HandingOff, LocalServerBooting,
            _hostLocal && _localServer.Ready, _hostLocal ? _localServer.BootStageId : null, "ui.loading.status");

        /// <summary>#3259: starts reading the singleplayer world list in the background, so the world picker opens from
        /// memory. Called when the main menu shows; a no-op while the list is still valid. Browsers have no world list
        /// (one in-process world per browser) and no threads, so they skip it.</summary>
        private static void PrefetchWorldList()
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            LocalServerLauncher.WorldList.Prefetch();
#endif
        }

        private GameObject _gameRoot;

        public bool ContentReady { get; private set; }

        /// <summary>Non-empty after a failed content load (malformed local file) or a failed WebGL content
        /// download — drives the blocking error+retry overlay instead of a dead shell (#422 M8/M9).</summary>
        public string ContentLoadError { get; private set; } = "";

        private bool _splashSoundDone;
        private bool _autoJoinWhenReady;

        /// <summary>
        /// Points the process working directory at a folder we own. Nothing in the client depends on the cwd
        /// (every path is Application.*-absolute, the bundled server gets an explicit WorkingDirectory), but
        /// Mono's Reflection.Emit reads it while MessagePack builds its runtime formatters — and on macOS
        /// <c>getcwd()</c> fails with EACCES when the app was launched from a folder it may not read (a
        /// Terminal sitting in a TCC-protected ~/Documents, a translocated quarantine mount). A Mac player's
        /// first crash report was exactly that: every network send threw UnauthorizedAccessException and the
        /// world was unplayable (#1250). Best effort — a failure here must never take the app down; the codec
        /// has its own JSON fallback for the case the pin did not help.
        /// </summary>
        private static void PinWorkingDirectory()
        {
            // The Unity Editor forbids changing the process working directory during Play Mode (fatal error
            // dialog + forced quit), and the pin is only needed for player builds (#1250) — so skip it in
            // the Editor; there the cwd is already the project folder and nothing depends on it.
#if !UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                string dir = AppPaths.Root;
                System.IO.Directory.CreateDirectory(dir);
                System.IO.Directory.SetCurrentDirectory(dir);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AppShell] Could not pin the working directory: {e.Message}");
            }
#endif
            BlocksBeyondTheStars.Networking.NetCodec.MessagePackFallbackActivated += e =>
                Debug.LogWarning($"[AppShell] MessagePack formatters unavailable — network encoding switched to JSON for this session: {e.GetBaseException().Message}");
        }

        private void Awake()
        {
            PinWorkingDirectory();
            MigrateRenamedPersistentData();
            Settings = ClientSettings.Load();
            FestivalMood.Enabled = Settings.FestivalMood; // #3004: the scene scripts read the mirror
            // Which graphics API this run got — in the browser that is WebGPU or the WebGL 2 fallback (#2390).
            Debug.Log($"[Graphics] {SystemInfo.graphicsDeviceType} — {SystemInfo.graphicsDeviceVersion} on {SystemInfo.graphicsDeviceName}");

            // Install the global crash reporter early (on its own DontDestroyOnLoad object) so unhandled client
            // exceptions are captured app-wide and reported automatically — see CrashReporter. AddComponent runs
            // its Awake (hooks the log callback) synchronously; we pass Settings right after for the report id.
            var crashGo = new GameObject("CrashReporter");
            crashGo.AddComponent<CrashReporter>().Settings = Settings;
            InputMap.Use(Settings); // route remappable controls through the loaded bindings (Stream C)
            AutoQualityCalibrator.SessionStart(Settings); // #3281: Medium → High on last session's world measurement
            Settings.Apply();

            // The player's local texture pack (#1952) — read once, before the first atlas is built, so the menu
            // backdrop already shows it. A missing folder is the normal case and costs nothing.
            GameTextures.UseLocalPack = Settings.UseTexturePack;
            GameTextures.ShowWorldTextures = Settings.ShowWorldTextures;
            TexturePackFolder.Reload();

            // Browser build (#1423): a phone/tablet-class device is touch-first before any touch happens —
            // pre-latch so the very first canvas gets touch-sized hit behavior.
            if (Application.platform == RuntimePlatform.WebGLPlayer && BrowserDevice.IsMobileBrowser)
            {
                TouchControlsUi.NoteTouch();
            }

            // Every platform (#3279): the shell frame-time calibrator steps an auto-managed preset by what THIS device
            // measures, and the world watch records the measurement High needs and hints when the world runs slowly.
            gameObject.AddComponent<AutoQualityCalibrator>().Shell = this;
            gameObject.AddComponent<WorldPerfWatch>().Shell = this;
            if (StreamingAssetsCache.UsesRemoteStreamingAssets)
            {
                StartCoroutine(LoadContentForStartup());
            }
            else
            {
                StreamingAssetsCache.EnsureLocalReady();
                LoadLocalizer();
            }

            if (!string.IsNullOrWhiteSpace(Settings.PlayerName))
            {
                PlayerName = Settings.PlayerName.Trim();
            }

            ApplyGlitchServerDefaults();
            ConfigureOptionalWebAutoJoin();

            // The update restart drains + saves a running singleplayer server before Unity quits (#1448).
            ClientUpdater.PrepareRestart = StopLocalServer;

            // Quiet update check (#543), fired during the splash so the answer is usually in before the
            // menu appears. Editor/WebGL/portable runs no-op inside; failures are silent by design.
            if (Settings.UpdateCheckOnStart)
            {
                ClientUpdater.CheckForNoticeOnStartup(Settings.UpdateFeedUrl);
            }

            // The 3D renders at native resolution (crisp on 4K); the IMGUI UI keeps a readable
            // physical size via UiScale (virtual 1080p layout) instead of a blunt resolution cap.
            _splash = new SplashScreen(this);
            _studio = new StudioSplash(this);
            _loading = new LoadingScreen(this);
            _intro = new IntroCinematic(this);

            // The launcher scene has no camera, and the backdrop's camera needs the content — in the browser that is
            // a whole download away. Until then nothing cleared the frame and every shell canvas left a ghost image
            // (#2185); this one clears while no other camera draws and steps aside for every real one.
            ShellClearCamera.Create();

            GlitchIntegration.InstallIfConfigured();
            if (ContentReady)
            {
                EnsureMenuBackground();
            }

            // Persistent background-music director: spans splash → menu → loading → in-game so the shell
            // screens get music too, and cross-fades context tracks (synth or the AI track library).
            gameObject.AddComponent<ClientMusic>().Shell = this;

            // The feedback hotkey in the main menu and the menu screens around it (#2523): a lean FeedbackUi with no
            // world behind it. It sleeps while a world is loaded — the world rig brings its own instance.
            var menuFeedback = gameObject.AddComponent<FeedbackUi>();
            menuFeedback.Shell = this;
            menuFeedback.Settings = Settings;

            PlaytestHub.Create(this); // the Test Pilot page's state and its catalogue fetch (desktop builds only)
            Playtime.Begin(Settings); // before the feed below builds its address: it may carry k=update or ls=

            // One-per-process background load of the release notes (#543), with the player's language — at program
            // start, so deep-link starts that skip the menu load (and count) it too. See WhatsNewSource.
            WhatsNew.BeginFetch(this, GameLocaleExtensions.Parse(Settings.Language).Code());
        }

        private void ConfigureOptionalWebAutoJoin()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            _autoJoinWhenReady = GlitchIntegration.AutoJoinRequested;
            string playerName = GlitchIntegration.AutoJoinPlayerName;
            if (!string.IsNullOrWhiteSpace(playerName))
            {
                PlayerName = playerName.Trim();
                // A deep-linked name is as deliberate as one typed in the menu (the portal's solo entry
                // sends the name it remembered, #1321): persist it, or the next visit without the parameter
                // fell back to whatever was saved before — or to nothing (#1322).
                if (Settings != null)
                {
                    Settings.PlayerName = PlayerName;
                    Settings.Save();
                }
            }

            // Official-worlds deep-link (the portal's Play button): the join grant rides the page URL
            // and is threaded through the same HostedToken path the native Official-Worlds menu uses —
            // without it the hosted instance's token gate rejects the browser join.
            string hostedToken = GlitchIntegration.AutoJoinHostedToken;
            if (!string.IsNullOrWhiteSpace(hostedToken))
            {
                HostedToken = hostedToken.Trim();
                HostedWorldId = (GlitchIntegration.AutoJoinHostedWorldId ?? "").Trim();
            }
            else if (GlitchIntegration.SingleplayerRequested)
            {
                // ?singleplayer=1 deep-link: straight into the in-browser world once content is ready.
                _autoSingleplayerWhenReady = true;
            }

            // glitch.fun deliberately does NOT auto-join anymore: the menu offers the choice between
            // the shared arcade worlds and the in-browser singleplayer — jumping straight into
            // multiplayer hid that singleplayer exists (first live feedback). The menu's arcade
            // button calls RetryArcadeJoin(); still one click, but a chosen one.
#endif
        }

        private bool _autoSingleplayerWhenReady;

        /// <summary>Set when a deep-linked singleplayer start still needs a name; the WebGL menu consumes it
        /// and opens the name prompt on top of itself (#1322) — unless the What's-new modal is up, in which
        /// case it stays set and <see cref="Update"/> rebuilds the menu once that modal closes (#1368).</summary>
        public bool BrowserNamePromptPending;

        /// <summary>True while the WebGL menu shows the name prompt (#1368): if the one-shot What's-new modal
        /// wants to open meanwhile, the prompt is re-armed and the menu rebuilt so it comes back AFTER the
        /// modal instead of sitting buried under it.</summary>
        public bool BrowserNamePromptShowing;

        /// <summary><c>?singleplayer=1</c> arrived without a name — none in the URL, the settings or an
        /// arcade session (#1322). The name IS the player id, so before asking we look at the world we are
        /// about to restore: a world with exactly one player belongs to that player (a second device
        /// restoring the Glitch cloud copy, settings lost) — adopt the name and go. Otherwise the menu asks
        /// once ("What's your name?") instead of the old silent "Explorer", which permanently baked a
        /// placeholder identity into that browser's one world.</summary>
        private IEnumerator ResolveBrowserPlayerNameThenStart()
        {
            byte[] blob = BrowserLocalServer.LoadLocalBlob();
            if (GlitchCloudSaves.Enabled)
            {
                // A peek only: the boot behind this does its own fetch, and it must still see the cloud
                // version as new — marking it synced here made that boot start from the older local blob
                // while the name had just been adopted from the newer cloud world (#1355).
                yield return GlitchCloudSaves.FetchLatest(cloudBlob =>
                {
                    if (cloudBlob != null)
                    {
                        blob = cloudBlob;
                    }
                }, markSeen: false);
            }

            string saved = BlocksBeyondTheStars.Persistence.MemoryWorldSnapshotPeek.SolePlayerId(blob);
            if (!string.IsNullOrWhiteSpace(saved))
            {
                PlayerName = saved;
                Settings.PlayerName = saved;
                Settings.Save();
                Debug.Log($"[BrowserSP] Adopted the saved world's player '{saved}' for the deep-linked start.");
                StartBrowserSingleplayer();
                yield break;
            }

            if (Phase != ShellPhase.MainMenu)
            {
                yield break; // the player moved on while we looked (menu → settings/credits)
            }

            BrowserNamePromptPending = true;
            if (_uiMenu != null)
            {
                Destroy(_uiMenu); // rebuilt next frame with the prompt open
                _uiMenu = null;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>Menu retry for the glitch.fun arcade: the auto-join runs on page load, but when it
        /// fails (gateway hiccup, full worlds) the menu's Play button re-requests a session instead of
        /// dialing the meaningless default host — on Glitch the player never picks a server.</summary>
        public void RetryArcadeJoin()
        {
            MenuNotice = "";
            StartCoroutine(RequestArcadeJoin());
        }

        private IEnumerator RequestArcadeJoin()
        {
            yield return GlitchIntegration.RequestArcadeSession(PlayerName, (session, error, errorCode) =>
            {
                if (session == null)
                {
                    Debug.LogWarning($"[Glitch] Arcade session failed: {error}");
                    // "glitch_full" = every arcade world is at its player cap, "no_capacity" = the
                    // fleet's RAM budget is spent — either way capacity, not an outage, so point the
                    // player at singleplayer (which needs no server slot) instead of "try again".
                    MenuNotice = errorCode == "glitch_full" || errorCode == "no_capacity"
                        ? L("ui.glitch.arcade_full")
                        : L("ui.glitch.arcade_failed");
                    return;
                }

                PlayerName = session.playerName;
                Host = session.wssUrl;
                HostedToken = session.joinToken;
                HostedWorldId = session.worldId;
                ArcadeNameToken = session.nameToken ?? "";
                _autoJoinWhenReady = true; // the Update() gate joins once content + menu are ready
            });
        }
#endif

        private void ApplyGlitchServerDefaults()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (!GlitchIntegration.TryGetConfiguredServer(out string host, out string port, out string password))
            {
                return;
            }

            Host = host;
            if (!string.IsNullOrWhiteSpace(port))
            {
                Port = port;
            }

            Password = password ?? string.Empty;
            Debug.Log($"[Glitch] Applied WebGL server defaults: {Host}:{Port}.");
#endif
        }

        private IEnumerator LoadContentForStartup()
        {
            // Locale files first (#831): the shell screens run on fixed timers — studio splash 5 s, title
            // splash 3.2 s, the film's shots — and start on the first frame, while the full content
            // cache is 30+ files / ~1.6 MB of HTTP. Waiting for all of it means they render raw "ui.*"
            // keys for their whole visible window. Two locale files are all they need, so fetch those and
            // publish a bootstrap localizer immediately; LoadLocalizer swaps in the content-backed one.
            yield return BootstrapLocalizer();

            System.Exception failure = null;
            yield return StreamingAssetsCache.EnsureReady(ex => failure = ex);
            if (failure != null)
            {
                // One failed download of the ~20 data files (CDN hiccup, flaky mobile network) must not
                // leave a dead menu with raw ui.* keys forever — surface it with a Retry instead (#422 M9).
                // EnsureReady is re-entrant, so RetryContentLoad can simply run this coroutine again.
                Debug.LogError($"Content startup failed: {failure.Message}");
                ContentLoadError = failure.Message;
                yield break;
            }

            LoadLocalizer();
            EnsureMenuBackground();

            // The parse left tens of MB of garbage, and the backdrop paints the block atlas in its first frame. A web build
            // collects between the two frames when asked to, so the atlas takes that room instead of growing the heap (#4578).
            System.GC.Collect();
        }

        /// <summary>Builds a localizer from just the locale tables (active language + the English fallback),
        /// so the browser's shell screens are localized seconds before the content cache is complete. Purely
        /// best-effort — a failed fetch leaves <see cref="Localizer"/> null and the normal load takes over.</summary>
        private IEnumerator BootstrapLocalizer()
        {
            var locale = GameLocaleExtensions.Parse(Settings.Language);
            System.Collections.Generic.Dictionary<string, string> english = null, active = null;

            yield return StreamingAssetsCache.FetchDataText("locales/en.json", text => english = ParseLocaleTable(text));
            if (locale != GameLocale.English)
            {
                yield return StreamingAssetsCache.FetchDataText($"locales/{locale.Code()}.json", text => active = ParseLocaleTable(text));
            }

            if (english == null && active == null)
            {
                yield break; // offline/404 — the keys stay visible until the full load succeeds or errors out
            }

            Localizer = new Localizer(locale, active ?? english, english ?? active);
            UiKit.Localize = L; // shared UI with no screen of its own resolves through here (#1211)
            Debug.Log($"Bootstrap localizer ready for '{locale.Code()}' before the content cache.");
        }

        private static System.Collections.Generic.Dictionary<string, string> ParseLocaleTable(string json)
        {
            try
            {
                return ContentLoader.ParseLocaleTable(json);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"Bootstrap locale parse failed: {e.Message}");
                return null;
            }
        }

        /// <summary>
        /// One-time migration for the game rename: the old install used "Spacecraft" as the Unity
        /// productName changed, which moved <see cref="Application.persistentDataPath"/> to a new
        /// folder. Adopt everything from the old folder (client settings, singleplayer saves,
        /// editor exports) so existing installs keep their data. Must run before anything reads
        /// or writes the persistent data path.
        /// </summary>
        private static void MigrateRenamedPersistentData()
        {
            try
            {
                string newRoot = Application.persistentDataPath;
                string parent = Path.GetDirectoryName(newRoot);
                if (string.IsNullOrEmpty(parent))
                {
                    return;
                }

                string oldRoot = Path.Combine(parent, "Spacecraft");
                if (!Directory.Exists(oldRoot) || File.Exists(Path.Combine(newRoot, "client_settings.json")))
                {
                    return; // nothing to migrate, or the new folder is already in use
                }

                Directory.CreateDirectory(newRoot);
                foreach (string entry in Directory.GetFileSystemEntries(oldRoot))
                {
                    string target = Path.Combine(newRoot, Path.GetFileName(entry));
                    if (File.Exists(target) || Directory.Exists(target))
                    {
                        continue; // never clobber data already present under the new name
                    }

                    if (Directory.Exists(entry))
                    {
                        Directory.Move(entry, target);
                    }
                    else
                    {
                        File.Move(entry, target);
                    }
                }

                Debug.Log($"Migrated persistent data from '{oldRoot}' to '{newRoot}' (game renamed).");
            }
            catch (System.Exception e)
            {
                // A failed migration must never block startup — the game just starts fresh.
                Debug.LogWarning($"Persistent-data migration from the old 'Spacecraft' folder failed: {e.Message}");
            }
        }

        private GameObject _menuBackground;

        /// <summary>Spawns the animated space-scene backdrop shown behind the shell screens.</summary>
        private void EnsureMenuBackground()
        {
            if (!ContentReady)
            {
                return;
            }

            if (_menuBackground == null)
            {
                _menuBackground = new GameObject("MenuBackground");
                _menuBackground.AddComponent<MenuBackground>().Shell = this; // supplies content + hull colour

                // Every rebuild after the first leaves a destroyed backdrop's cloud/sky textures, materials
                // and meshes behind (its OnDestroy frees only the atlas + chunk materials). ReturnToMenu
                // already sweeps; editor close and language change did not (#1463).
                if (_menuBackgroundBuilds++ > 0)
                {
                    StartCoroutine(UnloadDestroyedWorldAssets());
                }
            }
        }

        private int _menuBackgroundBuilds;

        /// <summary>Builds the backdrop anew — the poster capture (#3706) after it switched the preset and the framing.</summary>
        public void RebuildMenuBackground()
        {
            DestroyMenuBackground();
            EnsureMenuBackground();
        }

        private void DestroyMenuBackground()
        {
            if (_menuBackground != null)
            {
                UnityEngine.Object.Destroy(_menuBackground);
                _menuBackground = null;
            }
        }

        /// <summary>Plays the bombastic intro sting over the splash screen (ensures a listener exists).</summary>
        private void PlaySplashSound()
        {
            var clip = Resources.Load<AudioClip>("audio/splash_intro");
            if (clip == null)
            {
                return;
            }

            if (FindAnyObjectByType<AudioListener>() == null)
            {
                gameObject.AddComponent<AudioListener>();
            }

            var src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.volume = 1f; // the master bus is AudioListener.volume — set by Settings.Apply (#3237)
            src.PlayOneShot(clip);
        }

        /// <summary>Plays the developer-studio splash whoosh→tada sting (the bespoke ElevenLabs sound when
        /// bundled, else the intro sting as a fallback so the screen is never silent).</summary>
        public void PlayStudioSting()
        {
            var clip = Resources.Load<AudioClip>("audio/jumave_sting")
                       ?? Resources.Load<AudioClip>("audio/splash_intro");
            if (clip == null)
            {
                return;
            }

            if (FindAnyObjectByType<AudioListener>() == null)
            {
                gameObject.AddComponent<AudioListener>();
            }

            var src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f;
            src.volume = 1f; // the master bus is AudioListener.volume — set by Settings.Apply (#3237)
            src.PlayOneShot(clip);
        }

        /// <summary>(Re)loads content and the localizer for the currently selected language.</summary>
        public void LoadLocalizer()
        {
            if (!StreamingAssetsCache.IsReady)
            {
                if (StreamingAssetsCache.UsesRemoteStreamingAssets)
                {
                    Debug.LogWarning("Remote StreamingAssets content is not ready yet.");
                    return;
                }

                StreamingAssetsCache.EnsureLocalReady();
            }

            string dataDir = StreamingAssetsCache.DataDir;
            var locale = GameLocaleExtensions.Parse(Settings.Language);
            // #1522: the same data directory is already parsed → keep the snapshot; only the language may
            // have changed (Settings → CloseSettings, the language button), and the new locale's table
            // parses on first use inside CreateLocalizer. Nothing else is re-read.
            bool reuse = Content != null && string.Equals(ContentDataDir, dataDir, System.StringComparison.Ordinal);
            if (!reuse)
            {
                GameContent loaded;
                try
                {
                    // Only English + the active locale parse now; the other tables parse on demand (#1522).
                    loaded = ContentLoader.LoadFromDirectory(dataDir, eagerLocale: locale);
                    // #3518/#3523: generator entries the source registry does not accept are dropped as on the server (the editors
                    // never offer one) — inside the guard, so a failure there is a failed load, never an escaped exception.
                    BlocksBeyondTheStars.WorldGeneration.Sources.SourceTemplates.Validate(loaded, w => Debug.LogWarning("[Content] " + w));
                }
                catch (System.Exception e)
                {
                    // One malformed data file (corrupted install, interrupted patch, AV lock) must not escape
                    // Awake and brick the shell with per-frame NREs (#422 M8). With content already loaded
                    // (e.g. a re-load via Settings→CloseSettings) keep the working in-memory snapshot; on a
                    // cold start the error+retry overlay takes over.
                    Debug.LogError($"Content load from '{dataDir}' failed: {e}");
                    if (!ContentReady)
                    {
                        ContentLoadError = e.Message;
                    }

                    return;
                }

                Content = loaded;
                ContentDataDir = dataDir;
                ContentLoadError = "";
                if (AppearanceTemplates.RenewWorn(Content, Settings))
                {
                    Settings.Save(); // #4686: the player wore a skin template that has a new version now
                }

                foreach (var block in Content.Blocks.Values)
                {
                    if (block.Anim != null)
                    {
                        GameTextures.SetOfficialFps(block.Key, block.Anim.Fps); // the speed of its bundled frames (#1957)
                    }
                }

                Debug.Log($"Content loaded from '{dataDir}' ({Content.Blocks.Count} blocks, {Content.Items.Count} items, {Content.Recipes.Count} recipes, {Content.Planets.Count} planet types).");
            }

            Localizer = Content.CreateLocalizer(locale);
            UiKit.Localize = L;
            ContentReady = true;

            // A live world keeps its OWN Localizer (snapshotted at build) — push the change so the running
            // HUD/chat swap language immediately instead of after re-entering the world (Severin playtest).
            CurrentBoot?.SetLanguage(locale);

            // The pause menu caches its texts at build time — drop it so the next show rebuilds localized.
            if (_quitDialog != null)
            {
                Destroy(_quitDialog);
                _quitDialog = null;
            }

            // Same for the cached uGUI shell screens: on WebGL the locale files arrive asynchronously, so the
            // main menu can be built while Localizer is still null and would otherwise show raw ui.* keys until
            // the next phase change (#377). Dropping them here makes Update() rebuild them localized.
            if (_uiMenu != null)
            {
                Destroy(_uiMenu);
                _uiMenu = null;
            }

            if (_uiLoading != null)
            {
                Destroy(_uiLoading);
                _uiLoading = null;
            }
        }

        /// <summary>Retries a failed content load: re-runs the WebGL download when the remote cache never
        /// became ready, else re-reads the local data directory. Wired to the error overlay's button (#422).</summary>
        public void RetryContentLoad()
        {
            ContentLoadError = "";
            if (StreamingAssetsCache.UsesRemoteStreamingAssets && !StreamingAssetsCache.IsReady)
            {
                StartCoroutine(LoadContentForStartup());
            }
            else
            {
                LoadLocalizer();
                if (ContentReady)
                {
                    EnsureMenuBackground();
                }
            }
        }

        /// <summary>Localize, falling back to the key before content is loaded.</summary>
        public string L(string key) => Localizer != null ? Localizer.Get(key) : key;

        public void GoTo(ShellPhase phase) => Phase = phase;

        internal static bool InBrowser => Application.platform == RuntimePlatform.WebGLPlayer;

        /// <summary>No settings count as "seen": then there is nowhere to note that the film ran.</summary>
        private bool FilmSeen => Settings == null || Settings.IntroSeen;

        private static readonly string[] CaptureFlags = { "-captureShots", "-captureClip", "-capturePoster", "-captureMenus", "-perfProbe" };

        /// <summary>Unattended runs (ScreenshotDirector/ClipDirector, PerfProbe) skip the film — a first-run cinematic would stall
        /// their phase waits and land in the frames.</summary>
        private static readonly bool CaptureRun
            = System.Array.Exists(System.Environment.GetCommandLineArgs(), a => System.Array.Exists(CaptureFlags, f => string.Equals(a, f, System.StringComparison.OrdinalIgnoreCase)));

        /// <summary>The film follows the studio logo: its landscape can be read ahead.</summary>
        internal bool FilmComes => StartOrder.FilmAfterStudio(InBrowser, FilmSeen, CaptureRun, ContentReady);

        /// <summary>The film's scene is gone: frees what it made, as after a world.</summary>
        internal void SweepAfterFilm()
        {
            if (isActiveAndEnabled)
            {
                StartCoroutine(UnloadDestroyedWorldAssets());
            }
        }

        /// <summary>The studio logo is over. The first launch on a computer goes on with the film (#759, #4769), the title follows it;
        /// every other start goes to the title.</summary>
        public void OnStudioSplashDone()
            => GoTo(FilmComes ? ShellPhase.Intro : ShellPhase.Splash);

        /// <summary>The title is over: the menu, or in the browser on the first visit the film. Credits can replay it any time.</summary>
        public void OnTitleSplashDone()
            => GoTo(StartOrder.FilmAfterTitle(InBrowser, FilmSeen, CaptureRun) ? ShellPhase.Intro : ShellPhase.MainMenu);

        /// <summary>The title stands at the end of the film: the menu's music has carried the film and goes on under it.</summary>
        internal bool TitleEndsFilm => Phase == ShellPhase.Splash && _intro != null && _intro.RanBeforeTitle;

        /// <summary>Replays the intro cinematic from the Credits screen (never re-stamps the seen flag).</summary>
        public void PlayIntroFromCredits()
        {
            _intro.BeginReplay();
            GoTo(ShellPhase.Intro);
        }

        /// <summary>Intro finished or was skipped: stamp the once-per-install flag (not on replays) and go on to the title, whose
        /// logo takes the bombastic sting that otherwise plays on the menu's first reveal. In the browser the title came first: there
        /// the film ends in the menu.</summary>
        public void OnIntroFinished(bool replay)
        {
            if (!replay && Settings != null && !Settings.IntroSeen)
            {
                Settings.IntroSeen = true;
                Settings.Save();
            }

            if (!StartOrder.TitleAfterFilm(InBrowser))
            {
                GoTo(ShellPhase.MainMenu);
                return;
            }

            _splashSoundDone = true;
            PlaySplashSound();
            GoTo(ShellPhase.Splash);
        }

        /// <summary>Forces the save-select screen to rebuild next frame (e.g. after deleting a world) — the phase
        /// stays SaveSelect, so without this the list wouldn't refresh and a delete looked like it did nothing (B59).</summary>
        public void RefreshSaveSelect()
        {
            if (_uiSaveSelect != null)
            {
                Destroy(_uiSaveSelect);
                _uiSaveSelect = null;
            }
        }

        /// <summary>
        /// Builds a shell screen when its phase starts and destroys it when the phase ends — the same four lines every
        /// uGUI shell screen (settings, credits, editors, world picker, multiplayer) needed, now in one place (#3665).
        /// </summary>
        private void SyncShellScreen(ShellPhase phase, ref GameObject screen, System.Func<AppShell, GameObject> build)
        {
            if (Phase == phase && screen == null)
            {
                screen = build(this);
                UiKit.BootScreen(screen);
            }
            else if (Phase != phase && screen != null)
            {
                Destroy(screen);
                screen = null;
            }
        }

        /// <summary>Opens the Multiplayer screen (#3665): official worlds, joining a server, hosting on the network.</summary>
        public void OpenMultiplayer(int tab = 0)
        {
            MultiplayerTab = tab;
            Phase = ShellPhase.Multiplayer;
        }

        /// <summary>The tab the Multiplayer screen opens on: 0 official worlds, 1 join a server, 2 host on your network.</summary>
        public int MultiplayerTab { get; set; }

        /// <summary>Opens My worlds with the "Open to friends" switch already on — the Multiplayer screen's host tab (#3664).</summary>
        public void OpenMyWorldsForHosting() => StartHost();

        // Where CloseSettings returns to. Settings is opened both from the main menu and from the in-game pause
        // menu; it must go back to whichever it came from, so the player can change the volume mid-game without
        // quitting the world (Severin playtest).
        private ShellPhase _settingsReturnPhase = ShellPhase.MainMenu;

        public void OpenSettings()
        {
            _settingsReturnPhase = Phase;
            if (Phase == ShellPhase.InGame)
            {
                ShowQuitDialog(false); // tuck the pause menu away while the settings overlay is up
            }

            Phase = ShellPhase.Settings;
        }

        public void CloseSettings()
        {
            Settings.Save();
            Settings.Apply();
            LoadLocalizer(); // language may have changed
            if (_settingsReturnPhase == ShellPhase.InGame && _gameRoot != null)
            {
                Phase = ShellPhase.InGame;
                ShowQuitDialog(true); // back to the (still-paused) pause menu over the live world
            }
            else
            {
                Phase = ShellPhase.MainMenu;
            }
        }

        /// <summary>True while the save-select screen is picking a world to HOST (multiplayer)
        /// instead of singleplayer — set by the main menu, read by <see cref="UiSaveSelect"/>.</summary>
        public bool HostMode { get; private set; }

        /// <summary>While hosting: the LAN address friends can join ("ip:port"), shown in-game. Else empty.</summary>
        public string HostInfo { get; private set; } = "";

        /// <summary>Opens the singleplayer world picker (choose an existing save or start a new one).</summary>
        public void StartSingleplayer()
        {
            if (ShowBrowserLocalServerBlockedNotice())
            {
                return;
            }

            HostMode = false;
            Phase = ShellPhase.SaveSelect;
        }

        /// <summary>Opens the world picker in host mode (any singleplayer save can be hosted, "open to LAN" style).</summary>
        public void StartHost()
        {
            if (ShowBrowserLocalServerBlockedNotice())
            {
                return;
            }

            HostMode = true;
            Phase = ShellPhase.SaveSelect;
        }

        /// <summary>Launches singleplayer on a specific world (creates it if new); seed 0 = derive from name. The
        /// creative flags are only honoured when the world is first created (the server bakes them into the save).</summary>
        public void StartSingleplayerWorld(string worldName, long seed = 0,
            bool creativeUnlockAll = false, bool creativeAllShips = false, bool creativeKit = false,
            bool sandbox = false,
            WorldCreationOptions worldOptions = null, bool creativeFlight = false)
            => StartLocalWorld(worldName, seed, creativeUnlockAll, creativeAllShips, creativeKit, sandbox, worldOptions,
                maxPlayers: 1, password: null, creativeFlight);

        /// <summary>Hosts a multiplayer world in-game: launches the bundled server on a singleplayer save
        /// with the chosen player cap (+ optional join password) and joins it immediately. The host's
        /// player name is passed as <c>--admins</c>, so the host is always an admin (the very first
        /// player of a fresh world is its WorldAdmin anyway).</summary>
        public void StartHostWorld(string worldName, int maxPlayers, string password, long seed = 0,
            bool creativeUnlockAll = false, bool creativeAllShips = false, bool creativeKit = false,
            bool sandbox = false,
            WorldCreationOptions worldOptions = null, bool creativeFlight = false)
            => StartLocalWorld(worldName, seed, creativeUnlockAll, creativeAllShips, creativeKit, sandbox, worldOptions,
                Mathf.Clamp(maxPlayers, 2, 16), password, creativeFlight);

        private void StartLocalWorld(string worldName, long seed,
            bool creativeUnlockAll, bool creativeAllShips, bool creativeKit, bool sandbox, WorldCreationOptions worldOptions,
            int maxPlayers, string password, bool creativeFlight = false)
        {
            if (ShowBrowserLocalServerBlockedNotice())
            {
                return;
            }

            // Singleplayer AND in-game hosting run the bundled dedicated server as a child process
            // (Option A), then connect to it like any other server; hosting just opens the player cap.
            bool hosting = maxPlayers > 1;
            _hostLocal = true;
            MenuNotice = "";
            Settings.LastWorld = worldName;
            Settings.Save();
            LocalServerLauncher.InvalidateWorldList(); // #3259: this world is created or written now — the list re-reads

            // Prepare the launch on the main thread (it reads Unity paths), but DON'T spawn the server yet:
            // show the loading screen first (below), then spawn it on a background thread. Otherwise the
            // blocking Process.Start (a Defender first-scan of the freshly-built EXE can stall it for seconds)
            // would freeze the menu so "nothing happens" before the loading screen appears.
            if (_localServer.Prepare(LocalServerLauncher.ConfiguredPort, Settings.ViewDistanceChunks, worldName, seed,
                    creativeUnlockAll, creativeAllShips, creativeKit, sandbox, worldOptions?.ToArgs(),
                    maxPlayers, password, hosting ? worldName : "Singleplayer", PlayerName, creativeFlight))
                    // #3021: no operator override any more — "My festivals" rides on the join and the live intent, so a change
                    // takes effect at once, in this host and the browser's alike (#3020 fixed the browser by the same means).
            {
                Host = _localServer.Host;
                Port = _localServer.Port.ToString();
                Password = password ?? "";
                HostInfo = hosting ? $"{LocalLanIp()}:{_localServer.Port}" : "";
                _loading.MinShow = 2.5f; // minimum only — the hand-off then waits for the server's ready line (LocalServerBooting)
                _serverPending = true;
            }
            else
            {
                // No bundled server (not published yet): fall back to a manually started one.
                Host = "127.0.0.1";
                Password = "";
                HostInfo = "";
            }

            Phase = ShellPhase.Loading;
        }

        /// <summary>In-process singleplayer for browser builds: WebGL cannot spawn the bundled server
        /// process, so the REAL authoritative server runs inside this client (LoopbackTransport +
        /// MemoryWorldRepository), pumped by <see cref="BrowserLocalServer"/>. One persistent world per
        /// browser (IndexedDB blob), cloud-synced on glitch.fun for logged-in accounts.</summary>
        /// <summary>PerfProbe only (#1442): fixes the seed of the NEXT fresh browser world so A/B
        /// measurement runs generate identical terrain (each run starts on a fresh browser profile,
        /// so there is no saved blob to win over it). Null = the normal random seed.</summary>
        [System.NonSerialized] public long? BrowserSeedOverride;

        public void StartBrowserSingleplayer()
        {
            MenuNotice = "";
            HostedToken = "";
            HostedWorldId = "";
            ArcadeNameToken = "";
            Password = "";
            HostInfo = "";
            _hostLocal = false;
            _serverPending = false;
            Host = BrowserLoopbackHost; // GameBootstrap picks the loopback transport off shell.BrowserServer.Link
            _loading.MinShow = 1.2f;
            BrowserWorldBooting = true; // MinShow is a minimum, not a deadline — the boot gates the launch
            Phase = ShellPhase.Loading;
            StartCoroutine(BootBrowserSingleplayer());
        }

        /// <summary>"New world…" from the browser menu (#1181): throws the world saved in this browser away
        /// and starts a fresh one. The in-process host is already stopped in the menu (ReturnToMenu drained +
        /// saved it), so the delete is final — the menu asks for confirmation first. A host that is somehow
        /// still running is dropped WITHOUT saving, so no stop-save can resurrect the world being deleted.</summary>
        public void StartNewBrowserWorld()
        {
            if (BrowserServer != null && BrowserServer.Running)
            {
                BrowserServer.StopAndSave(save: false);
            }

            BrowserLocalServer.ResetLocalWorld();
            StartBrowserSingleplayer();
        }

        private IEnumerator BootBrowserSingleplayer()
        {
            // Two frames so the loading screen is actually visible before the synchronous initial
            // worldgen blocks the (single) thread.
            yield return null;
            yield return null;

            // The browser menu is usable before the game data has arrived, and after every update the whole data set
            // downloads again. Started without it, the in-process server threw in its constructor and the player got
            // "could not be started in this browser" (#2186). Hold here instead, behind the loading screen — it shows
            // the download meanwhile; a failed download belongs to the content-error overlay and its Retry.
            while (!ContentReady)
            {
                if (Phase != ShellPhase.Loading)
                {
                    BrowserWorldBooting = false;
                    yield break; // the shell moved on while the data was still loading
                }

                if (!string.IsNullOrEmpty(ContentLoadError))
                {
                    BrowserWorldBooting = false;
                    ReturnToMenu();
                    yield break;
                }

                yield return null;
            }

            if (BrowserServer == null)
            {
                var go = new GameObject("BrowserLocalServer");
                DontDestroyOnLoad(go);
                BrowserServer = go.AddComponent<BrowserLocalServer>();
            }
            else if (BrowserServer.Running)
            {
                BrowserServer.StopAndSave(); // restart cleanly (menu → SP → menu → SP)
            }

            byte[] blob = BrowserLocalServer.LoadLocalBlob();

            // glitch.fun cloud save: a newer cloud snapshot wins over the local blob (continuing on
            // another device). Guests and non-Glitch hosts skip this silently — local-only then.
            if (GlitchCloudSaves.Enabled)
            {
                yield return GlitchCloudSaves.FetchLatest(cloudBlob =>
                {
                    if (cloudBlob != null)
                    {
                        blob = cloudBlob;
                    }
                });
            }

            long freshSeed = BrowserSeedOverride ?? ((long)UnityEngine.Random.Range(1, int.MaxValue) << 16 ^ System.DateTime.UtcNow.Ticks);
            if (!BrowserServer.StartServer(Content, blob, freshSeed))
            {
                BrowserWorldBooting = false;
                ReturnToMenu();
                // #2223: a world saved by a newer build was refused and left as it is — "update", not "reload the page".
                MenuNotice = L(BrowserServer.SaveTooNew ? "ui.sp.save_too_new" : "ui.sp.browser_failed");
                if (BrowserServer.SaveTooNew)
                {
                    // If that world came from the cloud, it must not count as synced: the next start would boot the
                    // older local world and upload it over the newer one.
                    GlitchCloudSaves.ForgetFetched();
                }

                yield break;
            }

            GlitchCloudSaves.Attach(this, BrowserServer); // upload each durable save (no-op off glitch.fun)
            BrowserWorldBooting = false; // the wire exists — the loading screen may hand off now
        }

        /// <summary>The machine's LAN IPv4 (the address friends on the same network join), or loopback.
        /// Enumeration happens here (it needs the platform); WHICH interface wins is decided by the
        /// unit-tested <see cref="LanAddress"/> — "the first one that is up" used to hand out the
        /// Hyper-V/VirtualBox/VPN address on any box that has one (#984).</summary>
        public static string LocalLanIp()
        {
            try
            {
                var candidates = new List<LanCandidate>();
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up
                        || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                    {
                        continue;
                    }

                    var props = ni.GetIPProperties();
                    bool hasGateway = false;
                    foreach (var gw in props.GatewayAddresses)
                    {
                        // A gateway entry of 0.0.0.0 is Windows' way of saying "none" on some adapters.
                        if (gw?.Address != null
                            && gw.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                            && !System.Net.IPAddress.Any.Equals(gw.Address))
                        {
                            hasGateway = true;
                            break;
                        }
                    }

                    bool physical = ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet
                        || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211
                        || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.GigabitEthernet
                        || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.FastEthernetT
                        || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.FastEthernetFx;

                    foreach (var addr in props.UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        {
                            candidates.Add(new LanCandidate(addr.Address.ToString(), hasGateway, physical,
                                ni.Name + " " + ni.Description));
                        }
                    }
                }

                return LanAddress.Pick(candidates);
            }
            catch
            {
                // Fall through to loopback — the host can still read the port from the dialog.
                return LanAddress.Loopback;
            }
        }

        /// <summary>The "ip:port" a friend on the same network types into Connect — the host screen shows
        /// it BEFORE the world launches (#984), and <see cref="HostInfo"/> repeats it in-game. Reads the
        /// live interface list on each call, so switching from cable to Wi-Fi is picked up. The port is the one the
        /// bundled server will listen on — a start option may have moved it (<see cref="LocalServerLauncher.ConfiguredPort"/>).</summary>
        public static string LanJoinAddress()
            => (ScreenshotDirector.CapturingMenus ? ScreenshotDirector.SampleLanIp : LocalLanIp()) + ":" + LocalServerLauncher.ConfiguredPort.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public void StartJoin()
        {
            _hostLocal = false;
            HostInfo = "";
            MenuNotice = "";
            _loading.MinShow = 0.6f;
            Phase = ShellPhase.Loading;
        }

        public bool ShowBrowserLocalServerBlockedNotice()
        {
            if (!BrowserLocalServerBlocked)
            {
                return false;
            }

            MenuNotice = L("ui.webgl.gameplay_blocked");
            HostInfo = "";
            _serverPending = false;
            Phase = ShellPhase.MainMenu;
            if (_uiMenu != null)
            {
                Destroy(_uiMenu);
                _uiMenu = null;
            }

            return true;
        }

        /// <summary>#3021: drops the main menu so the next frame builds it again — the festival card after "My festivals"
        /// changed. Nothing happens outside the menu (the next return to it builds a fresh one anyway).</summary>
        public void RefreshMainMenu()
        {
            if (Phase == ShellPhase.MainMenu && _uiMenu != null)
            {
                Destroy(_uiMenu);
                _uiMenu = null;
            }
        }

        public void Quit()
        {
            Playtime.BeginQuitReport(); // the session-length report travels while the local world saves
            StopLocalServer();
            Application.Quit();
        }

        /// <summary>Stops the bundled singleplayer server (graceful: the launcher closes its stdin and waits for the
        /// drain + save). Internal for the clip recorder, which deletes its throwaway world afterwards (#2417).</summary>
        internal void StopLocalServer()
        {
            _serverPending = false;
            if (_serverLaunch != null)
            {
                try { _serverLaunch.Wait(3000); } catch { } // let an in-flight spawn finish so we can stop it
                _serverLaunch = null;
            }

            if (_hostLocal)
            {
                _localServer.Stop();
                _hostLocal = false;
                LocalServerLauncher.InvalidateWorldList(); // #3259: the final save moved this world to the top of the list
            }

            HostInfo = "";
        }

        private void OnApplicationQuit() => _localServer.Stop();

        private void OnDestroy() => _localServer.Stop();

        /// <summary>Builds the in-game rig (player + camera + world + HUD) and enters play.</summary>
        public void LaunchGame()
        {
            if (!ContentReady)
            {
                Debug.LogWarning("Game launch delayed until bundled content is ready.");
                return;
            }

            DestroyMenuBackground();
            LaunchTiming.Begin(); // #3261: the world's first frame logs where the client's preparation went
            var rigWatch = System.Diagnostics.Stopwatch.StartNew();
            _gameRoot = WorldRig.Build(this);
            LaunchTiming.Note("rig", rigWatch.Elapsed.TotalMilliseconds);
            CurrentBoot = Boot(); // hand the live world to the music director
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Phase = ShellPhase.InGame;
        }

        /// <summary>The loading screen waited the whole <see cref="LoadingHandoffPolicy.LocalBootCeilingSeconds"/>
        /// for the bundled server to report ready and it never did (alive but wedged, or its log line never
        /// came): stop it and go back to the menu with the launch-failed notice instead of launching into a
        /// world that cannot be joined. A server that DIES is caught earlier by the launch watcher in Update.</summary>
        public void AbortLocalServerBoot()
        {
            Debug.LogError($"Local server did not report ready within {LoadingHandoffPolicy.LocalBootCeilingSeconds:0} s — returning to menu.");
            ReturnToMenu();
            MenuNotice = LocalServerFailedNotice();
        }

        /// <summary>The menu notice for a bundled server that did not come up. A world that was saved by a newer
        /// version of the game has its own text (#2223): the server refused it and left it untouched, so the player
        /// needs "update the game" — not the antivirus-and-port hint of a server that could not start. The launcher
        /// keeps that verdict across its stop, so this reads the same before and after <see cref="ReturnToMenu"/>.</summary>
        private string LocalServerFailedNotice()
            => L(_localServer.SaveTooNew ? "ui.sp.save_too_new" : "ui.sp.server_failed");

        // NOTE (#413 N2): Alt-Tab cursor re-lock used to live in an OnApplicationFocus handler here — with
        // hand-rolled "is anyone else holding the cursor?" checks that missed space flight. The arbiter in
        // GameBootstrap.LateUpdate now re-asserts the lock every frame from the owner set, which covers
        // focus regain in every mode with no special-casing.

        /// <summary>Tears down the in-game world, stops the local server, and returns to the menu.</summary>
        public void ReturnToMenu()
        {
            CurrentBoot = null; // the music director falls back to shell-phase music
            if (_gameRoot != null)
            {
                WorldRig.TearDown(_gameRoot); // GameBootstrap.OnDestroy disconnects
                _gameRoot = null;
            }

            StopLocalServer();
            if (BrowserServer != null && BrowserServer.Running)
            {
                BrowserServer.StopAndSave(); // in-process SP: drain + save + persist the blob
            }

            EnsureMenuBackground();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _confirmQuit = false;
            // The world's hold arbiter goes with its GameBootstrap (OnDestroy forgets it, #2461) — no stale keep-alive
            // can put the NEXT world to sleep.
            if (_quitDialog != null)
            {
                UnityEngine.Object.Destroy(_quitDialog);
                _quitDialog = null;
            }

            Phase = ShellPhase.MainMenu; // leaving the game returns to the main menu
            StartCoroutine(UnloadDestroyedWorldAssets());
        }

        /// <summary>Sweeps the destroyed world's procedural assets (sky/starfield meshes+materials, chunk
        /// render meshes, icon sprites, the previous MenuBackground's leftovers). This is a single-scene game,
        /// so nothing else ever frees them — without this pass every menu↔world cycle leaks ~20 MB+, enough
        /// to OOM a WebGL tab after repeated world-hopping (#423). Deferred one frame so the
        /// <see cref="UnityEngine.Object.Destroy"/> calls above (end-of-frame) have actually released their
        /// references; GameBootstrap.OnDestroy clears the static caches that would otherwise pin the atlas.</summary>
        private IEnumerator UnloadDestroyedWorldAssets()
        {
            if (_assetSweepQueued)
            {
                yield break; // ReturnToMenu + the backdrop rebuild both ask in the same frame — one pass is enough
            }

            _assetSweepQueued = true;
            yield return null;
            _assetSweepQueued = false;
            Resources.UnloadUnusedAssets();
        }

        private bool _assetSweepQueued;

        private bool _confirmQuit; // showing the "quit to menu?" confirmation over the game
        private bool _chatTypingPrev; // chat focus last frame (so closing chat with Esc doesn't pop quit)
        private bool _fieldTypingPrev; // text field focused last frame (an Esc that unfocuses it clears isFocused the same frame)
        private GameObject _quitDialog;

        private GameBootstrap Boot() => _gameRoot != null ? _gameRoot.GetComponentInChildren<GameBootstrap>() : null;

        /// <summary>
        /// Asks the server to hold the world while the Esc menu is up, and to let it run again afterwards.
        /// A player asked for this: the dialog was already called "Pause" with a "Resume" button, but hunger,
        /// creatures and the clock all kept running behind it.
        /// <para>
        /// It has to go through the server — singleplayer runs the bundled server as its own process, so
        /// stopping the client alone would freeze the camera while the world carried on. In multiplayer the
        /// world only actually holds once every player is in their menu (#973); until then this is just an
        /// intent, and the dialog says who it is still waiting for.
        /// </para>
        /// Tied to <see cref="_confirmQuit"/> (the menu session), not to the dialog's visibility — opening
        /// Settings from the pause menu hides the dialog but must not resume the world.
        /// <para>
        /// The hold goes through the world's <see cref="GameBootstrap.WorldHold"/> arbiter under the "menu" name
        /// (#2461): the feedback dialog holds under its own name, so closing either one keeps the other's hold, and the
        /// arbiter runs the keep-alive the server relies on (#973, heartbeat from #964) for both.
        /// </para>
        /// </summary>
        private void SetWorldPaused(bool paused)
        {
            var hold = Boot()?.WorldHold;
            if (hold == null)
            {
                return; // no world (yet / any more) — nothing to hold
            }

            if (paused)
            {
                hold.Hold(BlocksBeyondTheStars.Client.WorldHoldArbiter.Menu, Time.realtimeSinceStartup);
            }
            else
            {
                hold.Release(BlocksBeyondTheStars.Client.WorldHoldArbiter.Menu);
            }
        }

        private void CancelQuit()
        {
            _confirmQuit = false;
            CloseCallAdminDialog(); // #3508: the "Call an admin" box goes with the pause menu (AppShell.Admin.cs)
            SetWorldPaused(false);
            ShowQuitDialog(false);
            // Release our ownership — the arbiter re-locks the cursor this frame unless another panel is
            // still open. Before #413 this path only cleared the shared MenuOpen bool and never re-locked,
            // so "Resume" left a live, visible OS cursor over the game (M3).
            Boot()?.SetMenuOwner(this, false);
        }

        private GameObject _uiMenu;
        private GameObject _uiUpdateNotice;
        private GameObject _uiWhatsNew;
        private bool _whatsNewOpen;
        private bool _whatsNewAutoDone;
        private GameObject _uiLoading;

        /// <summary>Opens the "What's new?" dialog over the main menu (menu button, and the one-shot
        /// auto-open after an update). Spawned/torn down by <see cref="Update"/> with the phase.</summary>
        public void OpenWhatsNew() => _whatsNewOpen = true;

        /// <summary>Closes the "What's new?" dialog (its Back button).</summary>
        public void CloseWhatsNew() => _whatsNewOpen = false;

        /// <summary>Whether the "What's new?" dialog is (about to be) shown — the WebGL name prompt defers to it (#1368).</summary>
        public bool WhatsNewOpen => _whatsNewOpen;
        private GameObject _uiSettings;
        private GameObject _uiCredits;
        private GameObject _uiEditors;
        private GameObject _uiSaveSelect;
        private GameObject _uiMultiplayer;
        private GameObject _uiContentError;

        /// <summary>Blocking "content failed to load" overlay with a Retry button (#422 M8/M9). Texts are
        /// hardcoded per-language here — the locale files themselves are part of the content that failed,
        /// so the localizer cannot help. Keep the switch in sync with the shipped languages.</summary>
        private GameObject BuildContentErrorUi()
        {
            string code = GameLocaleExtensions.Parse(Settings?.Language).Code();
            string titleText, bodyText, retryText;
            switch (code)
            {
                case "de":
                    titleText = "Inhalte konnten nicht geladen werden";
                    bodyText = "Das Laden der Spieldaten ist fehlgeschlagen. Prüfe deine Internetverbindung bzw. die Installation und versuche es dann erneut.";
                    retryText = "Erneut versuchen";
                    break;
                case "fr":
                    titleText = "Échec du chargement du contenu";
                    bodyText = "Le chargement des données du jeu a échoué. Vérifie ta connexion Internet ou l'installation, puis réessaie.";
                    retryText = "Réessayer";
                    break;
                case "es":
                    titleText = "No se pudo cargar el contenido";
                    bodyText = "No se pudieron cargar los datos del juego. Comprueba tu conexión a Internet o la instalación y vuelve a intentarlo.";
                    retryText = "Reintentar";
                    break;
                case "it":
                    titleText = "Impossibile caricare i contenuti";
                    bodyText = "Il caricamento dei dati di gioco non è riuscito. Controlla la connessione a Internet o l'installazione e riprova.";
                    retryText = "Riprova";
                    break;
                case "pt":
                    titleText = "Falha ao carregar o conteúdo";
                    bodyText = "Não foi possível carregar os dados do jogo. Verifique sua conexão com a internet ou a instalação e tente novamente.";
                    retryText = "Tentar novamente";
                    break;
                case "pl":
                    titleText = "Nie udało się wczytać zawartości";
                    bodyText = "Wczytywanie danych gry nie powiodło się. Sprawdź połączenie z internetem lub instalację i spróbuj ponownie.";
                    retryText = "Spróbuj ponownie";
                    break;
                case "tr":
                    titleText = "İçerik yüklenemedi";
                    bodyText = "Oyun verileri yüklenemedi. İnternet bağlantını veya kurulumu kontrol edip tekrar dene.";
                    retryText = "Tekrar dene";
                    break;
                case "nl":
                    titleText = "Inhoud kon niet worden geladen";
                    bodyText = "Het laden van de spelgegevens is mislukt. Controleer je internetverbinding of de installatie en probeer het daarna opnieuw.";
                    retryText = "Opnieuw proberen";
                    break;
                case "ru":
                    titleText = "Не удалось загрузить контент";
                    bodyText = "Не удалось загрузить данные игры. Проверь подключение к интернету или установку и попробуй ещё раз.";
                    retryText = "Повторить";
                    break;
                case "uk":
                    titleText = "Не вдалося завантажити вміст";
                    bodyText = "Не вдалося завантажити дані гри. Перевір з'єднання з інтернетом або встановлення і спробуй ще раз.";
                    retryText = "Спробувати ще раз";
                    break;
                case "zh":
                    titleText = "内容加载失败";
                    bodyText = "游戏数据加载失败。请检查网络连接或安装情况，然后重试。";
                    retryText = "重试";
                    break;
                case "ja":
                    titleText = "コンテンツを読み込めませんでした";
                    bodyText = "ゲームデータの読み込みに失敗しました。インターネット接続またはインストールを確認して、もう一度試してください。";
                    retryText = "再試行";
                    break;
                case "ko":
                    titleText = "콘텐츠를 불러오지 못했습니다";
                    bodyText = "게임 데이터를 불러오지 못했습니다. 인터넷 연결이나 설치 상태를 확인한 뒤 다시 시도해 주세요.";
                    retryText = "다시 시도";
                    break;
                default:
                    titleText = "Content failed to load";
                    bodyText = "Loading the game data failed. Check your internet connection or the install, then try again.";
                    retryText = "Retry";
                    break;
            }

            var canvas = UiKit.CreateCanvas("ContentErrorUI");
            canvas.sortingOrder = 90; // above every shell screen — the shell is unusable without content
            var root = canvas.transform;

            const float w = 720f, h = 320f;
            float x = (1920f - w) * 0.5f, y = (1080f - h) * 0.5f;
            // Shared scrim + opaque panel (#588). The content hangs on the panel: that one sits in the middle of any screen shape.
            var (_, panel) = UiKit.AddModalOverlay(root, x, y, w, h);

            var title = UiKit.AddText(panel, 32, 28, w - 64, 34,
                titleText, 26, UiKit.TextCol, TextAnchor.MiddleLeft);
            title.fontStyle = FontStyle.Bold;

            UiKit.AddText(panel, 32, 80, w - 64, 84, bodyText,
                18, UiKit.TextCol, TextAnchor.UpperLeft);

            UiKit.AddText(panel, 32, 168, w - 64, 60, ContentLoadError ?? string.Empty,
                14, UiKit.CyanDim, TextAnchor.UpperLeft);

            UiKit.AddButton(panel, (w - 280f) * 0.5f, h - 82, 280, 56,
                retryText, RetryContentLoad);

            return canvas.gameObject;
        }
        private GameObject _editorRoot;

        /// <summary>Opens the standalone ship-type editor (build a ship design + save it).</summary>
        public void OpenShipEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("ShipEditor");
            _editorRoot.AddComponent<ShipEditor>().Shell = this;
            Phase = ShellPhase.ShipEditor;
        }

        /// <summary>Closes the ship editor and returns to the editors submenu.</summary>
        public void CloseShipEditor() => CloseMenuEditor();

        /// <summary>
        /// Closes whichever menu editor is open and returns to the editors submenu (#3696) — the one body behind the eight
        /// public <c>Close*Editor</c> methods (each editor's Back, <c>ScreenshotDirector</c>), which used to be eight copies:
        /// the editor's root goes (its <c>OnDestroy</c> takes the canvas, the shell writes a draft of unsaved work), the menu
        /// backdrop comes back and the cursor is freed (a 3D editor may have locked it for right-mouse look).
        /// </summary>
        private void CloseMenuEditor()
        {
            if (_editorRoot != null)
            {
                Destroy(_editorRoot);
                _editorRoot = null;
            }

            EnsureMenuBackground();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Phase = ShellPhase.Editors; // back to the editors submenu
        }

        /// <summary>True for the phases of the menu editors (the cards of the editors submenu).</summary>
        private static bool IsMenuEditor(ShellPhase phase) => phase is ShellPhase.ShipEditor or ShellPhase.AvatarEditor
            or ShellPhase.StructureEditor or ShellPhase.ContentEditor or ShellPhase.MaterialEditor or ShellPhase.TextureEditor
            or ShellPhase.FormEditor or ShellPhase.ToolLookEditor;

        /// <summary>
        /// Esc / pad B in a menu editor (#3690) — the ONE reader of the key there. An editor on the <see cref="EditorShell"/>
        /// gets it through <see cref="EditorShell.HandleCancel"/>: a text field that just took the key, then the shell's own
        /// dialog, then the editor's topmost picker / panel / pad mode (<see cref="IEditorDocument.CloseTopLayer"/>) — never the
        /// editor itself; it is left only through Back, its draft keeps the work. An editor not on the shell yet keeps its
        /// old rule (the press closes it) — except while the press only left a text field, or a layer that reads its own
        /// cancel had it (the submit dialog, the pad's canvas mode).
        /// </summary>
        private void CancelInMenuEditor(bool fieldTypingRecent)
        {
            if (EditorShell.Current != null)
            {
                EditorShell.Current.HandleCancel(fieldTypingRecent);
                return;
            }

            if (!fieldTypingRecent && !CreationSubmitDialog.OwnsCancel && !PadCanvasFocus.OwnsCancel)
            {
                CloseMenuEditor();
            }
        }

        /// <summary>Opens the avatar skin designer (edit per-part colours + export a skin).</summary>
        public void OpenAvatarEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("AvatarEditor");
            _editorRoot.AddComponent<AvatarEditor>().Shell = this;
            Phase = ShellPhase.AvatarEditor;
        }

        /// <summary>Closes the avatar editor and returns to the editors submenu.</summary>
        public void CloseAvatarEditor() => CloseMenuEditor();

        /// <summary>Opens the station / settlement structure editor (build a template + save it).</summary>
        public void OpenStructureEditor(StructureEditor.Mode mode)
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("StructureEditor");
            var ed = _editorRoot.AddComponent<StructureEditor>();
            ed.Shell = this;
            ed.EditorMode = mode;
            StructureEditorPlaytestKind = mode == StructureEditor.Mode.Settlement
                ? BlocksBeyondTheStars.Shared.Playtests.PlaytestEditorEvents.Settlement
                : BlocksBeyondTheStars.Shared.Playtests.PlaytestEditorEvents.Station;
            Phase = ShellPhase.StructureEditor;
        }

        public void OpenStationEditor() => OpenStructureEditor(StructureEditor.Mode.Station);
        public void OpenSettlementEditor() => OpenStructureEditor(StructureEditor.Mode.Settlement);

        /// <summary>Opens the item + recipe designer.</summary>
        public void OpenContentEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("ContentEditor");
            _editorRoot.AddComponent<ContentEditor>().Shell = this;
            Phase = ShellPhase.ContentEditor;
        }

        /// <summary>Closes the item + recipe designer and returns to the editors submenu.</summary>
        public void CloseContentEditor() => CloseMenuEditor();

        /// <summary>Opens the material designer (paint/load a texture, set frequency + world type, mechanics).</summary>
        public void OpenMaterialEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("MaterialEditor");
            _editorRoot.AddComponent<MaterialEditor>().Shell = this;
            Phase = ShellPhase.MaterialEditor;
        }

        /// <summary>Opens the texture editor (#1955): paint any texture of the game, use it for yourself or export it.</summary>
        public void OpenTextureEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("TextureEditor");
            _editorRoot.AddComponent<TextureEditor>().Shell = this;
            Phase = ShellPhase.TextureEditor;
        }

        /// <summary>Opens the form editor (#1960): design the forms the form tool places — also over several blocks.</summary>
        public void OpenFormEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("FormEditor");
            _editorRoot.AddComponent<FormEditor>().Shell = this;
            Phase = ShellPhase.FormEditor;
        }

        /// <summary>Closes the form editor and returns to the editors submenu.</summary>
        public void CloseFormEditor() => CloseMenuEditor();

        /// <summary>Opens "My tools" (#1963): the player's own looks for drills, guns, blades and scanners.</summary>
        public void OpenToolLookEditor()
        {
            DestroyMenuBackground();
            _editorRoot = new GameObject("ToolLookEditor");
            _editorRoot.AddComponent<ToolLookEditor>().Shell = this;
            Phase = ShellPhase.ToolLookEditor;
        }

        /// <summary>Closes "My tools" and returns to the editors submenu.</summary>
        public void CloseToolLookEditor() => CloseMenuEditor();

        /// <summary>Closes the texture editor and returns to the editors submenu.</summary>
        public void CloseTextureEditor() => CloseMenuEditor();

        /// <summary>Closes the material designer and returns to the editors submenu.</summary>
        public void CloseMaterialEditor() => CloseMenuEditor();

        /// <summary>Closes the structure editor and returns to the editors submenu.</summary>
        public void CloseStructureEditor() => CloseMenuEditor();

        /// <summary>Time-based loading progress (0..1) for the uGUI loading bar.</summary>
        public float LoadingProgress => _loading.Progress;

        private void Update()
        {
            NoteTouchAndContentError();

            // Belt-and-braces (#422 M8): should Awake ever abort before these exist, a per-frame NRE
            // storm would freeze the shell with zero explanation — skip instead.
            if (_studio == null || _splash == null || _loading == null || _intro == null)
            {
                return;
            }

            TickShellScreens();
            AutoStartAndRevoke();
            SyncMainMenu();
            SyncUpdateNotice();
            SyncWhatsNew();
            SuspendMenuPadFocus();
            SyncLoadingAndServerStart();
            if (LocalServerLaunchFailed())
            {
                return;
            }

            SyncShellScreensAndPauseMenu();

            // Track chat focus across frames: an Esc that closes the chat clears ChatTyping in the SAME
            // frame (the InputField's end-edit), so by the time we read it here it may already be false.
            // Remembering the previous frame's state keeps that Esc from also popping the quit dialog.
            var igBoot = Phase == ShellPhase.InGame && _gameRoot != null ? _gameRoot.GetComponentInChildren<GameBootstrap>() : null;
            bool chatActive = (igBoot != null && igBoot.ChatTyping) || _chatTypingPrev;
            _chatTypingPrev = igBoot != null && igBoot.ChatTyping;

            // The server refused our join (wrong password, name in use / verified by someone else, full):
            // bail back to the menu and show the reason there instead of waiting on the loading overlay.
            if (igBoot != null && !string.IsNullOrEmpty(igBoot.JoinRejectedReason))
            {
                // A reason of the form "@<locale key>" is a message the SERVER wants shown in the player's
                // language — used by the moderation kick (#497), where the text is ours, not free prose.
                // Everything else stays verbatim: those reasons are operator- or owner-authored.
                // Routed through the token resolver so a ":arg" tail fills the template's {name} (#964):
                // a plain L() lookup treated "srv.join.name_online:Justus" as one key and showed the
                // player the raw "[srv.join.name_online:Justus]" instead of a sentence.
                string reason = igBoot.JoinRejectedReason;
                MenuNotice = igBoot.ServerTokenText(reason);
                ReturnToMenu();
                return;
            }

            // Never connected at all (#409): the bundled server never came up (blocked/crashed) or a
            // multiplayer host/port was mistyped. Same bail-out as a rejected join — menu + reason —
            // instead of an empty void once the loading veil times out. The local-server case gets the
            // more helpful "server could not start" text (antivirus hint) over the generic connect error.
            if (igBoot != null && !string.IsNullOrEmpty(igBoot.ConnectFailedReason))
            {
                MenuNotice = _hostLocal ? LocalServerFailedNotice() : igBoot.ConnectFailedReason;
                ReturnToMenu();
                return;
            }

            // Esc while typing in a text field (e.g. the world name on save-select) must only leave the
            // field, not tear the whole screen down (#413 N5). The InputField may process the same Esc
            // first and clear isFocused before we run, so remember the previous frame's focus too.
            bool fieldTyping = UiKit.TextFieldFocused();
            bool fieldTypingRecent = fieldTyping || _fieldTypingPrev;
            _fieldTypingPrev = fieldTyping;

            RouteCancel(igBoot, chatActive, fieldTypingRecent);
        }

        /// <summary>
        /// Shell-level touch latch (#1422): the first real touch flips the touch UI on for the MENUS too, not only in-game —
        /// the old latch lived in the in-game overlay's Update, so the whole pre-game phase (splash → intro → menu) ran with
        /// desktop mouse handling on tablets. Then a failed content load/download shows the blocking retry overlay (#422) —
        /// handled before anything else so it appears no matter which shell phase the failure hit.
        /// </summary>
        private void NoteTouchAndContentError()
        {
            if (Input.touchCount > 0)
            {
                TouchControlsUi.NoteTouch();
            }

            _ = DesktopInputSource.MouseCounts; // #4489: the touch guard sees every frame's fingers, even one nobody reads the mouse in

            bool contentError = !ContentReady && !string.IsNullOrEmpty(ContentLoadError);
            if (contentError && _uiContentError == null)
            {
                _uiContentError = BuildContentErrorUi();
            }
            else if (!contentError && _uiContentError != null)
            {
                Destroy(_uiContentError);
                _uiContentError = null;
            }
        }

        /// <summary>The shell's own screens tick, the menu backdrop parks during the intro, and the UI sound follows the
        /// audio settings.</summary>
        private void TickShellScreens()
        {
            _studio.Update();
            _splash.Update();
            _loading.Update();
            _intro.Update();

            // The intro renders its own space scene — park the menu backdrop (and its camera) while it
            // plays, or both scenes' objects would show up in both cameras.
            if (_menuBackground != null && _menuBackground.activeSelf != (Phase != ShellPhase.Intro))
            {
                _menuBackground.SetActive(Phase != ShellPhase.Intro);
            }

            // Keep the (procedural) UI click/hover volume in step with the audio settings.
            if (Settings != null)
            {
                UiSound.Volume = Mathf.Clamp01(Settings.SfxVolume) * Mathf.Clamp01(Settings.UiVolume) * 0.6f; // master: AudioListener.volume (#3237)
            }
        }

        /// <summary>A deep link's auto-join or auto-singleplayer once the content is in and the menu is up; and the
        /// glitch.fun arcade ban/license revocation (heartbeat relay answered 403): leave the world and tell the player
        /// why — the operator's live kick lever for account-less arcade guests.</summary>
        private void AutoStartAndRevoke()
        {
            if (_autoJoinWhenReady && ContentReady && Phase == ShellPhase.MainMenu)
            {
                _autoJoinWhenReady = false;
                StartJoin();
            }

            if (_autoSingleplayerWhenReady && ContentReady && Phase == ShellPhase.MainMenu)
            {
                _autoSingleplayerWhenReady = false;
                if (string.IsNullOrWhiteSpace(PlayerName))
                {
                    // The deep-link skipped the menu's name gate and the save identity needs one: adopt the
                    // saved world's player or ask — never a silent placeholder (#1322).
                    StartCoroutine(ResolveBrowserPlayerNameThenStart());
                }
                else
                {
                    StartBrowserSingleplayer();
                }
            }

            if (GlitchIntegration.ConsumeAccessRevoked())
            {
                if (Phase == ShellPhase.InGame)
                {
                    ReturnToMenu();
                }

                _autoJoinWhenReady = false;
                MenuNotice = L("ui.glitch.access_revoked");
            }
        }

        /// <summary>The main menu is uGUI (M27): spawned for its phase, torn down otherwise.</summary>
        private void SyncMainMenu()
        {
            if (Phase == ShellPhase.MainMenu && _uiMenu == null)
            {
                _uiMenu = UiMainMenu.Build(this);
                UiKit.BootScreen(_uiMenu); // the HUD's boot-up feel for the shell screens too (#1796)
                PrefetchWorldList(); // #3259: by the time "Singleplayer" is clicked, the world list is in memory

                // Land the bombastic intro sting on the first menu reveal (logo + full UI), rather
                // than during the mandatory black Unity engine splash that precedes it.
                if (!_splashSoundDone)
                {
                    _splashSoundDone = true;
                    PlaySplashSound();
                }
            }
            else if (Phase != ShellPhase.MainMenu && _uiMenu != null)
            {
                Destroy(_uiMenu);
                _uiMenu = null;
                BrowserNamePromptShowing = false; // the prompt went with the menu (#1368)
            }
        }

        /// <summary>Startup update notice (#543): once the menu is up and the quiet check found a version, offer it — on
        /// its own canvas, so a result landing late needs no menu rebuild. "Later" sets NoticeDismissed and the else-branch
        /// tears the dialog down until the next launch.</summary>
        private void SyncUpdateNotice()
        {
            if (Phase == ShellPhase.MainMenu && _uiUpdateNotice == null
                && ClientUpdater.NoticeVersion.Length > 0 && !ClientUpdater.NoticeDismissed)
            {
                _uiUpdateNotice = UiUpdateNotice.Build(this);
            }
            else if ((Phase != ShellPhase.MainMenu || ClientUpdater.NoticeDismissed) && _uiUpdateNotice != null)
            {
                Destroy(_uiUpdateNotice);
                _uiUpdateNotice = null;
            }
        }

        /// <summary>
        /// One-shot "What's new?" after an update (#543): once the release notes are loaded and the update notice is
        /// settled (none found, or dismissed — it has priority), compare the last seen version. A fresh install is stamped
        /// silently — its player has no "new" to catch up on. Then the dialog's own canvas, and a deferred name prompt.
        /// </summary>
        private void SyncWhatsNew()
        {
            if (WhatsNewAutoOpen.Ready(Phase == ShellPhase.MainMenu, _whatsNewAutoDone, WhatsNew.Entries != null,
                    _uiUpdateNotice != null, ClientUpdater.NoticeVersion.Length > 0, ClientUpdater.NoticeDismissed))
            {
                _whatsNewAutoDone = true;
                var step = WhatsNewAutoOpen.Decide(Settings.LastSeenVersion, Version, WhatsNew.Entries.Count);
                if (step != WhatsNewAutoStep.None)
                {
                    Settings.LastSeenVersion = Version;
                    Settings.Save();
                    if (step == WhatsNewAutoStep.StampAndOpen)
                    {
                        if (BrowserNamePromptShowing && _uiMenu != null)
                        {
                            // The name prompt is already up (#1368): re-arm it and rebuild the menu, so it
                            // returns once the release notes are closed instead of hiding under them.
                            BrowserNamePromptShowing = false;
                            BrowserNamePromptPending = true;
                            Destroy(_uiMenu);
                            _uiMenu = null;
                        }

                        OpenWhatsNew();
                    }
                }
            }

            if (Phase == ShellPhase.MainMenu && _whatsNewOpen && _uiWhatsNew == null)
            {
                _uiWhatsNew = UiWhatsNew.Build(this);
            }
            else if ((Phase != ShellPhase.MainMenu || !_whatsNewOpen) && _uiWhatsNew != null)
            {
                Destroy(_uiWhatsNew);
                _uiWhatsNew = null;
            }

            // A deferred name prompt (#1368): the menu was built while the What's-new modal was up and skipped
            // the prompt (the flag stayed set). Now that the modal is closed, rebuild the menu — the new build
            // consumes the flag and asks.
            if (Phase == ShellPhase.MainMenu && BrowserNamePromptPending && !_whatsNewOpen && _uiMenu != null)
            {
                Destroy(_uiMenu);
                _uiMenu = null;
            }
        }

        /// <summary>
        /// A shell modal over the menu owns the pad (#2165): the menu's own pad focus is suspended while one is up, so it
        /// neither races the modal for an empty selection nor keeps one on a control hidden behind the scrim. Re-applied
        /// every frame — a rebuilt menu (late content load, #1368 re-arm) comes back with a fresh, unsuspended UiNavFocus.
        /// A no-op while nothing changes. The menu's F1 feedback form — and a developer reply it shows — is such a modal
        /// over every menu screen (#2523).
        /// </summary>
        private void SuspendMenuPadFocus()
        {
            bool feedbackModal = FeedbackUi.ShellModalOpen;
            if (_uiMenu != null)
            {
                UiNav.SetSuspended(_uiMenu, _uiWhatsNew != null || _uiUpdateNotice != null || feedbackModal);
            }

            UiNav.SetSuspended(_uiSaveSelect, feedbackModal); // no-ops while a screen is absent or unchanged
            UiNav.SetSuspended(_uiSettings, feedbackModal);
            UiNav.SetSuspended(_uiCredits, feedbackModal);
            UiNav.SetSuspended(_uiEditors, feedbackModal);
            UiNav.SetSuspended(_uiMultiplayer, feedbackModal);
        }

        /// <summary>The loading screen for its phase; once it is on screen, the prepared local server is spawned on a
        /// background thread — so a blocking Process.Start (Defender first-scan of the freshly-built EXE) can't freeze the
        /// menu or the loading bar. The loading screen then holds until the server reports that it listens
        /// (LocalServerBooting → LoadingHandoffPolicy), so the rig dials a server that is already there.</summary>
        private void SyncLoadingAndServerStart()
        {
            if (Phase == ShellPhase.Loading && _uiLoading == null)
            {
                _uiLoading = UiLoading.Build(this);
            }
            else if (Phase != ShellPhase.Loading && _uiLoading != null)
            {
                Destroy(_uiLoading);
                _uiLoading = null;
            }

            if (_serverPending && _uiLoading != null)
            {
                _serverPending = false;
                _serverLaunch = System.Threading.Tasks.Task.Run(() => _localServer.LaunchPrepared());
            }
        }

        /// <summary>
        /// A failed local-server launch must never strand the player in an empty void (#409): consume the launch task's
        /// result (Process.Start refused — AV/SmartScreen block, broken bundle) and watch for an early process exit (port
        /// already bound, instant crash) while nothing is connected yet. Either way: back to the menu with a notice
        /// instead of a silent chunk-less world (true: the caller ends the frame). Once the client is connected, a dying
        /// server fires Disconnected → DisconnectScreen, so this watcher only owns the never-connected window.
        /// </summary>
        private bool LocalServerLaunchFailed()
        {
            if (_hostLocal && _serverLaunch != null && _serverLaunch.IsCompleted)
            {
                bool launched = _serverLaunch.Status == System.Threading.Tasks.TaskStatus.RanToCompletion
                                && _serverLaunch.Result;
                var bootForNet = Phase == ShellPhase.InGame ? Boot() : null;
                bool connected = bootForNet != null && bootForNet.Network != null && bootForNet.Network.Connected;
                bool running = !connected && launched && _localServer.IsRunning; // asked only when the old check did
                var watch = LocalServerLaunchWatch.Decide(connected, launched, running);
                if (watch == LocalServerWatchStep.StopWatching)
                {
                    _serverLaunch = null; // handed over to the normal disconnect handling — stop watching
                }
                else if (watch == LocalServerWatchStep.Bail)
                {
                    _serverLaunch = null;
                    Debug.LogError("Local server failed to launch or exited before the first connect — returning to menu.");
                    ReturnToMenu();
                    MenuNotice = LocalServerFailedNotice();
                    return true;
                }
            }

            return false;
        }

        /// <summary>The remaining shell screens for their phases, and the open pause menu's live rows.</summary>
        private void SyncShellScreensAndPauseMenu()
        {
            // Settings + credits are uGUI now too (the whole shell is one design).
            SyncShellScreen(ShellPhase.Settings, ref _uiSettings, UiSettings.Build);
            SyncShellScreen(ShellPhase.Credits, ref _uiCredits, UiCredits.Build);
            SyncShellScreen(ShellPhase.Editors, ref _uiEditors, UiEditors.Build);
            SyncShellScreen(ShellPhase.SaveSelect, ref _uiSaveSelect, UiSaveSelect.Build);
            SyncShellScreen(ShellPhase.Multiplayer, ref _uiMultiplayer, UiMultiplayer.Build);
            SyncTestPilot(); // the Test Pilot page, its "confirmed" dialog and the editors' task list (AppShell.TestPilot.cs)

            // The open pause menu keeps its own status line in step with who else has (not) paused yet (#973). The
            // keep-alive that tells the server it is still there runs in the world's hold arbiter (#2461).
            if (_confirmQuit)
            {
                RefreshPauseStatus();
                RefreshReturnShipButton(); // #2286: the cooldown on the "Back to my ship" row counts down live (#2559: the fight too, and a press's answer lands here)
            }
        }

        /// <summary>
        /// Esc / pad B. Pad B backs out of the MENU phases too (#1198) — settings, credits, save-select and the four
        /// standalone editors had no pad exit at all. Deliberately NOT in-game: there B is crouch
        /// (GamepadInputSource.CrouchHeld), and ducking must never pop the quit dialog. The one in-game exception is the
        /// pause dialog itself: while it is UP the world is held and B is nobody's crouch, so B resumes — the pad's way in
        /// is the "Pause menu" button on the Start screen (CraftingTechShipUI → OpenPauseMenu), since every stock pad
        /// button is already spoken for. The menu's F1 feedback form (#2523) takes its own cancel first — closing it must
        /// not also leave the screen underneath (its flag covers the frame it closed in, whichever Update ran first).
        /// </summary>
        private void RouteCancel(GameBootstrap igBoot, bool chatActive, bool fieldTypingRecent)
        {
            bool cancel = Phase == ShellPhase.InGame
                ? Input.GetKeyDown(KeyCode.Escape) || (_confirmQuit && InputMap.Down(InputAction.UiCancel))
                : InputMap.Down(InputAction.UiCancel) && !FeedbackUi.ShellOwnsCancel && !PlaytestModal.OwnsCancel;
            if (cancel)
            {
                if (Phase == ShellPhase.InGame)
                {
                    CancelInGame(igBoot, chatActive);
                }
                else
                {
                    CancelInMenuPhase(fieldTypingRecent);
                }
            }
        }

        /// <summary>Esc in the world, first match wins: the chat's own Esc, the "Call an admin" box, the open pause
        /// dialog, a menu, modal or cutscene that owns the press — else the pause menu opens.</summary>
        private void CancelInGame(GameBootstrap igBoot, bool chatActive)
        {
            var boot = igBoot;

            // The chat handled its own Esc (or just closed) — don't quit to the menu. A blocked pause menu: the in-game
            // menu / a modal owns this Esc press — or the death prompt is up (#413: the quit dialog would open invisibly
            // BEHIND its backdrop, sortingOrder 60 vs 85; only its "Weiter" button proceeds). The first-spawn prologue
            // (#738), the story-resolution cinematic (#1151) and any other cutscene (#2461) also own Esc as their skip
            // key, independent of script execution order. Each of the two reads happens only where the chain asks it.
            bool callAdminOpen = !chatActive && _confirmQuit && CallAdminDialogOpen;
            bool pauseBlocked = !chatActive && !_confirmQuit && PauseMenuBlocked(boot);
            var step = InGameCancel.Choose(chatActive, _confirmQuit, callAdminOpen, pauseBlocked);
            if (step == InGameCancelStep.CloseCallAdmin)
            {
                CloseCallAdminDialog(); // #3508: Esc first closes the "Call an admin" box, the pause menu stays
            }
            else if (step == InGameCancelStep.ClosePauseMenu)
            {
                CancelQuit(); // Esc again dismisses the confirmation
            }
            else if (step == InGameCancelStep.OpenPauseMenu)
            {
                OpenPauseMenu();
            }
        }

        /// <summary>Esc / pad B on a shell screen: each screen backs out its own way.</summary>
        private void CancelInMenuPhase(bool fieldTypingRecent)
        {
            if (Phase == ShellPhase.Settings)
            {
                // A capture owns the press (B may be the button being bound, Esc cancels the capture), and the screen's
                // reset question or festival list closes before the screen does.
                if (!UiSettings.CapturingKey && !UiSettings.CloseTopLayer())
                {
                    CloseSettings();
                }
            }
            else if (Phase == ShellPhase.Credits)
            {
                Phase = ShellPhase.MainMenu;
            }
            else if (Phase == ShellPhase.TestPilot)
            {
                BackOutOfTestPilot(); // a task's view first, then the page
            }
            else if (Phase == ShellPhase.Editors)
            {
                Phase = ShellPhase.MainMenu;
            }
            else if (Phase == ShellPhase.SaveSelect || Phase == ShellPhase.Multiplayer)
            {
                // My worlds: the delete question, the world options and the New-world form close first, one per press —
                // but not while the Esc only left a text field.
                bool dialogClosed = !fieldTypingRecent && Phase == ShellPhase.SaveSelect && UiSaveSelect.CloseTopLayer();
#if !UNITY_WEBGL || UNITY_EDITOR
                // #3665: a portal dialog first — but not while the Esc only left a dialog's text field.
                dialogClosed = dialogClosed
                    || (!fieldTypingRecent && Phase == ShellPhase.Multiplayer && UiOfficialWorlds.CloseTopDialog());
#endif
                if (!dialogClosed && !fieldTypingRecent)
                {
                    Phase = ShellPhase.MainMenu;
                }
            }
            else if (IsMenuEditor(Phase))
            {
                // One branch for every menu editor (#3690): on the editor shell the press closes the topmost layer and
                // never the editor (B in the ship editor's build view only leaves the view); see CancelInMenuEditor.
                CancelInMenuEditor(fieldTypingRecent);
            }
        }

        /// <summary>Fills the whole screen with an opaque background so menu screens never bleed through.</summary>
        public void DrawBackground()
        {
            // Semi-transparent so the animated space-scene backdrop shows through behind the menu.
            var prev = GUI.color;
            GUI.color = new Color(0.03f, 0.06f, 0.13f, 0.45f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }

        /// <summary>Returns from the credits screen to the main menu.</summary>
        public void CloseCredits() => Phase = ShellPhase.MainMenu;

        /// <summary>Builds the "leave the game?" confirmation as a uGUI overlay (consistent with the rest
        /// of the menus, instead of an IMGUI box) and shows/hides it with the confirmation state.</summary>
        private void ShowQuitDialog(bool show)
        {
            if (show)
            {
                // Rebuilt on every open (#2286): whether the "Back to my ship" row belongs in the menu depends on where
                // the player is right now (on foot vs. aboard / flying / driving), and the panel grows a row for it.
                if (_quitDialog != null)
                {
                    _quitDialog.SetActive(false); // Destroy() only takes effect at the end of the frame — hide first, or two pause canvases overlap for one frame
                    Destroy(_quitDialog);
                    _quitDialog = null;
                }

                BuildQuitDialog();
            }

            if (_quitDialog != null)
            {
                _quitDialog.SetActive(show);
            }
        }

        // The in-game Esc menu. Was a bare "leave the game?" confirmation; now a small pause menu so the player
        // can reach Settings (and the volume) without quitting the world — the tester had to leave the session
        // just to turn the sound down (Severin playtest). Resume/Settings/Quit, laid out top to bottom.
        /// <summary>Opens the in-game pause menu (Resume / Settings / Quit) and holds the world — what Esc does
        /// on the keyboard. Public for the pad route: the "Pause menu" button on the Start screen. No-op while
        /// it is already up or outside a game.</summary>
        public void OpenPauseMenu()
        {
            if (Phase != ShellPhase.InGame || _confirmQuit)
            {
                return;
            }

            // A local world's "last played" picture (My worlds) — taken now, before the menu and its blur show.
            WorldPreviewCapture.PauseMenuOpening();

            // Ask before leaving the game (rather than quitting instantly) — and actually hold the
            // world while the menu is up, which is what the dialog has always claimed to do.
            _confirmQuit = true;
            SetWorldPaused(true);
            ShowQuitDialog(true);
            Boot()?.SetMenuOwner(this, true); // freezes player control + frees the cursor for the buttons (#413)
        }

        private void BuildQuitDialog()
        {
            var canvas = UiKit.CreateCanvas("Pause Menu");
            canvas.sortingOrder = 60; // above the in-game HUD/menu
            _quitDialog = canvas.gameObject;
            UiNav.Enable(canvas.gameObject); // pad: stick walks Resume / Settings / Quit, A picks, B resumes

            // "Back to my ship" (#2286) only while on foot in a world whose rule allows it — the server decides the rest
            // (own ship landed here, not in a fight, not falling, the three-minute cooldown). Its refusal is shown in a
            // line of its own at the bottom of the panel (#2559), so the row adds that line too.
            var boot = Boot();
            bool returnShip = boot != null && boot.ReturnToShipOffered;
            const float ReasonH = 48f;
            // #3509: the Admin row (players the server lets into the admin view) and "Call an admin" (everyone in a world).
            int extraRows = (returnShip ? 1 : 0) + PauseAdminRowCount(boot) + PauseTestPilotRowCount + PauseFeedbackRowCount(boot);
            float panelH = 340f + PauseQuitGap + (extraRows * PauseRow) + (returnShip ? ReasonH : 0f);
            var (pauseOverlay, panel) = UiKit.AddModalOverlay(canvas.transform, 720f, (1080f - panelH) / 2f, 480f, panelH);
            _pauseOverlay = pauseOverlay;
            UiKit.AddText(panel.transform, 24f, 24f, 432f, 44f,
                L("ui.pause.title"), 26, UiKit.TextCol, TextAnchor.MiddleCenter);
            float y = 88f;
            // #3672: Resume is the one primary action; Leave sits apart at the bottom, every row with its icon.
            UiKit.AddTierButton(panel.transform, PauseRowX, y, PauseRowW, 56f, L("ui.pause.resume"), CancelQuit, ButtonTier.Primary, "btn_continue");
            y += PauseRow;
            UiKit.AddTierButton(panel.transform, PauseRowX, y, PauseRowW, 56f, L("ui.menu.settings"), OpenSettings, ButtonTier.Secondary, "btn_settings");
            y += PauseRow;
            y = AddPauseFeedbackRow(panel.transform, y, boot); // #4567
            y = AddPauseTestPilotRow(panel.transform, y);
            y = AddPauseAdminRows(panel.transform, y, boot);
            y = AddReturnShipRow(panel.transform, y, returnShip);
            y += PauseQuitGap;
            UiKit.AddTierButton(panel.transform, PauseRowX, y, PauseRowW, 56f, L("ui.pause.quit"), ReturnToMenu, ButtonTier.Quiet, "btn_exit");
            y += PauseRow;

            // In multiplayer the world only stops once everybody is in their menu (#973), so the dialog has to
            // say which of the two it is instead of silently claiming a pause that is not running.
            _pauseStatusText = UiKit.AddText(panel.transform, 24f, y, 432f, 40f,
                string.Empty, 16, UiKit.CyanDim, TextAnchor.MiddleCenter);
            RefreshPauseStatus();

            if (returnShip)
            {
                // #2559: a refused trip keeps the menu open and says why right here, under the status line — it used to
                // close the menu first and leave the reason to a toast behind it. Two lines at most (the fight refusal
                // names its seconds too).
                _returnShipReasonText = UiKit.AddText(panel.transform, 24f, y + 40f, 432f, ReasonH,
                    string.Empty, 16, UiKit.Warn, TextAnchor.UpperCenter);
                _returnShipReasonText.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
        }

        /// <summary>The pause menu's row height.</summary>
        private const float PauseRow = 64f;

        /// <summary>The pause menu's rows: x and width inside the 480-wide panel (#3672: wider, with icons).</summary>
        private const float PauseRowX = 50f, PauseRowW = 380f;

        /// <summary>The gap that sets "Leave the game" apart from the rows above it (#3672).</summary>
        private const float PauseQuitGap = 14f;

        /// <summary>"Back to my ship" (#2286) — the row and its state, fresh for a fresh menu; returns the next row's y.</summary>
        private float AddReturnShipRow(Transform panel, float y, bool returnShip)
        {
            _returnShipButton = null;
            _returnShipLabel = null;
            _returnShipReasonText = null;
            _returnShipShownState = int.MinValue; // a fresh row shows its first state right away
            _returnShipBlocked = false;
            _returnShipWaitUntil = 0f; // an answer to a menu that was closed before it came is not this menu's
            if (!returnShip)
            {
                return y;
            }

            _returnShipButton = UiKit.AddTierButton(panel, PauseRowX, y, PauseRowW, 56f, L("ui.pause.return_ship"), ReturnToShip, ButtonTier.Secondary, "map_ship");
            _returnShipLabel = _returnShipButton.GetComponentInChildren<UnityEngine.UI.Text>();
            RefreshReturnShipButton();
            return y + PauseRow;
        }

        private UnityEngine.UI.Text _pauseStatusText;
        private UnityEngine.UI.Button _returnShipButton; // #2286: the "Back to my ship" row (null when the menu has none)
        private UnityEngine.UI.Text _returnShipLabel;
        private UnityEngine.UI.Text _returnShipReasonText; // #2559: the server's refusal, shown inside the menu
        private int _returnShipShownState = int.MinValue; // what the row last showed (second · kind · waiting); the label is only re-formatted when it changes
        private bool _returnShipBlocked; // the row was greyed by a fight or the cooldown when it was last drawn
        private float _returnShipWaitUntil; // #2559: realtime until which the row waits for the server's answer (0 = not waiting)
        private int _returnShipArrivalsSeen; // GameBootstrap.ReturnToShipArrivals when the row was pressed
        private int _returnShipRefusalsSeen; // GameBootstrap.ReturnToShipRefusals when the row was pressed

        /// <summary>How long the row waits for the server's answer before it may be pressed again — a lost answer must
        /// not grey it out for good (the reliable channel delivers one long before that).</summary>
        private const float ReturnShipAnswerWait = 5f;

        /// <summary>"Back to my ship" (#2286): asks the server and keeps the menu open until it answers (#2559). The trip
        /// closes the menu (<see cref="GameBootstrap.ReturnToShipArrivals"/>); a refusal keeps it open and shows the
        /// reason inside it. Before #2559 the menu closed first, so a refused child found only a toast and the next click
        /// meant reopening the menu. In singleplayer this menu holds the world: the server serves the intent through the
        /// hold (<c>PausedMayHandle</c>) and its fight grace runs on behind it (#2558); the close after the snap releases
        /// the hold. In multiplayer nothing waits on a hold — the flow is the same.</summary>
        private void ReturnToShip()
        {
            var boot = Boot();
            if (boot?.Network == null || _returnShipWaitUntil > 0f)
            {
                return; // no world — or the last press is still waiting for its answer
            }

            _returnShipArrivalsSeen = boot.ReturnToShipArrivals;
            _returnShipRefusalsSeen = boot.ReturnToShipRefusals;
            _returnShipWaitUntil = Time.realtimeSinceStartup + ReturnShipAnswerWait;
            if (_returnShipReasonText != null)
            {
                _returnShipReasonText.text = string.Empty; // the old reason belongs to the old press
            }

            boot.Network.SendReturnToShip();
            RefreshReturnShipButton(); // greyed while the answer is on its way — no second intent behind the first
        }

        /// <summary>Follows the server's answer to a press (closes the menu on the trip, shows a refusal) and greys the
        /// "Back to my ship" row while something blocks it, with the time left on it: a fight (#2559, whole seconds, real
        /// time — the grace runs on behind the menu) or the cooldown (m:ss, frozen with the world), whichever lasts longer.
        /// Called every frame the menu is up, so the label is only re-formatted when what it shows changes.</summary>
        private void RefreshReturnShipButton()
        {
            if (_returnShipButton == null)
            {
                return;
            }

            var boot = Boot();
            if (_returnShipWaitUntil > 0f && boot != null)
            {
                if (boot.ReturnToShipArrivals != _returnShipArrivalsSeen)
                {
                    _returnShipWaitUntil = 0f;
                    CancelQuit(); // aboard: the menu closes (and releases the hold) — the snap and its toast are seen in the world
                    return;
                }

                if (boot.ReturnToShipRefusals != _returnShipRefusalsSeen)
                {
                    _returnShipWaitUntil = 0f;
                    if (_returnShipReasonText != null)
                    {
                        _returnShipReasonText.text = boot.ReturnToShipRefusalText;
                    }
                }
                else if (Time.realtimeSinceStartup >= _returnShipWaitUntil)
                {
                    _returnShipWaitUntil = 0f; // no answer came: the row may be pressed again
                }
            }

            float cooldown = boot?.ReturnToShipCooldownLeft ?? 0f;
            float fight = boot?.ReturnToShipFightLeft ?? 0f;
            bool robber = boot != null && boot.ReturnToShipRobberWaiting; // blocked until the hold-up is answered — no countdown
            bool fightShown = fight > 0f && fight >= cooldown; // the longer wait names the row
            int second = Mathf.CeilToInt(Mathf.Max(0f, Mathf.Max(cooldown, fight))); // rounded up, 0 = ready
            bool waiting = _returnShipWaitUntil > 0f;
            int state = second * 8 + (fightShown ? 1 : 0) + (waiting ? 2 : 0) + (robber ? 4 : 0);
            if (state == _returnShipShownState)
            {
                return;
            }

            _returnShipShownState = state;
            bool blocked = second > 0 || robber;
            if (_returnShipBlocked && !blocked && _returnShipReasonText != null)
            {
                _returnShipReasonText.text = string.Empty; // the wait the refusal named is over — its seconds are stale now
            }

            _returnShipBlocked = blocked;
            _returnShipButton.interactable = !blocked && !waiting;
            if (_returnShipLabel != null)
            {
                _returnShipLabel.text = !blocked
                    ? L("ui.pause.return_ship")
                    : robber
                        ? L("ui.pause.return_ship_robber")
                    : fightShown
                        ? string.Format(L("ui.pause.return_ship_fight"),
                            BlocksBeyondTheStars.Shared.Definitions.ReturnToShipRules.FormatFightSeconds(fight))
                        : string.Format(L("ui.pause.return_ship_cooldown"),
                            BlocksBeyondTheStars.Shared.Definitions.ReturnToShipRules.FormatRemaining(cooldown));
            }
        }

        /// <summary>Keeps the pause dialog's status line in step with the server's tally: held, or still waiting
        /// on the players who are named in it. Blank in singleplayer, where the hold is never in doubt.</summary>
        private void RefreshPauseStatus()
        {
            if (_pauseStatusText == null)
            {
                return;
            }

            var boot = Boot();
            if (boot == null || boot.PauseJoinedPlayers <= 1)
            {
                _pauseStatusText.text = string.Empty; // alone in the world — the hold always applies
                return;
            }

            if (boot.WorldPaused)
            {
                _pauseStatusText.text = L("ui.pause.world_held");
                return;
            }

            string waiting = boot.PauseWaitingFor;
            _pauseStatusText.text = string.IsNullOrEmpty(waiting)
                ? string.Empty
                : string.Format(L("ui.pause.waiting_for"), boot.PauseHoldingPlayers, boot.PauseJoinedPlayers, waiting);
        }
    }
}
