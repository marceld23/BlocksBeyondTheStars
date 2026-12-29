// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How high a figure's head stands on the screen, in pixels of the picture that is rendered (#4778): the size and not the distance
    /// decides whether a face is worth moving, so a wide view angle, a 4K screen and the lower render resolution of the small tiers all
    /// count by themselves. The nearest enabled camera counts, as for <see cref="RoundLod"/>: an editor's figure stands before its own.
    /// </summary>
    internal static class HeadPixels
    {
        private static Camera[] _cameras = new Camera[8];
        private static int _count, _frame = -1;

        public static float Of(Transform head)
        {
            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                if (Camera.allCamerasCount > _cameras.Length)
                {
                    _cameras = new Camera[Camera.allCamerasCount + 4];
                }

                _count = Camera.GetAllCameras(_cameras);
            }

            float scale = GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp ? urp.renderScale : 1f;
            float most = _count == 0 ? float.PositiveInfinity : 0f; // no camera is on yet, or a test: the whole face
            var at = head.position;
            float size = Mathf.Abs(head.lossyScale.y);
            for (int i = 0; i < _count; i++)
            {
                var camera = _cameras[i];
                if (camera == null)
                {
                    continue;
                }

                float distance = Mathf.Max(0.1f, (camera.transform.position - at).magnitude);
                float high = camera.orthographic ? camera.orthographicSize * 2f : 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                most = Mathf.Max(most, size / Mathf.Max(0.01f, high) * camera.pixelHeight * scale);
            }

            return most;
        }
    }
}
