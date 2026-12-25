// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The finer light of the look on a desktop client on Medium and High: where the light of a block's edges comes from, the
    /// glowing seam where rock touches melt, and how far the brightest places rise. Low, Potato, the browser and phones keep
    /// the plain forms. What only the traced light needs is in <c>IndirectLight.Look.cs</c>.
    /// </summary>
    public static partial class GameLook
    {
        /// <summary>Measurement switches like the ones of <see cref="LookProbe"/>, which sets them by their tokens (all off in
        /// play). The shade keeps the traced light's own hue: <c>coolshade=off</c>.</summary>
        public static bool CoolShadeOff;

        /// <summary>Melt, crystals and glowing plants shine into the rays as they look, without the seam at the rock's foot and
        /// without the glow a lake of melt throws up its canyon's walls: <c>meltlight=off</c>.</summary>
        public static bool MeltLightOff;

        /// <summary>The brightest places end where the tone curve alone puts them: <c>highlights=off</c>.</summary>
        public static bool HighlightsOff;

        /// <summary>The glows around lights lie over the picture as a veil instead of brightening it, a crystal block is one even
        /// glowing face, and lamps leave no sheen on metal, wet and polished ground and no wide pool in the night:
        /// <c>brightglows=off</c>.</summary>
        public static bool BrightGlowsOff;

        /// <summary>The lift of the highlights, from the scene's brightness <see cref="HighlightStart"/> on and in full at
        /// <see cref="HighlightEnd"/>. Sunlit tops ended near 0.63 to 0.67 behind the tone curve, close to the middle tones;
        /// with it they reach 0.70 to 0.76 and white plaster 0.81. Everything below the start stays exactly as it was. The end
        /// lies above the brightest sunlit ground, so pale sand and snow keep the difference between their light and dark grains.</summary>
        public const float HighlightLift = 0.10f, HighlightStart = 0.60f, HighlightEnd = 1.2f;

        private static readonly int LookEdgeId = Shader.PropertyToID("_Sc_LookEdge");

        /// <summary>The light a lit pane sends out into the open cell before it, on the lamps' scale of nine levels (the mesher's flood); 0 =
        /// none of its own, as on Low, Potato and in the browser. At 4.5 it runs out in the fifth cell. Safe on any thread.</summary>
        public static float WindowLevel => NearDrawersRun && !BrightGlowsOff ? 4.5f : 0f;

        /// <summary>The finer light runs on this device and preset.</summary>
        public static bool FineLight => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;

        /// <summary>Tells the block shader which parts of the finer light and of the material up close it draws, every frame with the
        /// look's other globals.</summary>
        internal static void PublishEdgeLight()
        {
            bool fine = FineLight;
            Shader.SetGlobalVector(LookEdgeId, new Vector4(
                fine && !LookProbe.EdgeLightOff ? 1f : 0f,
                fine && !MeltLightOff ? 1f : 0f,
                fine && !BrightGlowsOff ? 1f : 0f,
                fine && !LookProbe.CrownsOff ? 1f : 0f));
            PublishNearSurface(); // GameLook.Near.cs
        }
    }
}
