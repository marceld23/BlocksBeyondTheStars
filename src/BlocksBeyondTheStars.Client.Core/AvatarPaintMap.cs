// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Which edge of its strip the front lip of a helmet bar runs past (#1776): the lip shows a band of the strip
    /// again, so a painted helmet frames the face in the painting.</summary>
    public enum PaintLip : byte
    {
        None,

        /// <summary>The right bar: its outer edge meets the strip's right edge.</summary>
        OuterRight,

        /// <summary>The left bar: its outer edge meets the strip's left edge.</summary>
        OuterLeft,

        /// <summary>The chin: its outer edge meets the strip's upper edge.</summary>
        OuterTop,

        /// <summary>The top: its outer edge meets the strip's lower edge.</summary>
        OuterBottom,
    }

    /// <summary>One box of the figure as the body paintings know it: where it sat, and how big it was, in the frame of its part
    /// (the body root, a shoulder, a hip, the head) when the skins were painted.</summary>
    public sealed class PaintedBox
    {
        internal PaintedBox(string name, int part, int row, Vector3 center, Vector3 size, int lipChunk = -1, PaintLip lip = PaintLip.None)
        {
            Name = name;
            Part = part;
            Row = row;
            Center = center;
            Size = size;
            LipChunk = lipChunk;
            Lip = lip;
        }

        /// <summary>The name of the figure's cube.</summary>
        public string Name { get; }

        /// <summary>The painted part (<see cref="BodyPaint"/>).</summary>
        public int Part { get; }

        /// <summary>0 = a part with one row, or the left limb; 1 = the right limb.</summary>
        public int Row { get; }

        public Vector3 Center { get; }

        public Vector3 Size { get; }

        /// <summary>The strip chunk the box's front goes on with (the bars round the open helmet), -1 = none.</summary>
        public int LipChunk { get; }

        public PaintLip Lip { get; }
    }

    /// <summary>
    /// Where a body painting lies on the figure (#874, #4774). A painting is laid over a box round its whole part (the torso, one
    /// arm, one leg, the helmet), seen straight on from each side; every cube of the part shows the piece of the painting that is in
    /// front of it. <b>These boxes are fixed for good:</b> they are the figure the skins were painted on. They are numbers of their
    /// own and not taken from the figure's cubes, so a longer limb, a new joint or another edge never moves a dot. A cube with
    /// another shape is registered with the place its shape has now, in the same frame, and reads the same painting there.
    /// <c>AvatarPaintMapTests</c> holds every number.
    /// </summary>
    public static class AvatarPaintMap
    {
        /// <summary>How much of a strip the lip of a helmet bar shows again.</summary>
        private const float LipBand = 0.125f;

        private static readonly PaintedBox[] All = Build();

        private static readonly (Vector3 Min, Vector3 Max)[] Bounds = BuildBounds();

        // Strip chunks per face (+x, -x, +y, -y, +z, -z), -1 = none. The figure faces +z, so its own left is -x. Seen from in front,
        // the strip runs on from the front round its left side, the back and its right side (#2750).
        private static readonly int[] TorsoOrLeft = { 3, 1, -1, -1, 0, 2 };
        private static readonly int[] RightLimb = { 5, 7, -1, -1, 4, 6 };        // its outer side is +x
        private static readonly int[] HelmetShell = { 2, 0, 4, 3, -1, 1 };       // left, back, right, chin, top; open in front

        /// <summary>Every painted box of the figure.</summary>
        public static IReadOnlyList<PaintedBox> Boxes => All;

        /// <summary>The painted box of the cube <paramref name="name"/>. The caps on the arms (#4775) show the piece of the torso's
        /// painting that the shoulder blocks showed.</summary>
        public static PaintedBox Of(string name)
        {
            name = name == "ShoulderCapL" ? "ShoulderL" : name == "ShoulderCapR" ? "ShoulderR" : name;
            foreach (var box in All)
            {
                if (box.Name == name)
                {
                    return box;
                }
            }

            throw new ArgumentException("no painted box is named " + name, nameof(name));
        }

        /// <summary>The box the painting of a part (and limb) is laid over, in the part's frame.</summary>
        public static (Vector3 Min, Vector3 Max) BoundsOf(int part, int row) => Bounds[(part * 2) + row];

        /// <summary>The strip chunk each side of a cube shows (+x, -x, +y, -y, +z, -z); -1 = none: a top or a bottom goes on with
        /// its sides (#3178), the open front of the helmet has its lips. Do not change the array.</summary>
        public static int[] ChunksOf(int part, int row)
            => part == BodyPaint.Helmet ? HelmetShell : part == BodyPaint.Torso || row == 0 ? TorsoOrLeft : RightLimb;

        /// <summary>How far across its chunk (0 to 1, to the observer's right, #2750) a point is seen on a face; <paramref name="min"/>
        /// and <paramref name="max"/> are the box the painting is laid over.</summary>
        public static float Across(int face, Vector3 p, Vector3 min, Vector3 max) => face switch
        {
            0 => InverseLerp(min.Z, max.Z, p.Z),
            1 => InverseLerp(max.Z, min.Z, p.Z),
            5 => Fraction(p.X, min.X, max.X),
            _ => 1f - Fraction(p.X, min.X, max.X),
        };

        /// <summary>How far up its chunk (0 to 1) a point is seen on a face: the top from in front, its far edge up; the bottom from
        /// below, the front up.</summary>
        public static float Up(int face, Vector3 p, Vector3 min, Vector3 max) => face switch
        {
            2 => InverseLerp(max.Z, min.Z, p.Z),
            3 => InverseLerp(min.Z, max.Z, p.Z),
            _ => Fraction(p.Y, min.Y, max.Y),
        };

        /// <summary>The place in its strip a point on the front lip of a helmet bar shows: the outer edge sits on the strip's edge,
        /// the inner one a band further in.</summary>
        public static (float Across, float Up) OnLip(PaintLip lip, Vector3 p, Vector3 center, Vector3 size, Vector3 min, Vector3 max)
        {
            float x = size.X > 0f ? (p.X - (center.X - (size.X * 0.5f))) / size.X : 0.5f; // 0 = the -x side
            float y = size.Y > 0f ? (p.Y - (center.Y - (size.Y * 0.5f))) / size.Y : 0.5f; // 0 = the bottom
            return lip switch
            {
                PaintLip.OuterRight => (1f - ((1f - x) * LipBand), Fraction(p.Y, min.Y, max.Y)),
                PaintLip.OuterLeft => (x * LipBand, Fraction(p.Y, min.Y, max.Y)),
                PaintLip.OuterTop => (1f - Fraction(p.X, min.X, max.X), 1f - (y * LipBand)),
                _ => (1f - Fraction(p.X, min.X, max.X), (1f - y) * LipBand),
            };
        }

        /// <summary>
        /// #4773: whether anything is painted on the body of a figure: one painting of the torso, the arms, the legs or the helmet is
        /// enough, a drawn face does not count. A painted figure keeps the look its skin was painted in, down to its plain parts; every
        /// other figure shows its colours as they were chosen. A text of the wrong length is no painting (the figure ignores it too).
        /// </summary>
        public static bool IsPainted(string? torso, string? arms, string? legs, string? helmet)
            => Shows(BodyPaint.Torso, torso) || Shows(BodyPaint.Arms, arms) || Shows(BodyPaint.Legs, legs) || Shows(BodyPaint.Helmet, helmet);

        /// <summary>Whether <paramref name="pixels"/> is a painting the figure puts on this part.</summary>
        public static bool Shows(int part, string? pixels) => !string.IsNullOrEmpty(pixels) && pixels!.Length == BodyPaint.ExpectedLength(part);

        private static float InverseLerp(float from, float to, float value)
            => from != to ? Math.Max(0f, Math.Min(1f, (value - from) / (to - from))) : 0f;

        private static float Fraction(float value, float min, float max)
        {
            float extent = max - min;
            return extent > 0f ? (value - min) / extent : 0.5f;
        }

        private static (Vector3 Min, Vector3 Max)[] BuildBounds()
        {
            var bounds = new (Vector3 Min, Vector3 Max)[BodyPaint.PartCount * 2];
            for (int i = 0; i < bounds.Length; i++)
            {
                bounds[i] = (new Vector3(float.PositiveInfinity), new Vector3(float.NegativeInfinity));
            }

            foreach (var box in All)
            {
                int i = (box.Part * 2) + box.Row;
                bounds[i] = (Vector3.Min(bounds[i].Min, box.Center - (box.Size * 0.5f)), Vector3.Max(bounds[i].Max, box.Center + (box.Size * 0.5f)));
            }

            return bounds;
        }

        private static PaintedBox[] Build()
        {
            var boxes = new List<PaintedBox>
            {
                new PaintedBox("Pelvis", BodyPaint.Torso, 0, new Vector3(0f, 0.97f, 0f), new Vector3(0.46f, 0.22f, 0.28f)),
                new PaintedBox("Abdomen", BodyPaint.Torso, 0, new Vector3(0f, 1.18f, 0f), new Vector3(0.46f, 0.26f, 0.30f)),
                new PaintedBox("Chest", BodyPaint.Torso, 0, new Vector3(0f, 1.45f, 0f), new Vector3(0.58f, 0.40f, 0.34f)),
                new PaintedBox("ShoulderL", BodyPaint.Torso, 0, new Vector3(-0.30f, 1.55f, 0f), new Vector3(0.18f, 0.18f, 0.30f)),
                new PaintedBox("ShoulderR", BodyPaint.Torso, 0, new Vector3(0.30f, 1.55f, 0f), new Vector3(0.18f, 0.18f, 0.30f)),
            };

            for (int row = 0; row < 2; row++)
            {
                string arm = row == 0 ? "ArmLeft" : "ArmRight", leg = row == 0 ? "LegLeft" : "LegRight";
                boxes.Add(new PaintedBox(arm + "Upper", BodyPaint.Arms, row, new Vector3(0f, -0.21f, 0f), new Vector3(0.16f, 0.42f, 0.16f)));
                boxes.Add(new PaintedBox(arm + "Lower", BodyPaint.Arms, row, new Vector3(0f, -0.63f, 0f), new Vector3(0.15f, 0.42f, 0.15f)));
                boxes.Add(new PaintedBox(arm + "ElbowJoint", BodyPaint.Arms, row, new Vector3(0f, -0.42f, 0f), new Vector3(0.17f, 0.12f, 0.17f)));
                boxes.Add(new PaintedBox(arm + "HandMesh", BodyPaint.Arms, row, new Vector3(0f, -0.92f, 0f), new Vector3(0.2f, 0.16f, 0.2f)));
                boxes.Add(new PaintedBox(leg + "Upper", BodyPaint.Legs, row, new Vector3(0f, -0.23f, 0f), new Vector3(0.22f, 0.46f, 0.22f)));
                boxes.Add(new PaintedBox(leg + "Lower", BodyPaint.Legs, row, new Vector3(0f, -0.67f, 0f), new Vector3(0.20f, 0.42f, 0.20f)));
                boxes.Add(new PaintedBox(leg + "KneeJoint", BodyPaint.Legs, row, new Vector3(0f, -0.46f, 0f), new Vector3(0.23f, 0.13f, 0.21f)));
                boxes.Add(new PaintedBox(leg + "Foot", BodyPaint.Legs, row, new Vector3(0f, -0.90f, 0.06f), new Vector3(0.24f, 0.12f, 0.32f)));
            }

            // The helmet's five bars, in units of the head (a cube of 1).
            boxes.Add(new PaintedBox("SuitHelmetTop", BodyPaint.Helmet, 0, new Vector3(0f, 0.56f, 0f), new Vector3(1.16f, 0.16f, 1.16f), 4, PaintLip.OuterBottom));
            boxes.Add(new PaintedBox("SuitHelmetBack", BodyPaint.Helmet, 0, new Vector3(0f, 0.04f, -0.55f), new Vector3(1.16f, 1.2f, 0.14f)));
            boxes.Add(new PaintedBox("SuitHelmetL", BodyPaint.Helmet, 0, new Vector3(-0.55f, 0.04f, 0.03f), new Vector3(0.14f, 1.2f, 1.1f), 0, PaintLip.OuterLeft));
            boxes.Add(new PaintedBox("SuitHelmetR", BodyPaint.Helmet, 0, new Vector3(0.55f, 0.04f, 0.03f), new Vector3(0.14f, 1.2f, 1.1f), 2, PaintLip.OuterRight));
            boxes.Add(new PaintedBox("SuitHelmetChin", BodyPaint.Helmet, 0, new Vector3(0f, -0.56f, 0.03f), new Vector3(1.16f, 0.14f, 1.1f), 3, PaintLip.OuterTop));
            return boxes.ToArray();
        }
    }
}
