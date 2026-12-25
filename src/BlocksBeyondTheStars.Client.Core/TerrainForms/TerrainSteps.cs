// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What <see cref="TerrainSteps"/> has to know of a cell of the chunk being meshed.</summary>
    public interface ITerrainGround
    {
        /// <summary><see cref="TerrainSteps.Ground"/> of a natural terrain cell that may take a form; 0 for every other cell
        /// (air, a built or edited cell, a shore, rock beside a dug cell) and for every cell of another chunk.</summary>
        int GroundAt(int wx, int wy, int wz);
    }

    /// <summary>The pieces missing from a cell: up to <see cref="Max"/> boxes in its micro cells (8 per block edge).</summary>
    public sealed class TerrainStepForm
    {
        /// <summary>A cell loses at most one box at each of two sides.</summary>
        public const int Max = 2;

        private readonly Box[] _boxes = new Box[Max];

        /// <summary>A box in micro cells, [X0, X1) × [Y0, Y1) × [Z0, Z1).</summary>
        public readonly struct Box
        {
            public Box(int x0, int y0, int z0, int x1, int y1, int z1)
            {
                X0 = x0;
                Y0 = y0;
                Z0 = z0;
                X1 = x1;
                Y1 = y1;
                Z1 = z1;
            }

            public int X0 { get; }

            public int Y0 { get; }

            public int Z0 { get; }

            public int X1 { get; }

            public int Y1 { get; }

            public int Z1 { get; }

            /// <summary>The box's lower bound along an axis (0 = X, 1 = Y, 2 = Z).</summary>
            public int Low(int axis) => axis == 0 ? X0 : axis == 1 ? Y0 : Z0;

            /// <summary>The box's upper bound along an axis (0 = X, 1 = Y, 2 = Z).</summary>
            public int High(int axis) => axis == 0 ? X1 : axis == 1 ? Y1 : Z1;

            public bool Contains(int x, int y, int z) => x >= X0 && x < X1 && y >= Y0 && y < Y1 && z >= Z0 && z < Z1;
        }

        public int Count { get; private set; }

        public Box this[int i] => _boxes[i];

        public void Clear() => Count = 0;

        public void Add(Box box)
        {
            if (Count < Max)
            {
                _boxes[Count++] = box;
            }
        }

        /// <summary>Whether the micro cell is left standing.</summary>
        public bool Filled(int x, int y, int z)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_boxes[i].Contains(x, y, z))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Terrain steps (LOOK.md §17): the calm successor of the terrain forms' recipes. Where <see cref="TerrainForms"/> rolls a
    /// form for every single cell — so a rock edge reads as many thin ledges, grooves and joints — a step belongs to a group of
    /// blocks: one step of one depth and height runs along two to four blocks of an edge, and in a wall two or three blocks by
    /// two stand back together. Where the wall goes on under the edge, about half the steps of rock and a third of those of
    /// soil take half of the block below along. Flat ground and ceilings stay whole blocks.
    /// <para>
    /// <b>Groups.</b> The blocks along an edge are taken in windows of four, aligned with the chunks. A window's hash (world
    /// place, side, world seed) says whether it has a step, which of its blocks it covers and how large it is; the blocks that
    /// cannot take it (covered, edited, another material) cut the run short. So every client draws the same steps, and a step
    /// never reaches into another chunk, whose edited cells this build does not know.
    /// </para>
    /// <para>
    /// <b>Self-contained.</b> A step ends inside its last block (two or three micro cells before the border) or runs out into the open
    /// air. Between two blocks of a group its cross-section is the same on both sides. So a missing piece never lies against a
    /// block that does not have it too: no neighbour's face has to be drawn for it, and the block edges at the ends stay whole.
    /// </para>
    /// Display only: the cell stays a cube for collision and every rule.
    /// </summary>
    public static class TerrainSteps
    {
        private const int G = TerrainForms.G;
        private const int Chunk = Shared.World.WorldConstants.ChunkSize;

        /// <summary>Blocks per window. A chunk is a whole number of windows, so no group crosses a chunk border.</summary>
        public const int Window = 4;

        /// <summary>How deep a set-back wall lies behind its neighbours, in micro cells.</summary>
        public const int WallDepth = 2;

        private const int KindNone = 0, KindEdge = 1, KindWall = 2;

        // The base chance of a window per family (none, rock, soft, grass), before the region (TerrainForms.Zone) and the world.
        // For the steps it leaves about one edge block in three with a step: most edges are meant to be whole blocks.
        private static readonly float[] StepChance = { 0f, 0.65f, 0.65f, 0.65f };
        private static readonly float[] WallChance = { 0f, 0.45f, 0.30f, 0f };

        // The share of the steps that take half of the block below along where they can (IsTall), of 256.
        private static readonly int[] TallShare = { 0, 140, 80, 0 };

        /// <summary>A natural cell as <see cref="ITerrainGround.GroundAt"/> reports it: its material family
        /// (<see cref="TerrainForms.FamilyOf"/>) and its sides toward air (bit f, mesher order +Y, −Y, +X, −X, +Z, −Z).</summary>
        public static int Ground(byte family, int open) => family | (open << 2);

        /// <summary>
        /// The pieces missing from the cell into <paramref name="form"/>; false = it stays a cube. <paramref name="density"/>
        /// scales every chance (1 = the shipped look). <paramref name="notch"/> = the piece missing from the cell's top edge
        /// (the first one where two sides have a step): the ground details grow around it and on its lower step.
        /// </summary>
        public static bool TrySelect(ITerrainGround ground, int wx, int wy, int wz, long salt, float density, TerrainStepForm form,
            out TopNotch notch)
        {
            notch = default;
            form.Clear();
            int own = ground.GroundAt(wx, wy, wz);
            int kind = KindOf(own);
            if (kind == KindNone || density <= 0f)
            {
                return false;
            }

            for (int side = 2; side < 6; side++)
            {
                if (!TakesSide(own, side))
                {
                    continue;
                }

                int t = side < 4 ? wz : wx, p = side < 4 ? wx : wz;
                if (kind == KindEdge)
                {
                    if (StepAt(new Lane(ground, side, wy, p, own & 3, salt), t, density, out var step))
                    {
                        AddBox(form, side, step.From, step.To, Math.Max(0, G - step.Height), G, step.Depth);
                        notch = notch.Any ? notch : NotchOf(side, step);
                    }
                }
                else if (KindOf(ground.GroundAt(wx, wy + 1, wz)) == KindEdge)
                {
                    // The block under an edge: only the lower half of a tall step.
                    if (StepAt(new Lane(ground, side, wy + 1, p, own & 3, salt), t, density, out var step) && step.Height > G)
                    {
                        AddBox(form, side, step.From, step.To, (2 * G) - step.Height, G, step.Depth);
                    }
                }
                else
                {
                    AddWall(new Lane(ground, side, wy, p, own & 3, salt), t, density, form);
                }
            }

            return form.Count > 0;
        }

        /// <summary>Edge (open on top and at one or two sides), wall (open at one or two sides only) or neither.</summary>
        private static int KindOf(int ground)
        {
            int open = ground >> 2, sides = 0;
            for (int v = open >> 2; v != 0; v >>= 1)
            {
                sides += v & 1;
            }

            if ((ground & 3) == TerrainForms.FamilyNone || sides == 0 || sides > 2)
            {
                return KindNone;
            }

            return (open & 1) == 0 ? KindWall : (open & 2) == 0 ? KindEdge : KindNone;
        }

        /// <summary>Whether a piece may go missing at the open side: at its first one, and at the second one where the two meet
        /// at a corner — a ridge one block wide loses a step on one side only, or a blade would be left. Grass takes one side:
        /// its details know one missing piece (<see cref="TopNotch"/>).</summary>
        private static bool TakesSide(int ground, int side)
        {
            int open = ground >> 2;
            if ((open & (1 << side)) == 0)
            {
                return false;
            }

            int first = 2;
            while ((open & (1 << first)) == 0)
            {
                first++;
            }

            return side == first || ((ground & 3) != TerrainForms.FamilyGrass && side >> 1 != first >> 1);
        }

        /// <summary>The blocks a group lies in: a row at height <see cref="Y"/> behind the plane <see cref="P"/>, open at
        /// <see cref="Side"/>.</summary>
        private readonly struct Lane
        {
            private readonly ITerrainGround _ground;

            public Lane(ITerrainGround ground, int side, int y, int p, int family, long salt)
            {
                _ground = ground;
                Side = side;
                Y = y;
                P = p;
                Family = family;
                Salt = salt;
            }

            public int Side { get; }

            public int Y { get; }

            public int P { get; }

            public int Family { get; }

            public long Salt { get; }

            /// <summary>The cell <paramref name="t"/> along the row, <paramref name="up"/> blocks above it.</summary>
            public int At(int t, int up) => Side < 4 ? _ground.GroundAt(P, Y + up, t) : _ground.GroundAt(t, Y + up, P);

            /// <summary>Whether that cell is of this material and may lose a piece at this side as a <paramref name="kind"/>.</summary>
            public bool Takes(int t, int up, int kind)
            {
                int g = At(t, up);
                return (g & 3) == Family && KindOf(g) == kind && TakesSide(g, Side);
            }

            /// <summary>Whether that cell is open toward the row's low (−1) or high (+1) end.</summary>
            public bool OpenToward(int t, int up, int sign)
                => ((At(t, up) >> 2) & (1 << (Side < 4 ? (sign > 0 ? 4 : 5) : (sign > 0 ? 2 : 3)))) != 0;

            public ulong Hash(int t, int y, int kind) => TerrainForms.Hash(t, (y * 8) + Side, P, Salt ^ (0x57E95 + kind));

            /// <summary>Whether a window has a group at all: the base chance × the rough and calm regions × the world's
            /// strength, never above nine in ten.</summary>
            public bool Has(ulong hash, int window, float chance, float density)
            {
                int c = window + (Window / 2);
                float zone = Side < 4 ? TerrainForms.Zone(P, c, Salt) : TerrainForms.Zone(c, P, Salt);
                return (hash & 0xFFFF) / 65535f < Math.Min(0.9f, chance * zone * TerrainForms.WorldStrength(Salt) * density);
            }
        }

        /// <summary>A step in one cell: from … to along the edge, how deep it reaches in and how far down (more than a block:
        /// it goes on in the block below), in micro cells.</summary>
        private readonly struct Step
        {
            public Step(int from, int to, int depth, int height)
            {
                From = from;
                To = to;
                Depth = depth;
                Height = height;
            }

            public int From { get; }

            public int To { get; }

            public int Depth { get; }

            public int Height { get; }
        }

        /// <summary>The step of the edge cell <paramref name="t"/> of the row, if its window has one that reaches it.</summary>
        private static bool StepAt(in Lane lane, int t, float density, out Step step)
        {
            step = default;
            int window = t & ~(Window - 1);
            ulong h = lane.Hash(window, lane.Y, 0);
            if (!lane.Has(h, window, StepChance[lane.Family], density))
            {
                return false;
            }

            int roll = (int)((h >> 16) & 3), length = roll == 0 ? 2 : roll == 3 ? 4 : 3;
            int start = window + (int)((h >> 20) % (ulong)(Window + 1 - length)), end = start + length - 1;
            if (t < start || t > end || !lane.Takes(t, 0, KindEdge))
            {
                return false;
            }

            int lo = t, hi = t;
            while (lo > start && lane.Takes(lo - 1, 0, KindEdge))
            {
                lo--;
            }

            while (hi < end && lane.Takes(hi + 1, 0, KindEdge))
            {
                hi++;
            }

            bool tall = IsTall(lane, start, end, (int)((h >> 24) & 0xFF));
            bool outLo = lane.OpenToward(lo, 0, -1) && (!tall || lane.OpenToward(lo, -1, -1));
            bool outHi = lane.OpenToward(hi, 0, 1) && (!tall || lane.OpenToward(hi, -1, 1));
            if (lo == hi)
            {
                return false; // a dent in a single block is what the steps are meant to end, and under snow its rim is a white loop
            }

            int from = t == lo && !outLo ? 2 + (int)((h >> 32) & 1) : 0;
            int to = t == hi && !outHi ? G - 2 - (int)((h >> 33) & 1) : G;
            bool rock = lane.Family == TerrainForms.FamilyRock;
            int depth = rock && !tall ? 3 : 2 + (int)((h >> 34) & 1);
            step = new Step(from, to, depth, (rock ? 3 : 2) + (int)((h >> 35) & 1) + (tall ? G : 0));
            return true;
        }

        /// <summary>Whether the group's step goes on in the blocks below: by its roll, and only where every block of the group
        /// that takes the step stands on a block of the same wall. One answer for the whole group, so the block above and the
        /// one below read the same step — and on a ledge one block high the step is a low one instead of none.</summary>
        private static bool IsTall(in Lane lane, int start, int end, int roll)
        {
            bool tall = (lane.Y & (Chunk - 1)) != 0 && roll < TallShare[lane.Family];
            for (int i = start; tall && i <= end; i++)
            {
                tall = !lane.Takes(i, 0, KindEdge) || lane.Takes(i, -1, KindWall);
            }

            return tall;
        }

        /// <summary>The wall cell's share of a set-back: two or three blocks by two that stand back together. The group is taken
        /// whole or not at all, so its outline is always a plain rectangle.</summary>
        private static void AddWall(in Lane lane, int t, float density, TerrainStepForm form)
        {
            int window = t & ~(Window - 1), windowY = lane.Y & ~(Window - 1);
            ulong h = lane.Hash(window, windowY / Window, 1);
            if (!lane.Has(h, window, WallChance[lane.Family], density))
            {
                return;
            }

            int length = 2 + (int)((h >> 16) & 1);
            int t0 = window + (int)((h >> 20) % (ulong)(Window + 1 - length)), y0 = windowY + (int)((h >> 28) % (Window - 1));
            if (t < t0 || t >= t0 + length || lane.Y < y0 || lane.Y > y0 + 1)
            {
                return;
            }

            bool outLo = true, outHi = true, outDown = true;
            for (int y = y0; y <= y0 + 1; y++)
            {
                for (int i = t0; i < t0 + length; i++)
                {
                    int above = lane.At(i, y - lane.Y + 1);
                    if (!lane.Takes(i, y - lane.Y, KindWall) || above == 0 || ((above >> 2) & 1) != 0)
                    {
                        return; // not all of it is wall, or it lies right under an edge, where the steps are at home
                    }

                    outDown &= y > y0 || ((lane.At(i, y - lane.Y) >> 2) & 2) != 0;
                }

                outLo &= lane.OpenToward(t0, y - lane.Y, -1);
                outHi &= lane.OpenToward(t0 + length - 1, y - lane.Y, 1);
            }

            AddBox(form, lane.Side, t == t0 && !outLo ? 2 : 0, t == t0 + length - 1 && !outHi ? G - 2 : G,
                lane.Y == y0 && !outDown ? 2 : 0, lane.Y == y0 ? G : G - 2, WallDepth);
        }

        /// <summary>Takes the box [from, to) along the side × [y0, y1), <paramref name="depth"/> deep, out of the form.</summary>
        private static void AddBox(TerrainStepForm form, int side, int from, int to, int y0, int y1, int depth)
            => form.Add(side switch
            {
                2 => new TerrainStepForm.Box(G - depth, y0, from, G, y1, to),
                3 => new TerrainStepForm.Box(0, y0, from, depth, y1, to),
                4 => new TerrainStepForm.Box(from, y0, G - depth, to, y1, G),
                _ => new TerrainStepForm.Box(from, y0, 0, to, y1, depth),
            });

        private static TopNotch NotchOf(int side, in Step s)
        {
            int floor = Math.Max(0, G - s.Height);
            return side switch
            {
                2 => new TopNotch(side, G - s.Depth, s.From, G, s.To, floor),
                3 => new TopNotch(side, 0, s.From, s.Depth, s.To, floor),
                4 => new TopNotch(side, s.From, G - s.Depth, s.To, G, floor),
                _ => new TopNotch(side, s.From, 0, s.To, s.Depth, floor),
            };
        }
    }
}
