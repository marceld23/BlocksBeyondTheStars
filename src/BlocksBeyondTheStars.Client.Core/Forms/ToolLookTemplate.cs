// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The standard tool as a start for an own look (#4900): the editor opens a tool without an own look on an empty canvas, and
    /// the first painted cell replaces the whole tool — so nobody could simply recolour the drill they know. This turns the
    /// standard model's parts (<see cref="HeldItemShapes.Parts"/>) into cells of the look's grid.
    /// <list type="bullet">
    /// <item>The tool stays where the hand holds it. Along an axis where it sticks out of the grid it moves in; where it is longer
    /// than the grid (a sword, a spear) it is made shorter, so the whole tool is there (<see cref="Result.Shortened"/>).</item>
    /// <item>Big parts first, small ones over them, so the details stay. A thin part is at least one cell thick; a part that
    /// would fill hardly any of its cells (a screw, a wire) is left out instead of growing into a block.</item>
    /// <item>Every colour becomes the nearest of the fifteen; a colour glows when most of its cells come from glowing parts.</item>
    /// <item>When the result needs more boxes than a look may have, the smallest parts go until it fits.</item>
    /// </list>
    /// Unity-free and deterministic; the editor puts the result on the canvas as one undo step.
    /// </summary>
    public static class ToolLookTemplate
    {
        /// <summary>A part that fills less than this share of the cells it would take is left out.</summary>
        private const float LeastFill = 0.08f;

        /// <summary>The look (empty when there is nothing to draw) and whether the tool had to be made shorter for the grid.</summary>
        public readonly struct Result
        {
            public Result(string look, bool shortened)
            {
                Look = look;
                Shortened = shortened;
            }

            public string Look { get; }

            public bool Shortened { get; }
        }

        /// <summary>One part in grid cells: <c>[X0,X1)</c> × <c>[Y0,Y1)</c> × <c>[Z0,Z1)</c>.</summary>
        private readonly struct Cells
        {
            public Cells(int[] lo, int[] hi, int color, bool glow, float volume, float fill)
            {
                Lo = lo;
                Hi = hi;
                Color = color;
                Glow = glow;
                Volume = volume;
                Fill = fill;
            }

            public int[] Lo { get; }

            public int[] Hi { get; }

            public int Color { get; }

            public bool Glow { get; }

            public float Volume { get; }

            public float Fill { get; }
        }

        private static readonly int[] GridSize = { ToolLook.SizeX, ToolLook.SizeY, ToolLook.SizeZ };
        private static readonly float[] GridOrigin = { ToolLook.OriginX, ToolLook.OriginY, ToolLook.OriginZ };

        /// <summary>The look made from a tool's standard parts.</summary>
        public static Result From(IReadOnlyList<HeldItemShapes.Part>? parts)
        {
            if (parts == null || parts.Count == 0)
            {
                return new Result(string.Empty, false);
            }

            bool shortened = false;
            var move = new float[3];
            var scale = new float[3];
            for (int axis = 0; axis < 3; axis++)
            {
                shortened |= Fit(parts, axis, out move[axis], out scale[axis]);
            }

            var cells = parts.Select(p => ToCells(p, move, scale)).OrderByDescending(c => c.Volume).ToList();
            var kept = cells.Where(c => c.Fill >= LeastFill).ToList();
            if (kept.Count == 0)
            {
                kept = cells; // nothing but thin parts: better too thick than nothing
            }

            for (; kept.Count > 0; kept.RemoveAt(kept.Count - 1))
            {
                string look = Compose(kept); // empty while it needs too many boxes
                if (look.Length > 0)
                {
                    return new Result(look, shortened);
                }
            }

            return new Result(string.Empty, shortened);
        }

        /// <summary>The layer with the most cells — where a fresh template is best seen.</summary>
        public static int FullestLayer(string look)
        {
            if (!ToolLook.TryRead(look, out byte[] v, out _))
            {
                return 0;
            }

            int best = 0, most = -1;
            const int perLayer = ToolLook.SizeX * ToolLook.SizeZ;
            for (int y = 0; y < ToolLook.SizeY; y++)
            {
                int n = 0;
                for (int i = y * perLayer; i < (y + 1) * perLayer; i++)
                {
                    n += v[i] != 0 ? 1 : 0;
                }

                if (n > most)
                {
                    most = n;
                    best = y;
                }
            }

            return best;
        }

        /// <summary>The palette colour nearest to a colour (weighted as the eye sees it; never "empty").</summary>
        public static int NearestColor(float r, float g, float b)
        {
            int best = 1;
            float least = float.MaxValue;
            for (int i = 1; i < ToolLook.Palette.Count; i++)
            {
                if (!HeldModelPart.TryParseColor(ToolLook.Palette[i], out float pr, out float pg, out float pb))
                {
                    continue;
                }

                float red = (r + pr) / 2f, dr = r - pr, dg = g - pg, db = b - pb;
                float d = ((2f + red) * dr * dr) + (4f * dg * dg) + ((3f - red) * db * db);
                if (d < least)
                {
                    least = d;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>How the tool is moved and scaled along one axis so it lies in the grid; true when it had to shrink.</summary>
        private static bool Fit(IReadOnlyList<HeldItemShapes.Part> parts, int axis, out float move, out float scale)
        {
            float lo = parts.Min(p => Centre(p, axis) - (Size(p, axis) / 2f)), hi = parts.Max(p => Centre(p, axis) + (Size(p, axis) / 2f));
            float gridLo = GridOrigin[axis], length = GridSize[axis] * ToolLook.Voxel, gridHi = gridLo + length;
            const float half = ToolLook.Voxel / 2f; // less than half a cell outside is cut by the rounding, nobody sees it
            scale = 1f;
            move = 0f;
            if (lo >= gridLo - half && hi <= gridHi + half)
            {
                return false;
            }

            if (hi - lo <= length + half)
            {
                move = lo < gridLo ? gridLo - lo : gridHi - hi;
                return false;
            }

            scale = length / (hi - lo);
            move = gridLo - (lo * scale);
            return true;
        }

        private static Cells ToCells(HeldItemShapes.Part part, float[] move, float[] scale)
        {
            var lo = new int[3];
            var hi = new int[3];
            float volume = 1f, room = 1f;
            for (int axis = 0; axis < 3; axis++)
            {
                float size = Size(part, axis) * scale[axis];
                float centre = ((Centre(part, axis) * scale[axis]) + move[axis] - GridOrigin[axis]) / ToolLook.Voxel;
                float halfCells = size / ToolLook.Voxel / 2f;
                int a = Round(centre - halfCells), b = Round(centre + halfCells);
                if (b <= a)
                {
                    a = (int)Math.Floor(centre);
                    b = a + 1;
                }

                lo[axis] = Math.Max(0, Math.Min(GridSize[axis] - 1, a));
                hi[axis] = Math.Max(lo[axis] + 1, Math.Min(GridSize[axis], b));
                volume *= size;
                room *= (b - a) * ToolLook.Voxel;
            }

            bool glow = part.Glow || part.Material == HeldMaterials.Energy;
            return new Cells(lo, hi, NearestColor(part.Color.R, part.Color.G, part.Color.B), glow, volume, volume / room);
        }

        private static string Compose(List<Cells> parts)
        {
            var voxels = new byte[ToolLook.VoxelCount];
            var glows = new bool[ToolLook.VoxelCount];
            foreach (var part in parts)
            {
                for (int y = part.Lo[1]; y < part.Hi[1]; y++)
                {
                    for (int z = part.Lo[2]; z < part.Hi[2]; z++)
                    {
                        for (int x = part.Lo[0]; x < part.Hi[0]; x++)
                        {
                            int i = ToolLook.IndexOf(x, y, z);
                            voxels[i] = (byte)part.Color;
                            glows[i] = part.Glow;
                        }
                    }
                }
            }

            int mask = 0;
            for (int color = 1; color < ToolLook.Palette.Count; color++)
            {
                int lit = 0, all = 0;
                for (int i = 0; i < voxels.Length; i++)
                {
                    if (voxels[i] == color)
                    {
                        all++;
                        lit += glows[i] ? 1 : 0;
                    }
                }

                if (lit * 2 > all)
                {
                    mask |= 1 << color;
                }
            }

            return ToolLook.Compose(voxels, mask);
        }

        /// <summary>Half a cell rounds up on both ends, so a part keeps its width wherever it stands.</summary>
        private static int Round(float cells) => (int)Math.Floor(cells + 0.5f + 1e-4f);

        private static float Centre(HeldItemShapes.Part p, int axis) => axis == 0 ? p.Position.X : axis == 1 ? p.Position.Y : p.Position.Z;

        private static float Size(HeldItemShapes.Part p, int axis) => axis == 0 ? p.Size.X : axis == 1 ? p.Size.Y : p.Size.Z;
    }
}
