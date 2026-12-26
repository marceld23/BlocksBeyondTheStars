// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// "Is this cell under water?" for everything that must agree on it — the server's oxygen drain, the client's
/// underwater wash, audio muffle and swimming, and the mesher that draws the water (#1902).
/// <para>
/// A cell holds ONE block id, so a plant, a ladder or a building form standing in water deletes the water in its
/// cell. Asking only "is the block water?" turned every kelp stalk into an air shaft you could breathe in and
/// drew a dry hole in the surface around every reed. A non-full block counts as wet when the water would flow
/// into its cell if the block were air: water directly above it, or on at least two of its four sides. One
/// water block beside a plant on the bank (a notch in the shore, the foot of a waterfall) does not flood it.
/// </para>
/// <para>
/// #4075: the water also runs down a stalk. Inside a dense kelp patch a stalk cell has the next kelp cell above it and
/// mostly kelp around it, so it failed both tests — a dry air pocket under water, and the mesher drew the water's faces
/// toward it: flat "second water surfaces" floating in the sea. A non-full cell is therefore also wet when the non-full
/// cell straight above it is wet (the <see cref="WaterSurrounds(Func{int, int, int, ushort}, ushort, Func{int, int, int, bool}, int, int, int)"/>
/// overload that takes the non-full test).
/// </para>
/// <para>
/// #4707: the water also runs through a bed. In water one cell deep a plant of a dense bed has plants beside it and air above,
/// so both tests failed and the bed showed dry boxes. For the plants that grow in water
/// (<see cref="Definitions.FloraCatalog.GrowsInWater"/>) the caller may pass a species test: such a plant is also wet when it
/// stands closed in (at most ONE of its four sides is air) and has water on a side, or a plant like itself that carries the
/// water to it (at most <see cref="MaxBedSteps"/> steps on the same level, every plant on the way closed in too). The stalk rule
/// accepts that answer as well: a coral under a lily of the bed is under water. Water BELOW never counts, two plants without
/// water do not wet each other, and every other block keeps the rule above.
/// </para>
/// </summary>
public static class WetCell
{
    /// <summary>How many non-full cells above a cell the stalk rule follows (#4075). The tallest generated stalk (an
    /// underwater forest, #1757) is twelve cells; the cap keeps a pillar of ladders from becoming an unbounded walk.</summary>
    public const int MaxStalkCells = 16;

    /// <summary>#4707: how many plants the water passes through in a bed, on one level.</summary>
    public const int MaxBedSteps = 8;

    /// <summary>The plants within <see cref="MaxBedSteps"/> steps of a cell: the diamond the walk can reach.</summary>
    private const int BedCells = (2 * MaxBedSteps * (MaxBedSteps + 1)) + 1;

    /// <summary>The square around that diamond, the walk's "seen" map.</summary>
    private const int BedSide = (2 * MaxBedSteps) + 1;

    /// <summary>Blocks that fill only part of their cell by nature: every plant (<c>flora_*</c> and the other catalog
    /// species, <see cref="Definitions.FloraCatalog.IsPlantKey"/>) and the slim props (torch and lantern, lit or unlit, ladder, the
    /// furniture lamps of #4339, the light switch of #4587). Building forms are non-full through their shape descriptor instead — callers that hold shape data add
    /// <c>!ShapeCode.IsCube(descriptor)</c>.</summary>
    public static bool IsNonFullKey(string? key)
        => key != null && (Definitions.FloraCatalog.IsPlantKey(key) || key is "torch" or "lantern" or "torch_off" or "lantern_off" or "ladder"
                           || Definitions.FurnitureLamps.IsKey(key)
                           || key == Definitions.LightSwitchRules.BlockKey);

    /// <summary>True when water surrounds the cell closely enough to flood it: directly above, or on at least two of
    /// its four horizontal sides. Without a non-full test, so without the stalk rule — see the other overload.</summary>
    public static bool WaterSurrounds(Func<int, int, int, ushort> blockAt, ushort waterId, int x, int y, int z)
        => WaterSurrounds(blockAt, waterId, null, x, y, z);

    /// <summary>True when water surrounds the cell closely enough to flood it: directly above, or on at least two of
    /// its four horizontal sides — or (#4075) when the cell straight above is non-full (<paramref name="nonFull"/>) and
    /// wet by the same rule, so the water runs down a kelp stalk to its foot (at most <see cref="MaxStalkCells"/> cells
    /// up). A null <paramref name="nonFull"/> leaves the stalk rule out.</summary>
    public static bool WaterSurrounds(Func<int, int, int, ushort> blockAt, ushort waterId, Func<int, int, int, bool>? nonFull, int x, int y, int z)
    {
        if (waterId == 0)
        {
            return false;
        }

        for (int step = 0; step <= MaxStalkCells; step++)
        {
            int cy = y + step;
            if (FloodsCell(blockAt, waterId, x, cy, z))
            {
                return true;
            }

            if (nonFull == null || blockAt(x, cy + 1, z) == 0 || !nonFull(x, cy + 1, z))
            {
                return false; // the stalk ends in air or a full block: nothing runs down from above
            }
        }

        return false;
    }

    /// <summary>The one-cell test: water directly above, or on at least two of the four horizontal sides.</summary>
    private static bool FloodsCell(Func<int, int, int, ushort> blockAt, ushort waterId, int x, int y, int z)
    {
        if (blockAt(x, y + 1, z) == waterId)
        {
            return true;
        }

        int sides = 0;
        if (blockAt(x + 1, y, z) == waterId)
        {
            sides++;
        }

        if (blockAt(x - 1, y, z) == waterId)
        {
            sides++;
        }

        if (sides < 2 && blockAt(x, y, z + 1) == waterId)
        {
            sides++;
        }

        if (sides < 2 && blockAt(x, y, z - 1) == waterId)
        {
            sides++;
        }

        return sides >= 2;
    }

    /// <summary>True when the cell is water, or holds a non-full block (<paramref name="nonFull"/>) that water
    /// surrounds (<see cref="WaterSurrounds(Func{int, int, int, ushort}, ushort, Func{int, int, int, bool}, int, int, int)"/>,
    /// stalk rule included).</summary>
    public static bool IsWet(Func<int, int, int, ushort> blockAt, ushort waterId, Func<int, int, int, bool> nonFull, int x, int y, int z)
    {
        if (waterId == 0)
        {
            return false;
        }

        ushort b = blockAt(x, y, z);
        if (b == waterId)
        {
            return true;
        }

        return b != 0 && nonFull(x, y, z) && WaterSurrounds(blockAt, waterId, nonFull, x, y, z);
    }

    /// <summary>#4707: which block ids are plants that carry the water through a bed
    /// (<see cref="Definitions.FloraCatalog.GrowsInWater"/>), as the test the rules here take. Built once per content.</summary>
    public static Func<ushort, bool> WaterPlantTest(Content.GameContent content)
    {
        int size = 1;
        foreach (var block in content.Blocks.Values)
        {
            size = Math.Max(size, block.NumericId.Value + 1);
        }

        var plants = new bool[size];
        foreach (var block in content.Blocks.Values)
        {
            plants[block.NumericId.Value] = Definitions.FloraCatalog.GrowsInWater(block.Key);
        }

        return id => id < plants.Length && plants[id];
    }

    /// <summary>The surroundings rule with the bed rule of #4707: today's rule first
    /// (<see cref="WaterSurrounds(Func{int, int, int, ushort}, ushort, Func{int, int, int, bool}, int, int, int)"/>), then a
    /// plant of <paramref name="waterPlant"/> the bed carries the water to — the cell's own, or one up its stalk.
    /// <para><paramref name="loaded"/> says which cells the caller holds (null = all of them). A side it does not hold is not
    /// air, and the pond goes on in it: a bed that runs over the edge of the loaded chunks must not show a dry box until the
    /// next chunk arrives.</para></summary>
    public static bool WaterSurrounds(Func<int, int, int, ushort> blockAt, ushort waterId, Func<int, int, int, bool>? nonFull,
        Func<ushort, bool>? waterPlant, Func<int, int, int, bool>? loaded, int x, int y, int z)
    {
        if (WaterSurrounds(blockAt, waterId, nonFull, x, y, z))
        {
            return true;
        }

        if (waterId == 0 || waterPlant == null)
        {
            return false;
        }

        for (int step = 0; step <= MaxStalkCells; step++)
        {
            int cy = y + step;
            if (waterPlant(blockAt(x, cy, z)) && BedCarriesWater(blockAt, waterId, waterPlant, loaded, x, cy, z))
            {
                return true;
            }

            if (nonFull == null || blockAt(x, cy + 1, z) == 0 || !nonFull(x, cy + 1, z))
            {
                return false;
            }
        }

        return false;
    }

    /// <summary><see cref="IsWet(Func{int, int, int, ushort}, ushort, Func{int, int, int, bool}, int, int, int)"/> with the bed
    /// rule of #4707.</summary>
    public static bool IsWet(Func<int, int, int, ushort> blockAt, ushort waterId, Func<int, int, int, bool> nonFull,
        Func<ushort, bool>? waterPlant, Func<int, int, int, bool>? loaded, int x, int y, int z)
    {
        if (waterId == 0)
        {
            return false;
        }

        ushort b = blockAt(x, y, z);
        return b == waterId || (b != 0 && nonFull(x, y, z) && WaterSurrounds(blockAt, waterId, nonFull, waterPlant, loaded, x, y, z));
    }

    /// <summary>#4707: whether the plant in this cell stands closed in and has water on a side, or reaches one that has through
    /// plants that are closed in too. Breadth first from the asked cell, so the answer depends on the blocks alone and never
    /// on which cell was asked first; the maps live on the stack.</summary>
    private static bool BedCarriesWater(Func<int, int, int, ushort> blockAt, ushort waterId, Func<ushort, bool> waterPlant,
        Func<int, int, int, bool>? loaded, int x, int y, int z)
    {
        Span<bool> seen = stackalloc bool[BedSide * BedSide];
        Span<sbyte> queueX = stackalloc sbyte[BedCells];
        Span<sbyte> queueZ = stackalloc sbyte[BedCells];
        Span<ushort> sides = stackalloc ushort[4];
        seen.Clear();
        seen[(MaxBedSteps * BedSide) + MaxBedSteps] = true;
        queueX[0] = 0;
        queueZ[0] = 0;
        int count = 1, levelEnd = 1, steps = 0;
        for (int i = 0; i < count; i++)
        {
            if (i == levelEnd)
            {
                steps++;
                levelEnd = count;
            }

            int dx = queueX[i], dz = queueZ[i];
            if (!ClosedIn(blockAt, waterId, loaded, x + dx, y, z + dz, sides, out bool water))
            {
                continue; // two open sides: it stands in the air, and carries nothing on
            }

            if (water)
            {
                return true;
            }

            for (int s = 0; s < 4 && steps < MaxBedSteps; s++)
            {
                int nx = dx + SideX(s), nz = dz + SideZ(s);
                int at = ((nz + MaxBedSteps) * BedSide) + nx + MaxBedSteps;
                if (!seen[at] && waterPlant(sides[s]))
                {
                    seen[at] = true;
                    queueX[count] = (sbyte)nx;
                    queueZ[count] = (sbyte)nz;
                    count++;
                }
            }
        }

        return false;
    }

    /// <summary>Reads the four sides of a cell: false when more than one of them is air. <paramref name="water"/>: one of them is
    /// water, or lies in a chunk the caller does not hold.</summary>
    private static bool ClosedIn(Func<int, int, int, ushort> blockAt, ushort waterId, Func<int, int, int, bool>? loaded,
        int x, int y, int z, Span<ushort> sides, out bool water)
    {
        water = false;
        int air = 0;
        for (int s = 0; s < 4; s++)
        {
            int nx = x + SideX(s), nz = z + SideZ(s);
            ushort b = blockAt(nx, y, nz);
            sides[s] = b;
            if (b == waterId || (b == 0 && loaded != null && !loaded(nx, y, nz)))
            {
                water = true;
            }
            else if (b == 0)
            {
                air++;
            }
        }

        return air <= 1;
    }

    private static int SideX(int side) => side == 0 ? 1 : side == 1 ? -1 : 0;

    private static int SideZ(int side) => side == 2 ? 1 : side == 3 ? -1 : 0;
}
