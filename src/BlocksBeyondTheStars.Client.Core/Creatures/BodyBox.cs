// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// One box of a drawn body before it becomes a mesh: its middle, its sides and how it narrows (<see cref="PartTaper"/>),
    /// in the body's units (x right, y up, z forward). A body made of tapered boxes has a sloping back and a rising belly
    /// line, so whatever lies ON it — a belly band, a cape, a saddle — has to follow those slopes. This type knows them:
    /// <see cref="TopAt"/>, <see cref="BottomAt"/> and <see cref="WidthAt"/> give the surface along the body;
    /// <see cref="BodySections"/> cuts the bands by them.
    /// <para>The slopes run along Z only (a torso narrows to the front or to the back); a box tapered any other way counts as
    /// plain here. Soft ends (<see cref="PartSoft"/>) are part of the surface; <see cref="Hard"/> is the box without them.
    /// Unity-free, so a layout can be tested without a mesh.</para>
    /// </summary>
    public readonly struct BodyBox
    {
        public BodyBox(Vector3 at, Vector3 size, PartTaper taper = default)
        {
            At = at;
            Size = size;
            Taper = taper;
        }

        /// <summary>A torso box from where it begins and ends: <paramref name="z0"/> (rear) to <paramref name="z1"/> (front),
        /// <paramref name="bottom"/> to <paramref name="top"/>, centred on the spine.</summary>
        public static BodyBox Between(float z0, float z1, float bottom, float top, float width, PartTaper taper = default)
            => new BodyBox(new Vector3(0f, (bottom + top) * 0.5f, (z0 + z1) * 0.5f), new Vector3(width, top - bottom, z1 - z0), taper);

        public Vector3 At { get; }

        public Vector3 Size { get; }

        public PartTaper Taper { get; }

        public float Rear => At.Z - (Size.Z * 0.5f);

        public float Front => At.Z + (Size.Z * 0.5f);

        /// <summary>The same box in another scale (the layouts are written in the animal's unit).</summary>
        public BodyBox Times(float unit) => new BodyBox(At * unit, Size * unit, Taper);

        /// <summary>The box without its soft ends.</summary>
        public BodyBox Hard => new BodyBox(At, Size, Taper.With(default));

        /// <summary>The box with these soft ends.</summary>
        public BodyBox With(PartSoft soft) => new BodyBox(At, Size, Taper.With(soft));

        /// <summary>The height of the back line at <paramref name="z"/>.</summary>
        public float TopAt(float z) => Line(z, 0.5f);

        /// <summary>The height of the belly line at <paramref name="z"/>.</summary>
        public float BottomAt(float z) => Line(z, -0.5f);

        /// <summary>The body's width at <paramref name="z"/>.</summary>
        public float WidthAt(float z)
        {
            var at = Bent(0.5f, 0f, z);
            var other = Bent(-0.5f, 0f, z);
            return (at.X - other.X) * Size.X;
        }

        private float Line(float z, float side) => At.Y + (Bent(0f, side, z).Y * Size.Y);

        private Vector3 Bent(float x, float y, float z)
        {
            float along = Size.Z > 1e-6f ? (z - At.Z) / Size.Z : 0f;
            along = along < -0.5f ? -0.5f : along > 0.5f ? 0.5f : along;
            if (Taper.End is TaperEnd.Front or TaperEnd.Back or TaperEnd.None)
            {
                Taper.Warp(ref x, ref y, ref along);
            }

            return new Vector3(x, y, along);
        }
    }
}
