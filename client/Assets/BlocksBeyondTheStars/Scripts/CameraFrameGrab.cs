// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Copies one frame of a live camera into a render texture: the finished picture — light, anti-aliasing, bloom, grade and
    /// tonemap — before the visor lays the HUD over it. A clone of the camera cannot give that picture: the traced indirect
    /// light goes to the gameplay camera only (<see cref="IndirectLight"/>), and a clone that renders into an 8-bit texture
    /// has neither the HDR working buffer nor the preset's multisampling.
    ///
    /// The copy is a render-graph pass of the same event as the visor's (<see cref="VisorUrpCompositor"/>), and URP keeps passes
    /// of one event in the order they were enqueued. This class therefore subscribes before the first scene loads and
    /// the visor later, when it engages. The overlay canvases are drawn by URP after its last blit and are never in here.
    /// Nothing runs while no copy is asked for.
    /// </summary>
    public static class CameraFrameGrab
    {
        private static readonly GrabPass Pass = new GrabPass();
        private static Camera _camera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        /// <summary>Asks for the next picture <paramref name="camera"/> renders, scaled to <paramref name="target"/> (a colour
        /// texture without depth). Follow with <see cref="Disarm"/> after <c>WaitForEndOfFrame</c>.</summary>
        public static void Arm(Camera camera, RenderTexture target)
        {
            Disarm();
            Pass.Target = RTHandles.Alloc(target);
            _camera = camera;
        }

        /// <summary>Ends the request and lets go of the texture, which stays the caller's. True when a picture was taken; false
        /// when the camera drew nothing meanwhile, or straight to the screen, where no copy can be made.</summary>
        public static bool Disarm()
        {
            bool taken = Pass.Taken;
            Pass.Taken = false;
            _camera = null;
            if (Pass.Target != null)
            {
                RTHandles.Release(Pass.Target);
                Pass.Target = null;
            }

            return taken;
        }

        private static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (_camera == null || camera != _camera || Pass.Taken)
            {
                return;
            }

            camera.GetUniversalAdditionalCameraData()?.scriptableRenderer?.EnqueuePass(Pass);
        }

        private sealed class GrabPass : ScriptableRenderPass
        {
            public RTHandle Target;
            public bool Taken;

            public GrabPass()
            {
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
                requiresIntermediateTexture = true; // the back buffer cannot be read
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (Target == null || Target.rt == null || resources.isActiveTargetBackBuffer)
                {
                    return;
                }

                renderGraph.AddBlitPass(resources.activeColorTexture, renderGraph.ImportTexture(Target), Vector2.one, Vector2.zero,
                    passName: "Camera Frame Grab");
                Taken = true;
            }
        }
    }
}
