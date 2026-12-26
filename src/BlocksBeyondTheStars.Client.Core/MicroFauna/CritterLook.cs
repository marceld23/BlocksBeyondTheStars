// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The cut of a butterfly's four wings.</summary>
    public enum WingOutline
    {
        Round,
        Swallow,
        Scalloped,
        Pointed,
    }

    /// <summary>What is drawn on them. The order is the shader's (<c>BBTS_SKIN_VEINS</c> = 1 and the three after it).</summary>
    public enum WingPattern
    {
        Veins,
        Eyes,
        Bands,
        Specks,
    }

    /// <summary>One wing: a cut and a drawing.</summary>
    public readonly struct WingDesign : IEquatable<WingDesign>
    {
        public WingDesign(WingOutline outline, WingPattern pattern)
        {
            Outline = outline;
            Pattern = pattern;
        }

        public WingOutline Outline { get; }

        public WingPattern Pattern { get; }

        /// <summary>The design's number, 0..<see cref="CritterWings.Designs"/> - 1.</summary>
        public int Index => ((int)Outline * 4) + (int)Pattern;

        public bool Equals(WingDesign other) => Index == other.Index;

        public override bool Equals(object? obj) => obj is WingDesign other && Equals(other);

        public override int GetHashCode() => Index;
    }

    /// <summary>
    /// Which wings the butterflies and moths of a world wear: every kind has <see cref="PerWorld"/> designs there, always the same
    /// ones on the same world, no two of them of one cut or one drawing. Form only; the colour stays the world's.
    /// </summary>
    public static class CritterWings
    {
        /// <summary>All cuts in all drawings.</summary>
        public const int Designs = 16;

        /// <summary>How many of them one kind wears on one world.</summary>
        public const int PerWorld = 3;

        public static WingDesign Design(int index)
        {
            int i = ((index % Designs) + Designs) % Designs;
            return new WingDesign((WingOutline)(i / 4), (WingPattern)(i % 4));
        }

        /// <summary>The design of one individual. <paramref name="individual"/> is any number of its own.</summary>
        public static WingDesign Pick(string? world, string kind, int individual)
        {
            uint roll = Hash(kind, Hash(world ?? string.Empty, 2166136261u));
            int which = ((individual % PerWorld) + PerWorld) % PerWorld;
            // Steps of 1 or 3 visit all four before they come back: three individuals, three cuts, three drawings.
            int cut = (int)((roll & 3) + ((((roll >> 2) & 1) * 2 + 1) * (uint)which)) & 3;
            int drawing = (int)(((roll >> 4) & 3) + ((((roll >> 6) & 1) * 2 + 1) * (uint)which)) & 3;
            return new WingDesign((WingOutline)cut, (WingPattern)drawing);
        }

        // FNV-1a and a last stir (string.GetHashCode differs from run to run).
        private static uint Hash(string text, uint seed)
        {
            unchecked
            {
                uint h = seed;
                foreach (char c in text)
                {
                    h = (h ^ c) * 16777619u;
                }

                h ^= h >> 15;
                h *= 2246822519u;
                return h ^ (h >> 13);
            }
        }
    }

    /// <summary>The micro-fauna's tints were thinned with white for the pictures it used to be; on a lit body they look like chalk.</summary>
    public static class CritterTones
    {
        /// <summary>The white in a kind's own tint, on the mean.</summary>
        public const float PictureWash = 0.5f;

        /// <summary>The white in the honey insects' colour and in a tint from a world's own fauna palette (Soaniri): next to none, for
        /// that colour is chosen.</summary>
        public const float ChosenWash = 0.12f;

        private const float Share = 0.88f;

        /// <summary>Takes most of the white out again: the same hue, deeper. A strong colour keeps its brightness, a grey gets as dark
        /// as its kind was meant (a fly is black). A light's colour has no white in it (<paramref name="wash"/> = 0) and comes back as
        /// it is.</summary>
        public static (float R, float G, float B) Deepen(float r, float g, float b, float wash)
        {
            wash = Math.Min(wash, Math.Min(r, Math.Min(g, b))); // no channel has more white in it than the lowest one: beyond that the hue would shift
            float cr = Channel(r, wash), cg = Channel(g, wash), cb = Channel(b, wash);
            float before = Math.Max(r, Math.Max(g, b)), top = Math.Max(cr, Math.Max(cg, cb)), low = Math.Min(cr, Math.Min(cg, cb));
            if (top <= 1e-4f)
            {
                return (cr, cg, cb);
            }

            float strong = Math.Min(1f, (top - low) / top * 1.4f);
            float gain = 1f + (((before / top) - 1f) * strong);
            return (cr * gain, cg * gain, cb * gain);
        }

        private static float Channel(float c, float wash)
        {
            float clear = Math.Max(0f, (c - wash) / (1f - Math.Min(wash, 0.9f)));
            return c + ((clear - c) * Share);
        }
    }
}
