// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using LandingPad = BlocksBeyondTheStars.GameServer.GameServer.LandingPad;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Finds a body's landing pads (item 38) with a generator of its own, configured for that body and without pads: this decides WHERE
/// the pads go, so no levelled ground may show in the answers. Pure — it reads the generator only and writes nothing, so any thread
/// may run it, one step at a time (#4789).
/// <para>There is one search: <see cref="Search"/> walks <see cref="SearchInSlices"/> to its end.</para>
/// </summary>
internal sealed class LandingPadSearch
{
    private const int LandingPadRadius = GameServer.LandingPadRadius;

    private readonly WorldGenerator _generator;

    internal LandingPadSearch(WorldGenerator generator)
    {
        _generator = generator;
    }

    /// <summary>How far above the sea an islet pad's surface sits (a dry beach, not a tidal flat).</summary>
    private const int IsletRise = 3;

    /// <summary>The pre-generation-2 islet (#1453): two blocks over the sea, a 1:1 sand slope. Frozen for the
    /// saves created with it (#1665).</summary>
    private const int ClassicIsletRise = 2;

    /// <summary>Whether the active save plans its pads by the ocean-pad rules (#1618–#1622) — only worlds created
    /// with terrain generation 2 or later (#1665). The generator carries the save's generation from start-up.</summary>
    private bool OceanPadRules => _generator.TerrainGeneration >= WorldDescription.OceanPadsGeneration;

    /// <summary>Whether the active save plans its pads by the lava-pad rules (terrain generation 8): the full
    /// dry-footprint test and basalt islets over lava. Older saves keep their pads and only flag lava ones.</summary>
    private bool LavaPadRules => _generator.TerrainGeneration >= WorldDescription.LavaPadsGeneration;

    /// <summary>Roughly three of five all-water pads on a classic ocean-class world get an islet; the rest keep
    /// the seabed shaft (#1453, frozen for pre-generation-2 saves by #1665).</summary>
    private static bool ClassicIsletRoll(string locationId, int padIndex)
        => (WorldGenerator.StableHash("islet:" + locationId + ":" + padIndex) & 0xFF) < 154;

    /// <summary>The deepest water a pad may still be sunk into as a seabed shaft (#1619): a wade with daylight
    /// above, never a well. Deeper all-water pads always get an islet, so seabed landings stay possible but
    /// rare (decision 2026-09-05, after Marie's 88-block shaft on the school playtest).</summary>
    internal const int ShallowSeabedDepth = 8;

    /// <summary>How far the pad nudge searches for dry, flat ground around the planned position (#1618),
    /// in blocks, in BOTH X and Z. Ocean-class worlds get a larger budget: land is scarce there, and the
    /// probe (12 seeds) found real land within reach for 92 % of the all-water pads.</summary>
    private const int PadSearchBudget = 180;
    private const int PadSearchBudgetOcean = 300;

    /// <summary>A body's pads, all at once. Pads are spread across BOTH longitude (X) and latitude (Z) — pad 0 is the
    /// prime-meridian/equator home touchdown, the rest are scattered with a golden-ratio latitude sequence + an even longitude
    /// spread — each nudged onto dry, reasonably flat ground. Deterministic from the body's identity.</summary>
    internal List<LandingPad> Search(PlanetType planet, string locationId, int circumference, int count)
    {
        var pads = new List<LandingPad>(count);
        foreach (float _ in SearchInSlices(planet, locationId, circumference, count, pads))
        {
        }

        return pads;
    }

    /// <summary>The same search, one candidate per step; gives the share done (0 to 1, never falling). <paramref name="into"/> is
    /// complete when the walk has ended.</summary>
    internal IEnumerable<float> SearchInSlices(PlanetType planet, string locationId, int circumference, int count, List<LandingPad> into)
    {
        int latP = WorldConstants.LatitudePeriodFor(circumference);
        // Keep pads inside a navigable mid-latitude band (so they spread well on the map without touching
        // the latitude wrap), and ensure the footprint fits.
        int latBand = System.Math.Max(0, System.Math.Min((int)(latP * 0.38), latP / 2 - LandingPadRadius - 8));

        // A stable per-body latitude offset so different bodies don't share the same scatter pattern.
        double latOffset = (WorldGenerator.StableHash("padlat:" + locationId) & 0x3FF) / 1024.0;
        bool oceanClass = (planet.WaterAbundance ?? 0.0) >= 1.0;
        for (int i = 0; i < count; i++)
        {
            int baseX = 0, baseZ = 0; // home touchdown: prime meridian, equator
            if (i > 0)
            {
                baseX = WorldConstants.WrapX((int)((i / (double)count) * circumference), circumference);
                double gz = (i * 0.61803398875 + latOffset) % 1.0; // golden-ratio stratified latitude
                baseZ = (int)System.Math.Round((gz - 0.5) * 2.0 * latBand);
            }

            if (!OceanPadRules)
            {
                // A save from before the ocean-pad wave (#1665): the longitude-only march and the rolled
                // ocean-world islet it was created with, so its pads stay exactly where its ships and bases
                // are. Pads are not persisted — the rule that re-derives them is the only thing holding
                // them in place.
                var march = new ClassicWalk(this, planet, baseX, baseZ);
                foreach (float share in march.Run())
                {
                    yield return (i + share) / count;
                }

                var classic = DecideClassicPad(planet, locationId, i, march.X, baseZ, oceanClass);
                classic.Molten = !classic.Islet && FootprintLava(planet, classic.CenterX, classic.CenterZ, out _);
                into.Add(classic);
                yield return (i + 1f) / count;
                continue;
            }

            // Search around the planned position — longitude AND latitude (#1618) — for the nearest dry
            // + reasonably flat column, so a ship never lands in water (B36) or perches on a terrain
            // spike (dramatic-terrain worlds). Ocean-class worlds search further: land is scarce there.
            var walk = new NudgeWalk(this, planet, baseX, baseZ, latBand, oceanClass ? PadSearchBudgetOcean : PadSearchBudget);
            foreach (float share in walk.Run())
            {
                yield return (i + share) / count;
            }

            var decided = DecidePad(planet, i, walk.X, walk.Z);
            decided.Molten = !decided.Islet && FootprintLava(planet, walk.X, walk.Z, out _);
            into.Add(decided);
            yield return (i + 1f) / count;
        }
    }

    /// <summary>What a pad at its final column becomes (#1619): dry ground as it is; an all-water footprint in
    /// water deeper than <see cref="ShallowSeabedDepth"/> gets an islet raised to sea level + <see cref="IsletRise"/>
    /// (any world whose sea is water — not lava); shallow water, ponds and lava keep the seabed shaft and are
    /// flagged <see cref="LandingPad.Wet"/> with their depth so the chooser can say so (#1454/#1622).
    /// </summary>
    internal LandingPad DecidePad(PlanetType planet, int index, int cx, int cz)
    {
        int groundY = GroundY(planet, cx, cz);
        if (planet.IsGasWorld && _generator.SeaIsGas(planet))
        {
            // #2112: a gas giant has no ground to land on — every pad is a metal deck hanging over the gas, three blocks
            // above its surface (the gas stands over the whole heightfield, so the pad can never be dry).
            return new LandingPad
            {
                Index = index,
                CenterX = cx,
                CenterZ = cz,
                CenterY = _generator.SeaLevel(planet) + IsletRise,
                Islet = true,
                Deck = true,
            };
        }

        if (LavaPadRules && FootprintLava(planet, cx, cz, out int lavaTop))
        {
            // Generation 8: lava anywhere under the footprint — sea, crater, river, caldera or shield lake — gets a
            // basalt islet over the melt, whatever its depth. A shaft cut into lava stands as molten walls until the
            // first mined block wakes them. The plateau never sits below the natural ground median, so a pad on a
            // shore does not carve the bank away.
            return new LandingPad
            {
                Index = index,
                CenterX = cx,
                CenterZ = cz,
                CenterY = System.Math.Max(lavaTop + IsletRise, groundY),
                Islet = true,
                LavaIslet = true,
            };
        }

        bool wet = FootprintWet(planet, cx, cz);
        int seaLevel = PadWaterLevel(planet, cx, cz, out bool water);
        int seaDepth = wet && seaLevel != int.MinValue ? seaLevel - groundY : 0;
        bool islet = wet && seaDepth > ShallowSeabedDepth && water;
        int depth = 0;
        if (wet && !islet)
        {
            // A pond or river pad reports the water standing over its own ground, not the sea's.
            depth = _generator.TryGetWaterSurface(planet, cx, cz, out int waterTop, out _)
                ? System.Math.Max(0, waterTop - groundY)
                : System.Math.Max(0, seaDepth);
        }

        return new LandingPad
        {
            Index = index,
            CenterX = cx,
            CenterZ = cz,
            CenterY = islet ? seaLevel + IsletRise : groundY,
            Wet = wet && !islet,
            Depth = depth,
            Islet = islet,
        };
    }

    /// <summary>The level an islet pad at a column rises over, and whether that is water: the sea - or, in the middle of a wide
    /// crater lake (terrain generation 63, #4672), the LAKE, which is water whatever the world's sea is made of.</summary>
    private int PadWaterLevel(PlanetType planet, int cx, int cz, out bool water)
    {
        if (_generator.TryGetRimLake(planet, cx, cz, out int lakeTop, out _, out bool lavaLake) && !lavaLake)
        {
            water = true;
            return lakeTop;
        }

        water = _generator.SeaIsWater(planet);
        return _generator.SeaLevel(planet);
    }

    /// <summary>What a classic pad (pre-generation-2 save, #1665) becomes — the #1453/#1454 rule, frozen: still
    /// wet after the march = an all-sea band; an ocean-class world rolls an islet two blocks over the sea for
    /// roughly three pads in five, everything else keeps the seabed shaft and is flagged wet with its depth so
    /// the chooser can say so.</summary>
    private LandingPad DecideClassicPad(PlanetType planet, string locationId, int index, int cx, int cz, bool oceanClass)
    {
        bool wet = FootprintWet(planet, cx, cz);
        int seaLevel = _generator.SeaLevel(planet);
        bool islet = wet && seaLevel != int.MinValue && oceanClass && ClassicIsletRoll(locationId, index);
        int groundY = GroundY(planet, cx, cz);
        int depth = 0;
        if (wet && !islet)
        {
            depth = _generator.TryGetWaterSurface(planet, cx, cz, out int waterTop, out _)
                ? System.Math.Max(0, waterTop - groundY)
                : System.Math.Max(0, seaLevel != int.MinValue ? seaLevel - groundY : 0);
        }

        return new LandingPad
        {
            Index = index,
            CenterX = cx,
            CenterZ = cz,
            CenterY = islet ? seaLevel + ClassicIsletRise : groundY,
            Wet = wet && !islet,
            Depth = depth,
            Islet = islet,
            Classic = true,
        };
    }

    /// <summary>The ground a pad stands on: the MEDIAN surface height over the landing footprint (centre + four corners), so one
    /// rocky spike does not hoist the whole ship.</summary>
    internal int GroundY(PlanetType planet, int cx, int cz)
    {
        const int r = 4;
        var h = new[]
        {
            _generator.SurfaceHeight(planet, cx, cz),
            _generator.SurfaceHeight(planet, cx - r, cz - r),
            _generator.SurfaceHeight(planet, cx + r, cz - r),
            _generator.SurfaceHeight(planet, cx - r, cz + r),
            _generator.SurfaceHeight(planet, cx + r, cz + r),
        };
        System.Array.Sort(h);
        return h[2];
    }

    /// <summary>The nine columns a pad's flatness is measured over — a static set, because the ring search
    /// asks for tens of thousands of candidates and allocating this array per call was pure garbage (#1989).</summary>
    private static readonly (int Dx, int Dz)[] PadSpreadSamples =
    {
        (0, 0), (-4, -4), (4, -4), (-4, 4), (4, 4), (-4, 0), (4, 0), (0, -4), (0, 4),
    };

    /// <summary>Height spread over the landing footprint — small = flat enough to set a ship down on. A pad search passes
    /// its column memo (#3068); the answer is the same with or without it.</summary>
    private int FootprintSpread(PlanetType planet, int cx, int cz, int cutoff = int.MaxValue, GameServer.PadColumnMemo? memo = null)
    {
        int min = int.MaxValue, max = int.MinValue;
        foreach (var (dx, dz) in PadSpreadSamples)
        {
            int y = memo?.Height(cx + dx, cz + dz) ?? _generator.SurfaceHeight(planet, cx + dx, cz + dz);
            min = System.Math.Min(min, y);
            max = System.Math.Max(max, y);

            // #1989: once this candidate is already rougher than the best one found, the remaining samples
            // cannot change the outcome — every caller only ever asks "is this spread SMALLER". Stopping here
            // returns a value that is still ≥ cutoff, so the decision is bit-for-bit the one it was before.
            if (max - min >= cutoff)
            {
                return max - min;
            }
        }

        return max - min;
    }

    /// <summary>True if the pad (its centre or any radius edge) sits over surface water/lava, so a ship never touches down in a
    /// sea or pond, on any body (B36/B54). A pad search passes its column memo (#3068); the answer is the same with or without
    /// it.</summary>
    internal bool FootprintWet(PlanetType planet, int cx, int cz, GameServer.PadColumnMemo? memo = null)
    {
        if (LavaPadRules)
        {
            return FootprintWetGen8(planet, cx, cz, memo);
        }

        int r = LandingPadRadius;
        bool Wet(int x, int z) => _generator.IsSurfaceWater(planet, x, z) || _generator.IsSurfaceLava(planet, x, z);
        return Wet(cx, cz) || Wet(cx - r, cz) || Wet(cx + r, cz) || Wet(cx, cz - r) || Wet(cx, cz + r);
    }

    /// <summary>The footprint samples of the generation-8 pad tests: the centre, the four rim points, four diagonal rim
    /// points and four points halfway out — a lava river or a small caldera lake passes between the old five.</summary>
    private static readonly (int Dx, int Dz)[] PadFootprintSamples =
    {
        (0, 0),
        (LandingPadRadius, 0), (-LandingPadRadius, 0), (0, LandingPadRadius), (0, -LandingPadRadius),
        (6, 6), (-6, 6), (6, -6), (-6, -6),
        (4, 0), (-4, 0), (0, 4), (0, -4),
    };

    /// <summary>Generation-8 dry test (2026-09): wet if ANY footprint sample stands in a body of water or lava the
    /// generator makes — the seas and craters of the old test plus rivers, generation-1 lakes and every lava lake or
    /// flow (<see cref="WorldGenerator.TryGetLavaSurface"/>). Short-circuits on the first wet sample.</summary>
    private bool FootprintWetGen8(PlanetType planet, int cx, int cz, GameServer.PadColumnMemo? memo = null)
    {
        int circ = _generator.Circumference;
        foreach (var (dx, dz) in PadFootprintSamples)
        {
            int x = WorldConstants.WrapX(cx + dx, circ);
            int z = cz + dz;
            if (memo is null ? ColumnWetGen8(planet, x, z) : memo.IsWet(x, z))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>One footprint column of the generation-8 dry test: a sea, pond, river, generation-1 lake or lava there.</summary>
    private bool ColumnWetGen8(PlanetType planet, int x, int z)
        => _generator.IsSurfaceWater(planet, x, z)
            || _generator.SurfaceGen1WaterDepth(planet, x, z) > 0
            || _generator.TryGetLavaSurface(planet, x, z, out _, out _);

    /// <summary>#2334: a band over any of the pad's five cardinal samples — an arch bar, a crown, a sky island — makes
    /// the column no seat for a ship. The generator answers false on every world of a generation before 21, so no
    /// pinned pad moves; on a new world the nudge walks on to the next dry, flat, uncovered column.</summary>
    private bool FootprintCovered(PlanetType planet, int cx, int cz, GameServer.PadColumnMemo? memo = null)
    {
        int r = LandingPadRadius;
        int circ = _generator.Circumference;
        bool Band(int x, int z) => memo?.HasBand(x, z) ?? _generator.ColumnHasBandAbove(planet, x, z); // #3068: a search remembers
        return Band(cx, cz)
            || Band(WorldConstants.WrapX(cx - r, circ), cz)
            || Band(WorldConstants.WrapX(cx + r, circ), cz)
            || Band(cx, cz - r)
            || Band(cx, cz + r);
    }

    /// <summary>True if lava stands anywhere under a pad footprint (every lava body the generator makes), with the
    /// highest melt surface found. Used on every generation: generation 8 raises a basalt islet to it, older saves
    /// only flag the pad <see cref="LandingPad.Molten"/>.</summary>
    internal bool FootprintLava(PlanetType planet, int cx, int cz, out int lavaTop)
    {
        lavaTop = int.MinValue;
        int circ = _generator.Circumference;
        foreach (var (dx, dz) in PadFootprintSamples)
        {
            if (_generator.TryGetLavaSurface(planet, WorldConstants.WrapX(cx + dx, circ), cz + dz, out int top, out _))
            {
                lavaTop = System.Math.Max(lavaTop, top);
            }
        }

        return lavaTop != int.MinValue;
    }

    /// <summary>Where <see cref="NudgeWalk"/> moves a pad planned at a column.</summary>
    internal (int X, int Z) NudgeToDryAndFlat(PlanetType planet, int baseX, int baseZ, int latBand, int budget)
    {
        var walk = new NudgeWalk(this, planet, baseX, baseZ, latBand, budget);
        foreach (float _ in walk.Run())
        {
        }

        return (walk.X, walk.Z);
    }

    /// <summary>
    /// Moves a pad from its planned column to the nearest column that is both DRY and reasonably FLAT (footprint spread ≤ 5),
    /// searching outward in rings over X AND Z (#1618; step 3, up to the budget in blocks, |Z| kept inside the latitude band).
    /// Falls back to the flattest dry candidate seen, then to the nearest dry one, then to the planned column itself (an all-sea
    /// neighbourhood — the caller sinks or islets it). Deterministic: fixed ring order, no randomness.
    /// </summary>
    private sealed class NudgeWalk
    {
        private readonly LandingPadSearch _search;
        private readonly PlanetType _planet;
        private readonly int _baseX;
        private readonly int _baseZ;
        private readonly int _latBand;
        private readonly int _budget;
        private readonly int _circumference;

        // Prefer WELCOMING ground: on worlds that have grass/dirt biomes at all, keep searching for a green
        // column instead of settling on the first flat one — since the altitude-biome pass, "flat + dry"
        // is often the mud marsh just above the sea, where a new player's first dig finds no visible
        // topsoil ore windows (user playtest 2026-07-26). Preference only: a desert world, or a world
        // whose whole neighbourhood is marsh, still gets the flattest dry spot as before.
        private readonly bool _seekEarthy;
        private readonly GameServer.PadColumnMemo _memo;
        private int _bestX;
        private int _bestZ;
        private int _bestSpread = int.MaxValue;
        private int _earthyX = int.MinValue;
        private int _earthyZ;
        private int _earthySpread = int.MaxValue;
        private bool _anyDry;

        public NudgeWalk(LandingPadSearch search, PlanetType planet, int baseX, int baseZ, int latBand, int budget)
        {
            var generator = search._generator;
            _search = search;
            _planet = planet;
            _latBand = latBand;
            _budget = budget;
            _circumference = generator.Circumference;
            _seekEarthy = generator.HasEarthySurfaceBiome(planet);
            _baseX = _bestX = baseX;
            _baseZ = _bestZ = baseZ;

            // #3068: neighbouring candidates share most footprint columns — ask the generator once per column.
            _memo = new GameServer.PadColumnMemo(baseX, baseZ, budget + LandingPadRadius, _circumference, (x, z) => search.ColumnWetGen8(planet, x, z),
                (x, z) => generator.ColumnHasBandAbove(planet, x, z), (x, z) => generator.SurfaceHeight(planet, x, z));
        }

        /// <summary>Where the pad goes, once <see cref="Run"/> has ended.</summary>
        public int X { get; private set; }

        public int Z { get; private set; }

        /// <summary>One candidate per step; gives the share of the window looked at.</summary>
        public IEnumerable<float> Run()
        {
            Consider(_baseX, _baseZ);
            yield return 0f;
            if (_anyDry && _bestSpread <= 5 && (!_seekEarthy || _earthyX == _bestX))
            {
                (X, Z) = (_bestX, _bestZ); // already flat + dry (+ green where the world offers green)
                yield break;
            }

            // Rings of step 3 (the old ±180 X march found its green column at 138 on the 2026-07-26 playtest
            // world; the 2-D probe of 2026-09-05 found land within 30–90 blocks for most all-water pads).
            int rings = _budget / 3;
            for (int ring = 1; ring <= rings; ring++)
            {
                float share = (ring - 1f) * (ring - 1f) / (rings * (float)rings);
                for (int dz = -ring; dz <= ring; dz++)
                {
                    int z = _baseZ + dz * 3;
                    if ((System.Math.Abs(z) > _latBand && _latBand > 0) || (_latBand == 0 && dz != 0))
                    {
                        continue; // keep the pad inside the navigable latitude band (map + wrap safety)
                    }

                    foreach (int dx in RowOf(ring, dz))
                    {
                        Consider(WorldConstants.WrapX(_baseX + dx * 3, _circumference), z);
                        yield return share;
                    }

                    if (_earthySpread <= 5)
                    {
                        (X, Z) = (_earthyX, _earthyZ); // green + flat + dry — done
                        yield break;
                    }
                }

                if (!_seekEarthy && _bestSpread <= 5)
                {
                    (X, Z) = (_bestX, _bestZ); // flat + dry on a world without green — done
                    yield break;
                }
            }

            // Green ground wins while it is still reasonably level; else the flattest dry spot found; else the
            // planned column (all sea within the budget).
            (X, Z) = _earthyX != int.MinValue && _earthySpread <= 10 ? (_earthyX, _earthyZ) : (_bestX, _bestZ);
        }

        /// <summary>The offsets of one row of a ring: the whole row at its north and south edge, else its two ends, east first.</summary>
        private static IEnumerable<int> RowOf(int ring, int dz)
        {
            if (dz != -ring && dz != ring)
            {
                yield return ring;
                yield return -ring;
                yield break;
            }

            for (int dx = -ring; dx <= ring; dx++)
            {
                yield return dx;
            }
        }

        private void Consider(int x, int z)
        {
            if (_search.FootprintWet(_planet, x, z, _memo) || _search.FootprintCovered(_planet, x, z, _memo))
            {
                return;
            }

            _anyDry = true;
            // #1989: the flatness scan may stop as soon as this candidate is rougher than everything kept so far.
            int cutoff = _seekEarthy ? System.Math.Max(_bestSpread, _earthySpread) : _bestSpread;
            int spread = _search.FootprintSpread(_planet, x, z, cutoff, _memo);
            if (spread < _bestSpread)
            {
                (_bestSpread, _bestX, _bestZ) = (spread, x, z);
            }

            if (_seekEarthy && spread < _earthySpread && _search._generator.IsEarthySurface(_planet, x, z))
            {
                (_earthySpread, _earthyX, _earthyZ) = (spread, x, z);
            }
        }
    }

    /// <summary>
    /// The pre-#1618 pad nudge, frozen for pre-generation-2 saves (#1665): marches the pad LONGITUDE (at a fixed latitude) to the
    /// nearest column that is both dry and reasonably flat (footprint spread ≤ 5), preferring green ground where the world offers
    /// it. Falls back to the flattest dry candidate seen, then to the plain dry march (±120 blocks in steps of 3; the planned
    /// column itself on an all-ocean band). Byte-for-byte the rule those saves' pads were derived with.
    /// </summary>
    private sealed class ClassicWalk
    {
        private const int DrySteps = 40;
        private const int FlatSteps = 60;

        private readonly LandingPadSearch _search;
        private readonly PlanetType _planet;
        private readonly int _baseX;
        private readonly int _z;
        private readonly int _circumference;
        private readonly bool _seekEarthy;
        private int _bestX;
        private int _bestSpread = int.MaxValue;
        private int _earthyX = int.MinValue;
        private int _earthySpread = int.MaxValue;

        public ClassicWalk(LandingPadSearch search, PlanetType planet, int baseX, int z)
        {
            _search = search;
            _planet = planet;
            _baseX = _bestX = baseX;
            _z = z;
            _circumference = search._generator.Circumference;
            _seekEarthy = search._generator.HasEarthySurfaceBiome(planet);
        }

        /// <summary>Where the pad goes, once <see cref="Run"/> has ended.</summary>
        public int X { get; private set; }

        /// <summary>One column per step; gives the share of the march done.</summary>
        public IEnumerable<float> Run()
        {
            foreach (int x in Columns(0, DrySteps)) // the nearest dry column first
            {
                bool dry = !_search.FootprintWet(_planet, x, _z);
                yield return 0f;
                if (dry)
                {
                    _bestX = x;
                    break;
                }
            }

            int start = _bestX;
            Consider(start);
            yield return 0f;
            if (_bestSpread <= 5 && (!_seekEarthy || _earthyX == _bestX))
            {
                X = _bestX;
                yield break;
            }

            int done = 0;
            foreach (int x in Columns(1, FlatSteps))
            {
                Consider(x);
                yield return ++done / (2f * FlatSteps);
                if (_earthySpread <= 5)
                {
                    X = _earthyX;
                    yield break;
                }
            }

            X = _earthyX != int.MinValue && _earthySpread <= 10 ? _earthyX : _bestX;
        }

        /// <summary>The columns of a march, east before west; step 0 is the planned column.</summary>
        private IEnumerable<int> Columns(int firstStep, int lastStep)
        {
            for (int step = firstStep; step <= lastStep; step++)
            {
                yield return step == 0 ? _baseX : WorldConstants.WrapX(_baseX + step * 3, _circumference);
                if (step > 0)
                {
                    yield return WorldConstants.WrapX(_baseX - step * 3, _circumference);
                }
            }
        }

        private void Consider(int x)
        {
            if (_search.FootprintWet(_planet, x, _z))
            {
                return;
            }

            int spread = _search.FootprintSpread(_planet, x, _z);
            if (spread < _bestSpread)
            {
                (_bestSpread, _bestX) = (spread, x);
            }

            if (_seekEarthy && spread < _earthySpread && _search._generator.IsEarthySurface(_planet, x, _z))
            {
                (_earthySpread, _earthyX) = (spread, x);
            }
        }
    }
}
