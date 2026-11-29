// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The burst shapes of a firework (#4105).</summary>
    public enum FireworkPattern
    {
        /// <summary>An even sphere of stars.</summary>
        Peony,

        /// <summary>A sphere whose stars draw long light trails.</summary>
        Chrysanthemum,

        /// <summary>A flat ring, tilted at random.</summary>
        Ring,

        /// <summary>Slow golden stars with long lives that drift down like the branches of a willow.</summary>
        Willow,

        /// <summary>A sphere that ends in a second stage of white glitter that crackles.</summary>
        Crackle,

        /// <summary>Two shells at once: a slow inner one in the second colour, a fast outer one in the first.</summary>
        TwoTone,
    }

    /// <summary>One firework colour, sRGB 0..1.</summary>
    public readonly struct FireworkColour : IEquatable<FireworkColour>
    {
        public FireworkColour(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public float R { get; }

        public float G { get; }

        public float B { get; }

        /// <summary>From a <c>0xRRGGBB</c> value.</summary>
        public static FireworkColour Rgb(int rgb)
            => new(((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f);

        public bool Equals(FireworkColour other) => R == other.R && G == other.G && B == other.B;

        public override bool Equals(object? obj) => obj is FireworkColour other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(R, G, B);

        public static bool operator ==(FireworkColour a, FireworkColour b) => a.Equals(b);

        public static bool operator !=(FireworkColour a, FireworkColour b) => !a.Equals(b);
    }

    /// <summary>
    /// The look of one firework (#4105), rolled from the server's seed (<c>ActionFx.Seed</c>) — so every client that draws
    /// the same rocket draws the same pattern, the same colours and the same stars. Pure and Unity-free: the client's
    /// <c>FxFirework</c> turns it into particles.
    /// <list type="bullet">
    /// <item><b>Colours</b> are 1–3 distinct picks from a curated palette of vivid hues (<see cref="Palette"/>) — never a
    /// fully random RGB, which reads muddy. The willow burns gold, the crackle's glitter is silver.</item>
    /// <item><b>Stars</b>: <see cref="BaseStars"/> at full density; the client scales them by its preset
    /// (<see cref="StarsAt"/>: High ≈ 170, Potato ≈ 60).</item>
    /// <item><b>Directions</b> are an even golden-angle sphere (or a ring) turned by the seed, with a little seeded jitter.</item>
    /// </list>
    /// </summary>
    public sealed class FireworkShow
    {
        /// <summary>The vivid hues a burst picks from: red, orange, gold, lime, green, teal, cyan, blue, violet, magenta,
        /// pink and a warm white.</summary>
        public static readonly IReadOnlyList<FireworkColour> Palette = new[]
        {
            FireworkColour.Rgb(0xff3344), FireworkColour.Rgb(0xff8a1f), FireworkColour.Rgb(0xffd040),
            FireworkColour.Rgb(0xa6ff3a), FireworkColour.Rgb(0x2dff6e), FireworkColour.Rgb(0x2ef2d0),
            FireworkColour.Rgb(0x3ad7ff), FireworkColour.Rgb(0x4a7dff), FireworkColour.Rgb(0x9b5cff),
            FireworkColour.Rgb(0xff3ad7), FireworkColour.Rgb(0xff7ab4), FireworkColour.Rgb(0xfff2dc),
        };

        /// <summary>The willow's burning gold.</summary>
        public static readonly FireworkColour Gold = FireworkColour.Rgb(0xffc35a);

        /// <summary>The crackle's glitter.</summary>
        public static readonly FireworkColour Silver = FireworkColour.Rgb(0xe8eefa);

        /// <summary>The fewest stars a burst ever has, whatever the density.</summary>
        public const int MinStars = 14;

        private const float GoldenAngle = 2.39996323f;

        private readonly FireworkColour[] _colours;
        private readonly float _spin;
        private readonly float _ringTilt;
        private readonly float _ringHeading;
        private readonly uint _starSeed;

        private FireworkShow(int seed)
        {
            Seed = seed;
            var rng = new FireworkRng(seed);
            Pattern = (FireworkPattern)(rng.Next() % 6u);
            _colours = PickColours(ref rng, Pattern);
            _spin = rng.NextFloat() * (float)(Math.PI * 2.0);
            _ringTilt = 0.35f + (rng.NextFloat() * 0.9f); // 20°–72° off the vertical: never edge-on to everyone below
            _ringHeading = rng.NextFloat() * (float)(Math.PI * 2.0);
            _starSeed = rng.Next();
            (BaseStars, Speed, StarLife) = Pattern switch
            {
                FireworkPattern.Peony => (170, 17f, 1.7f),
                FireworkPattern.Chrysanthemum => (150, 18f, 2.1f),
                FireworkPattern.Ring => (100, 16f, 1.7f),
                FireworkPattern.Willow => (120, 12f, 3.2f),
                FireworkPattern.Crackle => (140, 16f, 1.6f),
                _ => (180, 18f, 1.8f),
            };
        }

        /// <summary>The server's roll this show came from.</summary>
        public int Seed { get; }

        public FireworkPattern Pattern { get; }

        /// <summary>The burst's 1–3 colours (the first is the main one).</summary>
        public IReadOnlyList<FireworkColour> Colours => _colours;

        /// <summary>Stars at full density (the desktop High preset).</summary>
        public int BaseStars { get; }

        /// <summary>The stars' speed when the shell breaks, in blocks per second (the drag slows them within a second).</summary>
        public float Speed { get; }

        /// <summary>How long a star burns, in seconds.</summary>
        public float StarLife { get; }

        /// <summary>Whether the stars want light trails (where the preset draws trails at all).</summary>
        public bool Trails => Pattern is FireworkPattern.Chrysanthemum or FireworkPattern.Willow;

        /// <summary>Whether the burst ends in the crackling glitter stage.</summary>
        public bool Glitter => Pattern == FireworkPattern.Crackle;

        /// <summary>The show for a seed (the same seed, the same show).</summary>
        public static FireworkShow For(int seed) => new(seed);

        /// <summary>The stars to draw at a particle <paramref name="density"/> (the client's preset × Reduced effects).</summary>
        public int StarsAt(float density)
            => Math.Max(MinStars, (int)Math.Round(BaseStars * Math.Max(0f, Math.Min(1f, density))));

        /// <summary>Whether star <paramref name="index"/> of <paramref name="count"/> belongs to the slow inner shell (two-tone
        /// only: the first third).</summary>
        public bool InnerShell(int index, int count) => Pattern == FireworkPattern.TwoTone && index < count / 3;

        /// <summary>The speed of star <paramref name="index"/>: the show's speed, the inner shell at half, ±8 % seeded.</summary>
        public float StarSpeed(int index, int count)
        {
            float jitter = 0.92f + (Hash01(index, 3) * 0.16f);
            return Speed * jitter * (InnerShell(index, count) ? 0.5f : 1f);
        }

        /// <summary>The colour of star <paramref name="index"/>: two-tone gives the inner shell the second colour; a
        /// multi-colour burst deals its colours out in turn; a crackle's stars burn its one colour.</summary>
        public FireworkColour StarColour(int index, int count)
        {
            if (Pattern == FireworkPattern.TwoTone)
            {
                return InnerShell(index, count) ? _colours[1 % _colours.Length] : _colours[0];
            }

            return _colours[index % _colours.Length];
        }

        /// <summary>The unit direction star <paramref name="index"/> of <paramref name="count"/> flies off in.</summary>
        public (float X, float Y, float Z) StarDirection(int index, int count)
        {
            count = Math.Max(1, count);
            if (Pattern == FireworkPattern.Ring)
            {
                return RingDirection(index, count);
            }

            // An even sphere: golden-angle spiral (two-tone: each shell its own spiral), turned by the seed, jittered.
            int n = count, i = index;
            if (Pattern == FireworkPattern.TwoTone)
            {
                int inner = count / 3;
                (n, i) = InnerShell(index, count) ? (Math.Max(1, inner), index) : (Math.Max(1, count - inner), index - inner);
            }

            float y = 1f - (2f * (i + 0.5f) / n);
            float r = (float)Math.Sqrt(Math.Max(0f, 1f - (y * y)));
            float phi = (i * GoldenAngle) + _spin;
            float x = (float)Math.Cos(phi) * r, z = (float)Math.Sin(phi) * r;
            x += (Hash01(index, 1) - 0.5f) * 0.12f;
            y += (Hash01(index, 2) - 0.5f) * 0.12f;
            z += (Hash01(index, 4) - 0.5f) * 0.12f;
            return Normalised(x, y, z);
        }

        private (float X, float Y, float Z) RingDirection(int index, int count)
        {
            float a = ((float)(Math.PI * 2.0) * index / count) + ((Hash01(index, 5) - 0.5f) * 0.05f);
            // A ring in the XZ plane, tipped by _ringTilt about the X axis, then turned to _ringHeading about Y.
            float x = (float)Math.Cos(a), z0 = (float)Math.Sin(a);
            float y = z0 * (float)Math.Sin(_ringTilt), z = z0 * (float)Math.Cos(_ringTilt);
            float ch = (float)Math.Cos(_ringHeading), sh = (float)Math.Sin(_ringHeading);
            return Normalised((x * ch) - (z * sh), y, (x * sh) + (z * ch));
        }

        private static (float X, float Y, float Z) Normalised(float x, float y, float z)
        {
            float len = (float)Math.Sqrt((x * x) + (y * y) + (z * z));
            return len < 1e-5f ? (0f, 1f, 0f) : (x / len, y / len, z / len);
        }

        /// <summary>A seeded 0..1 per star and channel — the same on every client.</summary>
        private float Hash01(int index, int channel)
        {
            uint h = _starSeed ^ ((uint)index * 0x9E3779B1u) ^ ((uint)channel * 0x85EBCA77u);
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        private static FireworkColour[] PickColours(ref FireworkRng rng, FireworkPattern pattern)
        {
            if (pattern == FireworkPattern.Willow)
            {
                // Gold, now and then with a tint of one hue.
                return rng.NextFloat() < 0.4f ? new[] { Gold, Palette[(int)(rng.Next() % (uint)Palette.Count)] } : new[] { Gold };
            }

            int wanted = pattern == FireworkPattern.TwoTone ? 2 : pattern == FireworkPattern.Crackle ? 1 : 1 + (int)(rng.Next() % 3u);
            var picked = new List<FireworkColour>(wanted);
            while (picked.Count < wanted)
            {
                var c = Palette[(int)(rng.Next() % (uint)Palette.Count)];
                if (!picked.Contains(c))
                {
                    picked.Add(c);
                }
            }

            return picked.ToArray();
        }

        /// <summary>A tiny seeded generator (splitmix-seeded xorshift) — the same numbers on every platform.</summary>
        private struct FireworkRng
        {
            private uint _state;

            public FireworkRng(int seed)
            {
                ulong z = unchecked((ulong)(uint)seed + 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                _state = (uint)z | 1u;
            }

            public uint Next()
            {
                _state ^= _state << 13;
                _state ^= _state >> 17;
                _state ^= _state << 5;
                return _state;
            }

            public float NextFloat() => (Next() & 0xFFFFFF) / (float)0x1000000;
        }
    }
}
