// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a face of a hull detail is made of.</summary>
    public enum HullPart : byte
    {
        /// <summary>The plate a bell is mounted on, in the hull's paint, a little darker.</summary>
        Mount = 0,

        /// <summary>The bell's outside.</summary>
        Bell = 1,

        /// <summary>The collar and the rim, darker metal.</summary>
        Rim = 2,

        /// <summary>The bell's inside.</summary>
        Lining = 3,

        /// <summary>The glowing bottom of the bell.</summary>
        Throat = 4,

        /// <summary>A raised plate, in the colour of the blocks under it.</summary>
        Plate = 5,

        /// <summary>The dark bottom of a vent.</summary>
        VentFloor = 6,
    }

    /// <summary>One face of a hull detail: a quad, or a triangle when <see cref="D"/> repeats <see cref="C"/>. The corners run so that
    /// (B − A) × (C − A) points out of the solid, as the mesher's faces do. Positions are in hull cells.</summary>
    public readonly struct HullQuad
    {
        public HullQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, HullPart part, float shadeAb, float shadeCd)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            Part = part;
            ShadeAb = shadeAb;
            ShadeCd = shadeCd;
        }

        public Vector3 A { get; }

        public Vector3 B { get; }

        public Vector3 C { get; }

        public Vector3 D { get; }

        public HullPart Part { get; }

        /// <summary>Brightness of the corners A and B, and of C and D (1 = plain). On the throat: the glow, 0..1.</summary>
        public float ShadeAb { get; }

        public float ShadeCd { get; }

        public bool IsTriangle => C == D;
    }

    /// <summary>
    /// The faces of bells (#4763) and raised plates (#4764), by level (docs/developer/LOOK.md). Soft edges are narrow cut faces, as on the
    /// blocks themselves; the mesher gives every face its flat normal.
    /// </summary>
    public static class HullDetailGeometry
    {
        /// <summary>How far a plate stands off the sides, the bow, the stern and the belly: about an eighth of a block.</summary>
        public const float PlateHeight = 0.12f;

        /// <summary>On top it is lower: people walk there, and their feet are on the block.</summary>
        public const float PlateHeightTop = 0.05f;

        /// <summary>The bare strip around a plate, one step of the 8-pixel raster.</summary>
        public const float PlateInset = 1f / 8f;

        private const float SoftCut = 0.03f;
        private const float MountHeight = 0.05f, MountInset = 1f / 16f;
        private const float ThroatDepth = 0.09f;

        /// <summary>How far the bell of an opening of w × h cells reaches astern.</summary>
        public static float BellLength(int w, int h) => Math.Min(0.38f + (0.14f * Math.Min(w, h)), 0.9f);

        // ---------------------------------------------------------------- the bell

        public static void AddBell(List<HullQuad> to, in HullBell bell, HullDetailLevel level)
        {
            var ring = new Ring(bell, Segments(level, Math.Min(bell.W, bell.H)));
            float length = BellLength(bell.W, bell.H);
            if (level == HullDetailLevel.Potato)
            {
                ring.Tube(to, HullPart.Rim, 0f, 0.7f, length, 0.94f, 0.8f, 1f);
                ring.Tube(to, HullPart.Rim, length, 0.94f, length, 0.74f, 1f, 1f);
                ring.Tube(to, HullPart.Lining, length, 0.74f, ThroatDepth, 0.6f, 0.8f, 0.4f);
                ring.Disc(to, HullPart.Throat, ThroatDepth, 0.6f);
                return;
            }

            AddMount(to, bell);
            float lip = length - 0.1f;
            ring.Tube(to, HullPart.Rim, MountHeight, 0.78f, 0.15f, 0.78f, 0.75f, 0.95f);
            if (level == HullDetailLevel.Low)
            {
                ring.Tube(to, HullPart.Bell, 0.15f, 0.78f, lip, 0.88f, 0.75f, 1f);
                ring.Tube(to, HullPart.Rim, lip, 0.88f, lip, 0.95f, 0.75f, 0.9f); // the rim's front: without it one looks in behind the rim
                ring.Tube(to, HullPart.Rim, lip, 0.95f, length, 0.95f, 0.9f, 1f);
                ring.Tube(to, HullPart.Rim, length, 0.95f, length, 0.8f, 1f, 1f);
                ring.Tube(to, HullPart.Lining, length, 0.8f, ThroatDepth, 0.5f, 0.85f, 0.35f);
                ring.Disc(to, HullPart.Throat, ThroatDepth, 0.5f);
                return;
            }

            float waist = 0.15f + ((lip - 0.15f) * 0.45f);
            ring.Tube(to, HullPart.Rim, 0.15f, 0.78f, 0.17f, 0.6f, 0.95f, 0.7f);
            ring.Tube(to, HullPart.Bell, 0.17f, 0.6f, waist, 0.76f, 0.7f, 0.9f);
            ring.Tube(to, HullPart.Bell, waist, 0.76f, lip, 0.88f, 0.9f, 1f);
            ring.Tube(to, HullPart.Rim, lip, 0.88f, lip + 0.03f, 0.96f, 0.85f, 1f);
            ring.Tube(to, HullPart.Rim, lip + 0.03f, 0.96f, length - 0.03f, 0.96f, 1f, 1f);
            ring.Tube(to, HullPart.Rim, length - 0.03f, 0.96f, length, 0.9f, 1.05f, 1.1f);
            ring.Tube(to, HullPart.Rim, length, 0.9f, length - 0.02f, 0.8f, 1.1f, 1f);
            ring.Tube(to, HullPart.Lining, length - 0.02f, 0.8f, length * 0.5f, 0.7f, 0.9f, 0.6f);
            ring.Tube(to, HullPart.Lining, length * 0.5f, 0.7f, ThroatDepth, 0.5f, 0.6f, 0.35f);
            ring.Disc(to, HullPart.Throat, ThroatDepth, 0.5f);
        }

        private static int Segments(HullDetailLevel level, int size)
        {
            bool soft = level >= HullDetailLevel.Medium;
            int segments = soft ? 12 + (4 * Math.Min(size - 1, 3)) : size > 2 && level != HullDetailLevel.Potato ? 12 : 8;
            return segments;
        }

        /// <summary>The mounting plate: a flat box over the engine's whole rear.</summary>
        private static void AddMount(List<HullQuad> to, in HullBell bell)
        {
            var frame = new Frame(new Vector3(bell.X, bell.Y, bell.Z), HullFaces.Stern); // A runs up, B across
            AddBox(to, frame, new Slab(MountInset, bell.H - MountInset, MountInset, bell.W - MountInset, 0f, MountHeight), HullPart.Mount, 1f, soft: false);
        }

        /// <summary>The outline of a bell: a circle, or for an opening that is not square two half circles with straight sides between
        /// them. Radii are shares of half the short side.</summary>
        private readonly struct Ring
        {
            private readonly Vector3 _centre;
            private readonly float _radius, _straightX, _straightY;
            private readonly int _segments;

            public Ring(in HullBell bell, int segments)
            {
                float hw = bell.W * 0.5f, hh = bell.H * 0.5f;
                _centre = new Vector3(bell.X + hw, bell.Y + hh, bell.Z);
                _radius = Math.Min(hw, hh);
                _straightX = hw - _radius;
                _straightY = hh - _radius;
                _segments = segments;
            }

            /// <summary>The faces between two rings, each at a depth astern and with a radius. They look outward when the depth grows (or
            /// the ring narrows at the same depth: a face that looks astern), inward when it shrinks.</summary>
            public void Tube(List<HullQuad> to, HullPart part, float depth0, float radius0, float depth1, float radius1, float shade0, float shade1)
            {
                for (int i = 0; i < _segments; i++)
                {
                    to.Add(new HullQuad(At(i + 1, depth0, radius0), At(i, depth0, radius0), At(i, depth1, radius1), At(i + 1, depth1, radius1),
                        part, shade0, shade1));
                }
            }

            public void Disc(List<HullQuad> to, HullPart part, float depth, float radius)
            {
                var middle = _centre - new Vector3(0f, 0f, depth);
                for (int i = 0; i < _segments; i++)
                {
                    to.Add(new HullQuad(At(i + 1, depth, radius), At(i, depth, radius), middle, middle, part, 0.45f, 1f));
                }
            }

            /// <summary>Seen from astern the points run around the bell; half a step off, so no point lies on an axis.</summary>
            private Vector3 At(int i, float depth, float radius)
            {
                double angle = ((i % _segments) + 0.5) * 2.0 * Math.PI / _segments;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle), r = radius * _radius;
                return new Vector3(
                    _centre.X + (Math.Sign(cos) * _straightX) + (cos * r),
                    _centre.Y + (Math.Sign(sin) * _straightY) + (sin * r),
                    _centre.Z - depth);
            }
        }

        // ---------------------------------------------------------------- the plates

        public static void AddPlate(List<HullQuad> to, in HullPlate plate, HullDetailLevel level)
        {
            bool soft = level == HullDetailLevel.High;
            float height = plate.Face == HullFaces.Up ? PlateHeightTop : PlateHeight;
            var frame = new Frame(new Vector3(plate.X, plate.Y, plate.Z), plate.Face);
            var whole = new Slab(PlateInset, plate.A - PlateInset, PlateInset, plate.B - PlateInset, 0f, height);
            switch (plate.Pattern)
            {
                case HullPlatePattern.Groove:
                    float cut = plate.Turned ? 1f : plate.A - 1f; // a block joint, so the groove lies in the raster
                    AddBox(to, frame, whole.WithA(whole.A0, cut - (1f / 16f)), HullPart.Plate, 1f, soft);
                    AddBox(to, frame, whole.WithA(cut + (1f / 16f), whole.A1), HullPart.Plate, 1f, soft);
                    break;
                case HullPlatePattern.Vent:
                    AddVent(to, frame, whole, plate.Turned, soft);
                    break;
                case HullPlatePattern.Step:
                    AddBox(to, frame, whole, HullPart.Plate, 1f, soft);
                    AddBox(to, frame, new Slab(whole.A0 + (2f / 8f), whole.A1 - (2f / 8f), whole.B0 + (2f / 8f), whole.B1 - (2f / 8f), height, height * 1.4f),
                        HullPart.Plate, 1.05f, soft);
                    break;
                default:
                    AddBox(to, frame, whole, HullPart.Plate, 1f, soft);
                    break;
            }
        }

        /// <summary>A slab with three slats at one end: the slats stand in a dark opening of six raster steps.</summary>
        private static void AddVent(List<HullQuad> to, in Frame frame, Slab whole, bool turned, bool soft)
        {
            const float step = 1f / 8f;
            float vent0 = turned ? whole.A0 : whole.A1 - (6f * step), vent1 = vent0 + (6f * step);
            AddBox(to, frame, turned ? whole.WithA(vent1, whole.A1) : whole.WithA(whole.A0, vent0), HullPart.Plate, 1f, soft);
            float low = whole.Top * 0.12f;
            to.Add(frame.Face(new Vector3(vent0, whole.B0, low), new Vector3(vent1, whole.B0, low), new Vector3(vent1, whole.B1, low),
                new Vector3(vent0, whole.B1, low), HullPart.VentFloor, 1f, 1f));
            for (int i = 0; i < 3; i++)
            {
                float a = vent0 + (((2 * i) + (turned ? 0 : 1)) * step);
                AddBox(to, frame, new Slab(a, a + step, whole.B0, whole.B1, 0f, whole.Top * 0.75f), HullPart.Plate, 0.92f, soft: false);
            }
        }

        /// <summary>A box in a face's own axes: along A, along B, and out of the face.</summary>
        private readonly struct Slab
        {
            public Slab(float a0, float a1, float b0, float b1, float foot, float top)
            {
                A0 = a0;
                A1 = a1;
                B0 = b0;
                B1 = b1;
                Foot = foot;
                Top = top;
            }

            public float A0 { get; }

            public float A1 { get; }

            public float B0 { get; }

            public float B1 { get; }

            public float Foot { get; }

            public float Top { get; }

            public Slab WithA(float a0, float a1) => new Slab(a0, a1, B0, B1, Foot, Top);
        }

        /// <summary>The five visible sides of a box, its foot darker (it stands on the hull); with soft edges its top is cut all
        /// around.</summary>
        private static void AddBox(List<HullQuad> to, in Frame frame, in Slab s, HullPart part, float shade, bool soft)
        {
            float cut = soft ? Math.Min(SoftCut, (s.Top - s.Foot) * 0.6f) : 0f;
            float edge = s.Top - cut;
            float dark = shade * 0.7f, side = shade * 0.92f;
            for (int i = 0; i < 4; i++)
            {
                var (p, q) = Side(s, i, 0f);
                to.Add(frame.Face(new Vector3(p, s.Foot), new Vector3(q, s.Foot), new Vector3(q, edge), new Vector3(p, edge), part, dark, side));
                if (soft)
                {
                    var (pi, qi) = Side(s, i, cut);
                    to.Add(frame.Face(new Vector3(p, edge), new Vector3(q, edge), new Vector3(qi, s.Top), new Vector3(pi, s.Top), part, side, shade * 1.08f));
                }
            }

            to.Add(frame.Face(new Vector3(s.A0 + cut, s.B0 + cut, s.Top), new Vector3(s.A1 - cut, s.B0 + cut, s.Top),
                new Vector3(s.A1 - cut, s.B1 - cut, s.Top), new Vector3(s.A0 + cut, s.B1 - cut, s.Top), part, shade, shade));
        }

        /// <summary>One of the four edges of a slab, drawn in by <paramref name="cut"/>, running around it.</summary>
        private static (Vector2 P, Vector2 Q) Side(in Slab s, int i, float cut)
        {
            float a0 = s.A0 + cut, a1 = s.A1 - cut, b0 = s.B0 + cut, b1 = s.B1 - cut;
            return i switch
            {
                0 => (new Vector2(a0, b0), new Vector2(a1, b0)),
                1 => (new Vector2(a1, b0), new Vector2(a1, b1)),
                2 => (new Vector2(a1, b1), new Vector2(a0, b1)),
                _ => (new Vector2(a0, b1), new Vector2(a0, b0)),
            };
        }

        /// <summary>Puts a face's own coordinates (along A, along B, outward) into the hull. On three of the six sides that turns the
        /// corners around, so the frame swaps them back.</summary>
        private readonly struct Frame
        {
            private readonly Vector3 _origin, _a, _b, _n;
            private readonly bool _flip;

            public Frame(Vector3 cell, int face)
            {
                HullFaces.Axes(face, out var along, out var across);
                var normal = HullFaces.Normal(face);
                _a = new Vector3(along.X, along.Y, along.Z);
                _b = new Vector3(across.X, across.Y, across.Z);
                _n = new Vector3(normal.X, normal.Y, normal.Z);
                _origin = cell + Vector3.Max(_n, Vector3.Zero);
                _flip = Vector3.Dot(Vector3.Cross(_a, _b), _n) < 0f;
            }

            public HullQuad Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, HullPart part, float shadeAb, float shadeCd)
                => _flip
                    ? new HullQuad(Put(b), Put(a), Put(d), Put(c), part, shadeAb, shadeCd)
                    : new HullQuad(Put(a), Put(b), Put(c), Put(d), part, shadeAb, shadeCd);

            private Vector3 Put(Vector3 p) => _origin + (_a * p.X) + (_b * p.Y) + (_n * p.Z);
        }
    }
}
