// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How one critter holds itself, from the way it really goes: its legs step by the ground it covers and stand when it stands,
    /// a flier leans into its curves and holds its wings now and then, a hopper stretches as it springs and squashes as it lands.
    /// The rules are pure; the client draws them (<c>CritterFine.shader</c> reads <see cref="Pack"/>).
    /// </summary>
    public struct CritterGait
    {
        /// <summary>The ground one full stride covers, in body lengths: a foot's reach fore and aft, twice.</summary>
        public const float StrideLength = 0.42f;

        /// <summary>No leg goes faster than this (strides a second): at 60 pictures a second a faster one would seem to run
        /// backwards.</summary>
        public const float FastestStep = 9f;

        /// <summary>The steepest lean in a curve, in radians.</summary>
        public const float SteepestBank = 0.62f;

        /// <summary>Where it is in its stride, 0..1.</summary>
        public float Step;

        /// <summary>How far the legs swing: 0 standing, 1 walking.</summary>
        public float Stride;

        /// <summary>The lean about its long axis, radians.</summary>
        public float Bank;

        /// <summary>The nose up (+) or down, radians.</summary>
        public float Pitch;

        /// <summary>Wings held still in a glide, or a hopper's legs stretched: 0..1.</summary>
        public float Held;

        /// <summary>The body's height against its rest: under 1 squashed, over 1 stretched. Its width goes the other way.</summary>
        public float Tall;

        private float _heading;
        private bool _known;

        /// <summary>One frame of a walker.</summary>
        /// <param name="walked">The ground covered, in blocks.</param>
        /// <param name="length">The body's length in blocks.</param>
        public void Walk(float dt, float walked, float length)
        {
            Tall = 1f;
            if (dt <= 0f)
            {
                return; // the world is held: so is the leg
            }

            float strides = Math.Min(walked / Math.Max(length * StrideLength, 1e-4f), FastestStep * dt);
            Step = Wrap(Step + strides);
            bool walks = walked > 0.02f * length * dt;
            Stride = Toward(Stride, walks ? 1f : 0f, dt * (walks ? 9f : 5f));
        }

        /// <summary>One frame of a flier or a swimmer.</summary>
        /// <param name="heading">Where it goes, radians.</param>
        /// <param name="climb">Blocks a second upward.</param>
        /// <param name="time">Its own clock in seconds, for when it glides.</param>
        /// <param name="glides">Whether its kind holds its wings at all.</param>
        public void Fly(float dt, float heading, float climb, float time, bool glides)
        {
            Tall = 1f;
            if (dt <= 0f)
            {
                return;
            }

            float turn = _known ? Turn(_heading, heading) / dt : 0f;
            _heading = heading;
            _known = true;
            // A wall turns it about in one frame: that is no curve to lean into.
            float lean = Math.Abs(turn) > 9f ? 0f : Clamp(turn * 0.30f, -SteepestBank, SteepestBank);
            Bank = Toward(Bank, lean, dt * 2.6f);
            Pitch = Toward(Pitch, Clamp(climb * 0.35f, -0.4f, 0.4f), dt * 1.6f);
            Held = Toward(Held, glides && Glides(time) ? 1f : 0f, dt * 5f);
        }

        /// <summary>One frame of a hopper. <paramref name="rise"/> = blocks a second upward, <paramref name="sitting"/> = seconds since it
        /// came down.</summary>
        public void Hop(float dt, bool airborne, float rise, float sitting)
        {
            if (dt <= 0f)
            {
                return;
            }

            float want = airborne ? 1f + Clamp(rise * 0.05f, -0.06f, 0.16f) : 1f - (0.26f * Math.Max(0f, 1f - (sitting * 6f)));
            Tall = Tall <= 0f ? 1f : Toward(Tall, want, dt * 3.2f);
            Held = Toward(Held, airborne ? 1f : 0f, dt * (airborne ? 11f : 6f));
            Pitch = Toward(Pitch, airborne ? Clamp(rise * 0.12f, -0.45f, 0.5f) : 0f, dt * 5f);
        }

        /// <summary>Whether a flier holds its wings at this moment of its clock: a second or so, every few seconds.</summary>
        public static bool Glides(float time)
            => Math.Sin(time * 0.9f) + (0.6f * Math.Sin((time * 0.37f) + 1.3f)) > 1.02f;

        /// <summary>All of it in one number for the shader. <paramref name="light"/> = its lamp, 1 = as its kind is lit (0..2).</summary>
        public readonly uint Pack(float light)
            => Bits(Wrap(Step), 1023f, 1023u)
               | (Bits(Stride, 63f, 63u) << 10)
               | (Bits(Held, 255f, 255u) << 16)
               | (Bits(light, 127f, 255u) << 24);

        /// <summary>The number of a critter at rest with its lamp on.</summary>
        public static uint Rest => 127u << 24;

        private static uint Bits(float value, float scale, uint most)
            => Math.Min((uint)(Math.Max(value, 0f) * scale), most);

        private static float Wrap(float v) => v - (float)Math.Floor(v);

        private static float Clamp(float v, float low, float high) => Math.Max(low, Math.Min(high, v));

        private static float Toward(float from, float to, float most)
            => Math.Abs(to - from) <= most ? to : from + (Math.Sign(to - from) * most);

        // The short way round from one heading to the next.
        private static float Turn(float from, float to)
        {
            const float full = (float)(Math.PI * 2.0);
            float d = (to - from) % full;
            return d > full / 2f ? d - full : d < -full / 2f ? d + full : d;
        }
    }

    /// <summary>
    /// The rhythm and the air of the micro-fauna's lights: the firefly, the glow-worm, the wisp, the drifting spore, the ember mite and
    /// the glow plankton, and the honey orb beside them. Each has a small lamp in its body and a soft ball of lit air round it.
    /// </summary>
    public static class CritterLamp
    {
        /// <summary>One kind's lamp: how wide its light stands in the air (blocks), how strong, how strong the point in its middle, and
        /// where on the body it sits (body lengths above and ahead of the middle).</summary>
        public readonly struct Lamp
        {
            public Lamp(float radius, float strength, float heart, float above = 0f, float ahead = 0f)
            {
                Radius = radius;
                Strength = strength;
                Heart = heart;
                Above = above;
                Ahead = ahead;
            }

            public float Radius { get; }

            public float Strength { get; }

            public float Heart { get; }

            public float Above { get; }

            public float Ahead { get; }

            public bool Lit => Radius > 0f;
        }

        /// <summary>The lamp of a kind; none for a kind that is no light.</summary>
        public static Lamp Of(string kind) => kind switch
        {
            "firefly" => new Lamp(0.30f, 0.16f, 0.30f, -0.08f, -0.25f),
            "wisp" => new Lamp(0.40f, 0.19f, 0.16f),
            "honeyorb" => new Lamp(0.32f, 0.12f, 0.10f),
            "glowworm" => new Lamp(0.30f, 0.14f, 0.14f, -0.30f),
            "sporedrifter" => new Lamp(0.28f, 0.14f, 0.22f, -0.22f),
            // It sits on the ground, which would cut the lower half off its light: the ball hangs over its back.
            "embermite" => new Lamp(0.18f, 0.16f, 0f, 0.45f),
            "glowplankton" => new Lamp(0.22f, 0.15f, 0.22f),
            _ => default,
        };

        /// <summary>How bright a lamp is at this moment (1 = as its kind is lit, never above 1.4). <paramref name="time"/> is the critter's own
        /// clock, so no two blink together; <paramref name="steady"/> = the player wants no flashes.</summary>
        public static float Level(string kind, float time, bool steady)
        {
            if (steady)
            {
                return 1f;
            }

            switch (kind)
            {
                case "firefly":
                    return Flash(time % 2.9f);
                case "embermite":
                    return 0.95f + (0.22f * Wave(time, 2.3f)) + (0.14f * Wave(time, 5.9f));
                case "glowplankton":
                    return 0.92f + (0.30f * Wave(time, 1.9f) * Wave(time, 0.7f));
                case "wisp":
                    return 1f + (0.17f * Wave(time, 1.15f));
                default:
                    return 1f + (0.14f * Wave(time, 1.4f));
            }
        }

        /// <summary>The colour of the lit air round a lamp of this tint (sRGB-authored): deep, so that what lies behind it keeps its
        /// own colours (<c>GlowHalos</c> does the same for plants and crystals). <paramref name="day"/> = 0 at night .. 1 by day.</summary>
        public static (float R, float G, float B) Air(float r, float g, float b, float day)
        {
            float top = Math.Max(Math.Max(r, g), Math.Max(b, 1e-3f));
            double deep = 1.8 + (0.4 * day);
            float bright = 1.7f - (0.1f * day);
            float Channel(float c) => bright * (float)Math.Pow(Math.Max(c, 0f) / top, deep);
            return (Channel(r), Channel(g), Channel(b));
        }

        /// <summary>What an eye at a distance (blocks) sees of a lamp's air. Right before the eye it would be a veil, so it is gone there;
        /// close by it is a breath that leaves the body to be looked at; from afar the body is a pixel or two, and a stronger ball with a
        /// brighter point in it stands for it.</summary>
        public static (float Strength, float Heart) From(float distance, float strength, float heart)
        {
            float near = Clamp01((distance - 0.5f) / 1.5f), far = Clamp01((distance - 4f) / 12f);
            return (strength * near * (1f + (1.6f * far)), heart * near * (1f + (1.9f * far)));
        }

        private static float Clamp01(float v) => Math.Max(0f, Math.Min(1f, v));

        /// <summary>How much of the lit air is left by day: a trace in the sun, all of it at night.</summary>
        public static float InDaylight(float day) => 1f - (0.75f * Clamp01(day));

        // Up in a quarter of a second, a slow fade, then a dark rest.
        private static float Flash(float at)
        {
            float up = Math.Min(1f, at / 0.28f), down = (float)Math.Exp(-Math.Max(0f, at - 0.42f) * 2.3f);
            return 0.14f + (1.26f * up * up * (3f - (2f * up)) * down);
        }

        private static float Wave(float time, float speed) => (float)Math.Sin(time * speed);
    }
}
