// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #4402: nothing roots on ground a worm tunnel carved away. The tunnel carver (#708) may open a column's surface cell —
/// a cave mouth cut into a hillside — but the surface flora and the stamp passes (trees, giant mushrooms and flora, Fifi
/// plants, the set-dressing props) root on the column's surface height, which knows nothing of the carve: the plant then
/// stood one cell over the mouth, in the air. The probe here answers "does the carver open this ground cell?" from the
/// column profile alone — the same decision <see cref="FillColumnCells"/> makes, without the chunk — so a tree rooted in a
/// neighbouring chunk is judged the same from either side. Every world and every generation: a plant over air was never
/// intended, and only the plants and props at a cave mouth change.
/// </summary>
public sealed partial class WorldGenerator
{
    /// <summary>What the probe reads beyond the column profile: the per-planet constants of the fill context.</summary>
    private sealed class TunnelProbe
    {
        public ColumnContext Ctx = null!;
        public long Seed;
        public bool TunnelWorld, WaterSealed, AirlessBody, CavernGlints;
        public int FluidLevel, DenseGasTop, FloorDepth, LavaTableDepth;
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TunnelProbe> _tunnelProbes = new();

    /// <summary>The probe of a planet, resolved once (a fill context's per-planet constants do not depend on the chunk).</summary>
    private TunnelProbe TunnelProbeFor(PlanetType planet)
        => _tunnelProbes.GetOrAdd(planet.Key, _ => NewTunnelProbe(ResolveFillContext(planet, default)));

    private TunnelProbe NewTunnelProbe(FillContext k) => new()
    {
        Ctx = BuildColumnContext(k),
        Seed = k.Seed,
        TunnelWorld = k.TunnelWorld,
        WaterSealed = k.WaterSealed,
        AirlessBody = k.AirlessBody,
        CavernGlints = !k.CavernCrystalId.IsAir,
        FluidLevel = k.FluidLevel,
        DenseGasTop = k.DenseGasTop,
        FloorDepth = k.FloorDepth,
        LavaTableDepth = k.LavaTableDepth,
    };

    /// <summary>Whether the tunnel carver opens ground cell <paramref name="y"/> of the column (<paramref name="worldX"/>,
    /// <paramref name="worldZ"/>) — a cave mouth under whatever would root on it. Chunk-independent; false on a world without
    /// tunnels and on every column whose tunnels do not reach the cell.</summary>
    private bool TunnelOpensGround(PlanetType planet, int worldX, int worldZ, int y)
    {
        var probe = TunnelProbeFor(planet);
        if (!probe.TunnelWorld)
        {
            return false;
        }

        // A cheap necessary condition first: the column's raw worm spans (the per-cell cached polylines, #712) or an
        // underground river's passage must reach the cell. Almost every root stops here, so the stamps' margin scans do not
        // fill the column cache with profiles of columns outside the chunk — only a real cave mouth reads its profile.
        System.Span<(int Lo, int Hi)> tunnels = stackalloc (int Lo, int Hi)[TunnelMaxSpans];
        int raw = TunnelSpans(planet, worldX, worldZ, tunnels);
        bool reaches = false;
        for (int i = 0; i < raw && !reaches; i++)
        {
            reaches = y >= tunnels[i].Lo && y <= tunnels[i].Hi;
        }

        if (!reaches && !(RiverFieldFor(planet).TryGet(worldX, worldZ, out var river) && river.Underground && y <= river.RoofY))
        {
            return false;
        }

        System.Span<ColumnBand> bands = stackalloc ColumnBand[MaxColumnBands];
        var col = ColumnProfileFor(probe.Ctx, worldX, worldZ, bands, tunnels);
        if (col.Tunnels.Length == 0 || y > col.SeabedY)
        {
            return false;
        }

        System.Span<(int Lo, int Hi)> seal = stackalloc (int Lo, int Hi)[4];
        int sealCount = CollectSealSpans(probe.Ctx, probe.WaterSealed, col, worldX, worldZ, bands, tunnels, seal, out bool ownFluid);
        return TunnelOpensGround(probe, col, worldX, worldZ, y, seal, sealCount, ownFluid);
    }

    /// <summary>Whether a tunnel opened the ground of any column of a <paramref name="size"/>-square footprint from
    /// (<paramref name="x0"/>, <paramref name="z0"/>) — a giant tree's trunk would leave that column standing in the air (the
    /// stamp and the streaming's tall-flora top share the site test that asks).</summary>
    private bool FootprintOverCaveMouth(PlanetType planet, int x0, int z0, int size)
    {
        for (int dx = 0; dx < size; dx++)
            for (int dz = 0; dz < size; dz++)
            {
                if (TunnelOpensGround(planet, x0 + dx, z0 + dz, SurfaceHeight(planet, x0 + dx, z0 + dz)))
                {
                    return true;
                }
            }

        return false;
    }

    /// <summary>How many planets' probes are memoised right now (tests: a world-mode change drops them).</summary>
    internal int CachedTunnelProbes => _tunnelProbes.Count;

    /// <summary>Tests: <see cref="TunnelOpensGround(PlanetType, int, int, int)"/>.</summary>
    internal bool TunnelOpensGroundForTest(PlanetType planet, int worldX, int worldZ, int y)
        => TunnelOpensGround(planet, worldX, worldZ, y);

    /// <summary>The probe's decision for one cell with the column's seal spans at hand: what <see cref="FillColumnCells"/>
    /// writes there, reduced to "the tunnel carver leaves it open". The claims the fill makes before the carver (the gas
    /// giant's gas, the world floor, the cavern, the sub-surface fluid, the geode, the oil pocket and seep, the cavern
    /// glints) keep the cell; so does a span's dripstone. Below the lava table the fill may set a lava pocket instead of air;
    /// a ground cell never lies that deep, so the probe simply keeps the cell there.</summary>
    private bool TunnelOpensGround(TunnelProbe p, ColumnProfile col, int worldX, int worldZ, int y,
        System.Span<(int Lo, int Hi)> sealSpans, int sealCount, bool ownFluid)
    {
        int depth = col.SeabedY - y;
        if (depth < 0 || (p.DenseGasTop != int.MinValue && y <= p.FluidLevel) || depth >= p.FloorDepth - FloorBandThickness)
        {
            return false;
        }

        if (ClaimedBeforeTunnels(p, col, worldX, worldZ, y))
        {
            return false;
        }

        if (!TunnelSpanAt(col.Tunnels, y, col.SeabedY, sealSpans, sealCount, ownFluid, out int spanLo, out int spanHi))
        {
            return false;
        }

        if (!p.AirlessBody && depth > p.LavaTableDepth)
        {
            return false;
        }

        return !TunnelDripstoneAt(col, spanLo, spanHi, y);
    }

    /// <summary>The fill's claims ahead of the tunnel carver at a cell (see <see cref="FillColumnCells"/>): the cavern and
    /// its shell glints, the sub-surface fluid, the geode, the oil pocket and the oil seep.</summary>
    private bool ClaimedBeforeTunnels(TunnelProbe p, ColumnProfile col, int worldX, int worldZ, int y)
    {
        if (col.CavernHere && y >= col.CavLo && y <= col.CavHi)
        {
            return true;
        }

        foreach (var f in col.SubFluid)
        {
            if (y >= f.Lo && y <= f.Hi)
            {
                return true;
            }
        }

        if ((col.GeodeHere && y >= col.GeoLo && y <= col.GeoHi) || (col.OilHere && y >= col.OilLo && y <= col.OilHi)
            || y >= col.OilSeepLo)
        {
            return true;
        }

        return col.CavernHere && y == col.CavLo - 1 && p.CavernGlints
            && Noise.Value01(p.Seed + 0x0CAFE1, WorldConstants.WrapX(worldX, _circumference), y, Wz(worldZ)) < 0.10;
    }

    /// <summary>The tunnel carver's claim on one cell (#708): whether <paramref name="worldY"/> lies in one of the column's
    /// worm-carve spans (that span in <paramref name="spanLo"/>..<paramref name="spanHi"/>) and the generation-24 seal
    /// (#2516) does not keep it shut — rock beside a neighbour's fluid, and the bed under the column's own fluid. Shared by
    /// the fill and the probe, so the two can never disagree.</summary>
    private static bool TunnelSpanAt(System.ReadOnlySpan<(int Lo, int Hi)> tunnelSpans, int worldY, int seabedY,
        System.Span<(int Lo, int Hi)> sealSpans, int sealCount, bool ownFluid, out int spanLo, out int spanHi)
    {
        spanLo = 0;
        spanHi = -1;
        bool inTunnel = false;
        for (int t = 0; t < tunnelSpans.Length; t++)
        {
            if (worldY >= tunnelSpans[t].Lo && worldY <= tunnelSpans[t].Hi)
            {
                inTunnel = true;
                spanLo = tunnelSpans[t].Lo;
                spanHi = tunnelSpans[t].Hi;
                break;
            }
        }

        // Generation 24 (#2516): sealed water — the cell stays rock beside a neighbour's fluid, and under the column's own
        // fluid the bed stays shut.
        if (inTunnel && sealCount + (ownFluid ? 1 : 0) > 0
            && ((ownFluid && worldY >= seabedY) || InSealSpans(sealSpans, sealCount, worldY)))
        {
            inTunnel = false;
        }

        return inTunnel;
    }

    /// <summary>Dripstone (generation 3) at a tunnel span's ends: the span takes formations at all, it is not the
    /// underground river's passage (the one span inside the cave shield, which never drips), and the cell is within a
    /// formation's reach of the roof or the floor. Zero-length on every generation 0–2 column.</summary>
    private static bool TunnelDripstoneAt(ColumnProfile col, int spanLo, int spanHi, int worldY)
    {
        int dripDown = col.DripDown, dripUp = col.DripUp;
        return (dripDown | dripUp) != 0 && DripstoneFits(spanLo, spanHi, dripDown, dripUp, col.SeabedY)
            && !(spanLo >= col.ShieldLo && spanHi <= col.ShieldHi)
            && (worldY > spanHi - dripDown || worldY < spanLo + dripUp);
    }
}
