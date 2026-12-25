// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Gives the first-person suit hand (<see cref="HeldHands"/>) its shape: the three or four boxes of a hand become a
    /// sleeve in soft folds with a hem, a cuff with a sealing ring, and a glove with a palm, four fingers and a thumb that
    /// close round what they hold. Everything is still built from small rounded blocks, like the avatar.
    /// <para>
    /// The boxes stay what they were — the measure of the hand: where it grips, what it keeps clear of, what a swing turns
    /// round — and what the low tiers draw. The pieces here stay within a finger's width of them. The frame is the held
    /// model's (metres before the item scale, +Z forward, a RIGHT hand with its thumb on −X). Unity-free, so the headless
    /// suite pins it; <c>HeldHandLook</c> turns the pieces into meshes.
    /// </para>
    /// </summary>
    public static class HandForms
    {
        /// <summary>What a piece is made of: each is one mesh and one material.</summary>
        public enum Cloth
        {
            Sleeve,
            Cuff,
            Glove,
        }

        /// <summary>How the fingers lie.</summary>
        public enum Curl
        {
            /// <summary>The empty fist: knuckles forward, the fingertips tucked in below.</summary>
            Bare,

            /// <summary>Round something that stands in the fist — a pistol grip, a stem, a sword's hilt: the fingers one above
            /// the other, their tips on the near side.</summary>
            Up,

            /// <summary>Round something that runs forward through the fist — a shaft, a knife's handle: the fingers one behind
            /// the other from below, the thumb along the top.</summary>
            Forward,

            /// <summary>The open hand under a block: the fingers flat below it, the thumb against its side.</summary>
            Palm,

            /// <summary>A card between the thumb and the fist behind it.</summary>
            Pinch,
        }

        /// <summary>One rounded block of the hand: its middle, its size and the radius of its edges, in metres.</summary>
        public readonly struct Piece
        {
            public Piece(Cloth cloth, Vector3 position, Vector3 size, float radius)
            {
                Cloth = cloth;
                Position = position;
                Size = size;
                Radius = radius;
            }

            public Cloth Cloth { get; }

            public Vector3 Position { get; }

            public Vector3 Size { get; }

            public float Radius { get; }
        }

        /// <summary>A dressed hand: its pieces, and what a player's arm painting is laid over (<c>HeldHandLook</c>): the box of
        /// the glove without its thumb, and the point on the sleeve's axis where the cuff ends and the glove begins.</summary>
        public sealed class Dressed
        {
            public List<Piece> Pieces { get; } = new List<Piece>(24);

            public Vector3 GloveCentre { get; internal set; }

            public Vector3 GloveSize { get; internal set; }

            public Vector3 Wrist { get; internal set; }
        }

        /// <summary>How far behind the wrist the avatar's forearm ends: this much of the first-person arm shows the forearm's
        /// painting, whatever the length of the sleeve, so a painted trim sits where it sits on the avatar.</summary>
        public const float PaintedForearm = 0.30f;

        /// <summary>The sleeve's width: half of it lies either side of its axis.</summary>
        public const float SleeveWidth = 0.11f;

        // A finger is this high (or wide) and lies this far from the next one: a dark line between two soft blocks.
        private const float Finger = 0.0275f, FingerGap = 0.0025f;

        private const float FistWidth = 0.13f, FistHeight = 0.12f, FistDepth = 0.14f;

        /// <summary>How the hand of <paramref name="grip"/> closes. A fist centred on <paramref name="fist"/> looks at what it
        /// holds: the part that fills most of it stands or runs forward. <paramref name="turned"/> = the item stands up in a
        /// hand that keeps its own pose (a sword).</summary>
        public static Curl CurlOf(string? grip, IReadOnlyList<HeldItemShapes.Part>? parts, Vector3 fist, bool turned) => grip switch
        {
            HeldGrips.Palm => Curl.Palm,
            HeldGrips.Pinch => Curl.Pinch,
            HeldGrips.Stem => Curl.Up,
            _ => turned || StandsIn(parts, fist) ? Curl.Up : Curl.Forward,
        };

        private static bool StandsIn(IReadOnlyList<HeldItemShapes.Part>? parts, Vector3 fist)
        {
            if (parts == null || parts.Count == 0)
            {
                return false;
            }

            float lowest = float.MaxValue, most = 0f;
            bool stands = false;
            foreach (var p in parts)
            {
                lowest = Math.Min(lowest, p.Position.Y - (p.Size.Y * 0.5f));
                float inside = HeldHands.Overlap(p, fist);
                if (inside > most)
                {
                    most = inside;
                    stands = p.Size.Y >= p.Size.Z;
                }
            }

            return stands || lowest > fist.Y; // an item that sits on the fist: a thumb laid over the top would cover it
        }

        /// <summary>
        /// The shape of <paramref name="hand"/> (<see cref="HeldHands.For"/> and its siblings) with its fingers in
        /// <paramref name="curl"/>. No piece keeps a face in the plane of a face of <paramref name="parts"/>
        /// (<see cref="HeldHands.ClearOf"/>). A lone forearm (under a fight glove, which brings its own hand) becomes the sleeve.
        /// </summary>
        public static Dressed Dress(IReadOnlyList<HeldHands.Box> hand, Curl curl, IReadOnlyList<HeldItemShapes.Part>? parts = null)
        {
            var dressed = new Dressed();
            HeldHands.Box? palm = null, thumb = null, cuff = null, forearm = null;
            foreach (var box in hand)
            {
                switch (box.Piece)
                {
                    case HeldHands.Piece.Forearm: forearm = box; break;
                    case HeldHands.Piece.Cuff: cuff = box; break;
                    default:
                        if (palm == null)
                        {
                            palm = box;
                        }
                        else
                        {
                            thumb = box;
                        }

                        break;
                }
            }

            if (forearm != null)
            {
                Sleeve(dressed, forearm.Value);
            }

            if (cuff != null)
            {
                Cuff(dressed, cuff.Value.Position);
            }

            if (palm != null)
            {
                Glove(dressed, palm.Value, thumb, curl);
            }

            KeepClear(dressed.Pieces, parts);
            return dressed;
        }

        /// <summary>The sleeve: a hem, then overlapping lengths of slightly different width and height, so the cloth lies in
        /// folds and the light finds an edge at each; the last one runs straight on out of view.</summary>
        private static void Sleeve(Dressed d, HeldHands.Box forearm)
        {
            float length = forearm.Size.Z;
            var front = forearm.Position + new Vector3(0f, 0f, length * 0.5f);
            d.Wrist = front;
            Fold(d, Cloth.Cuff, front, length, 0.006f, 0.024f, 0.122f, new Vector2(-0.014f, 0.024f), 0.013f);
            Fold(d, Cloth.Sleeve, front, length, -0.018f, 0.088f, 0.113f, new Vector2(-0.009f, 0.015f), 0.026f);
            Fold(d, Cloth.Sleeve, front, length, -0.080f, 0.152f, 0.107f, new Vector2(-0.004f, 0.007f), 0.026f);
            Fold(d, Cloth.Sleeve, front, length, -0.144f, 0.222f, 0.112f, new Vector2(-0.001f, 0.002f), 0.026f);
            Fold(d, Cloth.Sleeve, front, length, -0.214f, length, 0.106f, Vector2.Zero, 0.020f);
        }

        /// <summary>One length of the sleeve from <paramref name="from"/> (metres before the forearm's front) back to
        /// <paramref name="to"/> behind it, cut at the arm's end.</summary>
        private static void Fold(Dressed d, Cloth cloth, Vector3 front, float length, float from, float to, float width, Vector2 shift, float radius)
        {
            float back = Math.Max(-to, -length);
            if (from - back < 0.012f)
            {
                return;
            }

            d.Pieces.Add(new Piece(cloth, front + new Vector3(shift.X, shift.Y, (from + back) * 0.5f), new Vector3(width, width, from - back), radius));
        }

        /// <summary>The cuff between sleeve and glove, and the ring the glove is sealed with.</summary>
        private static void Cuff(Dressed d, Vector3 at)
        {
            d.Pieces.Add(new Piece(Cloth.Cuff, at + new Vector3(0f, 0f, -0.006f), new Vector3(0.116f, 0.116f, 0.050f), 0.016f));
            d.Pieces.Add(new Piece(Cloth.Cuff, at + new Vector3(0f, 0f, 0.024f), new Vector3(0.126f, 0.126f, 0.020f), 0.008f));
            d.Wrist = new Vector3(d.Wrist.X, d.Wrist.Y, at.Z + 0.034f);
        }

        private static void Glove(Dressed d, HeldHands.Box palm, HeldHands.Box? thumb, Curl curl)
        {
            d.GloveCentre = palm.Position;
            d.GloveSize = new Vector3(FistWidth, FistHeight, FistDepth);
            switch (curl)
            {
                case Curl.Up:
                    FistUp(d, palm.Position);
                    Add(d, palm.Position, -0.066f, -0.018f, 0.004f, 0.050f, -0.062f, -0.012f, 0.016f);
                    Add(d, palm.Position, -0.082f, -0.044f, 0.026f, 0.062f, -0.030f, 0.030f, 0.013f);
                    break;
                case Curl.Pinch:
                    FistUp(d, palm.Position);
                    Add(d, palm.Position, -0.066f, -0.018f, 0.000f, 0.046f, -0.066f, -0.016f, 0.016f);
                    Add(d, palm.Position, -0.040f, -0.006f, 0.026f, 0.089f, -0.040f, -0.010f, 0.013f); // up the card's near side
                    break;
                case Curl.Forward:
                    FistForward(d, palm.Position);
                    break;
                case Curl.Palm:
                    OpenPalm(d, palm, thumb);
                    break;
                default:
                    BareFist(d, palm.Position);
                    break;
            }
        }

        /// <summary>The palm behind the grip and four fingers, one above the other: along the outer side, across the front, the
        /// tip back on the near side. The first and the last are a little shorter.</summary>
        private static void FistUp(Dressed d, Vector3 at)
        {
            Add(d, at, -0.040f, 0.062f, -0.058f, 0.056f, -0.070f, 0.006f, 0.020f);
            for (int k = 0; k < 4; k++)
            {
                float top = 0.058f - (k * (Finger + FingerGap)), low = top - Finger;
                float shorter = (k == 0 ? 0.003f : 0f) + (k == 3 ? 0.007f : 0f);
                Add(d, at, 0.018f, 0.067f - shorter, low, top, -0.012f, 0.058f - shorter, 0.011f);
                Add(d, at, -0.052f, 0.050f, low + 0.001f, top - 0.001f, 0.026f, 0.068f - shorter, 0.011f);
                Add(d, at, -0.068f + shorter, -0.032f, low + 0.0005f, top - 0.0005f, k == 0 ? -0.008f : -0.004f, 0.056f - shorter, 0.011f);
            }
        }

        /// <summary>The palm on the outer side and four fingers, one behind the other: below the shaft and up its near side; the
        /// thumb lies along the top.</summary>
        private static void FistForward(Dressed d, Vector3 at)
        {
            Add(d, at, -0.020f, 0.064f, -0.040f, 0.052f, -0.068f, 0.060f, 0.020f);
            for (int k = 0; k < 4; k++)
            {
                float front = 0.068f - (k * 0.0325f), back = front - 0.030f;
                float shorter = (k == 0 ? 0.003f : 0f) + (k == 3 ? 0.006f : 0f);
                Add(d, at, -0.056f, 0.040f, -0.062f + shorter, -0.024f, back, front, 0.011f);
                Add(d, at, -0.068f + shorter, -0.032f, -0.052f, 0.020f - shorter, back + 0.0005f, front - 0.0005f, 0.011f);
            }

            Add(d, at, -0.040f, 0.030f, 0.034f, 0.062f, -0.066f, -0.012f, 0.013f);
            Add(d, at, -0.046f, -0.006f, 0.036f, 0.066f, -0.020f, 0.050f, 0.013f);
        }

        /// <summary>The empty fist: the back of the hand, four knuckles side by side, the fingers folded down in front of the
        /// palm and the thumb across them on the inner side. Its underside is the box fist's: the climbing gloves' palm pad
        /// (<see cref="HeldItemShapes.ClimbGear"/>) lies on it.</summary>
        private static void BareFist(Dressed d, Vector3 at)
        {
            Add(d, at, -0.062f, 0.062f, -0.060f, 0.058f, -0.070f, 0.034f, 0.020f);
            for (int k = 0; k < 4; k++)
            {
                float x = -0.064f + (k * 0.0325f);
                float reach = k == 0 ? 0.002f : k == 1 ? 0.005f : k == 2 ? 0.003f : -0.004f; // the middle finger is the longest
                Add(d, at, x, x + 0.030f, 0.010f, 0.060f + (reach * 0.4f), 0.006f, 0.052f + reach, 0.011f);
                Add(d, at, x + 0.0005f, x + 0.0295f, -0.059f, 0.024f, 0.022f, 0.070f + reach, 0.011f);
            }

            Add(d, at, -0.094f, -0.052f, -0.018f, 0.036f, -0.058f, -0.004f, 0.016f);
            Add(d, at, -0.090f, -0.050f, -0.030f, 0.012f, -0.016f, 0.044f, 0.014f);
        }

        /// <summary>The open hand under the item: the palm, four fingers of two joints, all a hair below the item's lower face,
        /// and the thumb from the ball of the hand up against the item's inner side.</summary>
        private static void OpenPalm(Dressed d, HeldHands.Box palm, HeldHands.Box? thumb)
        {
            var under = palm.Position + new Vector3(0f, 0.025f, 0.01f); // the middle of the palm on the item's lower face
            d.GloveCentre = palm.Position + new Vector3(0f, 0f, 0.015f);
            d.GloveSize = new Vector3(HeldHands.PalmWidth, 0.05f, 0.186f);
            Add(d, under, -0.066f, 0.066f, -0.050f, -0.0015f, -0.088f, 0.014f, 0.020f);
            for (int k = 0; k < 4; k++)
            {
                float x = -0.0675f + (k * 0.034f);
                float reach = k == 0 ? -0.004f : k == 1 ? 0.004f : k == 2 ? 0.006f : -0.002f;
                Add(d, under, x, x + 0.0315f, -0.042f, -0.003f, -0.004f, 0.052f + reach, 0.012f);
                Add(d, under, x + 0.0008f, x + 0.0307f, -0.036f, -0.0045f, 0.044f + reach, 0.092f + reach, 0.012f);
            }

            if (thumb == null)
            {
                return;
            }

            var side = new Vector3(thumb.Value.Position.X + 0.018f, under.Y, under.Z); // a hair before the item's inner side
            float ball = Math.Max(0.012f, under.X - 0.05f - side.X); // the ball reaches as far as the palm, however wide the item
            Add(d, side, -0.040f, ball, -0.044f, -0.002f, -0.066f, -0.006f, 0.016f);
            Add(d, side, -0.036f, 0f, -0.016f, 0.050f, -0.044f, 0.004f, 0.014f);
        }

        private static void Add(Dressed d, Vector3 at, float x0, float x1, float y0, float y1, float z0, float z1, float radius)
            => d.Pieces.Add(new Piece(Cloth.Glove, at + (new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), radius));

        private static void KeepClear(List<Piece> pieces, IReadOnlyList<HeldItemShapes.Part>? parts)
        {
            if (parts == null || parts.Count == 0)
            {
                return;
            }

            var boxes = new List<HeldHands.Box>(pieces.Count);
            foreach (var p in pieces)
            {
                boxes.Add(new HeldHands.Box(HeldHands.Piece.Hand, p.Position, p.Size));
            }

            HeldHands.ClearOf(boxes, parts);
            for (int i = 0; i < pieces.Count; i++)
            {
                pieces[i] = new Piece(pieces[i].Cloth, boxes[i].Position, boxes[i].Size, pieces[i].Radius);
            }
        }
    }
}
