// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary><c>-clipLiveView</c>: a HUD-free clip is filmed by the player's own camera and read from the screen instead
    /// of from the recorder's clone camera, so it shows the picture a player gets (<see cref="ClipLiveLens"/>). A look check
    /// uses it; without the switch a clip is filmed as before. <c>-clipLivePair</c> does the same and writes the clone
    /// camera's picture of every frame to <c>frames_clone</c> beside it.</summary>
    public sealed partial class ClipDirector
    {
        /// <summary>How long the camera stands at its pose before the first frame: the traced light gathers over many
        /// frames (as many as the graphics card draws, so both a time and a frame count must pass).</summary>
        private const float LiveSettleSeconds = 4f;
        private const int LiveSettleFrames = 120;

        /// <summary>A still advances the game by one ordinary frame, not by the second its 1 fps stands for.</summary>
        private const int LiveStillFps = 30;

        /// <summary>The held gameplay camera for this clip, or null: no switch, a clip with the HUD (it reads the screen
        /// anyway), or a camera move that is measured from the live view and would chase itself.</summary>
        private static ClipLiveLens TakeLiveLens(ClipSpec clip, string cam, Camera viewCam)
        {
            if (clip.hud || viewCam == null || !(HasSwitch("-clipLiveView") || HasSwitch("-clipLivePair")))
            {
                return null;
            }

            if (cam == "orbit" || cam == "dolly" || cam == "pan")
            {
                Debug.LogWarning($"[Clip] {clip.name}: -clipLiveView cannot film the camera move '{cam}' — using the clone camera.");
                return null;
            }

            bool still = string.Equals(clip.scene, "surface", StringComparison.OrdinalIgnoreCase)
                         && Mathf.Abs(clip.walkForward) < 0.001f && Mathf.Abs(clip.walkStrafe) < 0.001f;
            return ClipLiveLens.Take(viewCam, clip.fov, still);
        }

        private static bool HasSwitch(string name)
            => Array.FindIndex(Environment.GetCommandLineArgs(), a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) >= 0;

        /// <summary><c>-clipLivePair</c>: a second writer that films the held camera's pose with the clone camera; null without
        /// the switch.</summary>
        private static ClipFrameWriter LiveTwin(ClipLiveLens live, ClipSpec clip, string clipDir, Camera viewCam)
        {
            if (live == null || !HasSwitch("-clipLivePair"))
            {
                return null;
            }

            return new ClipFrameWriter(System.IO.Path.Combine(clipDir, "frames_clone"), ClipWidth, ClipHeight, viewCam)
            {
                RendererIndex = FindAnyObjectByType<AppShell>()?.Settings?.RendererIndex ?? -1,
                FieldOfView = clip.fov,
            };
        }

        /// <summary>Stands the held camera at the clip's first pose until the traced light has settled there.</summary>
        private IEnumerator SettleLiveLens(ClipLiveLens live, ClipSpec clip, string cam, Camera viewCam)
        {
            if (live == null)
            {
                yield break;
            }

            float until = Time.realtimeSinceStartup + LiveSettleSeconds;
            for (int f = 0; f < LiveSettleFrames || Time.realtimeSinceStartup < until; f++)
            {
                bool posed = ComputeCameraPose(cam, clip, viewCam, 0f, out var pos, out var rot);
                live.Hold(posed, pos, rot);
                yield return null;
            }

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Debug.Log($"[Clip] {clip.name}: live view {Screen.width}x{Screen.height}, tracedLight={IndirectLight.Active}, "
                      + $"msaa={(urp != null ? urp.msaaSampleCount : 0)}, hdr={viewCam.allowHDR && (urp == null || urp.supportsHDR)}, "
                      + $"scale={(urp != null ? urp.renderScale : 1f):F2}, fov={viewCam.fieldOfView:F0}, pose={viewCam.transform.position}");
        }
    }
}
