// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using BlocksBeyondTheStars.Shared.Primitives;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Purely local, client-side detection of falling water (a waterfall column) from block ids alone — no
    /// worldgen or network data, so it works on every world and old saves, like <c>WaterSurface</c>.
    /// The server marks falling fluid internally but never sends it, so both the mesher (visible cascade) and
    /// the mist VFX (<c>WaterfallMistView</c>) infer it here from the same rule. Lives in Client.Core since
    /// #1745 so the rule is covered by plain .NET tests; the Unity scripts only call it.
    /// </summary>
    public static class WaterfallDetect
    {
        /// <summary>#4728: water with this many cells of water behind its open side is the edge of a standing body.</summary>
        public const int BodyCells = 3;

        /// <summary>#4728: the highest open side a standing body has. Anything taller runs down however thick it is: the falls off a
        /// sky island are seven cells wide.</summary>
        public const int WallCells = 8;

        /// <summary>#4728: a column with this many thin cells hangs down as a sheet, whatever body its upper cells belong to.</summary>
        public const int SheetCells = 3;

        /// <summary>#4728: how far to the side and up or down of a cell a changed block can still turn its open side from a lake's
        /// into a fall's (<see cref="RunsFree"/>): the walk behind the side with a post in its way, and the open column.</summary>
        public const int SideReach = BodyCells + 1, HeightReach = WallCells + 2;

        /// <summary>A <i>falling</i> water cell: water with water directly above (so it's fed from above, not a
        /// surface) and open to the air on its sides — a thin hanging stream. The air-side test is what
        /// separates a waterfall column from a filled deep pool (whose sides are water or bank). By its shape alone the open side
        /// of a calm lake reads as falling too; for water <see cref="RunsFree"/> tells the two apart (#4728).
        /// <para>Two open sides settle it. ONE open side is a curtain (#1745): a row of waterfall blocks along a
        /// wall pours a sheet of side-by-side columns, and every column in it has water to its left and right,
        /// the wall behind and air only in front. Such a cell counts as falling when a neighbour along the sheet
        /// is the same kind of cell — water, water above, open toward the same side. A pool cell beside a bank
        /// has no such neighbour: its neighbours along the shore are closed on that side too.</para></summary>
        /// <param name="loaded">Optional "is this cell's chunk actually streamed in?" test. A cell we don't hold
        /// reads as air through <paramref name="worldBlock"/>, which used to make every submerged cell along the
        /// streamed region's edge a "waterfall" — scrolling streaks down the flanks of an ordinary deep sea
        /// (#987). Null = everything is loaded.</param>
        public static bool IsFalling(System.Func<int, int, int, BlockId> worldBlock, BlockId waterId, int x, int y, int z,
            System.Func<int, int, int, bool>? loaded = null)
        {
            if (worldBlock(x, y, z).Value != waterId.Value)
            {
                return false;
            }

            if (worldBlock(x, y + 1, z).Value != waterId.Value)
            {
                return false; // nothing above → it's the surface, not a falling column
            }

            bool px = OpenAir(worldBlock, loaded, x + 1, y, z);
            bool mx = OpenAir(worldBlock, loaded, x - 1, y, z);
            bool pz = OpenAir(worldBlock, loaded, x, y, z + 1);
            bool mz = OpenAir(worldBlock, loaded, x, y, z - 1);
            int air = (px ? 1 : 0) + (mx ? 1 : 0) + (pz ? 1 : 0) + (mz ? 1 : 0);
            if (air >= 2)
            {
                return true;
            }

            if (air == 0)
            {
                return false;
            }

            // Exactly one open side: a curtain cell if a neighbour along the sheet hangs the same way.
            if (px || mx)
            {
                int ox = px ? 1 : -1;
                return SheetNeighbour(worldBlock, loaded, waterId, x, y, z + 1, ox, 0)
                    || SheetNeighbour(worldBlock, loaded, waterId, x, y, z - 1, ox, 0);
            }

            int oz = pz ? 1 : -1;
            return SheetNeighbour(worldBlock, loaded, waterId, x + 1, y, z, 0, oz)
                || SheetNeighbour(worldBlock, loaded, waterId, x - 1, y, z, 0, oz);
        }

        /// <summary>#4728: whether the water of a cell runs down free, or only stands there with an open side. A lake beside a
        /// jetty, a dug bank or a dry room has the shape <see cref="IsFalling"/> looks for as well, over its whole length. What
        /// tells the two apart is the water behind the open side: a fall is a thin sheet in front of rock or air, a lake goes on.
        /// <para>The answer is one for the whole open column, from the layer it hangs from down to its foot, so no side is part
        /// lake and part fall. A column of two or three cells with two thin ones runs, and so does any with
        /// <see cref="SheetCells"/>; fewer are a stone on the bed or a bed that rises behind the side. An open side more than
        /// <see cref="WallCells"/> cells high is never a lake's.</para></summary>
        /// <param name="body">Which cells carry the body of water on (a plant or a stair standing in it does); null = only
        /// the water itself.</param>
        public static bool RunsFree(System.Func<int, int, int, BlockId> worldBlock, BlockId waterId, int x, int y, int z,
            System.Func<int, int, int, bool>? loaded = null, System.Func<int, int, int, bool>? body = null)
        {
            var water = new Body(worldBlock, waterId, loaded, body);
            if (waterId.IsAir || !water.IsFed(x, y, z))
            {
                return false;
            }

            int top = y, foot = y;
            while (y - foot < WallCells && water.IsOpen(x, foot - 1, z))
            {
                foot--;
            }

            while (top - foot < WallCells && water.IsFed(x, top + 1, z))
            {
                top++;
            }

            if (top - foot >= WallCells)
            {
                return true;
            }

            int lip = water.IsOpen(x, top + 1, z) ? top + 1 : top, thin = 0;
            for (int at = lip; at >= foot && thin < SheetCells; at--)
            {
                thin += water.StandsBehind(x, at, z) ? 0 : 1;
            }

            return thin >= SheetCells || (thin == 2 && lip - foot < SheetCells);
        }

        /// <summary>#4728: the drop of the water that <see cref="RunsFree"/> onto the landing cell (x,y,z), like
        /// <see cref="ImpactDrop"/>: 0 under the open side of a lake. One column has one answer, so it is asked for once.</summary>
        public static int FreeDrop(System.Func<int, int, int, BlockId> worldBlock, BlockId waterId, int x, int y, int z, int cap,
            System.Func<int, int, int, bool>? loaded = null, System.Func<int, int, int, bool>? body = null)
        {
            if (worldBlock(x, y + 1, z).Value != waterId.Value && worldBlock(x, y + 2, z).Value != waterId.Value)
            {
                return 0; // nearly every cell of a scan ends here
            }

            var water = new Body(worldBlock, waterId, loaded, body);
            if (!water.IsFed(x, y + 1, z) || water.IsFed(x, y, z))
            {
                return 0; // nothing falls onto this cell, or it is part of the column
            }

            int h = 0;
            while (h < cap && water.IsFed(x, y + h + 1, z))
            {
                h++;
            }

            return RunsFree(worldBlock, waterId, x, y + 1, z, loaded, body) ? h : 0;
        }

        /// <summary>#4728: whether an edit that opened or closed a cell can turn an open side near it from a lake's into a fall's
        /// or back: the cell is the open side of a water column, or lies in the way behind one (<see cref="SideReach"/>).</summary>
        public static bool EditTurnsASide(System.Func<int, int, int, ushort> blockAt, ushort waterId, ushort oldId, ushort newId, int x, int y, int z)
        {
            if (waterId == 0 || (oldId == 0) == (newId == 0))
            {
                return false;
            }

            for (int d = 1; d <= SideReach; d++)
            {
                for (int across = -1; across <= 1; across++)
                {
                    if (Column(x + d, z + across, d, across) || Column(x - d, z + across, d, across)
                        || Column(x + across, z + d, d, across) || Column(x + across, z - d, d, across))
                    {
                        return true;
                    }
                }
            }

            return false;

            bool Column(int cx, int cz, int d, int across)
                => blockAt(cx, y, cz) == waterId && (blockAt(cx, y + 1, cz) == waterId || blockAt(cx, y - 1, cz) == waterId)
                && ((d == 1 && across == 0) || blockAt(cx + 1, y, cz) == 0 || blockAt(cx - 1, y, cz) == 0
                    || blockAt(cx, y, cz + 1) == 0 || blockAt(cx, y, cz - 1) == 0);
        }

        /// <summary>The body of water <see cref="RunsFree"/> walks through: the water and what stands in it.</summary>
        private readonly struct Body
        {
            private readonly System.Func<int, int, int, BlockId> _block;
            private readonly System.Func<int, int, int, bool>? _loaded, _body;
            private readonly ushort _water;

            public Body(System.Func<int, int, int, BlockId> block, BlockId water, System.Func<int, int, int, bool>? loaded,
                System.Func<int, int, int, bool>? body)
            {
                _block = block;
                _water = water.Value;
                _loaded = loaded;
                _body = body;
            }

            private bool Holds(int x, int y, int z)
            {
                var b = _block(x, y, z);
                return b.Value == _water || (!b.IsAir && _body != null && _body(x, y, z));
            }

            private bool Air(int x, int y, int z) => OpenAir(_block, _loaded, x, y, z);

            /// <summary>Water with air on any side: a cell at a notch of a thick fall has just one open side and nobody beside it
            /// that hangs the same way, and still is a part of it.</summary>
            public bool IsOpen(int x, int y, int z)
                => Holds(x, y, z) && (Air(x + 1, y, z) || Air(x - 1, y, z) || Air(x, y, z + 1) || Air(x, y, z - 1));

            /// <summary>An open cell with water above it.</summary>
            public bool IsFed(int x, int y, int z) => Holds(x, y + 1, z) && IsOpen(x, y, z);

            /// <summary>Whether a standing body lies behind every open side of the cell. If not, the cell is thin.</summary>
            public bool StandsBehind(int x, int y, int z)
                => Backed(x, y, z, 1, 0) && Backed(x, y, z, -1, 0) && Backed(x, y, z, 0, 1) && Backed(x, y, z, 0, -1)
                && Corner(x, y, z, 1, 1) && Corner(x, y, z, 1, -1) && Corner(x, y, z, -1, 1) && Corner(x, y, z, -1, -1);

            /// <summary>A sheet that hangs around the corner of a rock is long along both of its sides; a lake fills the corner.</summary>
            private bool Corner(int x, int y, int z, int ox, int oz)
                => !Air(x + ox, y, z) || !Air(x, y, z + oz) || Holds(x - ox, y, z - oz) || (_loaded != null && !_loaded(x - ox, y, z - oz));

            private bool Backed(int x, int y, int z, int ox, int oz)
            {
                if (!Air(x + ox, y, z + oz))
                {
                    return true;
                }

                bool post = false;
                for (int cells = 1, d = 1; cells <= BodyCells; d++)
                {
                    int bx = x - (ox * d), bz = z - (oz * d);
                    if (Holds(bx, y, bz))
                    {
                        cells++;
                        continue;
                    }

                    // The water ends early: a pool three cells wide against its far bank still is one, and so is water that runs on
                    // into a chunk we do not hold; a thinner sheet, or one with air behind it as well, is a fall.
                    bool air = _block(bx, y, bz).IsAir;
                    if (_loaded != null && !_loaded(bx, y, bz))
                    {
                        return cells > 1;
                    }

                    if (air || cells == BodyCells)
                    {
                        return !air;
                    }

                    // One block with water on both sides is a post or a stone in the lake: look past it, once.
                    if (post || !Holds(bx + oz, y, bz + ox) || !Holds(bx - oz, y, bz - ox))
                    {
                        return false;
                    }

                    post = true;
                }

                return true;
            }
        }

        /// <summary>A cell that belongs to the same hanging sheet: water, fed from above, and open to the air
        /// on the same side (<paramref name="ox"/>/<paramref name="oz"/>) as the cell asking.</summary>
        private static bool SheetNeighbour(System.Func<int, int, int, BlockId> worldBlock, System.Func<int, int, int, bool>? loaded,
            BlockId waterId, int x, int y, int z, int ox, int oz)
            => worldBlock(x, y, z).Value == waterId.Value
            && worldBlock(x, y + 1, z).Value == waterId.Value
            && OpenAir(worldBlock, loaded, x + ox, y, z + oz);

        /// <summary>Air the column could actually fall through: empty AND in a chunk we hold.</summary>
        private static bool OpenAir(System.Func<int, int, int, BlockId> worldBlock, System.Func<int, int, int, bool>? loaded, int x, int y, int z)
            => worldBlock(x, y, z).IsAir && (loaded == null || loaded(x, y, z));

        /// <summary>If (x,y,z) is the LANDING cell a waterfall rests on — i.e. it is not itself falling water but
        /// the cell directly above it is — return how many falling-water cells stack above it (the drop height),
        /// counted up to <paramref name="cap"/>. Otherwise 0. The mist source sits just above this cell. This is
        /// what lets the caller spawn spray only where a real drop terminates, once per column.</summary>
        public static int ImpactDrop(System.Func<int, int, int, BlockId> worldBlock, BlockId waterId, int x, int y, int z, int cap)
        {
            if (IsFalling(worldBlock, waterId, x, y, z))
            {
                return 0; // mid-column, not a landing
            }

            if (!IsFalling(worldBlock, waterId, x, y + 1, z))
            {
                return 0; // nothing falling onto this cell
            }

            int h = 0;
            for (int d = 1; d <= cap; d++)
            {
                if (!IsFalling(worldBlock, waterId, x, y + d, z))
                {
                    break;
                }

                h++;
            }

            return h;
        }
    }
}
