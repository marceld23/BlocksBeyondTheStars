// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the boxes of a titan's body sit, in its unit (half its drawn size): two or three big masses — rump, barrel, chest —
    /// under one back line with shoulders, a saddle and a rump, a hump over the shoulders, a neck that grows out of the chest and
    /// gets thinner towards the head. Every mass draws in at both ends and ends INSIDE its neighbour, so where two meet one sees a
    /// soft fold and never the end of a crate.
    /// <para>A mass is drawn in two halves: the coat above, the belly below it. The belly hangs a little inside the coat, is
    /// narrower at its lower edge and goes up where the chest and the rump round off; the edge between the two colours is lowest
    /// under the barrel and climbs at both ends of the animal.</para>
    /// <para>The joints are the old ones — the hips at the old height of 1.15 but further in, under the flank; neck and head
    /// where they were — and the face ends where the server ends it (<c>CreatureFootprint</c>: 0.575 per segment + 0.6 + 0.18
    /// per neck, for a head of the middle size). Unity-free; <c>AnimalBodyLayoutTests</c> checks it.</para>
    /// </summary>
    public sealed class TitanLayout
    {
        /// <summary>Length of a body segment, and the height of the hips (= the leg's length).</summary>
        public const float SegmentLength = 1.15f, HipHeight = 1.15f;

        /// <summary>The step from one neck joint to the next, up and forward, and from the last one to the head.</summary>
        public const float NeckUp = 0.62f, NeckForward = 0.18f, HeadUp = 0.82f, HeadForward = 0.23f;

        /// <summary>The thigh's width where it is widest: at the hip. Its top draws in and sinks into the flank.</summary>
        public const float ThighWidth = 0.6f;

        /// <summary>How far the thigh reaches up over the hip.</summary>
        public const float ThighRise = 0.5f;

        private const float ThighOut = 0.12f;  // how far it bulges out of the flank
        private const float EndWidth = 0.7f;   // what a mass keeps of its width at its ends
        private const float Round = 0.46f;     // how long its ends are
        private const float Inset = 0.035f;    // how far the belly stands back behind the coat
        private const float Sunk = 0.3f;       // how far it reaches up into it: over the climb of the colour's edge
        private const float Keel = 0.66f;      // what its lower edge keeps of the width
        private const float Inside = 0.96f;    // a neck piece ends a little thinner than the next begins: it ends INSIDE it

        /// <param name="segments">Body segments (2 or 3).</param>
        /// <param name="wide">The species' girth, 1.0 to 1.3.</param>
        /// <param name="seed">The species' own number: how high its hump stands.</param>
        public TitanLayout(int segments, float wide, uint seed)
        {
            Segments = Math.Min(3, Math.Max(2, segments));
            Half = Segments * SegmentLength * 0.5f;
            Torso = Segments == 2 ? ShortBody(wide) : LongBody(wide);
            Coat = new BodyBox[Torso.Length];
            Belly = new BodyBox[Torso.Length];
            for (int i = 0; i < Torso.Length; i++)
            {
                Halve(Torso[i], ColourEdge(i), out Coat[i], out Belly[i]);
            }

            // An arch over the shoulders: its long ends run down into the back in front and behind.
            float humpHeight = 0.46f + (seed % 4 * 0.06f), humpZ = Half - 0.68f; // stands out 0.18 … 0.36
            float top = Coat[Coat.Length - 1].TopAt(humpZ);
            Hump = new BodyBox(new Vector3(0f, top + (humpHeight * 0.5f) - 0.28f, humpZ), new Vector3(0.86f * wide, humpHeight, 1.3f),
                PartTaper.Top(0.62f, 0.9f).With(PartSoft.Trunk(true, true, 0.5f, 0.6f, 0.62f, 0f)));
        }

        public int Segments { get; }

        /// <summary>Half the torso's length: it runs from −Half to about +Half.</summary>
        public float Half { get; }

        /// <summary>The masses of the torso as planned, back to belly, rump first and shoulders last (the order the coat reads
        /// "Body0", "Body1", … in). Drawn are the two halves of each, <see cref="Coat"/> and <see cref="Belly"/>.</summary>
        public BodyBox[] Torso { get; }

        /// <summary>The upper half of every mass.</summary>
        public BodyBox[] Coat { get; }

        /// <summary>The pale lower half, inside the coat's outline.</summary>
        public BodyBox[] Belly { get; }

        /// <summary>The hump over the shoulders.</summary>
        public BodyBox Hump { get; }

        /// <summary>The place of the first neck joint, or of the head itself on a body without a neck.</summary>
        public Vector3 NeckBase(int neck, float sideways)
            => neck > 0 ? new Vector3(sideways, 1.85f, Half - 0.3425f) : new Vector3(sideways, 2.05f, Half - 0.2925f);

        /// <summary>From the head's joint to the front of the face, for a head of <paramref name="headScale"/> (0.8 to 1.2).</summary>
        public static float FaceReach(float headScale) => 0.45f + (0.45f * headScale);

        /// <summary>The front of the face, ahead of the animal's middle, on a neck of <paramref name="neck"/> pieces.</summary>
        public float FaceFront(int neck, float headScale)
            => NeckBase(neck, 0f).Z + (neck > 0 ? (NeckForward * (neck - 1)) + HeadForward : 0f) + FaceReach(headScale);

        /// <summary>The hips of the pair at the front (row 0) or at the back: in the flank, the thigh bulging out of it.</summary>
        public Vector3 Hip(int row, bool right)
        {
            float z = (row == 0 ? 1f : -1f) * (Half - (SegmentLength * 0.5f));
            float x = FlankAt(z) - (ThighWidth * 0.5f) + ThighOut;
            return new Vector3(right ? x : -x, HipHeight, z);
        }

        /// <summary>Half the torso's width at a place along it.</summary>
        public float FlankAt(float z)
        {
            float half = 0f;
            foreach (var box in Coat)
            {
                if (z >= box.Rear && z <= box.Front)
                {
                    half = Math.Max(half, box.WidthAt(z) * 0.5f);
                }
            }

            return half;
        }

        /// <summary>The height of the back at a place along the torso (without the hump).</summary>
        public float BackAt(float z)
        {
            float top = 0f;
            foreach (var box in Coat)
            {
                if (z >= box.Rear - 1e-3f && z <= box.Front + 1e-3f)
                {
                    top = Math.Max(top, box.TopAt(z));
                }
            }

            return top;
        }

        /// <summary>
        /// Piece <paramref name="index"/> of a neck of <paramref name="count"/>: a box around the line between two joints
        /// (its middle at half <c>Length</c> up that line, which leans <see cref="NeckLean"/> degrees forward). Together they
        /// are one column that starts inside the shoulders and thins out evenly; each reaches a little into the next, so a
        /// bending neck opens no gap.
        /// </summary>
        public static NeckPiece Neck(int index, int count, float girth)
        {
            float step = Length(NeckUp, NeckForward), last = Length(HeadUp, HeadForward);
            float total = (step * (count - 1)) + last;
            bool first = index == 0, end = index == count - 1;
            float from = (step * index) - (first ? 0.3f : 0f);
            float to = end ? total + 0.1f : (step * (index + 1)) + 0.1f;
            var wide = Thickness(from / total, girth);
            var thin = Thickness(to / total, girth);
            return new NeckPiece(from - (step * index), to - from, wide.X, wide.Y, PartTaper.Top(Inside * thin.X / wide.X, Inside * thin.Y / wide.Y));
        }

        /// <summary>How far the neck's line leans forward, in degrees.</summary>
        public static float NeckLean => (float)(Math.Atan2(NeckForward, NeckUp) * 180.0 / Math.PI);

        /// <summary>Width and depth of the neck at a share of its length (0 the shoulders, 1 the head).</summary>
        private static Vector2 Thickness(float along, float girth)
            => new Vector2(0.86f - (0.34f * along), 0.98f - (0.4f * along)) * girth;

        private static float Length(float up, float forward) => (float)Math.Sqrt((up * up) + (forward * forward));

        /// <summary>The height at which the coat ends and the belly begins: lowest under the barrel.</summary>
        private float ColourEdge(int index) => Segments == 3 && index == 1 ? 1.24f : 1.33f;

        /// <summary>The coat and the belly of one mass.</summary>
        private static void Halve(BodyBox mass, float edge, out BodyBox coat, out BodyBox belly)
        {
            float rear = mass.Rear, front = mass.Front, cut = Round / mass.Size.Z;
            coat = BodySections.Between(rear, front, Above(rear), Above(front)).With(PartSoft.Trunk(true, true, cut, EndWidth, 0.19f, 0.13f));
            belly = BodySections.Between(rear + Inset, front - Inset, Below(rear), Below(front)).With(PartSoft.Trunk(true, true, cut, EndWidth, 0f, 0.5f, Keel));

            (float Bottom, float H, float W) Above(float z) => (edge, mass.TopAt(z) - edge, mass.WidthAt(z));

            (float Bottom, float H, float W) Below(float z) => (mass.BottomAt(z), edge + Sunk - mass.BottomAt(z), mass.WidthAt(z) - (2f * Inset));
        }

        // Two segments: the rump and the chest lean against each other, and the saddle is where they meet.
        private static BodyBox[] ShortBody(float wide) => new[]
        {
            BodySections.Between(-1.15f, 0.42f, (1.05f, 1.15f, 1.2f * wide), (1.0f, 1.04f, 1.26f * wide)),
            BodySections.Between(-0.42f, 1.13f, (0.98f, 1.1f, 1.22f * wide), (0.95f, 1.44f, 1.2f * wide)),
        };

        // Three segments: a barrel hangs between them.
        private static BodyBox[] LongBody(float wide) => new[]
        {
            BodySections.Between(-1.725f, -0.32f, (1.05f, 1.17f, 1.2f * wide), (0.98f, 1.1f, 1.24f * wide)),
            BodySections.Between(-1.16f, 0.78f, (0.98f, 1.08f, 1.3f * wide), (0.92f, 1.14f, 1.3f * wide)),
            BodySections.Between(-0.06f, 1.705f, (0.95f, 1.13f, 1.24f * wide), (0.94f, 1.48f, 1.2f * wide)),
        };

        /// <summary>One box of the neck, on the line from its joint to the next.</summary>
        public readonly struct NeckPiece
        {
            public NeckPiece(float start, float length, float width, float depth, PartTaper taper)
            {
                Start = start;
                Length = length;
                Width = width;
                Depth = depth;
                Taper = taper;
            }

            /// <summary>Where it begins, measured from its joint (below 0 = inside the shoulders).</summary>
            public float Start { get; }

            public float Length { get; }

            public float Width { get; }

            public float Depth { get; }

            public PartTaper Taper { get; }
        }
    }
}
