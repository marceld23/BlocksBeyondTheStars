// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the aim ray finds in a cell (<see cref="AimWalk"/>).</summary>
    public enum AimCell
    {
        /// <summary>Nothing that stops it.</summary>
        Open,

        /// <summary>A fluid it passes through.</summary>
        Fluid,

        /// <summary>A fluid that is the target itself: it is mined, or the placed block displaces it.</summary>
        Surface,

        /// <summary>A block: the ray ends here.</summary>
        Block,
    }

    /// <summary>The cells an aim ray walks through — the client's world and its parked ships, or a test's few blocks. A struct
    /// behind a generic parameter, so a walk a frame costs no garbage.</summary>
    public interface IAimCells
    {
        /// <summary>What the ray finds in a cell. <paramref name="fromFluid"/> = it comes out of a fluid cell: a swimmer's ray
        /// passes the fluid around it, so that cell is never a <see cref="AimCell.Surface"/>.</summary>
        AimCell At(int x, int y, int z, bool fromFluid);

        /// <summary>Whether a cell holds a fluid of any kind.</summary>
        bool IsFluid(int x, int y, int z);

        /// <summary>The key of the world's block in a cell; null for air.</summary>
        string? KeyAt(int x, int y, int z);
    }

    /// <summary>The aim ray: from the eye, along a unit direction, at most <see cref="Length"/> long.</summary>
    public readonly struct AimRay
    {
        public AimRay(float ox, float oy, float oz, float dx, float dy, float dz, float length)
        {
            Ox = ox;
            Oy = oy;
            Oz = oz;
            Dx = dx;
            Dy = dy;
            Dz = dz;
            Length = length;
        }

        public float Ox { get; }

        public float Oy { get; }

        public float Oz { get; }

        public float Dx { get; }

        public float Dy { get; }

        public float Dz { get; }

        public float Length { get; }
    }

    /// <summary>The cell an aim ray ends at, and the cell a block placed against it goes to.</summary>
    public readonly struct AimHit
    {
        public AimHit(int x, int y, int z, int placeX, int placeY, int placeZ, float distance, bool outsideCell)
        {
            X = x;
            Y = y;
            Z = z;
            PlaceX = placeX;
            PlaceY = placeY;
            PlaceZ = placeZ;
            Distance = distance;
            OutsideCell = outsideCell;
        }

        public int X { get; }

        public int Y { get; }

        public int Z { get; }

        public int PlaceX { get; }

        public int PlaceY { get; }

        public int PlaceZ { get; }

        /// <summary>How far along the ray it is.</summary>
        public float Distance { get; }

        /// <summary>True when the ray met the part of a growth form that is drawn outside its cell: the ray need not touch the
        /// cell itself, so its distance cannot be taken from the cell's box.</summary>
        public bool OutsideCell { get; }
    }

    /// <summary>
    /// The block march behind mining, placing and scanning: it visits the cells along the ray, nearest first (Amanatides &amp;
    /// Woo), and ends at the first one that stops it.
    /// <para>
    /// A growth form is ONE block drawn up to 1.45 blocks high, or hanging up to 1.7 blocks down (<see cref="GrowthForms"/>).
    /// The part outside its cell stands in a neighbour cell that is empty in the world, so a plain march went through the tip
    /// of a crystal and took the ground behind it. Here that part belongs to the plant: the hit is the plant's own cell — the
    /// one the server knows, mines and measures the reach to — and a block placed there goes into the cell the tip stands in,
    /// as it does on top of any other plant. A block that really stands in that neighbour cell ends the ray first.
    /// </para>
    /// Unity-free, so the same code is tested headless.
    /// </summary>
    public static class AimWalk
    {
        /// <summary>How far to each side of its middle line the part of a growth form outside its cell is hit. Every form is
        /// slimmer up there than its cell; the whole cell's width would catch rays that pass well beside the tip.</summary>
        public const float TipHalfWidth = 0.35f;

        /// <summary>Most cells one walk visits.</summary>
        private const int MaxCells = 80;

        /// <summary>Walks along <paramref name="ray"/>; false when nothing on it stops it. <paramref name="circumference"/> is the
        /// world's: a growth form's height belongs to its cell inside the world, and the scene runs on past the seam.</summary>
        public static bool March<T>(ref T cells, in AimRay ray, int circumference, out AimHit hit)
            where T : struct, IAimCells
        {
            int x = Floor(ray.Ox), y = Floor(ray.Oy), z = Floor(ray.Oz);
            int px = x, py = y, pz = z;
            int sx = ray.Dx >= 0f ? 1 : -1, sy = ray.Dy >= 0f ? 1 : -1, sz = ray.Dz >= 0f ? 1 : -1;
            float invX = Inverse(ray.Dx), invY = Inverse(ray.Dy), invZ = Inverse(ray.Dz);
            float tMaxX = FirstBoundary(ray.Ox, x, ray.Dx, invX);
            float tMaxY = FirstBoundary(ray.Oy, y, ray.Dy, invY);
            float tMaxZ = FirstBoundary(ray.Oz, z, ray.Dz, invZ);

            bool fromFluid = cells.IsFluid(x, y, z); // the eye's own cell: a swimmer looks through the water
            float t = 0f;
            for (int i = 0; i < MaxCells && t <= ray.Length; i++)
            {
                var here = cells.At(x, y, z, fromFluid);
                if (here == AimCell.Block)
                {
                    hit = new AimHit(x, y, z, px, py, pz, t, outsideCell: false);
                    return true;
                }

                if (here == AimCell.Surface)
                {
                    hit = new AimHit(x, y, z, x, y, z, t, outsideCell: false); // into the fluid cell itself: the block displaces it
                    return true;
                }

                if (MeetsTip(ref cells, ray, x, y, z, circumference, out hit))
                {
                    return true;
                }

                fromFluid = here == AimCell.Fluid;
                px = x;
                py = y;
                pz = z;
                if (tMaxX <= tMaxY && tMaxX <= tMaxZ)
                {
                    x += sx;
                    t = tMaxX;
                    tMaxX += invX;
                }
                else if (tMaxY <= tMaxZ)
                {
                    y += sy;
                    t = tMaxY;
                    tMaxY += invY;
                }
                else
                {
                    z += sz;
                    t = tMaxZ;
                    tMaxZ += invZ;
                }
            }

            hit = default;
            return false;
        }

        /// <summary>Whether the ray meets, inside this free cell, the part of a growth form that rises out of the cell below or
        /// hangs out of the cell above.</summary>
        private static bool MeetsTip<T>(ref T cells, in AimRay ray, int x, int y, int z, int circumference, out AimHit hit)
            where T : struct, IAimCells
        {
            hit = default;
            float rises = PartOutside(ref cells, x, y - 1, z, hangs: false, circumference);
            float drops = PartOutside(ref cells, x, y + 1, z, hangs: true, circumference);
            float up = rises > 0f ? TipEntry(ray, x, y, y + rises, z) : float.PositiveInfinity;
            float down = drops > 0f ? TipEntry(ray, x, y + 1f - drops, y + 1f, z) : float.PositiveInfinity;
            float at = Math.Min(up, down);
            if (at > ray.Length)
            {
                return false;
            }

            hit = new AimHit(x, up <= down ? y - 1 : y + 1, z, x, y, z, at, outsideCell: true);
            return true;
        }

        /// <summary>How far the growth form of a cell is drawn out of it, upward or (<paramref name="hangs"/>) downward; 0 for every
        /// other block, and for one that stays inside.</summary>
        private static float PartOutside<T>(ref T cells, int x, int y, int z, bool hangs, int circumference)
            where T : struct, IAimCells
        {
            string? key = cells.KeyAt(x, y, z);
            if (key == null || !GrowthForms.IsGrowthForm(key) || GrowthForms.Hangs(key) != hangs)
            {
                return 0f;
            }

            float height = GrowthForms.Height(key, WorldConstants.WrapX(x, circumference), y, WorldConstants.WrapZ(z, circumference));
            return Math.Clamp(height - 1f, 0f, 1f);
        }

        /// <summary>Where the ray enters the upright box of a tip. An eye inside it looks out of the plant: that is no hit, or a
        /// player standing among tall plants could aim at nothing else.</summary>
        private static float TipEntry(in AimRay ray, int x, float bottom, float top, int z)
        {
            float at = RayBox.Entry(ray.Ox, ray.Oy, ray.Oz, ray.Dx, ray.Dy, ray.Dz, x + 0.5f - TipHalfWidth, bottom, z + 0.5f - TipHalfWidth,
                x + 0.5f + TipHalfWidth, top, z + 0.5f + TipHalfWidth);
            return at > 0f ? at : float.PositiveInfinity;
        }

        private static int Floor(float v) => (int)Math.Floor(v);

        private static float Inverse(float d) => Math.Abs(d) > 1e-6f ? 1f / Math.Abs(d) : float.PositiveInfinity;

        /// <summary>The distance along the ray to the first cell boundary on one axis.</summary>
        private static float FirstBoundary(float o, int cell, float d, float inv)
            => float.IsInfinity(inv) ? float.PositiveInfinity : (d > 0f ? (cell + 1 - o) : (o - cell)) * inv;
    }
}
