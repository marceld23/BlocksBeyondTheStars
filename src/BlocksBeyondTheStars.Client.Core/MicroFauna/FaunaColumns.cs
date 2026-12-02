// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>How the micro-fauna's column probes class one cell — what a critter could stand on, cruise over or swim in.</summary>
    public enum FaunaCell
    {
        /// <summary>Empty — nothing there.</summary>
        Air,

        /// <summary>Lava or a still liquid (oil, gas, gas_dense, Ressaw): a surface a flier follows, never a floor, and
        /// nothing lives in it.</summary>
        Liquid,

        /// <summary>Any other cell that is not air — terrain, a deck, grass and flora alike.</summary>
        Ground,

        /// <summary>#4149: water (or a plant the water surrounds) — a surface for fliers like <see cref="Liquid"/>, and the
        /// one liquid the aquatic kinds live in.</summary>
        Water,
    }

    /// <summary>A world column the micro-fauna probes read cell by cell (#2581). Implemented by a struct so the probes scan
    /// the live world every frame without allocating (#1554), and by a plain array in the tests.</summary>
    public interface IFaunaColumn
    {
        FaunaCell CellAt(int y);
    }

    /// <summary>#4149: where in a body of water a cell lies — each zone has its own kinds.</summary>
    public enum WaterZone
    {
        /// <summary>The top water cell, air above it: the strider runs on it.</summary>
        Surface,

        /// <summary>Water above and below: schools, jellyfish, the larger swimmers.</summary>
        Open,

        /// <summary>The cell over the ground: crabs, starfish and shrimps walk the floor.</summary>
        Bed,
    }

    /// <summary>#4149: what the water probe found at one water cell.</summary>
    public readonly struct WaterSpot
    {
        public WaterSpot(WaterZone zone, bool sea, bool dark, int surfaceY, int bedY)
        {
            Zone = zone;
            Sea = sea;
            Dark = dark;
            SurfaceY = surfaceY;
            BedY = bedY;
        }

        public WaterZone Zone { get; }

        /// <summary>True for a water column of <see cref="FaunaColumns.SeaDepth"/> cells or more; less is a pond.</summary>
        public bool Sea { get; }

        /// <summary>True where little light reaches: <see cref="FaunaColumns.DarkDepth"/> cells or more under the surface, or
        /// water under a roof (a cave lake, the sea under the ice). The glowing kinds live there at any hour.</summary>
        public bool Dark { get; }

        /// <summary>The Y of the top water cell of the column (within reach).</summary>
        public int SurfaceY { get; }

        /// <summary>The Y of the ground cell under the water, or <see cref="int.MinValue"/> when none is in reach.</summary>
        public int BedY { get; }
    }

    /// <summary>The micro-fauna's column probes: the surface a critter stands on or cruises over (#2581), and where in a
    /// body of water a cell lies (#4149). Pure, so the headless tests pin them.</summary>
    public static class FaunaColumns
    {
        /// <summary>A water column this deep is a sea.</summary>
        public const int SeaDepth = 5;

        /// <summary>This many water cells overhead make the water dark.</summary>
        public const int DarkDepth = 8;

        /// <summary>How far up and down <see cref="ProbeWater{TColumn}"/> looks from its cell.</summary>
        public const int WaterReach = 12;

        /// <summary>The surface of a column for a critter (#2581). Scanning down from <paramref name="topY"/> to
        /// <paramref name="bottomY"/>, the first cell that is not air with air directly above it is the column's surface. A
        /// liquid surface (water included) counts only when <paramref name="liquidIsFloor"/>: fliers and drifters cruise
        /// over a pond or the gas giant's sea, but a crawler or hopper needs a real floor. The scan stops at that liquid
        /// surface instead of searching on below, which would seat a beetle on the sea bed or in a cave under the lake.
        /// Returns the surface Y, or <see cref="int.MinValue"/> when the column has no usable surface in the window.</summary>
        public static int TopY<TColumn>(TColumn column, int topY, int bottomY, bool liquidIsFloor)
            where TColumn : struct, IFaunaColumn
        {
            FaunaCell above = column.CellAt(topY + 1);
            for (int y = topY; y >= bottomY; y--)
            {
                FaunaCell cell = column.CellAt(y);
                if (cell != FaunaCell.Air && above == FaunaCell.Air)
                {
                    bool liquid = cell is FaunaCell.Liquid or FaunaCell.Water;
                    return liquid && !liquidIsFloor ? int.MinValue : y;
                }

                above = cell;
            }

            return int.MinValue;
        }

        /// <summary>#4149: the floor a bed walker (crab, shrimp, starfish) stands on near <paramref name="aroundY"/>: the
        /// first ground cell from one cell above down to two below that has air or water over it — never another liquid.
        /// The narrow window lets it climb one block and step down two, and keeps it from walking off a cliff. Returns the
        /// ground cell's Y, or <see cref="int.MinValue"/>.</summary>
        public static int BedY<TColumn>(TColumn column, int aroundY)
            where TColumn : struct, IFaunaColumn
        {
            FaunaCell above = column.CellAt(aroundY + 2);
            for (int y = aroundY + 1; y >= aroundY - 2; y--)
            {
                FaunaCell cell = column.CellAt(y);
                if (cell == FaunaCell.Ground && above is FaunaCell.Air or FaunaCell.Water)
                {
                    return y;
                }

                above = cell;
            }

            return int.MinValue;
        }

        /// <summary>#4149: where the water cell at <paramref name="y"/> lies in its body of water. The caller makes sure
        /// the cell is water.</summary>
        public static WaterSpot ProbeWater<TColumn>(TColumn column, int y)
            where TColumn : struct, IFaunaColumn
        {
            int above = 0;
            FaunaCell lid = FaunaCell.Water;
            while (above < WaterReach && (lid = column.CellAt(y + above + 1)) == FaunaCell.Water)
            {
                above++;
            }

            int below = 0;
            FaunaCell floor = FaunaCell.Water;
            while (below < WaterReach && (floor = column.CellAt(y - below - 1)) == FaunaCell.Water)
            {
                below++;
            }

            bool openTop = lid == FaunaCell.Air;
            WaterZone zone = above == 0 && openTop ? WaterZone.Surface
                : below == 0 && floor == FaunaCell.Ground ? WaterZone.Bed
                : WaterZone.Open;
            bool dark = above >= DarkDepth || !openTop; // a lid that is not air: a cave roof, the ice — or still water past the reach
            int bedY = floor == FaunaCell.Ground ? y - below - 1 : int.MinValue;
            return new WaterSpot(zone, above + below + 1 >= SeaDepth, dark, y + above, bedY);
        }
    }
}
