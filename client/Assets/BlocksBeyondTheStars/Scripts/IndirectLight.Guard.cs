// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    // Keeps Unity's traced light from sitting idle, and recovers when it fails all the same (#4361, #4671). When to do
    // what is IndirectLightGuard's (Client.Core); this part only carries it out.
    // Why: Unity's scene tracking (ObjectDispatcher) switches itself off in a player when nobody asks it for changes for
    // more than 64 frames (6000.7.0f1 lifts that limit in the Editor only), and the next frame that uses the light then
    // throws in SurfaceCacheWorldAdapter.UpdateMeshRenderers — every frame, so nothing is drawn any more. The renderer
    // feature builds its resources when the pipeline starts, long before the gameplay camera exists, so in the game that
    // limit is always hit. The light's resources therefore never sit idle here.
    public sealed partial class IndirectLight
    {
        private static readonly IndirectLightGuard Guard = new();
        private static IndirectLight _session;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void GuardLight()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
            Application.logMessageReceived -= OnLogged;
            Application.logMessageReceived += OnLogged; // the main thread's: Unity's render loop runs there
        }

        /// <summary>Runs before a camera's passes are set up. The gameplay camera on the lit renderer gets the light
        /// switched on — built anew first when it sat idle or failed; every other camera only notices when the light went
        /// unused (the very first camera of a session releases it: the menu comes long before a world).</summary>
        private static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!Shipped)
            {
                return;
            }

            // Active as well: a caller that switches the light off without moving the camera to its classic renderer
            // must not leave Unity's light running unseen.
            var cd = ClientSettings.ActiveCameraData;
            bool wanted = Active && _gameplayLit && cd != null && camera != null && camera.gameObject == cd.gameObject;
            switch (Guard.Step(Time.frameCount, wanted, wanted && Draws(camera, cd)))
            {
                case IndirectLightStep.Release:
                    _feature.SetActive(false); // keeps Unity from building it again until a frame needs it
                    _feature.Dispose();
                    break;
                case IndirectLightStep.Renew:
                    _feature.Dispose(); // drops whatever sat idle or broke; Unity builds it anew in this frame's setup
                    _feature.SetActive(true);
                    break;
            }

            if (wanted)
            {
                LendShadeHue();
            }
        }

        /// <summary>Whether this frame of the gameplay camera really reaches Unity's light. All of these announce the camera
        /// and never ask the light: a camera that shows no layer (a cutscene's stage takes the screen that way,
        /// <c>CutsceneStage.TakeScreen</c>), one with nothing to draw into (the pipeline drops it after the announcement), one
        /// on another renderer. Counted as used, 65 such frames made Unity lose track unnoticed, and the first real frame
        /// after the cutscene failed (#4671).</summary>
        private static bool Draws(Camera camera, UniversalAdditionalCameraData cd)
            => camera.cullingMask != 0
               && camera.TryGetCullingParameters(out _)
               && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp
               && cd.scriptableRenderer == urp.GetRenderer(_rendererIndex);

        /// <summary>Unity logs what its render loop throws. When it is the light's one known failure, the next frame builds
        /// the light anew; the numbers go to the log and into the crash report (<see cref="CrashReporter"/> hears of the
        /// same log entry after this handler: Unity calls the threaded handlers last).</summary>
        private static void OnLogged(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Exception || !IndirectLightGuard.IsLostTracking(condition, stackTrace)
                || Guard.Fail(Time.frameCount, Time.realtimeSinceStartupAsDouble) is not { } facts)
            {
                return;
            }

            IndirectLightReportInfo.Current = facts;
            Debug.LogWarning("[IndirectLight] Unity's light failed and is " + (facts.GivenUp ? "given up for this session: " : "built anew: ") + facts);
        }

        /// <summary>A world was entered: a light given up in the last one gets a new chance.</summary>
        private static void BeginGuardedSession(GameObject host)
        {
            if (Guard.BeginSession(Time.realtimeSinceStartupAsDouble))
            {
                Reconfigure(host);
            }
        }

        /// <summary>Once per frame, outside the render loop: the light was given up, so the session goes on as if the
        /// player had switched it off.</summary>
        private void HonourGuard()
        {
            if (Active && Guard.GivenUp)
            {
                Reconfigure(gameObject);
            }
        }

        /// <summary>The way the player's switch takes: the flags, then the gameplay camera's renderer; the loaded chunks are
        /// meshed again by themselves (<see cref="MeshKey"/>).</summary>
        private static void Reconfigure(GameObject host)
        {
            var settings = host.TryGetComponent(out GameBootstrap game) ? game.Settings : null;
            if (settings == null)
            {
                Configure(false);
                return;
            }

            HighDetails.Configure(settings);
            settings.ApplyCameraLook();
        }
    }
}
