// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Text;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The outline of a creature's flat part (<see cref="PlateForm"/>): 4 to 8 corners joined by straight edges — a fin,
    /// a wing, an ear, a crest that reads as itself against the sky instead of as a thin box.
    /// <para>The corners are given as pairs in the plate's plane, −0.5..0.5 along each side of the part's box. Which way
    /// the pairs run depends on the axis the plate is thin along (<see cref="PlateAxis"/>):</para>
    /// <list type="bullet">
    /// <item>thin along X (a back fin, a crest): first number forward (+Z), second up (+Y);</item>
    /// <item>thin along Y (a wing, a side fin, a fluke): first number forward (+Z), second to the right (+X);</item>
    /// <item>thin along Z (an ear, a tail fan): first number to the right (+X), second up (+Y).</item>
    /// </list>
    /// <para>The corners may run either way round and the outline may have notches (a crest's teeth), but its edges must
    /// not cross. They are quantised to 1/64 of the side, so equal outlines share a mesh. The named outlines are for the
    /// RIGHT side of the body; <see cref="PlateForm"/> mirrors them for the left.</para>
    /// </summary>
    public sealed class PartOutline
    {
        /// <summary>The fewest and the most corners of an outline.</summary>
        public const int MinCorners = 4, MaxCorners = 8;

        private const float Steps = 64f;

        // ---- thin along X: forward, up

        /// <summary>A back fin: a steep swept front edge, a cut tip, a hollow trailing edge.</summary>
        public static readonly PartOutline Fin = new(0.5f, -0.5f, 0.02f, 0.4f, -0.22f, 0.5f, -0.38f, 0.42f, -0.26f, -0.1f, -0.5f, -0.5f);

        /// <summary>A low sail along a back: rises from the front, falls off behind.</summary>
        public static readonly PartOutline Sail = new(0.5f, -0.5f, 0.36f, 0.2f, 0.08f, 0.5f, -0.2f, 0.42f, -0.42f, 0.02f, -0.5f, -0.5f);

        /// <summary>A crest of three blunt teeth, the middle one the tallest (a comb, a ridge plate).</summary>
        public static readonly PartOutline Comb = new(0.5f, -0.5f, 0.4f, 0.26f, 0.17f, 0f, 0f, 0.5f, -0.2f, 0f, -0.42f, 0.2f, -0.5f, -0.5f);

        /// <summary>One tooth of a ridge, leaning back.</summary>
        public static readonly PartOutline Spike = new(0.5f, -0.5f, -0.12f, 0.5f, -0.34f, 0.5f, -0.5f, -0.5f);

        /// <summary>A tail fin seen from the side: two lobes with a notch behind (a fish; the part's front is the root).</summary>
        public static readonly PartOutline TailFin = new(0.5f, 0.14f, -0.3f, 0.5f, -0.5f, 0.44f, -0.2f, 0f, -0.5f, -0.44f, -0.3f, -0.5f, 0.5f, -0.14f);

        // ---- thin along Y: forward, out to the right

        /// <summary>A wing's inner panel: full depth at the shoulder, a little less at the wrist, straight front.</summary>
        public static readonly PartOutline WingInner = new(0.5f, -0.5f, 0.5f, 0.5f, -0.36f, 0.5f, -0.5f, 0.1f, -0.44f, -0.5f);

        /// <summary>A wing's outer panel: the front edge sweeps back to a cut tip.</summary>
        public static readonly PartOutline WingOuter = new(0.5f, -0.5f, 0.34f, 0.2f, 0.02f, 0.5f, -0.3f, 0.5f, -0.42f, 0.1f, -0.36f, -0.5f);

        /// <summary>A side fin or flipper: broad at the root, swept back to a blunt tip.</summary>
        public static readonly PartOutline Flipper = new(0.5f, -0.5f, 0.22f, 0.16f, -0.16f, 0.5f, -0.44f, 0.46f, -0.32f, 0f, -0.2f, -0.5f);

        /// <summary>One half of a whale's tail (the root towards the body's middle).</summary>
        public static readonly PartOutline Fluke = new(0.5f, -0.5f, 0.3f, 0.1f, -0.3f, 0.5f, -0.5f, 0.44f, -0.24f, 0f, -0.4f, -0.5f);

        // ---- thin along Z: right, up

        /// <summary>A pointed ear with a blunt tip that leans outwards.</summary>
        public static readonly PartOutline EarPointed = new(-0.42f, -0.5f, 0.42f, -0.5f, 0.5f, -0.1f, 0.2f, 0.5f, 0f, 0.5f, -0.5f, -0.14f);

        /// <summary>A round ear drawn with blocks: a square with its upper corners cut off.</summary>
        public static readonly PartOutline EarRound = new(-0.3f, -0.5f, 0.3f, -0.5f, 0.5f, -0.2f, 0.5f, 0.22f, 0.24f, 0.5f, -0.24f, 0.5f, -0.5f, 0.22f, -0.5f, -0.2f);

        /// <summary>A long leaf: narrow at the root, widest above the middle, a blunt tip.</summary>
        public static readonly PartOutline EarLeaf = new(-0.26f, -0.5f, 0.26f, -0.5f, 0.5f, 0.02f, 0.4f, 0.34f, 0.14f, 0.5f, -0.14f, 0.5f, -0.4f, 0.34f, -0.5f, 0.02f);

        /// <summary>A fan that opens upwards (a tail fan, a neck frill).</summary>
        public static readonly PartOutline Fan = new(-0.16f, -0.5f, 0.16f, -0.5f, 0.5f, 0.2f, 0.34f, 0.44f, 0f, 0.5f, -0.34f, 0.44f, -0.5f, 0.2f);

        /// <summary>The whole box: a plain plate with the soft edge of the others.</summary>
        public static readonly PartOutline Square = new(-0.5f, -0.5f, 0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f);

        private readonly float[] _corners; // pairs, counter-clockwise in the (first, second) plane, the lowest corner first
        private PartOutline? _firstTurned, _secondTurned; // the mirrored twins, made when first asked for

        /// <summary>An outline from 4 to 8 corners, two numbers each. The wrong number of corners is a programming error
        /// and throws.</summary>
        public PartOutline(params float[] corners)
        {
            if (corners == null || corners.Length % 2 != 0 || corners.Length < MinCorners * 2 || corners.Length > MaxCorners * 2)
            {
                throw new ArgumentException($"An outline has {MinCorners} to {MaxCorners} corners of two numbers each.", nameof(corners));
            }

            var points = new float[corners.Length];
            for (int i = 0; i < points.Length; i++)
            {
                float q = float.IsNaN(corners[i]) ? 0f : (float)Math.Round(corners[i] * Steps, MidpointRounding.AwayFromZero) / Steps;
                points[i] = q < -0.5f ? -0.5f : q > 0.5f ? 0.5f : q;
            }

            _corners = FromLowestCorner(Area(points) < 0f ? Reversed(points) : points);
            var key = new StringBuilder(_corners.Length * 4);
            foreach (float value in _corners)
            {
                key.Append((int)(value * Steps)).Append(',');
            }

            Key = key.ToString();
        }

        /// <summary>The number of corners.</summary>
        public int Count => _corners.Length / 2;

        /// <summary>Equal for equal outlines (a cache key).</summary>
        public string Key { get; }

        /// <summary>The first number of corner <paramref name="i"/> (any whole number: the corners repeat).</summary>
        public float P(int i) => _corners[Wrap(i) * 2];

        /// <summary>The second number of corner <paramref name="i"/>.</summary>
        public float Q(int i) => _corners[(Wrap(i) * 2) + 1];

        /// <summary>The outline with the first (or else the second) number of every corner turned round.</summary>
        public PartOutline Mirrored(bool first)
            => first ? _firstTurned ??= Turned(0) : _secondTurned ??= Turned(1);

        private PartOutline Turned(int number)
        {
            var points = (float[])_corners.Clone();
            for (int i = number; i < points.Length; i += 2)
            {
                points[i] = -points[i];
            }

            return new PartOutline(points);
        }

        /// <summary>True when a point of the plane lies inside the outline.</summary>
        public bool Contains(float p, float q)
        {
            bool inside = false;
            for (int i = 0, j = Count - 1; i < Count; j = i++)
            {
                if (Q(i) > q != Q(j) > q && p < ((P(j) - P(i)) * (q - Q(i)) / (Q(j) - Q(i))) + P(i))
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        /// <summary>The outline cut into triangles: <see cref="Triangulate"/> on its own corners.</summary>
        public int[] Triangles() => Triangulate(_corners);

        /// <summary>Cuts a closed run of corners (pairs, counter-clockwise) into triangles by clipping ears: three corner
        /// numbers per triangle, counter-clockwise. Edges that cross give fewer triangles than corners − 2 (a hole, never an
        /// endless loop).</summary>
        public static int[] Triangulate(float[] corners)
        {
            var left = new List<int>();
            for (int i = 0; i < corners.Length / 2; i++)
            {
                left.Add(i);
            }

            var triangles = new List<int>(corners.Length);
            while (left.Count >= 3)
            {
                int ear = FindEar(corners, left);
                if (ear < 0)
                {
                    break;
                }

                triangles.Add(left[(ear + left.Count - 1) % left.Count]);
                triangles.Add(left[ear]);
                triangles.Add(left[(ear + 1) % left.Count]);
                left.RemoveAt(ear);
            }

            return triangles.ToArray();
        }

        private static int FindEar(float[] corners, List<int> left)
        {
            for (int k = 0; k < left.Count; k++)
            {
                int a = left[(k + left.Count - 1) % left.Count], b = left[k], c = left[(k + 1) % left.Count];
                if (Turn(corners, a, b, c) <= 1e-7f)
                {
                    continue; // a notch, or three corners in a line
                }

                bool free = true;
                foreach (int other in left)
                {
                    if (other != a && other != b && other != c
                        && Turn(corners, a, b, other) >= 0f && Turn(corners, b, c, other) >= 0f && Turn(corners, c, a, other) >= 0f)
                    {
                        free = false;
                        break;
                    }
                }

                if (free)
                {
                    return k;
                }
            }

            return -1;
        }

        /// <summary>Above 0 when corner <paramref name="c"/> lies left of the line from <paramref name="a"/> to
        /// <paramref name="b"/>.</summary>
        private static float Turn(float[] corners, int a, int b, int c)
        {
            float px = corners[a * 2], py = corners[(a * 2) + 1];
            return ((corners[b * 2] - px) * (corners[(c * 2) + 1] - py)) - ((corners[(b * 2) + 1] - py) * (corners[c * 2] - px));
        }

        private int Wrap(int i)
        {
            int n = Count;
            return ((i % n) + n) % n;
        }

        private static float Area(float[] points)
        {
            float twice = 0f;
            int n = points.Length / 2;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                twice += (points[i * 2] * points[(j * 2) + 1]) - (points[j * 2] * points[(i * 2) + 1]);
            }

            return twice;
        }

        /// <summary>The same run of corners starting at the lowest one (the first number decides between equals), so an
        /// outline has one key wherever its author began.</summary>
        private static float[] FromLowestCorner(float[] points)
        {
            int start = 0;
            for (int i = 2; i < points.Length; i += 2)
            {
                float lower = points[i + 1] - points[start + 1];
                if (lower < 0f || (lower == 0f && points[i] < points[start]))
                {
                    start = i;
                }
            }

            var turned = new float[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                turned[i] = points[(start + i) % points.Length];
            }

            return turned;
        }

        private static float[] Reversed(float[] points)
        {
            var back = new float[points.Length];
            for (int i = 0; i < points.Length; i += 2)
            {
                back[i] = points[points.Length - 2 - i];
                back[i + 1] = points[points.Length - 1 - i];
            }

            return back;
        }
    }
}
