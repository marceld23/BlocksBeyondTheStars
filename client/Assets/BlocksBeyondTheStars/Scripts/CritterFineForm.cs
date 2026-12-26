// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The modelling table of the finer micro-fauna (<see cref="CritterFineBodies"/>): rounded bodies drawn along a line of rings,
    /// wings and fins from an outline, legs, feelers, eyes. A form knows no colour. Every point holds shares of the critter's five
    /// tones (<see cref="Ink"/>), so one form serves every individual and every world.
    /// The brush (<see cref="Skin"/>, <see cref="Move"/>) stays as set until it is set again.
    /// </summary>
    internal sealed class CritterFineForm
    {
        // The patterns and the ways to move, as CritterFine.shader reads them.
        public const float Plain = 0f, Veins = 1f, Clear = 5f, Rays = 6f, Shell = 8f, Dots = 9f, Scales = 10f, Cracks = 11f,
            EyeBead = 12f, Core = 13f, Fuzz = 14f, Facet = 15f, Bell = 16f, Spots = 17f;

        public const float Wag = 2f, Leg = 3f, Kick = 4f, Draw = 5f, Hang = 6f, Orbit = 7f, Creep = 8f, Sidle = 9f;

        public readonly List<Vector3> Verts = new List<Vector3>(1024);
        public readonly List<Vector3> Normals = new List<Vector3>(1024);
        public readonly List<Ink> Inks = new List<Ink>(1024);
        public readonly List<Vector4> Parts = new List<Vector4>(1024);
        public readonly List<Vector4> Beats = new List<Vector4>(1024);
        public readonly List<Vector4> Skins = new List<Vector4>(1024);
        public readonly List<int> Tris = new List<int>(2048);

        private float _pattern, _gloss;
        private Vector4 _part, _beat;

        /// <summary>One ring of a body: its middle, its half width and half height, its tone above and below, and how much of the
        /// brush's motion it takes.</summary>
        public readonly struct Ring
        {
            public readonly Vector3 At;
            public readonly float Wide, High, Weight;
            public readonly Ink Top, Under;

            public Ring(Vector3 at, float wide, float high, Ink top, Ink under, float weight = 1f)
            {
                At = at;
                Wide = wide;
                High = high;
                Top = top;
                Under = under;
                Weight = weight;
            }
        }

        public void Begin()
        {
            Verts.Clear();
            Normals.Clear();
            Inks.Clear();
            Parts.Clear();
            Beats.Clear();
            Skins.Clear();
            Tris.Clear();
            Skin(Plain);
            Still();
        }

        public void Skin(float pattern, float gloss = 0f)
        {
            _pattern = pattern;
            _gloss = gloss;
        }

        public void Still()
        {
            _part = Vector4.zero;
            _beat = Vector4.zero;
        }

        /// <summary>How the next parts move: the shader's kind of motion, its hinge and its beat (CritterFine.shader).</summary>
        public void Move(float kind, float hingeA, float hingeB, Vector4 beat)
        {
            _part = new Vector4(kind, 1f, hingeA, hingeB);
            _beat = beat;
        }

        public void Move(float kind, Vector4 beat) => Move(kind, 0f, 0f, beat);

        private void Add(Vector3 at, Vector3 normal, in Ink ink, float weight, float u, float v)
        {
            Verts.Add(at);
            Normals.Add(normal);
            Inks.Add(ink);
            Parts.Add(new Vector4(_part.x, weight, _part.z, _part.w));
            Beats.Add(_beat);
            Skins.Add(new Vector4(u, v, _pattern, _gloss));
        }

        /// <summary>A rounded body through its rings, first to last. <paramref name="up"/> is where a ring's height points
        /// (roughly); <paramref name="flat"/> squeezes the lower half, for whatever lies on the ground. A ring of no width closes
        /// the body in a point.</summary>
        public void Loft(IReadOnlyList<Ring> rings, int sides, Vector3 up, float flat = 1f)
        {
            int first = Verts.Count, count = rings.Count, row = sides + 1;
            for (int r = 0; r < count; r++)
            {
                Ring ring = rings[r];
                Ring before = rings[Mathf.Max(r - 1, 0)], after = rings[Mathf.Min(r + 1, count - 1)];
                Vector3 way = after.At - before.At;
                float length = Mathf.Max(way.magnitude, 1e-5f);
                Vector3 ahead = way / length;
                Vector3 right = Vector3.Cross(up, ahead).normalized;
                Vector3 high = Vector3.Cross(ahead, right);
                float slope = ((after.Wide + after.High) - (before.Wide + before.High)) * 0.5f / length;
                for (int s = 0; s <= sides; s++)
                {
                    float around = ((float)s / sides) - 0.5f; // 0 on top, the seam below
                    float sin = Mathf.Sin(around * Mathf.PI * 2f), cos = Mathf.Cos(around * Mathf.PI * 2f);
                    float down = cos < 0f ? flat : 1f;
                    Vector3 off = (right * (sin * ring.Wide)) + (high * (cos * ring.High * down));
                    Vector3 normal = (right * (sin * Mathf.Max(ring.High * down, 1e-3f))) + (high * (cos * Mathf.Max(ring.Wide, 1e-3f)));
                    normal = (normal.normalized - (ahead * Mathf.Clamp(slope, -4f, 4f))).normalized;
                    Ink ink = Ink.Between(ring.Under, ring.Top, Mathf.SmoothStep(0f, 1f, (cos + 0.35f) / 0.7f));
                    Add(ring.At + off, normal, ink, ring.Weight, around, (float)r / (count - 1));
                }
            }

            for (int r = 0; r < count - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + (r * row) + s, b = a + row;
                    if (rings[r].Wide > 1e-4f) Triangle(a, b, a + 1);
                    if (rings[r + 1].Wide > 1e-4f) Triangle(a + 1, b, b + 1);
                }
            }
        }

        private void Triangle(int a, int b, int c)
        {
            Tris.Add(a);
            Tris.Add(b);
            Tris.Add(c);
        }

        /// <summary>A ball of three half axes, its poles before and behind (<paramref name="upright"/>: above and below).</summary>
        public void Ball(Vector3 at, Vector3 half, Ink top, Ink under, int sides = 6, int rows = 4, bool upright = false, float weight = 1f)
        {
            var rings = new Ring[rows + 1];
            for (int r = 0; r <= rows; r++)
            {
                float angle = Mathf.PI * r / rows;
                float along = -Mathf.Cos(angle), round = r == 0 || r == rows ? 0f : Mathf.Sin(angle);
                rings[r] = upright
                    ? new Ring(at + new Vector3(0f, along * half.y, 0f), half.x * round, half.z * round, Ink.Between(under, top, r / (float)rows), Ink.Between(under, top, r / (float)rows), weight)
                    : new Ring(at + new Vector3(0f, 0f, along * half.z), half.x * round, half.y * round, top, under, weight);
            }

            Loft(rings, sides, upright ? Vector3.forward : Vector3.up);
        }

        /// <summary>A thin round line through points: a leg, a feeler, a thread, a spine. Its motion grows from
        /// <paramref name="root"/> at the first point to 1 at the last.</summary>
        public void Strand(Vector3[] points, float[] radii, Ink from, Ink to, int sides = 3, float root = 0f)
        {
            var rings = new Ring[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                float t = (float)i / (points.Length - 1);
                Ink ink = Ink.Between(from, to, t);
                rings[i] = new Ring(points[i], radii[i], radii[i], ink, ink, Mathf.Lerp(root, 1f, t));
            }

            Vector3 way = points[points.Length - 1] - points[0];
            Loft(rings, sides, Mathf.Abs(way.y) > Mathf.Abs(way.x) + Mathf.Abs(way.z) ? Vector3.forward : Vector3.up);
        }

        /// <summary>A walking leg of two parts. <paramref name="gait"/> = its place in the stride (0..1); <paramref name="swing"/>
        /// in radians about the hip.</summary>
        public void WalkingLeg(Vector3 hip, Vector3 knee, Vector3 foot, float thick, Ink ink, Ink tip, float gait, float swing)
        {
            Vector4 part = _part, beat = _beat;
            Move(Leg, hip.x, hip.z, new Vector4(gait, swing, 0.09f, 0f));
            Strand(new[] { hip, knee, foot }, new[] { thick, thick * 0.8f, 0f }, ink, tip);
            _part = part;
            _beat = beat;
        }

        /// <summary>Three or four pairs of legs, in the gait of insects and spiders: neighbours and opposites take turns.</summary>
        public void Legs(float[] places, Vector3 hip, Vector3 knee, Vector3 foot, float fan, float thick, Ink ink, Ink tip, float swing = 0.50f)
        {
            float middle = (places[0] + places[places.Length - 1]) * 0.5f;
            for (int i = 0; i < places.Length; i++)
            {
                float z = places[i], spread = (z - middle) * fan;
                for (int side = -1; side <= 1; side += 2)
                {
                    float gait = ((i & 1) == 0) == (side > 0) ? 0f : 0.5f;
                    WalkingLeg(new Vector3(side * hip.x, hip.y, z), new Vector3(side * knee.x, knee.y, z + (spread * 0.6f) + knee.z),
                        new Vector3(side * foot.x, foot.y, z + spread + foot.z), thick, ink, tip, gait + (i * 0.06f), swing);
                }
            }
        }

        /// <summary>An eye: a dark bead looking along <paramref name="look"/>, in a ring of its own tone if
        /// <paramref name="iris"/> is given.</summary>
        public void Eye(Vector3 at, Vector3 look, float radius, Ink ink, Ink? iris = null)
        {
            float pattern = _pattern, gloss = _gloss;
            Skin(EyeBead);
            Vector3 way = look.normalized;
            Cap(at, way, radius, 1.80f, iris.HasValue ? 0.92f : 1.10f, iris ?? ink);
            Cap(at, way, radius, iris.HasValue ? 0.92f : 1.10f, 0.48f, ink);
            Cap(at, way, radius, 0.48f, 0f, ink);
            Skin(pattern, gloss);
        }

        /// <summary>Both eyes of a head.</summary>
        public void Eyes(Vector3 right, Vector3 look, float radius, Ink ink, Ink? iris = null)
        {
            Eye(right, look, radius, ink, iris);
            Eye(new Vector3(-right.x, right.y, right.z), new Vector3(-look.x, look.y, look.z), radius, ink, iris);
        }

        // One zone of a ball between two angles from its pole, with the ball's own normals: an eye is small, but its point of light
        // shows every edge.
        private void Cap(Vector3 at, Vector3 pole, float radius, float from, float to, Ink ink)
        {
            const int sides = 8;
            int first = Verts.Count;
            Vector3 right = Vector3.Cross(Mathf.Abs(pole.y) > 0.8f ? Vector3.forward : Vector3.up, pole).normalized, up = Vector3.Cross(pole, right);
            for (int r = 0; r < 2; r++)
            {
                float angle = r == 0 ? from : to;
                for (int s = 0; s <= sides; s++)
                {
                    float around = Mathf.PI * 2f * s / sides;
                    Vector3 normal = (pole * Mathf.Cos(angle)) + (((right * Mathf.Cos(around)) + (up * Mathf.Sin(around))) * Mathf.Sin(angle));
                    Add(at + (normal * radius), normal, ink, 0f, (float)s / sides, r);
                }
            }

            for (int s = 0; s < sides; s++)
            {
                int a = first + s, b = a + sides + 1;
                Triangle(a, b, a + 1);
                if (to > 0f) Triangle(a + 1, b, b + 1);
            }
        }

        /// <summary>Lays the pattern of everything since <paramref name="from"/> flat over it, as seen from above: for a broad thin
        /// body whose own places run from its middle to its rim.</summary>
        public void Flat(int from, float across, float along)
        {
            for (int i = from; i < Skins.Count; i++)
            {
                Skins[i] = new Vector4(Verts[i].x * across, (Verts[i].z * along) + 0.5f, Skins[i].z, Skins[i].w);
            }
        }

        /// <summary>A pair of feelers from the head: out over a bend to their tips, with a small club if <paramref name="club"/> is
        /// above 0.</summary>
        public void Feelers(Vector3 root, Vector3 bend, Vector3 tip, float thick, Ink ink, float club = 0f)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = new Vector3(side * root.x, root.y, root.z), b = new Vector3(side * bend.x, bend.y, bend.z), c = new Vector3(side * tip.x, tip.y, tip.z);
                if (club <= 0f)
                {
                    Strand(new[] { a, b, c }, new[] { thick, thick * 0.8f, 0f }, ink, ink);
                }
                else
                {
                    Vector3 way = (c - b).normalized;
                    Strand(new[] { a, b, c, c + (way * club), c + (way * club * 2.2f) }, new[] { thick, thick * 0.75f, thick * 0.7f, club * 0.62f, 0f }, ink, ink);
                }
            }
        }

        /// <summary>A pair of wings from an outline (x = out from the body, y = along it), front edge first, both roots at the body.
        /// They are cupped a little and beat about their hinge; <paramref name="beat"/> = phase, speed, highest and lowest angle.</summary>
        public void Wings(Vector2[] outline, Vector2 root, float hingeX, float hingeY, float cup, Ink inner, Ink outer, Vector4 beat)
        {
            Vector2[] round = Rounded(outline);
            for (int side = -1; side <= 1; side += 2)
            {
                Move(side, side * hingeX, hingeY, beat);
                Wing(round, root, side, hingeY, cup, inner, outer);
            }

            Still();
        }

        // One more point between every two, on the curve through their neighbours.
        private static Vector2[] Rounded(Vector2[] line)
        {
            int n = line.Length;
            var round = new Vector2[(n * 2) - 1];
            for (int i = 0; i < n; i++)
            {
                round[i * 2] = line[i];
                if (i < n - 1)
                {
                    Vector2 before = line[Mathf.Max(i - 1, 0)], after = line[Mathf.Min(i + 2, n - 1)];
                    round[(i * 2) + 1] = ((line[i] + line[i + 1]) * 0.5625f) - ((before + after) * 0.0625f);
                }
            }

            return round;
        }

        private void Wing(Vector2[] outline, Vector2 root, int side, float height, float cup, Ink inner, Ink outer)
        {
            int first = Verts.Count, n = outline.Length;
            float reach = 0f;
            foreach (Vector2 p in outline) reach = Mathf.Max(reach, p.x);

            Vector3 Place(Vector2 p)
            {
                float t = p.x / reach;
                return new Vector3(side * p.x, height + (cup * t * (1.6f - (1.9f * t))), p.y);
            }

            Vector3 Up(Vector2 p)
            {
                float t = p.x / reach;
                return new Vector3(-side * cup * (1.6f - (3.8f * t)) / reach, 1f, 0f).normalized;
            }

            Add(Place(root), Up(root), inner, 0f, 0f, 0.5f);
            for (int ring = 1; ring <= 2; ring++)
            {
                float t = ring == 1 ? 0.52f : 1f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = Vector2.Lerp(root, outline[i], t);
                    Add(Place(p), Up(p), Ink.Between(inner, outer, ring == 1 ? 0.45f : 1f), p.x / reach, t, (float)i / (n - 1));
                }
            }

            for (int i = 0; i < n - 1; i++)
            {
                int a = first + 1 + i, b = a + n;
                Triangle(first, a, a + 1);
                Triangle(a, b, b + 1);
                Triangle(a, b + 1, a + 1);
            }
        }

        /// <summary>A thin sheet between a root line and a tip line of the same number of points: a fin, a frill, a feather.</summary>
        public void Sheet(Vector3[] root, Vector3[] tip, Ink from, Ink to, float rootWeight = 1f, float tipWeight = 1f)
        {
            int first = Verts.Count, n = root.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 along = root[Mathf.Min(i + 1, n - 1)] - root[Mathf.Max(i - 1, 0)];
                Vector3 normal = Vector3.Cross(along + (tip[Mathf.Min(i + 1, n - 1)] - tip[Mathf.Max(i - 1, 0)]), tip[i] - root[i]).normalized;
                float u = (float)i / (n - 1);
                Add(root[i], normal, from, rootWeight, u, 0f);
                Add(tip[i], normal, to, tipWeight, u, 1f);
            }

            for (int i = 0; i < n - 1; i++)
            {
                int a = first + (i * 2);
                Triangle(a, a + 1, a + 3);
                Triangle(a, a + 3, a + 2);
            }
        }

        /// <summary>One flat plate, both sides seen: a shard, a spoke's tuft.</summary>
        public void Plate(Vector3 a, Vector3 b, Vector3 c, Ink inner, Ink outer)
        {
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            int first = Verts.Count;
            Add(a, normal, inner, 1f, 0f, 0f);
            Add(b, normal, outer, 1f, 0.5f, 1f);
            Add(c, normal, outer, 1f, 1f, 1f);
            Triangle(first, first + 1, first + 2);
        }

        /// <summary>A swimmer's body bends: everything since <paramref name="from"/> that has no motion of its own sways in one wave,
        /// little at the head (z = <paramref name="head"/>) and fully at the tail.</summary>
        public void Bend(int from, float head, float tail, float least, Vector4 beat)
        {
            for (int i = from; i < Verts.Count; i++)
            {
                if (Parts[i].x == 0f)
                {
                    float t = Mathf.Clamp01((Verts[i].z - head) / (tail - head));
                    Parts[i] = new Vector4(Wag, Mathf.Lerp(least, 1f, t * t), 0f, 0f);
                    Beats[i] = beat;
                }
            }
        }
    }

    /// <summary>A tone as shares of the critter's own five: no form holds a colour. <see cref="Glow"/> = how much of its kind's light
    /// the place gives.</summary>
    internal readonly struct Ink
    {
        public readonly float Main, Light, Dark, Pale, Glow;

        public Ink(float main, float light, float dark, float pale, float glow)
        {
            Main = main;
            Light = light;
            Dark = dark;
            Pale = pale;
            Glow = glow;
        }

        public static Ink M => new Ink(1f, 0f, 0f, 0f, 0f);

        public static Ink L => new Ink(0f, 1f, 0f, 0f, 0f);

        public static Ink D => new Ink(0f, 0f, 1f, 0f, 0f);

        public static Ink P => new Ink(0f, 0f, 0f, 1f, 0f);

        /// <summary>The same tone, darker (under 1) or brighter.</summary>
        public Ink By(float f) => new Ink(Main * f, Light * f, Dark * f, Pale * f, Glow);

        /// <summary>The same tone giving light.</summary>
        public Ink Lit(float glow = 1f) => new Ink(Main, Light, Dark, Pale, glow);

        public static Ink Between(in Ink a, in Ink b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Ink(Mathf.Lerp(a.Main, b.Main, t), Mathf.Lerp(a.Light, b.Light, t), Mathf.Lerp(a.Dark, b.Dark, t),
                Mathf.Lerp(a.Pale, b.Pale, t), Mathf.Lerp(a.Glow, b.Glow, t));
        }
    }
}
