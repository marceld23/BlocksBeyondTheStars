// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>flora rosters, surface + water flora selection and densities (partial of <see cref="WorldGenerator"/>, split from the single file by seam).</summary>
public sealed partial class WorldGenerator
{
    /// <summary>Places aquatic flora in one submerged column: a seabed plant — a kelp/seagrass stalk that grows
    /// up a few cells (leaving the top open water) or a single coral clump on the bed — and, separately, an
    /// occasional lily pad on the surface. Per-column + deterministic from the seed, so no cross-chunk margin
    /// is needed (unlike trees). Density is generous so a lake reads as visibly planted, not bare.</summary>
    private void StampWaterFlora(ChunkData chunk, Vector3i origin, int lx, int lz, long seed,
        int worldX, int worldZ, int surfaceY, int fluidLevel, BlockId kelpId, BlockId lilyId,
        BlockId coralId, BlockId seagrassId, double floraDensity, bool forests = false)
    {
        int columnDepth = fluidLevel - surfaceY; // water cells above the seabed (>= 1 here)
        double roll = Noise.Value01(seed + 9007, WorldConstants.WrapX(worldX, _circumference), 11, Wz(worldZ));

        // #1757 (generation 5, UnderwaterForests): inside a forest patch the stalks grow to twelve cells and three
        // times as many columns carry one — a kelp forest you swim through, not a lawn. Outside the patches the
        // classic rule below applies unchanged; older worlds never pass `forests`.
        bool forestHere = forests && FbmT(seed + 0x5EAF0, worldX, worldZ, 18.0, octaves: 2) > 0.52;
        if (forestHere)
        {
            floraDensity *= 3.0;
        }

        // The seabed plant for this column: pick deterministically among the active seabed archetypes, then
        // place it if the planting roll lands in this column's (generous) density band. Coral sits as a single
        // clump on the bed (shallow-friendly); kelp/seagrass need a little depth and grow up a stalk.
        var stalkOptions = new System.Collections.Generic.List<BlockId>(2);
        if (_kelpActive && !kelpId.IsAir) stalkOptions.Add(kelpId);
        if (_seagrassActive && !seagrassId.IsAir) stalkOptions.Add(seagrassId);
        bool coral = _coralActive && !coralId.IsAir;

        // A coherent patch field decides WHICH seabed plant dominates here (not per-cell salt-and-pepper).
        double pick = FbmT(seed + 0x5EA6, worldX, worldZ, 14.0, octaves: 2);

        if ((stalkOptions.Count > 0 || coral) && roll < floraDensity * 2.4)
        {
            // Prefer a stalk where there's room; fall back to a coral clump in shallow water.
            if (stalkOptions.Count > 0 && columnDepth >= 2)
            {
                var stalk = stalkOptions[System.Math.Min(stalkOptions.Count - 1, (int)(pick * stalkOptions.Count))];
                int height = 2 + (int)(roll * 997) % 3; // 2..4 cells
                if (forestHere)
                {
                    height = 8 + (int)(roll * 997) % 5; // 8..12 cells (#1757)
                }

                int top = System.Math.Min(fluidLevel - 1, surfaceY + height);
                for (int wy = surfaceY + 1; wy <= top; wy++)
                {
                    int sly = wy - origin.Y;
                    if (sly >= 0 && sly < WorldConstants.ChunkSize)
                    {
                        chunk.Set(lx, sly, lz, stalk);
                    }
                }

                return;
            }

            if (coral)
            {
                int bed = (surfaceY + 1) - origin.Y; // the bottom water cell, sitting on the seabed
                if (bed >= 0 && bed < WorldConstants.ChunkSize)
                {
                    chunk.Set(lx, bed, lz, coralId);
                }

                return;
            }
        }

        // Separately, an occasional lily pad floating on the topmost water cell (if the lily archetype is active).
        if (_lilyActive && !lilyId.IsAir && roll > 1.0 - floraDensity * 0.9)
        {
            int lily = fluidLevel - origin.Y;
            if (lily >= 0 && lily < WorldConstants.ChunkSize)
            {
                chunk.Set(lx, lily, lz, lilyId);
            }
        }
    }

    // The planet key the resolved flora state below belongs to (null = not yet resolved). Flora is a
    // PER-PLANET subset (FloraGenerator.GenerateRoster XORs the planet key into the seed), and this one
    // generator instance serves every body in the save — so the state must be re-resolved whenever the
    // requested planet changes, or the first-visited planet's flora would contaminate all others (and the
    // baseline would depend on visit order instead of the seed).
    private string? _floraResolvedFor;
    private long _floraResolvedSalt; // the body salt the pools were resolved under (#478 — per-body rosters)
    private int _floraResolvedGeneration = -1; // the roster reads the generation (#1715, generation 11), so it is part of the key
    private bool _kelpActive, _lilyActive; // whether the seabed kelp / surface lily archetypes grow on this world
    private bool _coralActive, _seagrassActive; // the other two seabed archetypes (coral reefs / seagrass)
    private BlockId _hangingFloraId = BlockId.Air; // #1759: the species hanging from island undersides (Air = none)
    // #2038 (generation 14): the world's active fruit shapes in catalog order — FruitRules rolls per tree kind which one
    // the kind bears. Empty below generation 14, where the fruit species stay inactive.
    private readonly System.Collections.Generic.List<string> _activeFruitKeys = new();
    // surface block id -> the pool of (this world's active) flora that may grow on it.
    private readonly System.Collections.Generic.Dictionary<ushort, BlockId[]> _floraBySurface = new();
    // flora block id -> its climate tags (for theme-weighted, patchy species selection).
    private readonly System.Collections.Generic.Dictionary<ushort, FloraTag> _floraTagByBlock = new();
    // #2857 (generation 29): the world's glow level, resolved with the roster (Normal below generation 29, where nothing reads it).
    private GlowLevel _floraGlowLevel = GlowLevel.Normal;

    /// <summary>The pick weight of a glowing surface species on a <see cref="GlowLevel.Luminous"/> world (#2857) — its patches
    /// lead there; on every other generation-29 world a glowing species weighs 1.</summary>
    internal const int LuminousGlowPickWeight = 4;

    /// <summary>Resolves this world's active flora subset (once): builds the per-surface land-flora pools from
    /// only the archetypes <see cref="FloraGenerator"/> activated for this world, and records whether the two
    /// aquatic archetypes are active. Different worlds activate different forms (coverage is kept, so no host
    /// surface or the seas ever go bare).</summary>
    private void ResolveFlora(PlanetType planet)
    {
        if (_floraResolvedFor == planet.Key && _floraResolvedSalt == _locationSalt && _floraResolvedGeneration == _terrainGeneration)
        {
            return;
        }

        _floraResolvedFor = planet.Key;
        _floraResolvedSalt = _locationSalt;
        _floraResolvedGeneration = _terrainGeneration;
        _floraBySurface.Clear(); // re-resolving for a different planet/body: drop the previous pools
        _floraTagByBlock.Clear();
        _floraGlowLevel = GlowRules.LevelFor(planet, RosterSeed, _terrainGeneration); // #2857: the roster's own level

        var active = new System.Collections.Generic.HashSet<string>();
        foreach (var fs in FloraGenerator.GenerateRoster(planet, RosterSeed, _terrainGeneration)) // #1715: the generation gates the biome-theme roll
        {
            if (fs.Active)
            {
                active.Add(fs.BlockKey);
            }
        }

        _kelpActive = active.Contains("flora_kelp");
        _lilyActive = active.Contains("flora_lily");
        _coralActive = active.Contains("flora_coral");
        _seagrassActive = active.Contains("flora_seagrass");
        // #1759: the one hanging species of this world (the underside of a floating island), or Air. The roster
        // only activates it on a generation-5 world (FloraCatalog MinGeneration), so older islands stay bare below.
        _hangingFloraId = BlockId.Air;
        foreach (var sp in BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.All)
        {
            // A cave species that hangs (generation 11, the glow threads) roots in a cave ceiling, never under an island.
            if (sp.Hanging && !sp.Fruit && !sp.Growth && sp.OnSurface && active.Contains(sp.Key) && _content.GetBlock(sp.Key) is { } hang)
            {
                _hangingFloraId = hang.NumericId;
                break;
            }
        }

        _activeFruitKeys.Clear();
        foreach (var sp in BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.All)
        {
            if (sp.Fruit && active.Contains(sp.Key) && _content.GetBlock(sp.Key) is { } fruit && !fruit.NumericId.IsAir)
            {
                _activeFruitKeys.Add(sp.Key); // #2038: a fruit hangs under a crown, never in a surface pool
            }
        }

        ResolveCaveFlora(planet, active); // generation 11: the cave pools, the rainbow class and the cold-adapted set

        var acc = new System.Collections.Generic.Dictionary<ushort, System.Collections.Generic.List<BlockId>>();
        foreach (var sp in BlocksBeyondTheStars.Shared.Definitions.FloraCatalog.All)
        {
            // Aquatic flora are placed in submerged columns, hanging flora under islands, cave-only flora underground
            // and the rainbow class in its own rare clusters (generation 11); inactive forms don't grow here at all. The
            // growth forms (generation 62) stand in the hearts of their own pass (WorldGenerator.GrowthGen62.cs).
            if (sp.Aquatic || sp.Hanging || !sp.OnSurface || sp.Rainbow || sp.Growth || !active.Contains(sp.Key)
                || _content.GetBlock(sp.Key) is not { } flora)
            {
                continue;
            }

            _floraTagByBlock[flora.NumericId.Value] = sp.Tags;
            foreach (var hostKey in sp.Hosts)
            {
                AddHost(hostKey);
            }

            // Late hosts (terrain generation 3): the peat of part 5. Pooled only on a generation-3 world, so an
            // older world's pools — and its goldens — never see a host block it cannot generate anyway.
            if (_terrainGeneration >= 3)
            {
                foreach (var hostKey in sp.LateHosts)
                {
                    AddHost(hostKey);
                }
            }

            void AddHost(string hostKey)
            {
                if (_content.GetBlock(hostKey) is { } host)
                {
                    if (!acc.TryGetValue(host.NumericId.Value, out var list))
                    {
                        acc[host.NumericId.Value] = list = new System.Collections.Generic.List<BlockId>();
                    }

                    list.Add(flora.NumericId);
                }
            }
        }

        foreach (var kv in acc)
        {
            _floraBySurface[kv.Key] = kv.Value.ToArray();
        }
    }

    /// <summary>The block key of this world's hanging species (#1759), or null when none is active (tests).</summary>
    /// <summary>Test seam (#2038): the fruit shapes this world activated, in catalog order.</summary>
    internal IReadOnlyList<string> ActiveFruitKeysForTest(PlanetType planet)
    {
        ResolveFlora(planet);
        return _activeFruitKeys;
    }

    internal string? HangingFloraForTest(PlanetType planet)
    {
        ResolveFlora(planet);
        return _hangingFloraId.IsAir ? null : _content.BlockById(_hangingFloraId)?.Key;
    }

    /// <summary>The share of surface-flora columns that pick their species from a per-column hash instead of the patch
    /// field (#2833, generation 28 — <see cref="WorldDescription.MixedFloraGeneration"/>): enough that a meadow mixes
    /// several species, few enough that the patches still read.</summary>
    internal const double MixedFloraShare = 0.4;

    /// <summary>The small plant in the air cell over a column's ground, or Air: none under water or on a seep's tar (#2371), else
    /// one by the biome's surface and a density roll. The flora pass plants it; the growth forms (generation 62) ask the same
    /// question before they take a cell.</summary>
    private BlockId GroundPlantAt(FillContext k, ColumnProfile col, int worldX, int worldZ)
    {
        if (!k.Flora || col.SeabedY + 1 <= col.WaterTop || col.OilSeepLo != int.MaxValue)
        {
            return BlockId.Air;
        }

        // On a beach the painted ground is the beach block, not the biome surface — grow that
        // host's flora (sparse sand tufts), never grass plants standing in sand (#679).
        // A generation-3 landmark paint likewise hosts its own flora (reeds on peat, lichen on a frost
        // ridge's stone, ember blooms on a lava flow's basalt) — never on an older world. Generation 11: altitude
        // snow and ice host their own flora too (frost flowers on a snow cap).
        // Local density is modulated by a vegetation-richness mask (lush forest floors / meadows vs
        // sparse open ground) + the per-biome density, so undergrowth gathers into thickets instead
        // of an even sprinkle — and the same forest the trees cluster in is also carpeted with plants.
        // Generation 48: the plants also stand in groups (WorldGenerator.FloraGroupsGen48.cs).
        var floraId = GroupedSurfaceFlora(k.Planet, k.Biomes[col.BiomeIndex], k.FloraDensity, k.Seed, worldX, worldZ,
            col.BeachHere || col.PaintedHost || FrozenFloraHost(col.SurfaceId, k.SnowId, k.IceId) ? col.SurfaceId : (BlockId?)null,
            out double density);
        if (floraId.IsAir)
        {
            return BlockId.Air;
        }

        // The cold factor (#476) thins growth toward the snow line and stops it at the ice — except, from
        // generation 11, for the cold-adapted species, which grow on far into the frost.
        density *= SurfaceFloraColdFactor(k.Calib, col.SurfaceY, floraId);
        if (col.BeachHere)
        {
            density *= 0.35; // beaches read best mostly bare
        }

        return Noise.Value01(k.Seed + 9001, WorldConstants.WrapX(worldX, _circumference), 7, Wz(worldZ)) < density ? floraId : BlockId.Air;
    }

    /// <summary>
    /// Picks the flora block for a biome's surface (Air = none). Selection is PATCHY (a low-frequency noise,
    /// not per-cell white noise) so one species dominates a contiguous patch — a fern glade here, a flower
    /// meadow there — instead of a salt-and-pepper mix; and it is THEME-WEIGHTED so the biome's preferred
    /// climate species fill most of the patches while off-theme ones still turn up for variety. From generation 28
    /// (#2833) <see cref="MixedFloraShare"/> of the columns pick per column, so the species of a patch mix.
    /// </summary>
    private BlockId FloraForSurface(PlanetType planet, BiomeResolved biome, long seed, int worldX, int worldZ,
        BlockId? surfaceOverride = null)
    {
        ResolveFlora(planet);
        var host = surfaceOverride ?? biome.Surface; // a beach column hosts the beach block's flora (#679)
        if (!_floraBySurface.TryGetValue(host.Value, out var pool) || pool.Length == 0)
        {
            return BlockId.Air;
        }

        if (pool.Length == 1)
        {
            return pool[0];
        }

        // A low-frequency patch field selects WITHIN the weighted distribution; nearby columns share a value,
        // so the chosen species changes only at patch boundaries (coherent fields, not per-cell noise).
        double t = FbmT(seed + 9101, worldX, worldZ, 18.0, octaves: 2);
        // #2833 (generation 28): a share of the columns picks from a per-column hash instead, within the same weighted
        // distribution — so different species stand side by side and a meadow is no longer one plant, while the patch
        // field still decides most columns. Both values are stateless hashes of the column; an older world never reads them.
        if (_terrainGeneration >= WorldDescription.MixedFloraGeneration)
        {
            long wx = WorldConstants.WrapX(worldX, _circumference);
            int wz = Wz(worldZ);
            if (Noise.Value01(seed + 9102, wx, 13, wz) < MixedFloraShare)
            {
                t = Noise.Value01(seed + 9103, wx, 13, wz);
            }
        }

        return PickSurfaceSpecies(pool, biome.Theme, t);
    }

    /// <summary>The species at <paramref name="t"/> (in [0, 1)) within a surface pool's theme-weighted distribution: preferred
    /// species count more, so a patch is most likely one of the biome's signature plants. The pool is a handful of species, so
    /// summing the weights per column is cheap.</summary>
    private BlockId PickSurfaceSpecies(BlockId[] pool, FloraThemes.Theme theme, double t)
    {
        int total = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            total += _floraTagByBlock.TryGetValue(pool[i].Value, out var tag)
                ? SurfacePickWeight(theme, tag) : 1;
        }

        int target = (int)(t * total);
        if (target >= total)
        {
            target = total - 1;
        }

        int acc = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            acc += _floraTagByBlock.TryGetValue(pool[i].Value, out var tag)
                ? SurfacePickWeight(theme, tag) : 1;
            if (target < acc)
            {
                return pool[i];
            }
        }

        return pool[pool.Length - 1];
    }

    /// <summary>A surface species' pick weight in its patch: the theme's (<see cref="FloraThemes.PickWeight"/>) — except, from
    /// generation 29 (#2857), for a glowing species, which no longer leads the patches of a theme that prefers one of its other
    /// tags (the glow vine on a green world): weight 1, or <see cref="LuminousGlowPickWeight"/> on a luminous world. Every pool
    /// species of a generation-29 world that carries the glow tag is a surface glower — the cave-only species, the rainbow
    /// class and the hanging species never join a surface pool.</summary>
    private int SurfacePickWeight(FloraThemes.Theme theme, FloraTag tags)
    {
        if (_terrainGeneration >= WorldDescription.TreeVarietyGeneration && (tags & FloraTag.Glow) != 0)
        {
            return _floraGlowLevel == GlowLevel.Luminous ? LuminousGlowPickWeight : 1;
        }

        return FloraThemes.PickWeight(theme, tags);
    }

    /// <summary>Test seam (#2857): the pick weight a surface species with these tags gets in a biome of this theme on this
    /// world.</summary>
    internal int SurfacePickWeightForTest(PlanetType planet, string themeName, FloraTag tags)
    {
        ResolveFlora(planet);
        return SurfacePickWeight(FloraThemes.Resolve(themeName), tags);
    }

    /// <summary>Test seam (#2857): this world's glow level as world generation resolved it.</summary>
    internal GlowLevel GlowLevelForTest(PlanetType planet)
    {
        ResolveFlora(planet);
        return _floraGlowLevel;
    }

    /// <summary>The per-column surface-flora density: the world/biome base scaled by a vegetation-richness
    /// mask (lush thickets vs sparse open ground) and the per-biome density, capped so even the lushest
    /// patch leaves some bare ground.</summary>
    private double LocalFloraDensity(PlanetType planet, BiomeResolved biome, double baseDensity, long seed, int wx, int wz)
    {
        double d = RawFloraDensity(planet, biome, baseDensity, seed, wx, wz);
        return d > FloraDensityCap ? FloraDensityCap : d;
    }

    /// <summary>The highest per-column surface-flora density: even the lushest patch leaves some bare ground.</summary>
    private const double FloraDensityCap = 0.95;

    /// <summary>The per-column surface-flora density before the cap: the world/biome base × the biome's and theme's density
    /// × the vegetation richness.</summary>
    private double RawFloraDensity(PlanetType planet, BiomeResolved biome, double baseDensity, long seed, int wx, int wz)
        => baseDensity * biome.FloraMul * biome.Theme.DensityMul * VegetationRichness(planet, seed, wx, wz);

    /// <summary>0.45..2.2 vegetation-richness multiplier per column. Couples undergrowth to the SAME forest
    /// mask the trees cluster in (so woods get a carpeted floor, not bare ground under the trunks) plus an
    /// independent meadow mask, so treeless biomes also break into lush thickets and sparse clearings.</summary>
    private double VegetationRichness(PlanetType planet, long seed, int wx, int wz)
    {
        double forest = FbmT(seed + 0xF07E57, wx, wz, planet.TerrainScale * 2.0, octaves: 3); // matches StampTrees' grove mask
        double meadow = FbmT(seed + 0x9E2D07, wx, wz, planet.TerrainScale * 1.6, octaves: 2); // independent lush/sparse patches
        double m = forest > meadow ? forest : meadow; // a wood OR a meadow makes a column lush
        return m > 0.62 ? 2.2 : m > 0.52 ? 1.5 : m > 0.40 ? 1.0 : 0.45;
    }
}
