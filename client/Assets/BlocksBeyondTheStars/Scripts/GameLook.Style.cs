// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The player's look slider: from realistic (0) over the standard look (0.5) to candy (1). It moves how strong the
    /// colours are, how round and how separate the blocks read, how much of a tile's own pattern and relief shows, and
    /// how much things shine and glow. It never picks a hue: every world keeps its own colour mood at every setting.
    /// <para>
    /// Only shader globals and the colour grade follow it, so it applies at once, costs nothing and works on every preset
    /// and in the browser. What the chunk mesher and the model builders read stays fixed (<c>GameLook.cs</c>).
    /// </para>
    /// </summary>
    public static partial class GameLook
    {
        /// <summary>The slider's middle: the standard look.</summary>
        public const float StandardStyle = 0.5f;

        private static float _style = StandardStyle;

        /// <summary>The slider, 0 realistic … 0.5 standard … 1 candy.</summary>
        public static float Style
        {
            get => _style;
            set => _style = Mathf.Clamp01(value);
        }

        /// <summary>A value of the look at the current setting, from its three marks.</summary>
        private static float Styled(float realistic, float standard, float candy)
            => _style <= StandardStyle
                ? Mathf.Lerp(realistic, standard, _style / StandardStyle)
                : Mathf.Lerp(standard, candy, (_style - StandardStyle) / (1f - StandardStyle));

        /// <summary>How far a natural tile fades toward its average colour: realistic keeps most of its pattern.</summary>
        public static float CalmNow => Styled(0.2f, Calm, 0.97f);

        /// <summary>The rounded border of every block face, in tile units.</summary>
        public static float SoftEdgeNow => Styled(0.05f, SoftEdge, 0.18f);

        /// <summary>The darkness of the joint between two blocks.</summary>
        public static float JointNow => Styled(0.2f, Joint, 0.6f);

        public static float GrainNow => Styled(1.35f, Grain, 0.55f);

        public static float RimNow => Styled(0.22f, Rim, 1.0f);

        /// <summary>How much of the sky's hue the shaded side takes by day.</summary>
        public static float AmbSatNow => Styled(0.6f, AmbSat, 1f);

        /// <summary>The ambient's share by day, before <c>Sky.ShadeLevel</c> evens out what a shade hue takes from the ground.</summary>
        public static float AmbShareNow => Styled(0.6f, AmbShare, 0.8f);

        /// <summary>The sun's share by day: a photograph has the harder sun.</summary>
        public static float SunShareNow => Styled(2f, SunShare, 1.72f);

        /// <summary>How much of the sun a shadow keeps out by day.</summary>
        public static float ShadowStrengthNow => Styled(0.94f, ShadowStrength, 0.86f);

        /// <summary>How far the shade leans to the counter colour of the world's own light and sky where the two share a hue, so
        /// light and shade never melt into one colour.</summary>
        public static float CounterHueNow => Styled(0.6f, 0.85f, 0.9f);

        /// <summary>How much of the shade's hue the haze between the eye and the far hills takes.</summary>
        public static float HazeHueNow => Styled(0.45f, 0.7f, 0.8f);

        /// <summary>How far the ground's light is evened out under a white to yellow star that stands high: 0 = everything takes
        /// its hue, 1 = the light is white. Other stars and the evening keep their full colour (<c>Sky.EvenedShare</c>).</summary>
        public static float EyeAdaptNow => Styled(0.3f, 0.1f, 0f);

        public static float ZenithSatNow => Styled(1.15f, ZenithSat, 1.7f);

        public static float WaterGlitterNow => Styled(0.7f, WaterGlitter, 1.5f);

        public static float GlowHazeNow => Styled(0.55f, GlowHaze, 1f);

        private static float BloomGainNow => Styled(1.05f, BloomGain, 2.1f);

        private static float BloomThresholdNow => Styled(1.3f, BloomThreshold, 0.95f);

        /// <summary>What the slider adds to the frame's saturation (ColorAdjustments units, 0 at the standard look).</summary>
        public static float GradeSaturation => Styled(-24f, 0f, 12f);

        /// <summary>What it adds to the frame's contrast: photographs carry more of it than sweets.</summary>
        public static float GradeContrast => Styled(7f, 0f, -3f);

        /// <summary>The shaders' share (<c>_Sc_LookStyle</c>, all 0 = neutral): x = how firmly the strongest colours are
        /// held back, y = the change of the tiles' relief, z = the change of the gloss, w = how much a light wraps
        /// around a body (candy is softer).</summary>
        public static Vector4 StyleVector => new Vector4(
            Styled(0.75f, 0.35f, 0f), Styled(0.6f, 0f, -0.4f), Styled(0f, 0f, 0.3f), Styled(0f, 0f, 1f));
    }
}
