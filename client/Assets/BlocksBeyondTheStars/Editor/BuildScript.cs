// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BlocksBeyondTheStars.Client;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client.EditorTools
{
    /// <summary>
    /// Builds the standalone player (Windows or Linux). The launcher scene is normally created at runtime, so
    /// this first generates and saves a minimal scene containing a single <see cref="AppShell"/>
    /// GameObject, registers it in the build settings, then builds. Run from the editor menu
    /// (BlocksBeyondTheStars → Build Windows/Linux Player) or headless via <c>scripts/build-client.ps1</c> /
    /// <c>scripts/build-client.sh</c>.
    ///
    /// The build automatically includes everything under <c>StreamingAssets/</c> (the synced
    /// data and, if published, the bundled local server), so run sync-client-libs and
    /// publish-local-server first for a self-contained singleplayer build.
    /// </summary>
    public static class BuildScript
    {
        private const string SceneDir = "Assets/Scenes";
        private const string ScenePath = SceneDir + "/Launcher.unity";

        /// <summary>Shaders the client loads at runtime via Shader.Find — must be force-included or the build strips them.
        /// Keep this the FULL set of <c>Shader.Find("BlocksBeyondTheStars/…")</c> names in Scripts/ (plus the built-in
        /// fallbacks those call sites use): GraphicsSettings.asset normally already lists them, but this pass is the
        /// safety net when that asset regresses (merge conflict, Unity rewrite) — a missing entry strips silently and
        /// the build succeeds with no glass submesh / starfield / visor (#428). Check with
        /// <c>grep -rhoE 'Shader\.Find\("[^"]+"\)' client/Assets/BlocksBeyondTheStars/Scripts | sort -u</c>.</summary>
        private static readonly string[] RuntimeShaders =
        {
            "BlocksBeyondTheStars/Atmosphere",
            "BlocksBeyondTheStars/Aurora",
            "BlocksBeyondTheStars/BlockAtlas",
            "BlocksBeyondTheStars/BlockAtlasTransparent",
            "BlocksBeyondTheStars/BlockFlame",   // #4518: the flame cards of fire, campfire, torch and lantern (FlameView)
            "BlocksBeyondTheStars/Cloud",
            "BlocksBeyondTheStars/CloudSea",     // #3272: the sea of clouds below a summit (CloudSea, Medium+ desktop)
            "BlocksBeyondTheStars/Decal",        // #3058: the High preset's scorch marks and craters (FxDecals)
            "BlocksBeyondTheStars/DistanceSoft", // #3462: the soft distance on worlds with air (DistanceSoftView, Medium+ desktop)
            "BlocksBeyondTheStars/EntryCloud",   // #4793: the clouds between space and a planet (EntryCloudBank, every level)
            "BlocksBeyondTheStars/FarTerrain",
            "BlocksBeyondTheStars/FxBeam",   // VFX overhaul (#2152): beams, rings, shells, holograms, chips, dust, warp, cracks
            "BlocksBeyondTheStars/FxRing",
            "BlocksBeyondTheStars/FxShell",
            "BlocksBeyondTheStars/FxHolo",
            "BlocksBeyondTheStars/FxDebris",
            "BlocksBeyondTheStars/FxSpaceDust",
            "BlocksBeyondTheStars/FxTunnel",
            "BlocksBeyondTheStars/FxCrack",
            "BlocksBeyondTheStars/FxOutline", // #2556: the blue selection frame on the aimed block (MiningFx)
            "BlocksBeyondTheStars/GrassClump",   // Grass as dense clumps of blades (GrassClumps)
            "BlocksBeyondTheStars/GrassShell",   // #3056: the High preset's grass carpet (GrassShells)
            "BlocksBeyondTheStars/PlantBody",    // Small plants as bodies (PlantBodies)
            "BlocksBeyondTheStars/CreatureCoat", // Fur and feathers as geometry (CoatForms)
            "BlocksBeyondTheStars/CritterBody",  // The micro-fauna as small bodies (CritterBodies)
            "BlocksBeyondTheStars/CritterFine",  // ... and as the fine forms of desktop Medium and High (CritterFineBodies)
            "BlocksBeyondTheStars/HeatHaze",
            "BlocksBeyondTheStars/LitColor",
            "BlocksBeyondTheStars/MeadowFlower", // #3056: the High preset's meadow flowers (GrassShells.Flowers)
            "BlocksBeyondTheStars/MistCard",     // #3273: fog banks in the air (MistCards, Low+ desktop)
            "BlocksBeyondTheStars/Nebula",
            "BlocksBeyondTheStars/Particle",
            "BlocksBeyondTheStars/ParticleAlpha",
            "BlocksBeyondTheStars/ParticleSmoke", // #3274: sun-lit, eroding smoke puffs (FxKit Smoke/Plume)
            "BlocksBeyondTheStars/WeatherBit",   // The weather's particles with forms (WeatherBits, Medium+ desktop)
            "BlocksBeyondTheStars/PlanetRing",
            "BlocksBeyondTheStars/PlanetLimb",   // #2400: the lit atmosphere rim of a planet seen from orbit
            "BlocksBeyondTheStars/ScatterLit",
            "BlocksBeyondTheStars/SkyBodyPhase",
            "BlocksBeyondTheStars/Starfield",
            "BlocksBeyondTheStars/StarBall",     // #4725: the flight view's star near by, and the glow round it (StarBall.cs)
            "BlocksBeyondTheStars/StarCorona",
            "BlocksBeyondTheStars/SunGlow",
            "BlocksBeyondTheStars/SunRays",
            "BlocksBeyondTheStars/Thermal",
            "BlocksBeyondTheStars/ThermalMarker",
            "BlocksBeyondTheStars/VertexColorOpaque",
            "BlocksBeyondTheStars/Visor",
            "BlocksBeyondTheStars/VisorGlass",
            "BlocksBeyondTheStars/VolumetricLight", // #3060: the volumetric sun light (VolumetricSunLight, High on desktop)
            "BlocksBeyondTheStars/Wormhole",   // #2242: the tear in space-time and its glow (WormholeView)
            "BlocksBeyondTheStars/WorldText",  // #2531: depth-tested world TextMesh labels (WorldTextMaterial)
            "BlocksBeyondTheStars/UiHolo",   // shader-drawn HUD chrome (UiHolo.cs)
            "TextMeshPro/Distance Field",    // runtime-created SDF font materials (UiText.cs) — all keyword variants (glow/underlay)
            "TextMeshPro/Mobile/Distance Field",
            "TextMeshPro/Sprite",
            "Unlit/Color",
            "Unlit/Transparent", // `?? Shader.Find("Unlit/Transparent")` fallbacks (glow/field quads)
            "Sprites/Default",   // MenuBackground particle fallback
        };

        [MenuItem("BlocksBeyondTheStars/Build Windows Player")]
        public static void BuildWindows()
            => BuildPlayer(BuildTarget.StandaloneWindows64, "BlocksBeyondTheStars.exe", "Build/Windows");

        /// <summary>Builds the Linux player (StandaloneLinux64). Now that UWB/CEF (Windows-only) is gone the client
        /// builds on Linux too; the remaining piece is the CI/packaging side (a linux-x64 bundled server, no
        /// WinForms launcher, tar/AppImage packaging). Headless: same path with
        /// <c>-buildMethod BlocksBeyondTheStars.Client.EditorTools.BuildScript.BuildLinux -buildOut &lt;dir&gt;</c>.</summary>
        [MenuItem("BlocksBeyondTheStars/Build Linux Player")]
        public static void BuildLinux()
            => BuildPlayer(BuildTarget.StandaloneLinux64, "BlocksBeyondTheStars.x86_64", "Build/Linux");

        /// <summary>Builds the macOS player (StandaloneOSX) as a <c>.app</c> bundle. Because the project uses the
        /// Mono scripting backend (not IL2CPP), GameCI cross-builds this on a Linux runner — no Mac hardware needed.
        /// Experimental: the resulting bundle is unsigned/un-notarized, so macOS Gatekeeper quarantines it (users
        /// run <c>xattr -dr com.apple.quarantine</c> once). Headless: same path with
        /// <c>-buildMethod BlocksBeyondTheStars.Client.EditorTools.BuildScript.BuildMacOS -buildOut &lt;dir&gt;</c>.</summary>
        [MenuItem("BlocksBeyondTheStars/Build macOS Player")]
        public static void BuildMacOS()
            => BuildPlayer(BuildTarget.StandaloneOSX, "BlocksBeyondTheStars.app", "Build/macOS");

        /// <summary>Builds the WebGL player folder for browser deployment. The browser path uses WebSockets
        /// against a hosted authoritative server, so this target keeps browser-client packaging repeatable.</summary>
        [MenuItem("BlocksBeyondTheStars/Build WebGL Player")]
        public static void BuildWebGL()
            => BuildPlayer(BuildTarget.WebGL, string.Empty, "Build/WebGL");

        private static void BuildPlayer(BuildTarget target, string exeName, string defaultOutDir)
        {
            EnsureLauncherScene();
            EnsureShadersIncluded();
            EnsureRendererFeatures();
            var indirectLight = IndirectLightBuild.Prepare(target); // #4361: the lit renderer, for the builds that carry it
            EnsureAppIcon();
            EnsureSplashLook();
            if (target == BuildTarget.WebGL)
            {
                ConfigureWebGLPlayer();
                EnsureStreamingAssetsManifest();
            }

            string version = GetArg("-buildVersion");
            if (!string.IsNullOrEmpty(version))
            {
                PlayerSettings.bundleVersion = version;
                Debug.Log($"BlocksBeyondTheStars version set from -buildVersion: {version}");
            }

            // macOS (and iOS) require a non-empty usage description for any Apple "Usage Description" API the
            // player touches, or the StandaloneOSX post-processor fails the build with
            // "Microphone class is used but Microphone Usage Description is empty in Player Settings."
            // Voice chat (BBS_VOICE) uses the Microphone API, so set the Info.plist string here. No-op on
            // Windows/Linux, which don't gate on it. Idempotent; safe to set on every build.
            if (target == BuildTarget.StandaloneOSX)
            {
                PlayerSettings.macOS.microphoneUsageDescription =
                    "Used for in-game voice chat with other players.";
            }

            string outDir = GetArg("-buildOut") ?? defaultOutDir;
            Directory.CreateDirectory(outDir);
            string locationPathName = target == BuildTarget.WebGL ? outDir : Path.Combine(outDir, exeName);

            // #1521 (desktop players only — WebGL keeps its own tuned settings below): Graphics Jobs let URP's
            // Render Graph build the ~1.5–2.5k chunk/shadow draws off the main thread; LZ4HC compresses the data
            // files at build time for a faster asset load (and smaller Velopack packages); managed stripping at
            // Low uses the link.xml the WebGL build already relies on, so the reflection-based codec/content
            // paths keep their types while unused framework code is dropped.
            bool desktop = target != BuildTarget.WebGL;
            if (desktop)
            {
                // Graphics Jobs stay OFF for now (#4049). Measured again 2026-11-26 on Unity 6000.6, reference laptop with 16
                // logical processors: with them the main thread takes 10.8 → 7.8 ms on High, 7.5 → 5.9 ms on Medium and
                // 4.1 → 2.9 ms on Potato, the render thread 5.6 → 1.7 ms, with no extra long frames — on Direct3D 12 (native
                // jobs, split threading) and on Direct3D 11 (legacy jobs: High 12.0 → 8.1 ms, Potato 3.9 → 3.3 ms) alike. So
                // the 2026-09-04 result (1.5–2 ms SLOWER, Unity 6000.4) no longer holds on a large machine. What is not shown is
                // that a small one gains: held to four logical processors, Potato was no faster (one run each: 55 → 52 fps
                // walking, the world ready a second later), and Potato exists for exactly those machines; Linux is unmeasured.
                // They go on once a real small machine has been checked. BBS_GRAPHICS_JOBS=1 builds a player WITH them for
                // that check; the release scripts never set it, and the player's log names the mode it runs in.
                bool graphicsJobs = string.Equals(Environment.GetEnvironmentVariable("BBS_GRAPHICS_JOBS"), "1", StringComparison.OrdinalIgnoreCase);
                PlayerSettings.graphicsJobs = graphicsJobs;
                if (graphicsJobs)
                {
                    Debug.Log("BlocksBeyondTheStars build: Graphics Jobs ON (BBS_GRAPHICS_JOBS=1) — a measurement build");
                }

                // Managed stripping stays Disabled on desktop: Low already removes the generic Serialize overloads that
                // MessagePack's non-generic path looks up by reflection (NetCodec.Encode → "Sequence contains no matching element").
                PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Standalone, ManagedStrippingLevel.Disabled);
                // Plain-HTTP downloads stay off on desktop (every URL there is https or file://); only the WebGL player
                // allows them (ConfigureWebGLPlayer), and an editor session that built WebGL first must not carry it over.
                PlayerSettings.insecureHttpOption = InsecureHttpOption.NotAllowed;
            }

            // #1537: BBS_DEV_BUILD=1 → a Development player, so PerfProbe -perfProfile
            // can write a Unity Profiler capture (allocation call stacks) headless. Never set by the release scripts.
            bool devBuild = string.Equals(Environment.GetEnvironmentVariable("BBS_DEV_BUILD"), "1", StringComparison.OrdinalIgnoreCase);
            var buildOptions = desktop ? BuildOptions.CompressWithLz4HC : BuildOptions.None;
            if (devBuild)
            {
                buildOptions |= BuildOptions.Development; // NOT EnableDeepProfilingSupport: it instruments every method — 3 fps and 18 GB per 40 s capture
                Debug.Log("BlocksBeyondTheStars build: DEVELOPMENT player (BBS_DEV_BUILD=1) — profiler capture enabled");
            }

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = locationPathName,
                target = target,
                options = buildOptions,
            };

            var report = BuildPipeline.BuildPlayer(options);
            IndirectLightBuild.Restore(indirectLight); // before the result check: a failed build leaves the project clean too
            var summary = report.summary;
            // Keep the exact "BlocksBeyondTheStars build: <result>" prefix — scripts/build-client.ps1 greps for
            // "build: Succeeded" as the authoritative success marker; the target goes in parens after it.
            Debug.Log($"BlocksBeyondTheStars build: {summary.result} ({target}) → {summary.outputPath} ({summary.totalSize} bytes)");

            if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }

            // The game-ci CLI (unity-builder v6) validates a build by this literal in the editor's output — its own
            // reporter prints it for BuildResult.Succeeded; a custom build method must say it too, or the CLI fails
            // the job after a successful build ("There was an error building the project").
            Debug.Log("Build succeeded!");

            if (target == BuildTarget.WebGL)
            {
                RemoveAutoFullscreen(outDir);
                StripBundledServerFromWebGLOutput(outDir);
                StripSurfaceFormsFromWebGLOutput(outDir);
                StripFilmSetFromWebGLOutput(outDir);
                // Baked into the player above; back to the committed value so a local WebGL build leaves
                // ProjectSettings.asset unchanged.
                PlayerSettings.insecureHttpOption = InsecureHttpOption.NotAllowed;
            }

            File.WriteAllText(Path.Combine(outDir, "version.txt"), PlayerSettings.bundleVersion);
        }

        /// <summary>Strips the bundled native game server from a WebGL build's output StreamingAssets. On desktop
        /// the client launches this server for Singleplayer/Host, so a prior desktop build leaves
        /// <c>StreamingAssets/server/</c> in the project — and Unity copies the whole StreamingAssets folder into
        /// every build, WebGL included. A browser can never run a native server, so it is ~70 MB of dead weight
        /// (and a stray platform binary) that must not ride along in the web bundle. Only the build OUTPUT is
        /// touched; the source project is left intact so a later desktop Singleplayer build/run still finds it.</summary>
        private static void StripBundledServerFromWebGLOutput(string outDir)
            => StripFromWebGLOutput(outDir, "server", "the bundled native server");

        /// <summary>The surface forms are read on desktop Medium and High only (client/SurfaceForms, synced by the same
        /// script for every build), so the browser bundle must not carry their 2.5 MB. Output only, as above.</summary>
        private static void StripSurfaceFormsFromWebGLOutput(string outDir)
            => StripFromWebGLOutput(outDir, "surface_forms", "the desktop surface forms");

        /// <summary>The landscape of the first-start film (client/FilmSet) is for the desktop: in the browser the film ends in orbit.</summary>
        private static void StripFilmSetFromWebGLOutput(string outDir)
            => StripFromWebGLOutput(outDir, "film_set", "the first-start film's landscape");

        private static void StripFromWebGLOutput(string outDir, string folder, string what)
        {
            string dir = Path.Combine(outDir, "StreamingAssets", folder);
            if (!Directory.Exists(dir))
            {
                return;
            }

            try
            {
                Directory.Delete(dir, recursive: true);
                Debug.Log($"WebGL: stripped {what} from the build output ({dir}).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"WebGL: could not strip {what} at {dir}: {ex.Message}");
            }
        }

        /// <summary>Best-effort WebGL production defaults. Reflection keeps this resilient across Unity 6 patch
        /// API shuffles while still applying Brotli + 512 MB heap when those properties are available.</summary>
        public static void ConfigureWebGLPlayer()
        {
            bool fastLocal = string.Equals(Environment.GetEnvironmentVariable("BBS_WEBGL_FAST_LOCAL"), "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Environment.GetEnvironmentVariable("BBS_WEBGL_FAST_LOCAL"), "true", StringComparison.OrdinalIgnoreCase);

            EditorUserBuildSettings.development = false;

            // Wasm-size diet (#1442/#1443): the module V8 must compile is the biggest fixed block of the
            // renderer footprint that gets browser tabs lmkd-killed on 3-4 GB Android tablets (measured:
            // 61.4 MB wasm, killed at ~307 MB heap). Medium stripping is safe for our own assemblies —
            // link.xml preserves all seven wholesale for reflection-based System.Text.Json (#378) — and
            // free at runtime (61.4 → 58.9 MB). Code generation stays OptimizeSpeed DELIBERATELY, and
            // explicitly so nobody flips it casually: OptimizeSize shrank the wasm to 37.8 MB but its
            // shared generics tripled desktop-browser frame times in the in-game A/B probe
            // (idle 23.7 → 69.0 ms, scripted flight 23.5 → 59.5 ms; #1442, measured 2026-09-01).
            // WebGL target only; desktop/native builds keep their settings.
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSpeed);

            // #2390: WebGPU first, WebGL 2 as the automatic fallback for browsers without it (and for plain-HTTP /
            // file:// contexts, where Unity always falls back). Set here rather than in the serialised ProjectSettings
            // so every build — local, GameCI, glitch — carries the same list; BBS_WEBGL_API=webgl2 pins the old API
            // for an A/B build. The player logs SystemInfo.graphicsDeviceType at start, so a browser run says which
            // one it got.
            string apiPin = Environment.GetEnvironmentVariable("BBS_WEBGL_API") ?? string.Empty;
            var apis = string.Equals(apiPin, "webgl2", StringComparison.OrdinalIgnoreCase)
                ? new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 }
                : new[] { UnityEngine.Rendering.GraphicsDeviceType.WebGPU, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 };
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, apis);
            Debug.Log("WebGL graphics APIs: " + string.Join(" → ", apis));

            // A self-hosted server serves this player at http://<lan-address>:<port>/play/ (#121). With "Allow downloads
            // over HTTP" off, every UnityWebRequest to the page's own origin — the StreamingAssets data with the locale
            // files, the music — threw "Insecure connection not allowed": the menu showed raw locale keys and each try
            // filed a crash report (2026-11-15, 22 of them from one player). Unity exempts only localhost. In a browser the
            // browser itself guards https pages against plain-http requests (mixed content), so the player allows HTTP;
            // desktop builds keep it off (BuildPlayer resets it).
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            SetWebGLProperty("memorySize", 512);
            SetWebGLProperty("compressionFormat", fastLocal ? "Disabled" : "Brotli");
            SetWebGLProperty("decompressionFallback", !fastLocal);
            SetWebGLProperty("dataCaching", true);
            if (fastLocal)
            {
                Debug.Log("BBS_WEBGL_FAST_LOCAL enabled: WebGL build compression disabled for local browser verification.");
            }

            // Debug aid: BBS_WEBGL_DEBUG_EXCEPTIONS=1 builds with full managed stack traces, so a
            // browser-console exception names its real call site instead of an IL2CPP one-liner
            // (shared generic bodies otherwise mis-attribute frames). Never for release: slower + bigger.
            bool debugExceptions = string.Equals(Environment.GetEnvironmentVariable("BBS_WEBGL_DEBUG_EXCEPTIONS"), "1", StringComparison.OrdinalIgnoreCase)
                || string.Equals(Environment.GetEnvironmentVariable("BBS_WEBGL_DEBUG_EXCEPTIONS"), "true", StringComparison.OrdinalIgnoreCase);
            PlayerSettings.WebGL.exceptionSupport = debugExceptions
                ? WebGLExceptionSupport.FullWithStacktrace
                : WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            if (debugExceptions)
            {
                Debug.Log("BBS_WEBGL_DEBUG_EXCEPTIONS enabled: WebGL build carries full managed stack traces.");
            }
        }

        private static void EnsureStreamingAssetsManifest()
        {
            string dataRoot = Path.Combine(Application.dataPath, "StreamingAssets", "data");
            if (!Directory.Exists(dataRoot))
            {
                Debug.LogWarning($"StreamingAssets data folder not found at {dataRoot}; WebGL content manifest skipped.");
                return;
            }

            var files = new List<string>();
            foreach (string file in Directory.GetFiles(dataRoot, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(Path.GetFileName(file), "manifest.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string relative = file.Substring(dataRoot.Length + 1)
                    .Replace(Path.DirectorySeparatorChar, '/')
                    .Replace(Path.AltDirectorySeparatorChar, '/');
                if (StreamingAssetsCache.IsOnDemandDataFile(relative))
                {
                    continue; // #3979: the planet maps ship in StreamingAssets but are fetched when a world needs one
                }

                files.Add(relative);
            }

            files.Sort(StringComparer.Ordinal);

            var json = new StringBuilder();
            json.AppendLine("{");
            json.AppendLine("  \"files\": [");
            for (int i = 0; i < files.Count; i++)
            {
                json.Append("    \"").Append(EscapeJson(files[i])).Append('"');
                if (i < files.Count - 1)
                {
                    json.Append(',');
                }

                json.AppendLine();
            }

            json.AppendLine("  ]");
            json.AppendLine("}");

            string manifestPath = Path.Combine(dataRoot, "manifest.json");
            File.WriteAllText(manifestPath, json.ToString());
            AssetDatabase.ImportAsset("Assets/StreamingAssets/data/manifest.json", ImportAssetOptions.ForceUpdate);
            Debug.Log($"WebGL StreamingAssets manifest written with {files.Count} files.");
            WriteGeneratedFallbackList(files);
            WarnOnStaleFallbackManifest(files);
        }

        /// <summary>#2462 (B71): the same file list as a Resources text asset, baked into the player — the fallback the
        /// browser client reads when <c>manifest.json</c> cannot be fetched (<c>StreamingAssetsCache.FallbackFiles</c>).
        /// Generated here from the synced folder, so new content (a story pack's locales, a wiki image) never needs a
        /// hand-kept list again. A few KB of text; git-ignored with its <c>.meta</c>.</summary>
        private static void WriteGeneratedFallbackList(List<string> files)
        {
            string resources = Path.Combine(Application.dataPath, "Resources");
            Directory.CreateDirectory(resources);
            string name = StreamingAssetsCache.GeneratedFallbackResource + ".txt";
            File.WriteAllText(Path.Combine(resources, name), string.Join("\n", files.ToArray()) + "\n");
            AssetDatabase.ImportAsset("Assets/Resources/" + name, ImportAssetOptions.ForceUpdate);
            Debug.Log($"WebGL fallback file list written to Assets/Resources/{name} ({files.Count} files).");
        }

        /// <summary>Compares the generated manifest with <c>StreamingAssetsCache.FallbackManifest</c>, the
        /// hard-coded list used when a deployment has no <c>manifest.json</c>. Drift there is invisible at
        /// runtime — such a build simply never fetches the missing files (a language, a ship, the
        /// achievements) and reports no error — so the build says it out loud instead.</summary>
        private static void WarnOnStaleFallbackManifest(List<string> files)
        {
            var generated = new HashSet<string>(files, StringComparer.Ordinal);
            var fallback = new HashSet<string>(StreamingAssetsCache.FallbackManifestFiles, StringComparer.Ordinal);

            var missing = new List<string>(files.Count);
            foreach (string file in files)
            {
                if (!fallback.Contains(file))
                {
                    missing.Add(file);
                }
            }

            var stale = new List<string>();
            foreach (string file in StreamingAssetsCache.FallbackManifestFiles)
            {
                if (!generated.Contains(file))
                {
                    stale.Add(file);
                }
            }

            if (missing.Count == 0 && stale.Count == 0)
            {
                return;
            }

            var message = new StringBuilder("StreamingAssetsCache.FallbackManifest is out of sync with data/.");
            if (missing.Count > 0)
            {
                message.Append(" Missing: ").Append(string.Join(", ", missing.ToArray())).Append('.');
            }

            if (stale.Count > 0)
            {
                message.Append(" No longer present: ").Append(string.Join(", ", stale.ToArray())).Append('.');
            }

            Debug.LogWarning(message.ToString());
        }

        private static void RemoveAutoFullscreen(string outDir)
        {
            string indexPath = Path.Combine(outDir, "index.html");
            if (!File.Exists(indexPath))
            {
                Debug.LogWarning($"WebGL index.html not found at {indexPath}; fullscreen patch skipped.");
                return;
            }

            string[] lines = File.ReadAllLines(indexPath);
            var kept = new List<string>(lines.Length);
            bool changed = false;
            foreach (string line in lines)
            {
                if (line.Trim() == "unityInstance.SetFullscreen(1);")
                {
                    changed = true;
                    continue;
                }

                kept.Add(line);
            }

            if (changed)
            {
                File.WriteAllLines(indexPath, kept);
                Debug.Log("Removed generated WebGL auto-fullscreen call; fullscreen remains available from the button.");
            }
        }

        private static string EscapeJson(string value)
            => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static void SetWebGLProperty(string propertyName, object value)
        {
            Type webGlType = typeof(PlayerSettings).GetNestedType("WebGL", BindingFlags.Public | BindingFlags.NonPublic);
            var property = webGlType?.GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (property == null || !property.CanWrite)
            {
                Debug.Log($"WebGL PlayerSettings.{propertyName} is not available in this Unity version; leaving default.");
                return;
            }

            try
            {
                object converted = value;
                if (property.PropertyType.IsEnum)
                {
                    converted = Enum.Parse(property.PropertyType, value.ToString());
                }
                else if (property.PropertyType != value.GetType())
                {
                    converted = Convert.ChangeType(value, property.PropertyType);
                }

                property.SetValue(null, converted, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"Could not set WebGL PlayerSettings.{propertyName}: {ex.Message}");
            }
        }

        /// <summary>
        /// Adds the runtime <see cref="Shader.Find"/> shaders to GraphicsSettings' "Always Included
        /// Shaders" so the player build keeps them (otherwise Shader.Find returns null at runtime and
        /// WorldRig.Build throws on <c>new Material(null)</c>, hanging Singleplayer at loading).
        /// </summary>
        public static void EnsureShadersIncluded()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("GraphicsSettings.asset not found; cannot register always-included shaders.");
                return;
            }

            var so = new SerializedObject(assets[0]);
            var list = so.FindProperty("m_AlwaysIncludedShaders");

            foreach (var name in RuntimeShaders)
            {
                var shader = Shader.Find(name);
                if (shader == null)
                {
                    Debug.LogWarning($"Shader '{name}' not found in the editor; skipping always-include.");
                    continue;
                }

                bool present = false;
                for (int i = 0; i < list.arraySize; i++)
                {
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader)
                    {
                        present = true;
                        break;
                    }
                }

                if (present)
                {
                    continue;
                }

                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                Debug.Log($"Always-included shader added: {name}");
            }

            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }

        private const string RendererPath = "Assets/Settings/BlocksBeyondTheStarsURP_Renderer.asset";

        /// <summary>
        /// Cleanup pass: strips the retired <c>VolumetricFog</c> full-screen renderer feature from the URP renderer
        /// (and any null/missing feature entries), keeping SSAO. The volumetric full-screen pass darkened the whole
        /// frame (its colour copy), so its fog role was replaced by the in-shader distance haze in BlockAtlas and
        /// its light-shafts by the additive SunRays billboard. Idempotent (no-op once gone); rebuilds the
        /// renderer-feature map to match the trimmed list. Runs at build so the asset cleans itself.
        /// </summary>
        public static void EnsureRendererFeatures()
        {
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (rd == null)
            {
                return;
            }

            bool changed = false;
            for (int i = rd.rendererFeatures.Count - 1; i >= 0; i--)
            {
                var f = rd.rendererFeatures[i];
                if (f == null || f.name == "VolumetricFog")
                {
                    rd.rendererFeatures.RemoveAt(i);
                    if (f != null)
                    {
                        AssetDatabase.RemoveObjectFromAsset(f);
                        UnityEngine.Object.DestroyImmediate(f, true);
                    }

                    changed = true;
                }
            }

            if (!changed)
            {
                return;
            }

            EditorUtility.SetDirty(rd);
            var so = new SerializedObject(rd);
            var feats = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = feats.arraySize;
            for (int i = 0; i < feats.arraySize; i++)
            {
                var f = feats.GetArrayElementAtIndex(i).objectReferenceValue;
                if (f != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long localId))
                {
                    map.GetArrayElementAtIndex(i).longValue = localId;
                }
            }

            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("Removed retired VolumetricFog renderer feature from the URP renderer.");
        }

        private const string IconAssetPath = "Assets/BlocksBeyondTheStars/Icon/app_icon.png";

        /// <summary>
        /// Embeds the application icon into BlocksBeyondTheStars.exe and sets the product/company name. The source
        /// PNG (<see cref="IconAssetPath"/>, regenerate via tools/ai-assets/gen_app_icon.py) is loaded as
        /// an imported asset (NOT an in-memory texture — PlayerSettings stores an asset reference, which a
        /// transient Texture2D can't satisfy, and the asset must live outside any Editor folder or the
        /// player build strips it). It's assigned to every standalone icon size so Windows shows it in
        /// Explorer and the taskbar.
        /// </summary>
        public static void EnsureAppIcon()
        {
            PlayerSettings.companyName = "JuMaVe Games";
            // Display title of the game; "BlocksBeyondTheStars" stays the technical codename (exe, namespaces, paths).
            PlayerSettings.productName = "Blocks Beyond the Stars";

            string absPath = Path.Combine(Application.dataPath, "BlocksBeyondTheStars", "Icon", "app_icon.png");
            if (!File.Exists(absPath))
            {
                Debug.LogWarning($"App icon not found at {absPath}; building without a custom .exe icon.");
                return;
            }

            AssetDatabase.ImportAsset(IconAssetPath, ImportAssetOptions.ForceUpdate);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconAssetPath);
            if (tex == null)
            {
                Debug.LogWarning($"App icon asset could not be loaded from {IconAssetPath}; building without a custom .exe icon.");
                return;
            }

            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            var icons = new Texture2D[sizes.Length == 0 ? 1 : sizes.Length];
            for (int i = 0; i < icons.Length; i++)
            {
                icons[i] = tex; // Unity rescales the single source to each required size.
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
            AssetDatabase.SaveAssets();
            Debug.Log($"App icon embedded ({icons.Length} sizes) from {IconAssetPath}.");
        }

        /// <summary>The game's navy (#05070D — the browser page, the menu's space) behind Unity's own splash (#3706).</summary>
        private static readonly Color SplashNavy = new Color(5f / 255f, 7f / 255f, 13f / 255f, 1f);

        /// <summary>
        /// Unity's start-up splash in the game's colours (#3706): the light "Made with Unity" logo on the game's navy instead of
        /// Unity's grey, so the first frames already match the launcher, the studio logo and the menu. The splash stays on
        /// (switching it off waits for a check of the Unity licence terms). The same values are committed in
        /// ProjectSettings.asset; this pass is the safety net should that asset regress.
        /// </summary>
        public static void EnsureSplashLook()
        {
            PlayerSettings.SplashScreen.show = true;
            PlayerSettings.SplashScreen.showUnityLogo = true;
            PlayerSettings.SplashScreen.backgroundColor = SplashNavy;
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;
            PlayerSettings.SplashScreen.overlayOpacity = 1f;
        }

        /// <summary>Creates and saves the launcher scene (one AppShell object) if it doesn't exist.</summary>
        public static void EnsureLauncherScene()
        {
            if (File.Exists(ScenePath))
            {
                return;
            }

            if (!Directory.Exists(SceneDir))
            {
                Directory.CreateDirectory(SceneDir);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("AppShell");
            go.AddComponent<AppShell>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        private static string GetArg(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
#endif
