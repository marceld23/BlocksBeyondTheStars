// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The closed mouth of a rolled animal with a snout: a fine dark line round the tip that turns up at its two corners. The
    /// one board it used to be stood out evenly on all sides over the whole snout and read as a strap round it, with a spike
    /// at each front corner where the snout is rounded and the board was not.
    /// <para>Two boxes on the snout's upper half, in units (u = half the animal's size), y from the height of the mouth, z
    /// from the front of the skull. Both follow the snout's sides, so they stand out by the same hair everywhere.
    /// Unity-free; <c>CreatureBuilder.Face.cs</c> bakes them into the skull's mesh.</para>
    /// </summary>
    public readonly struct CreatureMouth
    {
        /// <summary>How far the snout reaches back into the skull, as a share of the head's depth.</summary>
        public const float Sunk = 0.25f;

        /// <summary>How steeply the corners go up (degrees).</summary>
        public const float CornerDegrees = 30f;

        private const float High = 0.028f;       // the line's height, of the head's
        private const float Proud = 0.004f;      // how far it stands out on each side and at the tip
        private const float Reach = 0.7f;        // how much of the snout it runs along, from the tip
        private const float CornerLength = 0.13f;
        private const float CornerShare = 0.32f; // … and never more of the snout than this, so that it ends before the skull

        /// <summary>The line, level, from the tip back.</summary>
        public readonly BodyBox Line;

        /// <summary>The two corners, one box: its rear end is meant to be turned up by <see cref="CornerDegrees"/> about its
        /// middle.</summary>
        public readonly BodyBox Corner;

        private CreatureMouth(BodyBox line, BodyBox corner)
        {
            Line = line;
            Corner = corner;
        }

        /// <summary>The mouth of a face with a snout. <paramref name="round"/> is the share of its thinnest side by which the
        /// snout's edges are rounded: the line is drawn in at the tip as far as the snout is.</summary>
        public static CreatureMouth For(in CreatureFaceKit face, in BuildShape shape, float round)
        {
            float high = shape.HeadH * High, rear = face.Depth * (1f - Reach), tip = face.Depth + Proud;
            var line = Strip(face, shape, rear, tip, high);
            float radius = Math.Max(0f, round) * Math.Min(Math.Min(face.Width, face.Upper), face.Depth + (shape.HeadD * Sunk));
            if (radius > 0f)
            {
                line = line.With(PartSoft.Trunk(front: true, back: false, radius / (tip - rear), 1f - (2f * radius / SnoutWidth(face, shape, face.Depth)), 0f, 0f));
            }

            float corner = Math.Min(CornerLength, face.Depth * CornerShare);
            double turn = CornerDegrees * Math.PI / 180.0;
            var end = Strip(face, shape, rear - (corner * (float)Math.Cos(turn)), rear, high);
            return new CreatureMouth(line, new BodyBox(
                new Vector3(0f, corner * 0.5f * (float)Math.Sin(turn), end.At.Z),
                new Vector3(end.Size.X, high, corner + high), // it runs into the line's end
                end.Taper));
        }

        /// <summary>How wide the snout is at a place along it.</summary>
        public static float SnoutWidth(in CreatureFaceKit face, in BuildShape shape, float z)
        {
            float sunk = shape.HeadD * Sunk;
            return face.Width * (1f - ((1f - PartTaper.Front(face.TipWidth, 1f).ShareA) * (z + sunk) / (face.Depth + sunk)));
        }

        /// <summary>A board that stands out of both sides of the snout from <paramref name="rear"/> to <paramref name="front"/>.
        /// A taper is cut to 1/32, which is more than the board stands out: both ends share that error.</summary>
        private static BodyBox Strip(in CreatureFaceKit face, in BuildShape shape, float rear, float front, float high)
        {
            float wide = SnoutWidth(face, shape, rear) + (2f * Proud), slim = SnoutWidth(face, shape, front) + (2f * Proud);
            var taper = PartTaper.Front(slim / wide, 1f);
            return BodyBox.Between(rear, front, high * -0.5f, high * 0.5f, (wide + slim) / (1f + taper.ShareA), taper);
        }
    }
}
