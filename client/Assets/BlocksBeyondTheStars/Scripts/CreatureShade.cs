// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.Rendering;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The light that is an animal's own.
    /// <para>In the shade it keeps animals readable. The shade's counter hue swallows part of a coat of the opposite colour (a
    /// fox in a blue shade); the shaders of an animal's body and fur measure how much against the plain light of the same sky
    /// (<c>_Sc_CoatSky</c> from above, <c>_Sc_CoatGround</c> from below, luminance 1 and <see cref="GameLook.GroundLevel"/>)
    /// and give it back. The previews have a light of their own, so nothing is measured there (alpha 0).</para>
    /// <para>In the sun it gives a coat the same bright and shaded side as the ground has (<c>_Sc_BeastLook</c>,
    /// <c>CreatureLight.hlsl</c>), and switches on what else that file draws. All 0 with <see cref="LookProbe.AnimalsOff"/>: then
    /// an animal is lit as it was before.</para></summary>
    internal static class CreatureShade
    {
        /// <summary>How much more sun an animal takes than the plain model light gives it (0.48). With the full 1.48 its bright side
        /// is about three times as strong as its shaded one, like a block's.</summary>
        internal const float SunMore = 1.0f;

        /// <summary>... on Low and in the browser, where a coat is one flat colour a side.</summary>
        internal const float SunMoreLow = 0.7f;

        /// <summary>... on Potato: no shadow map tells whether the animal stands under a tree, so it takes only a little. The same
        /// goes on every tier beyond the reach of its shadows.</summary>
        internal const float SunMorePotato = 0.35f;

        private static readonly int CoatSkyId = Shader.PropertyToID("_Sc_CoatSky");
        private static readonly int CoatGroundId = Shader.PropertyToID("_Sc_CoatGround");
        private static readonly int BeastLookId = Shader.PropertyToID("_Sc_BeastLook");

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
            Shader.SetGlobalVector(BeastLookId, BeastLook());
        }

        /// <summary>x = the extra share of the sun, y = 1: the light, the coat and the contact shades of <c>CreatureLight.hlsl</c>,
        /// z = 1: the sun shines through thin parts (it asks the shadow map once more, so not on Low), w = what is left of x where
        /// no shadow map reaches.</summary>
        private static Vector4 BeastLook()
        {
            if (LookProbe.AnimalsOff)
            {
                return Vector4.zero;
            }

            float sun = GameLook.FineLight ? SunMore : FxKit.Preset > QualityPreset.Potato ? SunMoreLow : SunMorePotato;
            return new Vector4(sun, 1f, GameLook.FineLight ? 1f : 0f, SunMorePotato / sun);
        }
    }
}
