// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The coat pattern of a very big animal (a titan, a colossus). A normal animal repeats its 64-texel coat every 0.6 m on
    /// every part (<see cref="TiledCube"/>); on a trunk many metres long that is the same few blotches in rows, and every box
    /// starts them anew. Here the pattern belongs to the body: ONE picture as long as the trunk (<see cref="Reach"/>), drawn
    /// finer and bent so that it does not repeat inside (<see cref="Mask"/>), and laid round the whole animal as if its skin were
    /// unrolled (<see cref="Unroll"/>), so a patch runs on over the seam between two boxes and, nearly, over the edge of the back.
    /// <para>Unity-free; <c>CreatureBuilder.BigCoat.cs</c> gives the finished parts these coordinates.</para>
    /// </summary>
    public static class BigCoat
    {
        /// <summary>What one picture covers, in units of the animal (a titan's trunk is 2.3 or 3.45 long).</summary>
        public const float Reach = 3.5f;

        /// <summary>Where the skin is folded over: half the trunk's width and the height of its back, in units. One pair of numbers
        /// for all boxes, so that the picture does not jump where one is a little wider than the next. A back that is wider, higher
        /// or lower than that is off by the difference at its edges: up to a quarter of a unit on the right one and half a unit,
        /// about one spot, on the left one.</summary>
        public const float HalfWidth = 0.62f, BackLine = 2.2f;

        private const int Src = CoatMasks.Size;
        private const int Times = 2;           // how often the pattern's own tile lies in the picture, along and up
        private const int WarpCells = 32;
        private const float Uneven = 0.34f;    // how much bigger or smaller the marks get from place to place
        private const int HideTimes = 8;      // how often the hide's drawing lies in the picture: once a metre or so on a titan
        private const int GlowTimes = 4;      // and the glow marks, which are to be as big as the body asks for on every tier

        /// <summary>True for a pattern that runs in one direction: it has to go round a leg and across the back.</summary>
        public static bool Directed(CoatPattern pattern) => pattern is CoatPattern.CrossStripes or CoatPattern.TigerStripes or CoatPattern.ScaleBands
            or CoatPattern.Tabby or CoatPattern.Brindle or CoatPattern.Okapi or CoatPattern.Chevrons or CoatPattern.Lengthwise or CoatPattern.Diamondback;

        /// <summary>The part whose orientation a part takes: spots and patches lie the same way everywhere, so that they run on
        /// from the flank into the thigh and the neck — and one picture serves the whole animal.</summary>
        public static CoatPart Lie(CoatPattern pattern, CoatPart part) => Directed(pattern) ? part : CoatPart.Torso;

        /// <summary>How far a mark is pushed aside, in texels of the pattern's tile: a big patch bears much, small spots turn into
        /// streaks, and stripes have to stay stripes.</summary>
        private static float BendOf(CoatPattern pattern) => Directed(pattern) ? 6f
            : pattern is CoatPattern.Patches or CoatPattern.Pinto or CoatPattern.Giraffe or CoatPattern.Marbling ? 16f : 9f;

        /// <summary>
        /// The pattern as a picture of <paramref name="size"/>² values (0 the body's colour, 1 the pattern's, a soft step of about a
        /// texel between), tileable. The pattern's own mask (<see cref="CoatMasks.Draw"/>) lies in it <see cref="Times"/>² times,
        /// each time bent differently and with marks of another size, so no two look alike.
        /// </summary>
        public static float[] Mask(CoatPattern pattern, CoatPart part, uint seed, int size, Func<string, byte[]?>? tiles = null)
        {
            var soft = AsMuchAs(CoatMasks.Draw(pattern, Lie(pattern, part), seed, tiles));
            var (aside, up, more) = (Field(seed ^ 0x51u, 4, size), Field(seed ^ 0xA7u, 4, size), Field(seed ^ 0xC3u, 8, size));
            float bend = BendOf(pattern), step = 0.5f * Src * Times / size; // half a texel of the picture, in the tile's texels
            var mask = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int i = (y * size) + x;
                    float u = ((x + 0.5f) * Src * Times / size) + (bend * aside[i]), v = ((y + 0.5f) * Src * Times / size) + (bend * up[i]);
                    float here = (At(soft, u, v) - 0.5f + (Uneven * more[i])) / (0.36f * step * 2f);
                    mask[i] = Math.Max(0f, Math.Min(1f, 0.5f + (here * 0.5f)));
                }
            }

            return mask;
        }

        /// <summary>The coat as RGBA32 (<see cref="CoatBake.Bake"/> for a picture of 64 to 256 texels a side): the hide
        /// <see cref="HideTimes"/> times along each side under the big pattern, and the small glow mask <paramref name="glow"/>
        /// <see cref="GlowTimes"/> times. Both are averaged down to the picture's texels, so that hair stays hair on a body this big
        /// instead of growing with the pattern, and a thin glowing line gets paler and not lost.</summary>
        public static byte[] Bake(byte[]? hide, (float R, float G, float B) body, (float R, float G, float B) mark, float[]? mask, float[]? glow,
            (float R, float G, float B) shine, int size)
        {
            int cloth = size / HideTimes, lamps = size / GlowTimes; // one lay of each, in texels of the picture
            bool tiled = hide != null && hide.Length == CoatBake.TileBytes;
            var hides = new float[3][];
            for (int c = 0; c < 3; c++)
            {
                int channel = c;
                hides[c] = Shrunk(i => tiled ? hide![(i * 4) + channel] / 255f : 1f, cloth);
            }

            var light = Shrunk(i => glow == null || glow[i] < 0.5f ? 0f : 1f, lamps);
            var made = new byte[size * size * 4];
            for (int i = 0; i < size * size; i++)
            {
                int x = i % size, y = i / size, h = (y % cloth * cloth) + (x % cloth), p = i * 4;
                float hr = hides[0][h], hg = hides[1][h], hb = hides[2][h];
                float m = mask == null ? 0f : mask[i], lit = light[(y % lamps * lamps) + (x % lamps)];
                float shade = 0.8f + (0.2f * CreatureCoat.Luma(hr, hg, hb));
                made[p] = Byte(Mix(Mix(body.R, mark.R, m) * hr, shine.R * shade, lit));
                made[p + 1] = Byte(Mix(Mix(body.G, mark.G, m) * hg, shine.G * shade, lit));
                made[p + 2] = Byte(Mix(Mix(body.B, mark.B, m) * hb, shine.B * shade, lit));
                made[p + 3] = Byte(1f - lit); // what the creature shader reads as "shines"
            }

            return made;
        }

        /// <summary>A 64-texel tile averaged down to <paramref name="edge"/> texels a side.</summary>
        private static float[] Shrunk(Func<int, float> texel, int edge)
        {
            int step = Src / edge;
            var small = new float[edge * edge];
            for (int i = 0; i < Src * Src; i++)
            {
                small[(i / Src / step * edge) + (i % Src / step)] += texel(i) / (step * step);
            }

            return small;
        }

        private static float Mix(float from, float to, float share) => from + ((to - from) * share);

        /// <summary>
        /// Where a point of the animal lies on the unrolled skin (in units; x along the body, y round it): up the right flank, over
        /// the back, down the left one. A chest and a rump go on round the corner from the flank, an underside from the right one's
        /// lower edge. Exact at the edges of a back as high and wide as <see cref="BackLine"/> and <see cref="HalfWidth"/> say.
        /// <paramref name="face"/> is the way the whole FACE of the part looks, not the point: a face is never cut in two.
        /// </summary>
        public static Vector2 Unroll(Vector3 at, Vector3 face)
        {
            float x = Math.Abs(face.X), y = Math.Abs(face.Y), z = Math.Abs(face.Z);
            if (x >= y && x >= z)
            {
                return new Vector2(at.Z, face.X >= 0f ? at.Y : (2f * (BackLine + HalfWidth)) - at.Y);
            }

            if (y >= z)
            {
                return new Vector2(at.Z, face.Y >= 0f ? at.Y + HalfWidth - at.X : at.Y - HalfWidth + at.X);
            }

            return new Vector2(at.Z + ((face.Z >= 0f ? 1f : -1f) * (HalfWidth - at.X)), at.Y);
        }

        /// <summary>
        /// The texture coordinates of a finished part. A face is what hangs together in the mesh (every face of a part has corners
        /// of its own): all its corners are laid by the way it looks as a whole. Only the triangles in <paramref name="triangles"/>
        /// count, the other corners keep what <paramref name="uvs"/> holds.
        /// </summary>
        /// <param name="points">The corners on the animal, in units.</param>
        /// <param name="shift">Where this animal's picture begins (herd mates wear the same coat a little differently).</param>
        public static void Lay(Vector3[] points, IReadOnlyList<int> triangles, Vector2 shift, Vector2[] uvs)
        {
            var root = new int[points.Length];
            for (int i = 0; i < root.Length; i++)
            {
                root[i] = i;
            }

            int Find(int i)
            {
                while (root[i] != i)
                {
                    i = root[i] = root[root[i]];
                }

                return i;
            }

            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                root[Find(triangles[t])] = Find(triangles[t + 1]);
                root[Find(triangles[t + 1])] = Find(triangles[t + 2]);
            }

            var faces = new Vector3[points.Length];
            var used = new bool[points.Length];
            for (int t = 0; t + 2 < triangles.Count; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                faces[Find(a)] += Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                used[a] = used[b] = used[c] = true;
            }

            for (int i = 0; i < points.Length; i++)
            {
                if (used[i])
                {
                    uvs[i] = (Unroll(points[i], faces[Find(i)]) / Reach) + shift;
                }
            }
        }

        /// <summary>A soft, wrapping field of −1..1 (its values stay inside about ±0.8), one value per texel of the picture.</summary>
        private static float[] Field(uint seed, int cells, int size)
        {
            var field = new float[WarpCells * WarpCells];
            for (int i = 0; i < field.Length; i++)
            {
                int x = i % WarpCells * (Src / WarpCells), y = i / WarpCells * (Src / WarpCells);
                field[i] = (((CoatMasks.Noise(x, y, cells, seed) * 0.7f) + (CoatMasks.Noise(x, y, cells * 2, seed ^ 0x1Fu) * 0.3f)) * 2f) - 1f;
            }

            // Stretched first along the rows, then between them: a quarter of the work of reading it four points at a time.
            var rows = new float[WarpCells * size];
            var wide = new float[size * size];
            for (int x = 0; x < size; x++)
            {
                var (l, r, t) = Between(x, size);
                for (int y = 0; y < WarpCells; y++)
                {
                    rows[(y * size) + x] = field[(y * WarpCells) + l] + ((field[(y * WarpCells) + r] - field[(y * WarpCells) + l]) * t);
                }
            }

            for (int y = 0; y < size; y++)
            {
                var (d, u, t) = Between(y, size);
                for (int x = 0; x < size; x++)
                {
                    wide[(y * size) + x] = rows[(d * size) + x] + ((rows[(u * size) + x] - rows[(d * size) + x]) * t);
                }
            }

            return wide;
        }

        /// <summary>The two points of a field a texel of the picture lies between, and how far it is on the way.</summary>
        private static (int From, int To, float Share) Between(int texel, int size)
        {
            float at = ((texel + 0.5f) * WarpCells / size) - 0.5f;
            int from = (int)Math.Floor(at);
            return (CoatMasks.Wrap(from, WarpCells), CoatMasks.Wrap(from + 1, WarpCells), at - from);
        }

        /// <summary>
        /// The mask softened, and drawn out again until half lies where as much of the tile is covered as before. A big mark is
        /// still 1 in its middle and stays as it is; a dot of one texel or a thin vein is down to a seventh after the smoothing and
        /// would be gone.
        /// </summary>
        private static float[] AsMuchAs(float[] mask)
        {
            float covered = 0f;
            foreach (float m in mask)
            {
                covered += m / mask.Length;
            }

            var soft = Soften(mask);
            var order = (float[])soft.Clone();
            Array.Sort(order);
            float half = order[Math.Max(0, Math.Min(order.Length - 1, (int)((1f - covered) * order.Length)))];
            for (int i = 0; i < soft.Length && half > 0f && half < 0.5f; i++)
            {
                soft[i] *= 0.5f / half;
            }

            return soft;
        }

        /// <summary>The mask with its steps smoothed away, so that the finer picture shows round marks and not the tile's texels.</summary>
        private static float[] Soften(float[] mask)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var from = mask;
                mask = new float[from.Length];
                for (int i = 0; i < mask.Length; i++)
                {
                    int x = i % Src, y = i / Src, l = CoatMasks.Wrap(x - 1, Src), r = CoatMasks.Wrap(x + 1, Src), d = CoatMasks.Wrap(y - 1, Src) * Src, u = CoatMasks.Wrap(y + 1, Src) * Src, m = y * Src;
                    mask[i] = ((from[m + x] * 4f) + ((from[m + l] + from[m + r] + from[d + x] + from[u + x]) * 2f) + from[d + l] + from[d + r] + from[u + l] + from[u + r]) / 16f;
                }
            }

            return mask;
        }

        /// <summary>The softened tile read between its texels, whose middles are at .5; it wraps (its size is a power of two).</summary>
        private static float At(float[] tile, float x, float y)
        {
            const int Far = Src * 16, Last = Src - 1; // makes both positive, so that cutting off rounds down
            x += Far - 0.5f;
            y += Far - 0.5f;
            int x0 = (int)x, y0 = (int)y, l = x0 & Last, r = (x0 + 1) & Last, d = (y0 & Last) * Src, u = ((y0 + 1) & Last) * Src;
            float tx = x - x0, ty = y - y0;
            float low = tile[d + l] + ((tile[d + r] - tile[d + l]) * tx), high = tile[u + l] + ((tile[u + r] - tile[u + l]) * tx);
            return low + ((high - low) * ty);
        }

        private static byte Byte(float v) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, v)) * 255f);
    }
}
