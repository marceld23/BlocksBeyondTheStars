// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The bodies of the billow clouds, drawn once into textures the cloud shader lights (<c>Cloud.shader</c>, <c>_Billow</c>),
    /// and the wisps of ice that stand high over them.
    /// <para>A heap is built the way a cumulus stands in the sky. A few big round crowns carry it, each with a wreath of smaller
    /// heads around its upper half and theirs on them; every head is sunk so far into the one it sits on that only a cap of it
    /// stands out, so the heap reads as one swelling body and not as a pile of balls. In front of the crowns stand low broad
    /// humps, which hide the crowns' feet — without them each crown shows its own neck and the lower half turns into a row of
    /// columns — and under everything lies one long flat body that runs out into points. The heads are ellipsoids: a hump that is
    /// wider than high is a flattened one, never a tall ball cut off at the base.</para>
    /// <para>The balls are placed on a card of the shape the clouds are drawn in (<see cref="CumulusWide"/>, <see cref="BankWide"/>),
    /// so they stay round on the sky. The texture holds: r and g = the surface normal, b = how far the surface stands out toward
    /// the eye, a = the distance to the outline (0.5 = on it, more = inside), from which the shader cuts a crisp edge at every
    /// size.</para>
    /// </summary>
    public sealed partial class Clouds
    {
        private const float CumulusWide = 2f; // the card's width over its height the balls are round in
        private const float BankWide = 4.5f;
        private const float CumulusBase = 0.2f; // the flat underside (v: 0 = the bottom of the card)
        private const float BankBase = 0.34f;

        // The shader decodes b and a with the same numbers (HEAP_DEEP and HEAP_EDGE in Cloud.shader).
        private const float HeapBack = 0.4f;     // the height b = 0 stands for, below the card's plane (card heights)
        private const float HeapDeep = 0.8f;     // the height b = 1 stands above it
        private const float EdgeRange = 0.08f;   // the distance to the outline a = 0 and a = 1 stand for
        private const float EdgeReach = 0.035f;  // how far outside the outline the distance is worth drawing

        // How sharply one ball meets the next (higher = a harder crease): the crown stands crisp in the sun, the body under it
        // melts together, because the shade there comes from one soft mass.
        private const float MeltBase = 14f;
        private const float MeltCrown = 55f;

        private const int Heaps = 9; // of the twelve silhouettes: six cumulus, three banks; three wisps follow

        /// <summary>The twelve silhouettes of the billow look. Painting them is plain arithmetic, so it runs on every core at once;
        /// the browser has one thread and paints them in turn, at half the size like every light device.</summary>
        private static Texture2D[] HeapSilhouettes()
        {
            int tall = HeapTall;
            var pixels = _ahead?.GetAwaiter().GetResult() ?? Paint(tall);
            _ahead = null;
            var textures = new Texture2D[pixels.Length];
            for (int i = 0; i < textures.Length; i++)
            {
                // A heap is data (normals, heights), so its texture is linear; a wisp is a white card with an opacity.
                bool heap = i < Heaps;
                int ny = heap ? tall : tall / 2;
                textures[i] = new Texture2D(pixels[i].Length / ny, ny, TextureFormat.RGBA32, true, heap)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                textures[i].SetPixels32(pixels[i]);
                textures[i].Apply(true, true); // drawn once: no copy stays in main memory
            }

            CloudShapes.Build(pixels, Heaps, tall); // the water mirrors the same outlines
            return textures;
        }

        private static int HeapTall => HighDetails.DesktopClass ? 256 : 128;

        private static System.Threading.Tasks.Task<Color32[][]> _ahead;

        /// <summary>Paints them on workers for the next clouds that wake: those of the start film wake between two of its pictures,
        /// where up to a second of painting would stop it.</summary>
        internal static void PaintAhead()
        {
            int tall = HeapTall;
            _ahead ??= System.Threading.Tasks.Task.Run(() => Paint(tall));
        }

        /// <summary>Whether the next clouds find their silhouettes painted, or nobody asked for that.</summary>
        internal static bool PaintedAhead => _ahead?.IsCompleted ?? true;

        private static Color32[][] Paint(int tall)
        {
            var pixels = new Color32[12][];
#if UNITY_WEBGL && !UNITY_EDITOR
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = SilhouettePixels(i, tall);
            }
#else
            System.Threading.Tasks.Parallel.For(0, pixels.Length, i => pixels[i] = SilhouettePixels(i, tall));
#endif
            return pixels;
        }

        /// <summary>The pixels of silhouette <paramref name="i"/>: six cumulus (twice as wide as high), three banks (four times)
        /// and three wisps (four times, half as high), <paramref name="tall"/> = the height of a heap.</summary>
        private static Color32[] SilhouettePixels(int i, int tall)
        {
            if (i >= Heaps)
            {
                return WispPixels(8800 + ((i - Heaps) * 53), tall * 2, tall / 2);
            }

            bool bank = i >= 6;
            HeapShape shape = bank ? BankShape(i - 6) : CumulusShape(i);
            var field = new HeapField(tall * (bank ? 4 : 2), tall, bank ? BankWide : CumulusWide, bank ? BankBase : CumulusBase);
            foreach (HeapBall ball in shape.Balls)
            {
                field.Add(ball);
            }

            return field.Pixels();
        }

        /// <summary>The six cumulus: their crowns stand at different places and heights, so no two share an outline, and one has a
        /// small companion beside it.</summary>
        private static HeapShape CumulusShape(int which)
        {
            var heap = new HeapShape(1234 + (which * 97), CumulusWide, CumulusBase);
            switch (which)
            {
                case 0: // a high middle between two shoulders
                    heap.Dome(0.92f, 0.66f, 0.29f, -0.22f, 10);
                    heap.Dome(1.28f, 0.46f, 0.22f, -0.12f, 9);
                    heap.Dome(0.56f, 0.44f, 0.20f, -0.12f, 8);
                    heap.Row(0.22f, 1.80f, 6, 0.05f, 0.30f, 0.03f);
                    break;
                case 1: // the high crown on the right, a lower one on the left
                    heap.Dome(1.34f, 0.60f, 0.26f, -0.20f, 10);
                    heap.Dome(0.62f, 0.42f, 0.23f, -0.14f, 9);
                    heap.Row(0.20f, 1.80f, 7, 0.05f, 0.28f, 0.03f);
                    break;
                case 2: // three low crowns side by side
                    heap.Dome(0.66f, 0.38f, 0.21f, -0.12f, 8);
                    heap.Dome(1.10f, 0.44f, 0.24f, -0.16f, 9);
                    heap.Dome(1.46f, 0.32f, 0.17f, -0.08f, 8);
                    heap.Row(0.20f, 1.80f, 6, 0.05f, 0.26f, 0.03f);
                    break;
                case 3: // steps down from the left
                    heap.Dome(0.62f, 0.70f, 0.26f, -0.24f, 10);
                    heap.Dome(0.94f, 0.52f, 0.23f, -0.16f, 9);
                    heap.Dome(1.28f, 0.34f, 0.17f, -0.08f, 8);
                    heap.Row(0.24f, 1.76f, 6, 0.04f, 0.30f, 0.03f, lean: -0.35f);
                    break;
                case 4: // one crown, and a small cloud of its own beside it
                    heap.Dome(0.70f, 0.46f, 0.22f, -0.14f, 9);
                    heap.Row(0.20f, 1.36f, 5, 0.04f, 0.30f, 0.03f);
                    heap.Row(1.56f, 1.88f, 2, 0.05f, 0.16f, 0f, 6);
                    break;
                default: // the crown right of the middle, a long tail to the left
                    heap.Dome(1.18f, 0.52f, 0.25f, -0.16f, 9);
                    heap.Dome(0.80f, 0.36f, 0.19f, -0.10f, 8);
                    heap.Row(0.22f, 1.80f, 6, 0.04f, 0.28f, 0.03f, lean: 0.3f);
                    break;
            }

            heap.Foot(0.05f, which == 4 ? 1.50f : 1.95f, 0.055f);
            if (which == 4)
            {
                heap.Foot(1.52f, 1.95f, 0.03f);
            }

            return heap;
        }

        /// <summary>The three banks: long low rows of humps, one behind the other, thicker toward one end.</summary>
        private static HeapShape BankShape(int which)
        {
            var heap = new HeapShape(5500 + (which * 71), BankWide, BankBase);
            switch (which)
            {
                case 0:
                    heap.Row(0.9f, 4.2f, 9, 0.06f, 0.28f, -0.08f, 8, 0.5f);
                    heap.Row(0.5f, 4.2f, 10, 0.03f, 0.16f, 0.03f, 6, 0.4f);
                    break;
                case 1:
                    heap.Row(0.6f, 3.2f, 8, 0.05f, 0.24f, -0.08f, 8, -0.2f);
                    heap.Row(0.5f, 3.6f, 9, 0.03f, 0.13f, 0.03f, 6, -0.2f);
                    heap.Row(3.0f, 4.4f, 5, 0.02f, 0.10f, 0f, 6);
                    break;
                default:
                    heap.Dome(2.75f, 0.34f, 0.18f, -0.14f, 8);
                    heap.Dome(2.3f, 0.27f, 0.15f, -0.12f, 8);
                    heap.Row(0.7f, 4.0f, 9, 0.06f, 0.24f, -0.06f, 8, 0.2f);
                    heap.Row(0.5f, 4.1f, 10, 0.03f, 0.14f, 0.03f, 6, 0.1f);
                    break;
            }

            heap.Foot(0.05f, 4.45f, 0.07f);
            return heap;
        }

        /// <summary>A wisp: fibres of ice the wind has drawn out, in three long strokes that end thin. White; only its opacity
        /// counts.</summary>
        private static Color32[] WispPixels(int seed, int nx, int ny)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            float bend = (R() * 0.3f) - 0.15f;
            var strokes = new Vector4[3]; // x = its middle, y = its height, z = half its length, w = how thick it is
            for (int k = 0; k < strokes.Length; k++)
            {
                float half = 0.26f + (0.18f * R());
                float middle = half + 0.04f + ((0.92f - (2f * half)) * R());
                strokes[k] = new Vector4(middle, 0.30f + (0.40f * R()), half, 0.06f + (0.07f * R()));
            }

            var px = new Color32[nx * ny];
            for (int at = 0; at < px.Length; at++)
            {
                float u = ((at % nx) + 0.5f) / nx, v = ((at / nx) + 0.5f) / ny, ice = 0f;
                for (int k = 0; k < strokes.Length; k++)
                {
                    float along = (u - strokes[k].x) / strokes[k].z, body = 1f - (along * along);
                    if (body > 0f)
                    {
                        float wave = 0.10f * (Fbm((u * 3f) + (k * 7f), v * 1.2f, seed + 40 + k) - 0.47f);
                        float thick = strokes[k].w * (0.2f + (0.8f * Mathf.Clamp01((along * 0.5f) + 0.6f)));
                        float off = (v - strokes[k].y - (bend * along * along * 0.4f) - wave) / thick;
                        ice = Mathf.Max(ice, Mathf.Exp(-off * off) * body);
                    }
                }

                // The fibres: noise that is stretched along the wind and wanders a little across it.
                float fibre = ice <= 0.05f ? 0f : Fbm((u * 5f) + (v * 2f), (v * 26f) + (Fbm(u * 4f, v * 3f, seed + 9) * 7f), seed);
                px[at] = new Color32(255, 255, 255, Pack(Ramp(0.16f, 0.96f, ice * (0.1f + (1.7f * fibre))) * 0.85f));
            }

            return px;
        }

        private static byte Pack(float v) => (byte)((Mathf.Clamp01(v) * 255f) + 0.5f);

        /// <summary>0 below <paramref name="from"/>, 1 above <paramref name="to"/>, a smooth ramp between (the shader
        /// languages' smoothstep; Unity's Mathf.SmoothStep is an interpolation and takes its arguments differently).</summary>
        private static float Ramp(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - (2f * t));
        }

        /// <summary>One head of a heap: an ellipsoid at x, y, z (card heights) with the radius R, <see cref="Flat"/> = its height
        /// over its width.</summary>
        private readonly struct HeapBall
        {
            public HeapBall(float x, float y, float z, float r, float flat) => (X, Y, Z, R, Flat) = (x, y, z, r, flat);

            public float X { get; }

            public float Y { get; }

            public float Z { get; }

            public float R { get; }

            public float Flat { get; }
        }

        /// <summary>Puts a heap together out of crowns, rows of humps and a flat foot. Everything it rolls comes from one seed in one
        /// fixed order, so a cloud keeps its shape.</summary>
        private sealed class HeapShape
        {
            private readonly System.Random _rng;
            private readonly float _wide, _base;

            public HeapShape(int seed, float wide, float baseY) => (_rng, _wide, _base) = (new System.Random(seed), wide, baseY);

            public List<HeapBall> Balls { get; } = new List<HeapBall>(1500);

            /// <summary>A round crown that reaches <paramref name="height"/> above the base, further back the lower its
            /// <paramref name="z"/>. A high one stands on a second, wider ball; around its upper half sit <paramref name="wreath"/>
            /// heads and a few flat ones on its front.</summary>
            public void Dome(float x, float height, float r, float z, int wreath, float flat = 1f)
            {
                float y = _base + Mathf.Max(height - (r * flat), 0f);
                HeapBall crown = Ball(x, y, z, r, flat);
                if (y - _base > 0.3f * r)
                {
                    Ball(x + (Roll(-0.2f, 0.2f) * r), _base + (0.4f * (y - _base)), z, r * 1.06f, 1f);
                }

                for (int k = 0; k < wreath + 3; k++)
                {
                    bool rim = k < wreath;
                    float turn = Mathf.PI * (rim ? -0.06f + (1.12f * (k + Roll(0.1f, 0.9f)) / wreath) : Roll(0.1f, 0.9f));
                    float face = rim ? Roll(-0.1f, 0.5f) : Roll(0.5f, 1.05f);
                    float size = r * (0.26f + (0.44f * Mathf.Pow(Roll(0f, 1f), 1.4f)));
                    Bud(Cap(crown, turn, face, size, rim ? Roll(0.26f, 0.46f) : Roll(0.12f, 0.24f)), turn);
                }
            }

            /// <summary><paramref name="count"/> humps side by side that run into each other, between <paramref name="low"/> and
            /// <paramref name="high"/> above the base, lower toward both ends; <paramref name="lean"/> moves the high part toward one
            /// of them (-1..1).</summary>
            public void Row(float from, float to, int count, float low, float high, float z, int wreath = 7, float lean = 0f)
            {
                for (int k = 0; k < count; k++)
                {
                    float at = (k + Roll(0.3f, 0.7f)) / count, off = ((2f * at) - 1f - lean) / (1f + Mathf.Abs(lean));
                    float height = Mathf.Lerp(low, high, Mathf.Max(1f - (off * off), 0f) * Roll(0.55f, 1f));
                    float r = Mathf.Max((to - from) / count * Roll(0.75f, 1.05f), height * 0.7f);
                    Dome(from + ((to - from) * at), height, r, z + Roll(-0.03f, 0.03f), wreath, Mathf.Min(height / r, 1f));
                }
            }

            /// <summary>The flat foot: one long low body that runs out into points and ties the humps together.</summary>
            public void Foot(float from, float to, float height)
            {
                float half = (to - from) * 0.5f;
                Balls.Add(new HeapBall(from + half, _base, 0.04f, half, height / half));
            }

            private float Roll(float from, float to) => from + ((to - from) * (float)_rng.NextDouble());

            /// <summary>Smaller heads on a head, and on most of them one smaller still: the cauliflower of the outline.</summary>
            private void Bud(in HeapBall on, float turn)
            {
                int count = 2 + (int)(4f * Roll(0f, 1f));
                for (int k = 0; k < count; k++)
                {
                    float side = turn + Roll(-1.3f, 1.3f);
                    HeapBall bud = Cap(on, side, Roll(-0.1f, 0.8f), on.R * Roll(0.30f, 0.60f), Roll(0.2f, 0.4f));
                    if (Roll(0f, 1f) < 0.6f)
                    {
                        Cap(bud, side + Roll(-1.2f, 1.2f), Roll(-0.1f, 0.6f), bud.R * Roll(0.38f, 0.6f), Roll(0.2f, 0.4f));
                    }
                }
            }

            /// <summary>A head sunk into the head <paramref name="on"/>: only <paramref name="outside"/> of its radius stands out,
            /// at the angle <paramref name="turn"/> around it and <paramref name="face"/> toward the eye (radians).</summary>
            private HeapBall Cap(in HeapBall on, float turn, float face, float r, float outside)
            {
                float away = on.R - (r * (1f - outside)), side = Mathf.Cos(face) * away;
                return Ball(on.X + (Mathf.Cos(turn) * side), on.Y + (Mathf.Sin(turn) * side * on.Flat), on.Z + (Mathf.Sin(face) * away * on.Flat),
                    r, Mathf.Lerp(on.Flat, 1f, 0.5f));
            }

            /// <summary>A head, made small enough to stay inside the card, its middle on or above the base; one smaller than a few
            /// pixels is left out.</summary>
            private HeapBall Ball(float x, float y, float z, float r, float flat)
            {
                r = Mathf.Min(r, Mathf.Min((0.95f - y) / flat, Mathf.Min(x, _wide - x) - 0.04f));
                var ball = new HeapBall(x, Mathf.Max(y, _base), z, r, flat);
                if (r > 0.012f)
                {
                    Balls.Add(ball);
                }

                return ball;
            }
        }

        /// <summary>The surface of a heap while its balls are added: the balls' normals and heights weighted by e^(height), so the
        /// foremost ball decides and two of the same height melt into a crease.</summary>
        private sealed class HeapField
        {
            private readonly int _nx, _ny;
            private readonly float _wide, _base;
            private readonly float[] _weight, _normalX, _normalY, _normalZ, _inside, _melt;

            public HeapField(int nx, int ny, float wide, float baseY)
            {
                (_nx, _ny, _wide, _base) = (nx, ny, wide, baseY);
                int n = nx * ny;
                (_weight, _normalX, _normalY, _normalZ, _inside) = (new float[n], new float[n], new float[n], new float[n], new float[n]);
                System.Array.Fill(_inside, -EdgeRange);
                _melt = new float[ny];
                for (int y = 0; y < ny; y++)
                {
                    _melt[y] = Mathf.Lerp(MeltBase, MeltCrown, Ramp(0f, 0.3f, ((y + 0.5f) / ny) - baseY));
                }
            }

            /// <summary>Adds one ball, touching only the pixels it can reach.</summary>
            public void Add(in HeapBall ball)
            {
                float tall = ball.R * ball.Flat, sx = _wide / _nx, sy = 1f / _ny;
                int x0 = Mathf.Max(0, (int)((ball.X - ball.R - EdgeReach) / sx)), x1 = Mathf.Min(_nx - 1, (int)((ball.X + ball.R + EdgeReach) / sx) + 1);
                int y0 = Mathf.Max(0, (int)((ball.Y - tall - EdgeReach) / sy)), y1 = Mathf.Min(_ny - 1, (int)((ball.Y + tall + EdgeReach) / sy) + 1);
                for (int y = y0; y <= y1; y++)
                {
                    float dy = (((y + 0.5f) * sy) - ball.Y) / tall;
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = (((x + 0.5f) * sx) - ball.X) / ball.R;
                        Touch((y * _nx) + x, dx, dy, ball, tall, _melt[y]);
                    }
                }
            }

            /// <summary>One pixel of a ball, <paramref name="dx"/> and <paramref name="dy"/> from its middle in its own radii. Past
            /// its outline a ball falls away steeply instead of ending, so no hard line runs where it leaves its neighbour.</summary>
            private void Touch(int at, float dx, float dy, in HeapBall ball, float tall, float melt)
            {
                float d2 = (dx * dx) + (dy * dy), d = Mathf.Sqrt(d2);
                float gx = dx / ball.R, gy = dy / tall;
                float slope = Mathf.Sqrt((gx * gx) + (gy * gy)) / Mathf.Max(d, 1e-4f); // the way to the outline, near enough for an ellipse
                float inside = Mathf.Min((1f - d) / Mathf.Max(slope, 1e-4f), tall);
                if (inside <= -EdgeReach)
                {
                    return;
                }

                _inside[at] = Mathf.Max(_inside[at], inside);
                float up = Mathf.Sqrt(Mathf.Max(1f - d2, 0f));
                float nx = dx * ball.Flat, len = Mathf.Sqrt((nx * nx) + (dy * dy) + (up * up));
                float w = Mathf.Exp((ball.Z + (tall * up) + (12f * Mathf.Min(inside, 0f))) * melt), share = w / Mathf.Max(len, 1e-6f);
                _weight[at] += w;
                _normalX[at] += share * nx;
                _normalY[at] += share * dy;
                _normalZ[at] += share * up;
            }

            /// <summary>The finished pixels, the heap cut flat at its base with a rounded lower edge.</summary>
            public Color32[] Pixels()
            {
                var px = new Color32[_nx * _ny];
                for (int y = 0; y < _ny; y++)
                {
                    float above = ((y + 0.5f) / _ny) - (_base - 0.012f);
                    for (int x = 0; x < _nx; x++)
                    {
                        int at = (y * _nx) + x;
                        float w = _weight[at], nx = 0f, ny = 0f, height = -HeapBack;
                        if (w > 0f)
                        {
                            float len = Mathf.Sqrt((_normalX[at] * _normalX[at]) + (_normalY[at] * _normalY[at]) + (_normalZ[at] * _normalZ[at]));
                            nx = _normalX[at] / Mathf.Max(len, 1e-30f);
                            ny = _normalY[at] / Mathf.Max(len, 1e-30f);
                            height = Mathf.Log(w) / _melt[y];
                        }

                        const float Round = 0.05f;
                        float blend = Mathf.Clamp01(0.5f + (0.5f * (above - _inside[at]) / Round));
                        float inside = Mathf.Lerp(above, _inside[at], blend) - (Round * blend * (1f - blend));
                        px[at] = new Color32(
                            Pack((nx * 0.5f) + 0.5f), Pack((ny * 0.5f) + 0.5f),
                            Pack((height + HeapBack) / HeapDeep), Pack((inside / EdgeRange * 0.5f) + 0.5f));
                    }
                }

                return px;
            }
        }
    }
}
