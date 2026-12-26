// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How <c>WeatherBit.shader</c> draws one weather particle (its <c>_Form</c>).</summary>
    public enum WeatherBitForm
    {
        /// <summary>One cell of the sheet of <see cref="WeatherForms"/>, turning and rocking as it falls.</summary>
        Flake = 0,

        /// <summary>A line of falling water or burning grit: a bright head, a tail that runs out thin.</summary>
        Streak = 1,

        /// <summary>Blown grit: grains, fine lines and a few faint wisps in one stream.</summary>
        Blown = 2,

        /// <summary>The splash where a drop meets the ground.</summary>
        Splash = 3,
    }

    /// <summary>The finer look of one kind of precipitation. Lengths in metres, times in seconds. Set once, here in
    /// <see cref="WeatherBitRules"/>.</summary>
    public sealed class WeatherBitLook
    {
        public WeatherBitForm Form { get; internal set; }

        /// <summary>First cell in the sheet and how many follow (flakes and grains).</summary>
        public int Cell { get; internal set; }

        public int Cells { get; internal set; } = 1;

        /// <summary>Smallest and largest particle: the side of a flake's card, the width of a streak at its head.</summary>
        public float SizeFrom { get; internal set; }

        public float SizeTo { get; internal set; }

        /// <summary>Shortest and longest streak.</summary>
        public float LengthFrom { get; internal set; }

        public float LengthTo { get; internal set; }

        /// <summary>How far the bright head reaches up a streak.</summary>
        public float Head { get; internal set; } = 0.1f;

        /// <summary>The widest a streak gets on the screen, as a share of its distance: 0.018 is about 15 pixels at 1080 lines. Without
        /// it a drop right before the eye would be a broad bar.</summary>
        public float Slim { get; internal set; } = 0.018f;

        /// <summary>Fastest turn about its own middle (radians per second) and how far it rocks out of facing the eye (radians).</summary>
        public float Turn { get; internal set; }

        public float Rock { get; internal set; }

        /// <summary>0 = flat, 1 = a curled scrap.</summary>
        public float Curl { get; internal set; }

        /// <summary>The glint of the sun on a facet or a flake, 0..1.</summary>
        public float Glint { get; internal set; }

        /// <summary>1 = shines by itself as it always did (glowing ash, meteor grit, spores), 0 = only in the light of the world
        /// and of lamps.</summary>
        public float OwnLight { get; internal set; }

        /// <summary>1 = thin, lit from either side; 0 = a solid grain with a dark side.</summary>
        public float Thin { get; internal set; } = 1f;

        /// <summary>Nothing is drawn closer to the eye than the first distance; full strength from the second.</summary>
        public float NearFrom { get; internal set; } = 0.6f;

        public float NearTo { get; internal set; } = 1.8f;

        /// <summary>What the world's light is multiplied with. Bad weather dims it by almost half: without the gain a day's snow would
        /// turn grey.</summary>
        public float Gain { get; internal set; } = 1.7f;

        /// <summary>The least light (0..1) this kind keeps in the dark. Falling water and snow never took the light of the
        /// world and always showed at night, so they keep most of theirs; blown grit follows the light of the world down.</summary>
        public float Night { get; internal set; } = WeatherBitRules.NightLight;

        /// <summary>1 = dull grey char whose thin rim still glows close by (ash), 0 = the weather's own colour.</summary>
        public float Char { get; internal set; }

        /// <summary>Opacity of the whole kind.</summary>
        public float Opacity { get; internal set; } = 1f;

        /// <summary>A particle fades over this way (m) before the surface behind it. A form needs less than a soft dot.</summary>
        public float SoftMetres { get; internal set; } = 0.20f;

        /// <summary>How strongly the fall quickens and slows while it sways (0 = even).</summary>
        public float Flutter { get; internal set; }

        /// <summary>True for what sways on its way down (or up) instead of following one line.</summary>
        public bool Sways => Form == WeatherBitForm.Flake && Rock > 0.5f;
    }

    /// <summary>
    /// The rules of the finer weather particles (desktop, Medium and High): which form each kind of precipitation wears, how large the
    /// particles of the pool are, how flakes sway. Number, speed and colour of the particles stay the weather's own
    /// (<c>WeatherFx3D.StyleFor</c>, <see cref="WindGrit"/>). Unity-free, so the headless tests pin them; <c>WeatherBits</c> draws.
    /// </summary>
    public static class WeatherBitRules
    {
        /// <summary>The pool slot travels to the shader in the particle's age, in steps of 1 / this. Above the pool's size.</summary>
        public const int SlotSteps = 512;

        /// <summary>What falling water, snow and hail keep of their light in the darkest night (<see cref="WeatherBitLook.Night"/>).</summary>
        public const float NightLight = 0.85f;

        /// <summary>Of this many neighbouring slots of blown grit <see cref="BlownGrains"/> are grains and the last
        /// <see cref="BlownWisps"/> faint wisps; the rest are fine lines.</summary>
        public const int BlownCycle = 20;

        public const int BlownGrains = 7;

        public const int BlownWisps = 5;

        /// <summary>A splash's life (s) and size (m), about the soft puff's it replaces.</summary>
        public const float SplashSeconds = 0.32f;

        public const float SplashFrom = 0.16f;

        public const float SplashTo = 0.26f;

        /// <summary>A splash's opacity: fine droplets need more than the wide puff had.</summary>
        public const float SplashAlpha = 0.72f;

        /// <summary>Most splashes alive at once.</summary>
        public const int SplashPool = 48;

        private static readonly WeatherBitLook Snow = new WeatherBitLook
        {
            Cell = WeatherForms.Snow,
            Cells = 4,
            SizeFrom = 0.070f,
            SizeTo = 0.134f,
            Turn = 1.7f,
            Rock = 0.85f,
            Curl = 0.25f,
            Glint = 0.5f,
            Flutter = 0.15f,
        };

        private static readonly WeatherBitLook Hail = new WeatherBitLook
        {
            Cell = WeatherForms.Hail,
            Cells = 4,
            SizeFrom = 0.098f,
            SizeTo = 0.172f,
            Turn = 5f,
            Rock = 0.35f,
            Glint = 1f,
            Thin = 0f,
            NearFrom = 0.7f,
            NearTo = 1.7f,
        };

        private static readonly WeatherBitLook Ash = new WeatherBitLook
        {
            Cell = WeatherForms.Ash,
            Cells = 4,
            SizeFrom = 0.068f,
            SizeTo = 0.142f,
            Turn = 1.0f,
            Rock = 0.6f,
            Curl = 0.5f,
            OwnLight = 1f,
            Flutter = 0.15f,
            Char = 1f,
            Thin = 0.3f,
        };

        private static readonly WeatherBitLook Spores = new WeatherBitLook
        {
            Cell = WeatherForms.Spore,
            Cells = 2,
            SizeFrom = 0.045f,
            SizeTo = 0.092f,
            Turn = 0.7f,
            Rock = 0.55f,
            OwnLight = 1f,
            Thin = 0f,
            Flutter = 0.1f,
        };

        private static readonly WeatherBitLook Rain = new WeatherBitLook
        {
            Form = WeatherBitForm.Streak,
            SizeFrom = 0.038f,
            SizeTo = 0.064f,
            LengthFrom = 1.20f,
            LengthTo = 2.15f,
            Head = 0.14f,
            Opacity = 1f,
            NearFrom = 0.7f,
            NearTo = 1.8f,
        };

        private static readonly WeatherBitLook StormRain = new WeatherBitLook
        {
            Form = WeatherBitForm.Streak,
            SizeFrom = 0.040f,
            SizeTo = 0.068f,
            LengthFrom = 1.7f,
            LengthTo = 3.0f,
            Head = 0.18f,
            Opacity = 1f,
            NearFrom = 0.7f,
            NearTo = 1.8f,
        };

        private static readonly WeatherBitLook Drizzle = new WeatherBitLook
        {
            Form = WeatherBitForm.Streak,
            SizeFrom = 0.024f,
            SizeTo = 0.040f,
            LengthFrom = 0.50f,
            LengthTo = 0.90f,
            Head = 0.07f,
            Opacity = 1f,
            NearFrom = 0.6f,
            NearTo = 1.6f,
        };

        private static readonly WeatherBitLook Sleet = new WeatherBitLook
        {
            Form = WeatherBitForm.Streak,
            SizeFrom = 0.070f,
            SizeTo = 0.118f,
            LengthFrom = 0.42f,
            LengthTo = 0.80f,
            Head = 0.09f,
            Opacity = 1f,
            NearFrom = 0.7f,
            NearTo = 1.8f,
            Slim = 0.025f,
        };

        private static readonly WeatherBitLook Acid = new WeatherBitLook
        {
            Form = WeatherBitForm.Streak,
            SizeFrom = 0.060f,
            SizeTo = 0.100f,
            LengthFrom = 1.15f,
            LengthTo = 2.00f,
            Head = 0.13f,
            Opacity = 1f,
            NearFrom = 0.7f,
            NearTo = 1.8f,
            Slim = 0.019f,
        };

        private static readonly WeatherBitLook Meteor = new WeatherBitLook
        {
            Form = WeatherBitForm.Streak,
            SizeFrom = 0.060f,
            SizeTo = 0.116f,
            LengthFrom = 2.4f,
            LengthTo = 5.0f,
            Head = 0.45f,
            OwnLight = 1f,
            Opacity = 1f,
            NearFrom = 0.9f,
            NearTo = 2.4f,
            Slim = 0.022f,
        };

        // Near and edge fade of the grit come with its colour (WindGrit.GrainFade), so nothing fades here a second time.
        private static readonly WeatherBitLook Grit = new WeatherBitLook
        {
            Form = WeatherBitForm.Blown,
            Cell = WeatherForms.Sand,
            SizeFrom = 0.030f,
            SizeTo = 0.068f,
            LengthFrom = 0.35f,
            LengthTo = 1.60f,
            Head = 0.15f,
            Turn = 6f,
            Rock = 0.3f,
            Glint = 0.25f,
            Thin = 0f,
            NearFrom = 0f,
            NearTo = 0f,
            Gain = 1.2f,
            Night = 0.05f,
        };

        private static readonly WeatherBitLook Spindrift = new WeatherBitLook
        {
            Form = WeatherBitForm.Blown,
            Cell = WeatherForms.Ice,
            SizeFrom = 0.030f,
            SizeTo = 0.068f,
            LengthFrom = 0.30f,
            LengthTo = 1.30f,
            Head = 0.12f,
            Turn = 7f,
            Rock = 0.5f,
            Glint = 0.9f,
            Thin = 0.5f,
            NearFrom = 0f,
            NearTo = 0f,
            Gain = 1.2f,
            Night = 0.12f,
        };

        /// <summary>The splash of a drop. It lies on the ground, so it fades only right at a surface.</summary>
        public static readonly WeatherBitLook Splash = new WeatherBitLook
        {
            Form = WeatherBitForm.Splash,
            NearFrom = 0.5f,
            NearTo = 1.4f,
            Opacity = 0.85f,
            SoftMetres = 0.04f,
            Night = 0.5f,
        };

        /// <summary>The look of a kind of precipitation. <paramref name="storm"/> lengthens the rain; <paramref name="frozen"/> turns
        /// blown grit into spindrift.</summary>
        public static WeatherBitLook LookFor(string? precipitation, bool storm = false, bool frozen = false) => precipitation switch
        {
            "snow" => Snow,
            "hail" => Hail,
            "ash" => Ash,
            "spores" => Spores,
            "drizzle" => Drizzle,
            "sleet" => Sleet,
            "acid" => Acid,
            "meteor" => Meteor,
            "dust" or "sandstorm" => frozen ? Spindrift : Grit,
            _ => storm ? StormRain : Rain,
        };

        /// <summary>The size of the particle in a pool slot, fixed for the slot: few large ones among many small ones.</summary>
        public static float Size(WeatherBitLook look, int slot)
        {
            float h = Hash01(slot, 0x1D);
            return look.SizeFrom + ((look.SizeTo - look.SizeFrom) * h * h);
        }

        /// <summary>The opacity of blown grit in a pool slot: small sharp grains are drawn firmer than the wide bars were
        /// (<see cref="WindGrit.GrainAlpha"/>).</summary>
        public static float GrainAlpha(int slot) => 0.70f + (0.30f * Hash01(slot, 0xA7));

        /// <summary>The share of its life a pool slot's particle claims to have lived: the shader reads the slot from it. The half step
        /// keeps it away from the next slot while the particle system counts a frame's time on it.</summary>
        public static float SlotAge(int slot) => ((slot % SlotSteps) + 0.25f) / SlotSteps;

        /// <summary>The sway of the flake in a pool slot at time <paramref name="t"/>: its speed across the wind, along it and the
        /// factor on its fall. On average it goes nowhere, so a flake falls where and as fast as it always did.
        /// <paramref name="drift"/> is the weather's own swirl (m/s).</summary>
        public static (float Across, float Along, float Fall) Sway(WeatherBitLook look, int slot, float t, float drift)
        {
            float beat = 1.2f + (1.3f * Hash01(slot, 0x2B));
            float phase = (t * beat) + (6.2831853f * Hash01(slot, 0x47));
            float swing = MathF.Sin(phase);
            float across = drift * ((0.80f * swing) + (0.20f * MathF.Sin((phase * 2.7f) + slot)));
            float along = drift * 0.40f * MathF.Cos(phase * 0.83f);
            // A thin flake hangs at each turn of its swing and slips down fastest through the middle.
            return (across, along, 1f + (look.Flutter * MathF.Cos(phase * 2f)));
        }

        private static float Hash01(int index, int salt)
        {
            unchecked
            {
                uint h = ((uint)index * 374761393u) ^ ((uint)salt * 668265263u);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }
    }
}
