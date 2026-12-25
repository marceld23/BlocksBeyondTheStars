// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The forms a model's data asks for by name (<see cref="HeldFormWord"/>): the tapered bar, the wedge, the soft box and
    /// the threaded bit. All of them are cut from flat faces with hard edges — nothing here is round — and each is a closed
    /// unit mesh inside the part's box like the chamfered bar.
    /// </summary>
    public static partial class HeldFormMeshes
    {
        /// <summary>A taper's narrow end as a share of its wide one.</summary>
        public const float TaperTip = 0.6f;

        /// <summary>What a wedge leaves of the side it closes: a narrow flat edge that catches the light.</summary>
        public const float WedgeEdge = 0.1f;

        /// <summary>The cut of a wedge's long edges at its thick end, as a share of the smaller cross side — about a box's
        /// rounding, so a blade's point goes on where its box ends.</summary>
        public const float WedgeCut = 0.18f;

        /// <summary>The cut of a soft box's twelve edges, as a share of its thinnest side.</summary>
        public const float SoftCut = 0.2f;

        /// <summary>The share of a threaded bit's length its thread runs along; the rest is the plain point.</summary>
        public const float HelixThread = 0.88f;

        /// <summary>The thread's outer radius where it ends, as a share of the outer radius at the base.</summary>
        public const float HelixTip = 0.3f;

        /// <summary>The bit's core between the turns of the thread, as a share of the thread's outer radius there.</summary>
        public const float HelixCore = 0.62f;

        /// <summary>The radius of the very point, as a share of the outer radius at the base.</summary>
        public const float HelixPoint = 0.05f;

        /// <summary>One turn of the thread along the axis, as a share of the bit's smaller cross side (before it is rounded to
        /// whole turns).</summary>
        public const float HelixPitch = 0.6f;

        private const int HelixSides = 8;

        // One turn of the thread along the axis: where the groove, the rising flank, the crest and the falling flank begin.
        private static readonly double[] ThreadAt = { 0.0, 0.46, 0.54, 0.90 };

        /// <summary>
        /// The chamfered bar (<see cref="BuildChamfer"/>) narrowing evenly toward the <paramref name="tip"/> side of
        /// <paramref name="axis"/> to <see cref="TaperTip"/> of both cross sides: 48 vertices, 28 triangles.
        /// </summary>
        public static HeldMaterialRules.CubeMesh BuildTaper(Vector3 size, int axis, int tip, float cut)
        {
            var frame = new Frame(size, axis);
            float hu = frame.Su * 0.5f, hv = frame.Sv * 0.5f, end = frame.Sa * 0.5f * (tip < 0 ? -1f : 1f);
            float c = Math.Max(0.01f, Math.Min(0.45f, cut)) * Math.Min(frame.Su, frame.Sv);
            var mesh = new Builder(frame);
            mesh.Solid(
                (-end, Octagon(Vector2.Zero, hu, hv, c)),
                (end, Octagon(Vector2.Zero, hu * TaperTip, hv * TaperTip, c * TaperTip)));
            return mesh.Finish();
        }

        /// <summary>
        /// A wedge along <paramref name="axis"/>: full at one end, and at the <paramref name="tip"/> end its side
        /// <paramref name="across"/> closed to <see cref="WedgeEdge"/> of itself — in the middle (<paramref name="lean"/> 0) or
        /// in the + or − face (±1, a ramp). Its long edges are cut a little (<see cref="WedgeCut"/>), the cut running out toward
        /// the edge: 48 vertices, 28 triangles.
        /// </summary>
        public static HeldMaterialRules.CubeMesh BuildWedge(Vector3 size, int axis, int tip, int across, int lean)
        {
            var frame = new Frame(size, axis);
            bool closesU = across != frame.V; // u unless v is named
            float hu = frame.Su * 0.5f, hv = frame.Sv * 0.5f, end = frame.Sa * 0.5f * (tip < 0 ? -1f : 1f);
            float eu = closesU ? hu * WedgeEdge : hu, ev = closesU ? hv : hv * WedgeEdge;
            var shift = Math.Sign(lean) * new Vector2(hu - eu, hv - ev);
            float c = WedgeCut * Math.Min(frame.Su, frame.Sv);
            var mesh = new Builder(frame);
            mesh.Solid((-end, Octagon(Vector2.Zero, hu, hv, c)), (end, Octagon(shift, eu, ev, c * WedgeEdge)));
            return mesh.Finish();
        }

        /// <summary>
        /// The box with all twelve edges cut flat at 45° (in metres) by <see cref="SoftCut"/> of its thinnest side, a small
        /// triangle on each corner: 96 vertices, 44 triangles.
        /// </summary>
        public static HeldMaterialRules.CubeMesh BuildSoft(Vector3 size)
        {
            var frame = new Frame(size, 2);
            float hu = frame.Su * 0.5f, hv = frame.Sv * 0.5f, ha = frame.Sa * 0.5f;
            float c = SoftCut * Math.Min(frame.Sa, Math.Min(frame.Su, frame.Sv));
            var inner = Octagon(Vector2.Zero, hu - c, hv - c, 0f);
            var full = Octagon(Vector2.Zero, hu, hv, c);
            var mesh = new Builder(frame);
            mesh.Solid((-ha, inner), (-ha + c, full), (ha - c, full), (ha, inner));
            return mesh.Finish();
        }

        /// <summary>How many whole turns the thread of a bit <paramref name="length"/> long and <paramref name="across"/> wide
        /// (metres) has: 2 to 5.</summary>
        public static int HelixTurns(float length, float across)
            => Math.Max(2, Math.Min(5, (int)Math.Round(length * HelixThread / Math.Max(1e-4f, across * HelixPitch), MidpointRounding.AwayFromZero)));

        /// <summary>
        /// A drill's bit along <paramref name="axis"/>, pointing to the <paramref name="tip"/> side: an eight-sided core with a
        /// flat-crested thread wound round it in <see cref="HelixTurns"/> turns, both narrowing to <see cref="HelixTip"/> and
        /// running out into a plain point. At its base the thread reaches the sides of the part's box. The thread turns the way
        /// the client spins a bit (x toward y): while it runs, the turns travel back toward the hand and draw the chips out.
        /// About 600 vertices and 300 triangles for four turns: what one rounded box costs.
        /// </summary>
        public static HeldMaterialRules.CubeMesh BuildHelix(Vector3 size, int axis, int tip)
        {
            var frame = new Frame(size, axis);
            float hu = frame.Su * 0.5f, hv = frame.Sv * 0.5f, s = tip < 0 ? -1f : 1f;
            int turns = HelixTurns(frame.Sa, Math.Min(frame.Su, frame.Sv));
            var ring = Corners(hu, hv);
            float At(double t) => (float)((t - 0.5) * frame.Sa * s); // 0 = the base, 1 = the point

            var columns = new Vector3[HelixSides + 1][];
            for (int k = 0; k <= HelixSides; k++)
            {
                var line = ThreadLine(k, turns);
                var across = ring[k % HelixSides];
                columns[k] = Array.ConvertAll(line, p => new Vector3(At(p.T), across.X * (float)p.R, across.Y * (float)p.R));
            }

            var mesh = new Builder(frame);
            for (int k = 0; k < HelixSides; k++)
            {
                for (int i = 0; i + 1 < columns[k].Length; i++)
                {
                    mesh.Flat(s > 0f, columns[k][i], columns[k + 1][i], columns[k + 1][i + 1], columns[k][i + 1]);
                }
            }

            var foot = new Vector2[HelixSides];
            for (int k = 0; k < HelixSides; k++)
            {
                foot[k] = new Vector2(columns[k][0].Y, columns[k][0].Z);
            }

            float neck = HelixTip * HelixCore;
            var end = Array.ConvertAll(ring, q => q * HelixPoint);
            mesh.Fan(foot, At(0.0));
            mesh.Band(At(HelixThread), Array.ConvertAll(ring, q => q * neck), At(1.0), end);
            mesh.Cap(end, s);
            return mesh.Finish();
        }

        // The eight corners of the regular octagon whose flat sides touch the box: at 22.5°, 67.5° … like a chamfered bar's.
        private static Vector2[] Corners(float hu, float hv)
        {
            var ring = new Vector2[HelixSides];
            double reach = 1.0 / Math.Cos(Math.PI / HelixSides);
            for (int k = 0; k < HelixSides; k++)
            {
                double a = 2.0 * Math.PI * (k + 0.5) / HelixSides;
                ring[k] = new Vector2((float)(Math.Cos(a) * reach * hu), (float)(Math.Sin(a) * reach * hv));
            }

            return ring;
        }

        /// <summary>The outline of the thread along corner <paramref name="k"/> of the bit, from the base to where the thread ends:
        /// t = the share of the bit's length, r = the share of the outer radius at the base. Every corner has the same number of
        /// points, each an eighth of a turn further along than its neighbour's; what lies beyond an end is laid onto that
        /// end.</summary>
        private static (double T, double R)[] ThreadLine(int k, int turns)
        {
            double pitch = HelixThread / turns;
            var raw = new List<(double T, double R)>();
            for (int n = -2; n <= turns; n++)
            {
                for (int j = 0; j < ThreadAt.Length; j++)
                {
                    double t = (n + (k / (double)HelixSides) + ThreadAt[j]) * pitch;
                    double outer = 1.0 - ((1.0 - HelixTip) * t / HelixThread);
                    double runOut = Math.Max(0.0, Math.Min(1.0, (HelixThread - t) / (0.5 * pitch))); // the last half turn sinks into the core
                    double crest = j >= 2 ? runOut : 0.0;
                    raw.Add((t, outer * (HelixCore + ((1.0 - HelixCore) * crest))));
                }
            }

            (double T, double R) foot = (0.0, RadiusAt(raw, 0.0)), end = (HelixThread, HelixTip * HelixCore);
            const double same = 1e-6; // a point this close to an end is that end: no slivers
            return raw.ConvertAll(p => p.T <= same ? foot : p.T >= HelixThread - same ? end : p).ToArray();
        }

        private static double RadiusAt(List<(double T, double R)> line, double t)
        {
            for (int i = 1; i < line.Count; i++)
            {
                if (line[i].T >= t)
                {
                    var (a, b) = (line[i - 1], line[i]);
                    return a.R + ((b.R - a.R) * (t - a.T) / (b.T - a.T));
                }
            }

            return line[line.Count - 1].R;
        }

        private sealed partial class Builder
        {
            /// <summary>A closed solid through <paramref name="rings"/> (eight corners each, at a place along the axis, in
            /// metres), from one end to the other, with a flat cap on both.</summary>
            public void Solid(params (float A, Vector2[] Ring)[] rings)
            {
                for (int i = 0; i + 1 < rings.Length; i++)
                {
                    Band(rings[i].A, rings[i].Ring, rings[i + 1].A, rings[i + 1].Ring);
                }

                int last = rings.Length - 1;
                Cap(Distinct(rings[0].Ring), Math.Sign(rings[0].A));
                Cap(Distinct(rings[last].Ring), Math.Sign(rings[last].A));
            }

            /// <summary>The flat faces between two rings; corners that fall together leave out their face.</summary>
            public void Band(float a0, Vector2[] ring0, float a1, Vector2[] ring1)
            {
                for (int k = 0; k < ring0.Length; k++)
                {
                    int next = (k + 1) % ring0.Length;
                    Flat(a1 > a0, At(a0, ring0[k]), At(a0, ring0[next]), At(a1, ring1[next]), At(a1, ring1[k]));
                }
            }

            /// <summary>One flat-shaded face over three or four points given as (along the axis, u, v) in metres, counter-clockwise
            /// seen from outside — or clockwise with <paramref name="turnsLeft"/> false. Points that fall together count once;
            /// what is left without an area is no face. The UVs lie in the face's own plane, u along its longer edge
            /// round the axis.</summary>
            public void Flat(bool turnsLeft, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                var points = Distinct(turnsLeft ? new[] { p0, p1, p2, p3 } : new[] { p1, p0, p3, p2 });
                if (points.Length < 3)
                {
                    return;
                }

                var along = Vector3.DistanceSquared(p0, p1) >= Vector3.DistanceSquared(p2, p3) ? p1 - p0 : p2 - p3;
                var u = Vector3.Normalize(along);
                var v = Vector3.Normalize(Vector3.Cross(Area(points), u));
                var min = new Vector2(float.MaxValue);
                foreach (var p in points)
                {
                    min = Vector2.Min(min, new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, v)));
                }

                var unit = Array.ConvertAll(points, p => _f.Unit(p.X, new Vector2(p.Y, p.Z)));
                var normal = Vector3.Normalize(UnitArea(unit)); // in unit space: the part's scale turns it into the true one
                int first = _positions.Count;
                for (int i = 0; i < points.Length; i++)
                {
                    var uv = new Vector2(Vector3.Dot(points[i], u), Vector3.Dot(points[i], v)) - min;
                    Add(unit[i], normal, uv / HeldMaterialRules.TileMetres);
                }

                for (int i = 1; i + 1 < points.Length; i++)
                {
                    Triangle(first, first + i, first + i + 1);
                }
            }

            /// <summary>A flat end at <paramref name="a"/> (metres) over a ring that need not be convex: triangles round its
            /// middle.</summary>
            public void Fan(Vector2[] ring, float a)
            {
                float hu = _f.Su * 0.5f, hv = _f.Sv * 0.5f;
                var normal = _f.Compose(Math.Sign(a), 0f, 0f);
                Vector2 Uv(Vector2 q) => new Vector2((a > 0f ? q.X + hu : hu - q.X) / HeldMaterialRules.TileMetres, (q.Y + hv) / HeldMaterialRules.TileMetres);
                int middle = Add(_f.Unit(a, Vector2.Zero), normal, Uv(Vector2.Zero));
                foreach (var q in ring)
                {
                    Add(_f.Unit(a, q), normal, Uv(q));
                }

                for (int k = 0; k < ring.Length; k++)
                {
                    Triangle(middle, middle + 1 + k, middle + 1 + ((k + 1) % ring.Length));
                }
            }

            private static Vector3 At(float a, Vector2 across) => new Vector3(a, across.X, across.Y);

            // The face's area vector, its points as (axis, u, v): that order is right-handed, u × v = axis.
            private static Vector3 Area(Vector3[] p)
                => p.Length == 3 ? Vector3.Cross(p[1] - p[0], p[2] - p[0]) : Vector3.Cross(p[2] - p[0], p[3] - p[1]);

            private static Vector3 UnitArea(Vector3[] p) => Area(p);

            private static T[] Distinct<T>(T[] ring)
                where T : struct, IEquatable<T>
            {
                var kept = new List<T>(ring.Length);
                for (int i = 0; i < ring.Length; i++)
                {
                    if (!ring[i].Equals(ring[(i + 1) % ring.Length]))
                    {
                        kept.Add(ring[i]);
                    }
                }

                return kept.ToArray();
            }
        }
    }
}
