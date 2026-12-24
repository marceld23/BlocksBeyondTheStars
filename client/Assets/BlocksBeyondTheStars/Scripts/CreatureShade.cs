// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Keeps animals readable in the shade. The shade's counter hue swallows part of a coat of the opposite colour (a
    /// fox in a blue shade); the shaders of an animal's body and fur measure how much against the plain light of the same sky
    /// (<c>_Sc_CoatSky</c> from above, <c>_Sc_CoatGround</c> from below, luminance 1 and <see cref="GameLook.GroundLevel"/>)
    /// and give it back. The previews have a light of their own, so nothing is measured there (alpha 0).</summary>
    internal static class CreatureShade
    {
        private static readonly int CoatSkyId = Shader.PropertyToID("_Sc_CoatSky");
        private static readonly int CoatGroundId = Shader.PropertyToID("_Sc_CoatGround");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            RenderPipelineManager.beginCameraRendering -= Publish;
            RenderPipelineManager.beginCameraRendering += Publish;
        }

        private static void Publish(ScriptableRenderContext context, Camera camera)
        {
            float inWorld = camera.TryGetComponent<LookPreviewLight>(out _) ? 0f : 1f;
            Color sky = Sky.PlainShadeHue, ground = Sky.PlainSunHue * GameLook.GroundLevel;
            Shader.SetGlobalVector(CoatSkyId, new Vector4(sky.r, sky.g, sky.b, inWorld));
            Shader.SetGlobalVector(CoatGroundId, new Vector4(ground.r, ground.g, ground.b, inWorld));
        }
    }
}
