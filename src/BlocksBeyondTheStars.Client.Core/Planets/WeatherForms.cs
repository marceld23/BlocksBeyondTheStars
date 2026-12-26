// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The forms of the weather's small particles (snow, hail, ash, spores, sand, ice splinters), drawn by rules into one sheet of
    /// 4 × 4 cells that the client uploads once; <c>WeatherBit.shader</c> shows one cell per particle. Light and dark only: the
    /// colour always comes from the weather or the world, so a form fits every palette.
    /// <list type="bullet">
    /// <item>R, G = the slope of the surface (0.5 = level), so that the sun finds a facet or a ridge;</item>
    /// <item>B = the pattern: 0.5 keeps the weather's colour, less darkens it, more lightens it;</item>
    /// <item>A = the cover.</item>
    /// </list>
    /// Every cell is empty at its border, so no mip step mixes two forms. Unity-free and deterministic.
    /// </summary>
    public static class WeatherForms
    {
        public const int CellSize = 128;
        public const int Columns = 4;
        public const int CellCount = Columns * Columns;
        public const int AtlasSize = CellSize * Columns;

        /// <summary>First cell of four snowflakes.</summary>
        public const int Snow = 0;

        /// <summary>First cell of four hail grains.</summary>
        public const int Hail = 4;

        /// <summary>First cell of four crumbs of ash.</summary>
        public const int Ash = 8;

        /// <summary>First cell of two spores.</summary>
        public const int Spore = 12;

        /// <summary>A grain of sand.</summary>
        public const int Sand = 14;

        /// <summary>A splinter of ice (the spindrift of a frozen world).</summary>
        public const int Ice = 15;

        /// <summary>Nothing is drawn beyond this distance from the middle of a cell (1 = its edge).</summary>
        public const float Reach = 0.94f;

        private const float Soft = 0.035f; // the width of a drawn edge, about two texels
        private const float Tau = 6.2831853f;

        private static readonly Facets[] HailFacets = { new Facets(3, 6), new Facets(11, 7), new Facets(23, 6), new Facets(37, 8) };
        private static readonly Facets SandFacets = new Facets(53, 5);
        private static readonly Facets IceFacets = new Facets(71, 5);

        /// <summary>One point of a form: how much it covers, how high it stands (for its slope) and its light or dark.</summary>
        public readonly struct Point
        {
            public Point(float cover, float height, float shade)
            {
                Cover = cover;
                Height = height;
                Shade = shade;
            }

            public float Cover { get; }

            public float Height { get; }

            public float Shade { get; }
        }

        /// <summary>The whole sheet as RGBA32 bytes, rows bottom-up (Unity's texture data order). Takes some tens of
        /// milliseconds: call it off the main thread.</summary>
        public static byte[] BuildAtlas()
        {
            var px = new byte[AtlasSize * AtlasSize * 4];
            var cell = new Point[CellSize * CellSize];
            for (int c = 0; c < CellCount; c++)
            {
                for (int y = 0; y < CellSize; y++)
                {
                    for (int x = 0; x < CellSize; x++)
                    {
                        cell[(y * CellSize) + x] = Sample(c, At(x), At(y));
                    }
                }

                WriteCell(px, cell, (c % Columns) * CellSize, (c / Columns) * CellSize);
            }

            return px;
        }

        /// <summary>The form in <paramref name="cell"/> at (<paramref name="x"/>, <paramref name="y"/>), both −1..1.</summary>
        public static Point Sample(int cell, float x, float y)
        {
            float r = MathF.Sqrt((x * x) + (y * y));
            if (r >= Reach)
            {
                return new Point(0f, 0f, 0.5f);
            }

            return cell switch
            {
                < Hail => Flake(cell - Snow, x, y, r),
                < Ash => Stone(HailFacets[cell - Hail], x, y, r),
                < Spore => Cinder(cell - Ash, x, y, r),
                < Sand => Seed(cell - Spore, x, y, r),
                Sand => Pebble(x, y),
                _ => Splinter(x, y),
            };
        }

        private static float At(int texel) => ((texel + 0.5f) / CellSize * 2f) - 1f;

        /// <summary>Cover and pattern as they are, the slope from the heights of the neighbours.</summary>
        private static void WriteCell(byte[] px, Point[] cell, int x0, int y0)
        {
            const float Run = 4f / CellSize; // two texels in cell units
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    float H(int hx, int hy) => cell[(Math.Clamp(hy, 0, CellSize - 1) * CellSize) + Math.Clamp(hx, 0, CellSize - 1)].Height;
                    float sx = (H(x - 1, y) - H(x + 1, y)) / Run, sy = (H(x, y - 1) - H(x, y + 1)) / Run;
                    float n = 1f / MathF.Sqrt((sx * sx) + (sy * sy) + 1f);
                    Point p = cell[(y * CellSize) + x];
                    int i = (((y0 + y) * AtlasSize) + x0 + x) * 4;
                    px[i] = ToByte((sx * n * 0.5f) + 0.5f);
                    px[i + 1] = ToByte((sy * n * 0.5f) + 0.5f);
                    px[i + 2] = ToByte(p.Shade);
                    px[i + 3] = ToByte(p.Cover);
                }
            }
        }

        /// <summary>A snowflake: three six-armed stars, one with side arms, one grown from a plate, one with knobs, and a clump
        /// of small ones. A faint veil lies between the arms, or a flake would fall apart into lines a few metres away.</summary>
        private static Point Flake(int kind, float x, float y, float r)
        {
            if (kind == 2)
            {
                return Clump(x, y, r);
            }

            float depth = kind == 0 ? BranchedStar(x, y) : kind == 1 ? PlateStar(x, y) : KnobStar(x, y);
            return Frosted(depth, 0.40f * Fade(r, 0.90f));
        }

        /// <summary>Turns "how deep inside the form" (in cell units, negative outside) into a frosted point: a bright ridge, a
        /// slightly darker rim, the veil around it.</summary>
        private static Point Frosted(float depth, float veil)
        {
            float cover = Step(-Soft * 0.5f, Soft * 0.5f, depth);
            float ridge = Clamp01(depth / 0.075f);
            float shade = Lerp(0.44f, 0.36f + (0.30f * ridge), cover);
            return new Point(MathF.Max(cover * (0.80f + (0.20f * ridge)), veil), ridge * 0.06f, shade);
        }

        private static float BranchedStar(float x, float y)
        {
            Fold(x, y, out float along, out float beside);
            float depth = Bar(along, beside, 0f, 0f, 0.84f, 0f, 0.060f);
            depth = MathF.Max(depth, Bar(along, beside, 0.32f, 0f, 0.47f, 0.25f, 0.050f));
            depth = MathF.Max(depth, Bar(along, beside, 0.56f, 0f, 0.68f, 0.20f, 0.044f));
            return MathF.Max(depth, 0.17f - along); // the hexagon in the middle: its flat sides face the arms
        }

        private static float PlateStar(float x, float y)
        {
            Fold(x, y, out float along, out float beside);
            float plate = 0.46f - along;
            if (plate > 0f)
            {
                // Pressed into the plate: a smaller hexagon and the six lines out to its corners.
                float line = MathF.Min(MathF.Abs(along - 0.27f), ((along * 0.577f) - beside) * 0.866f);
                plate = MathF.Min(plate, 0.018f + line);
            }

            float depth = MathF.Max(plate, Bar(along, beside, 0f, 0f, 0.84f, 0f, 0.064f));
            return MathF.Max(depth, Bar(along, beside, 0.60f, 0f, 0.70f, 0.17f, 0.046f));
        }

        private static float KnobStar(float x, float y)
        {
            Fold(x, y, out float along, out float beside);
            float depth = Bar(along, beside, 0f, 0f, 0.70f, 0f, 0.062f);
            float dx = along - 0.70f;
            depth = MathF.Max(depth, 0.125f - MathF.Sqrt((dx * dx) + (beside * beside)));
            depth = MathF.Max(depth, Bar(along, beside, 0.36f, 0f, 0.46f, 0.17f, 0.050f));
            return MathF.Max(depth, 0.15f - along);
        }

        private static Point Clump(float x, float y, float r)
        {
            float depth = -1f;
            for (int k = 0; k < 4; k++)
            {
                float a = 0.7f + (k * Tau / 3f), off = k == 3 ? 0f : 0.36f, size = 0.50f - (0.05f * k);
                float dx = (x - (MathF.Cos(a) * off)) / size, dy = (y - (MathF.Sin(a) * off)) / size;
                Fold((dx * MathF.Cos(0.5f * k)) - (dy * MathF.Sin(0.5f * k)), (dx * MathF.Sin(0.5f * k)) + (dy * MathF.Cos(0.5f * k)), out float along, out float beside);
                float star = MathF.Max(Bar(along, beside, 0f, 0f, 0.74f, 0f, 0.125f), 0.38f - along);
                depth = MathF.Max(depth, star * size);
            }

            return Frosted(depth, 0.50f * Fade(r, 0.90f));
        }

        /// <summary>A hail grain: cut facets, each a little lighter or darker, with a milky heart and bright edges.</summary>
        private static Point Stone(Facets f, float x, float y, float r)
        {
            f.At(x * 1.32f, y * 1.32f, out float height, out float edge, out float tone);
            float cover = Step(0f, 0.10f, height);
            float bright = 1f - Clamp01(edge / 0.045f);
            float heart = Clamp01(1f - (r / 0.42f));
            return new Point(cover * (0.78f + (0.22f * MathF.Max(bright, heart))), height, 0.45f + (0.16f * tone) + (0.20f * bright) + (0.14f * heart));
        }

        /// <summary>An ash flake: a few blunt crumbs of char, one large, the others broken off beside it, each a flat crooked piece with
        /// straight edges that catches the light its own way. Here and there an edge still smoulders: light in the pattern.</summary>
        private static Point Cinder(int kind, float x, float y, float r)
        {
            int seed = 91 + (kind * 7), pieces = 3 + (kind & 1), which = 0;
            float depth = -1f, start = Tau * Hash(seed, 0, 1);
            for (int k = 0; k < pieces; k++)
            {
                float a = start + (k * (2.0f + (0.5f * Hash(seed, k, 2)))), off = k == 0 ? 0.16f : 0.46f + (0.05f * k);
                float piece = Piece(seed + (k * 13), k == 0 ? 1f : 0.62f - (0.12f * k), x - (MathF.Cos(a) * off), y - (MathF.Sin(a) * off));
                if (piece > depth)
                {
                    depth = piece;
                    which = k;
                }
            }

            depth = MathF.Min(depth, 0.88f - r) + (0.07f * (Noise(x * 9f, y * 9f, seed) - 0.5f)) + (0.05f * (Noise(x * 19f, y * 19f, seed + 3f) - 0.5f));

            float cover = Step(-Soft * 0.5f, Soft * 0.5f, depth);
            float rim = (1f - Clamp01(depth / 0.08f)) * Step(0.50f, 0.68f, Noise(x * 2.6f, y * 2.6f, seed + 9f));
            float pores = Noise(x * 11f, y * 11f, seed + 21f), lean = Tau * Hash(seed, which, 5);
            float height = (0.55f * ((x * MathF.Cos(lean)) + (y * MathF.Sin(lean)))) + (0.03f * pores);
            float tone = (0.12f * Hash(seed, which, 6)) + (0.14f * pores);
            return new Point(cover * 0.96f, height, MathF.Max(tone, rim));
        }

        /// <summary>How deep a point lies in one crumb of char around the origin: a crooked four-sided piece, <paramref name="size"/> large.</summary>
        private static float Piece(int seed, float size, float x, float y)
        {
            float depth = 1f, first = Tau * Hash(seed, 7, 3);
            for (int i = 0; i < 4; i++)
            {
                float turn = first + ((i + (0.5f * Hash(seed, i, 3))) / 4f * Tau), reach = size * (0.30f + (0.20f * Hash(seed, i, 4)));
                depth = MathF.Min(depth, reach - (x * MathF.Cos(turn)) - (y * MathF.Sin(turn)));
            }

            return depth;
        }

        /// <summary>A spore: a small ball with a bumpy skin, a fringe of short uneven hairs and a soft haze around it.</summary>
        private static Point Seed(int kind, float x, float y, float r)
        {
            int hairs = kind == 0 ? 29 : 23;
            float ball = kind == 0 ? 0.44f : 0.50f, step = Tau / hairs;
            float a = MathF.Atan2(y, x), which = MathF.Round(a / step);
            float tip = ball + 0.07f + (0.13f * Hash(((int)which + hairs) % hairs, kind, 3));
            float hair = 0.014f - MathF.Abs(r * MathF.Sin(a - (which * step)));
            float fringe = r < tip ? Step(-0.02f, 0.01f, hair) * MathF.Min(1f, (tip - r) / 0.07f) * 0.55f : 0f;
            float haze = 0.75f * Fade(r, 0.92f);
            if (r >= ball + Soft)
            {
                return new Point(Clamp01(MathF.Max(fringe, haze)), 0f, 0.60f);
            }

            float dome = MathF.Sqrt(MathF.Max(0f, 1f - (r * r / (ball * ball))));
            float bump = (Noise(x * 9f, y * 9f, 131f + kind) - 0.5f) * 2f;
            float solid = Step(-Soft * 0.5f, Soft * 0.5f, ball - r);
            return new Point(MathF.Max(solid, MathF.Max(fringe, haze)), (dome * ball * 0.8f) + (0.020f * bump * dome), 0.30f + (0.28f * dome) + (0.17f * bump * dome));
        }

        /// <summary>A grain of sand: a small broken stone.</summary>
        private static Point Pebble(float x, float y)
        {
            SandFacets.At(x * 1.16f, y * 1.40f, out float height, out float edge, out float tone);
            float bright = 1f - Clamp01(edge / 0.05f);
            return new Point(Step(0f, 0.08f, height), height, 0.42f + (0.24f * tone) + (0.12f * bright));
        }

        /// <summary>A splinter of ice: a long cut sliver.</summary>
        private static Point Splinter(float x, float y)
        {
            IceFacets.At(x * 1.12f, y * 2.9f, out float height, out float edge, out float tone);
            float bright = 1f - Clamp01(edge / 0.07f);
            return new Point(Step(0f, 0.12f, height) * (0.72f + (0.28f * bright)), height * 0.4f, 0.46f + (0.12f * tone) + (0.26f * bright));
        }

        /// <summary>Folds a point into one of six equal arms: along the arm and beside it.</summary>
        private static void Fold(float x, float y, out float along, out float beside)
        {
            const float Arm = Tau / 6f;
            float a = MathF.Atan2(y, x), r = MathF.Sqrt((x * x) + (y * y));
            float turn = a - (MathF.Round(a / Arm) * Arm);
            along = r * MathF.Cos(turn);
            beside = MathF.Abs(r * MathF.Sin(turn));
        }

        /// <summary>How deep a point lies inside a bar with round ends from (ax, ay) to (bx, by), <paramref name="half"/> wide
        /// to each side.</summary>
        private static float Bar(float x, float y, float ax, float ay, float bx, float by, float half)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Clamp01((((x - ax) * dx) + ((y - ay) * dy)) / ((dx * dx) + (dy * dy)));
            float ex = x - ax - (dx * t), ey = y - ay - (dy * t);
            return half - MathF.Sqrt((ex * ex) + (ey * ey));
        }

        /// <summary>The planes of one cut stone: a ring of steep ones, a ring of flatter ones and a top.</summary>
        private sealed class Facets
        {
            private readonly float[] _nx, _ny, _nz, _d, _tone;

            public Facets(int seed, int sides)
            {
                int n = sides + 5;
                _nx = new float[n];
                _ny = new float[n];
                _nz = new float[n];
                _d = new float[n];
                _tone = new float[n];
                for (int i = 0; i < n; i++)
                {
                    bool steep = i < sides, top = i == n - 1;
                    float turn = steep ? (i + (0.55f * Hash(seed, i, 1))) / sides * Tau : (i + (0.6f * Hash(seed, i, 2))) / 4f * Tau;
                    float lean = steep ? 1.30f : top ? 0.10f : 0.62f + (0.22f * Hash(seed, i, 3));
                    _nx[i] = MathF.Sin(lean) * MathF.Cos(turn);
                    _ny[i] = MathF.Sin(lean) * MathF.Sin(turn);
                    _nz[i] = MathF.Cos(lean);
                    _d[i] = steep ? 0.62f + (0.10f * Hash(seed, i, 4)) : top ? 0.47f : 0.55f + (0.06f * Hash(seed, i, 5));
                    _tone[i] = (Hash(seed, i, 6) * 2f) - 1f;
                }
            }

            /// <summary>The height of the stone over a point (0 or less = beside it), how far the next facet's plane is above
            /// it (0 = on an edge) and the tone −1..1 of the facet that is on top.</summary>
            public void At(float x, float y, out float height, out float edge, out float tone)
            {
                float low = float.MaxValue, next = float.MaxValue;
                int which = 0;
                for (int i = 0; i < _d.Length; i++)
                {
                    float z = (_d[i] - (_nx[i] * x) - (_ny[i] * y)) / _nz[i];
                    if (z < low)
                    {
                        next = low;
                        low = z;
                        which = i;
                    }
                    else if (z < next)
                    {
                        next = z;
                    }
                }

                height = MathF.Max(0f, low);
                edge = next - low;
                tone = _tone[which];
            }
        }

        private static float Noise(float x, float y, float seed)
        {
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y), s = (int)(seed * 10f);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - (2f * fx));
            fy = fy * fy * (3f - (2f * fy));
            return Lerp(Lerp(Hash(xi, yi, s), Hash(xi + 1, yi, s), fx), Lerp(Hash(xi, yi + 1, s), Hash(xi + 1, yi + 1, s), fx), fy);
        }

        private static float Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = ((uint)a * 374761393u) ^ ((uint)b * 668265263u) ^ ((uint)c * 2246822519u);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2654435761u;
                return ((h ^ (h >> 15)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>1 in the middle, running out without an edge at <paramref name="end"/>.</summary>
        private static float Fade(float r, float end)
        {
            float t = Clamp01(1f - (r / end));
            return t * t;
        }

        private static float Step(float from, float to, float v)
        {
            float t = Clamp01((v - from) / (to - from));
            return t * t * (3f - (2f * t));
        }

        private static byte ToByte(float v) => (byte)((Clamp01(v) * 255f) + 0.5f);

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
