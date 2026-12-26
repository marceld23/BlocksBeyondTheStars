// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The stands of generation 62 (<c>WorldGenerator.LandGroupsGen62</c>, <c>PropGroupsGen62</c>, <c>EyeCatchersGen62</c>): plants,
/// boulders, crystals and dead trees gather under one mask with open ground between, about as many of them as before, and every
/// 200 blocks or so stands something worth walking to. All of it from the seed and the position alone.
/// </summary>
public sealed class LandGroupsTests
{
    private const int Gen = WorldDescription.GrowthFormsGeneration;
    private const int Size = WorldConstants.ChunkSize;

    private readonly GameContent _content = TestContent.Shared;
    private readonly ITestOutputHelper _output;

    public LandGroupsTests(ITestOutputHelper output) => _output = output;

    /// <summary>A world with a place in a galaxy, so it has a landscape and a roster of its own.</summary>
    private WorldGenerator World(string planetKey, long seed, int generation, out PlanetType planet, out long planetSeed,
        int circumference = WorldConstants.Circumference, IReadOnlyList<LandingPadFlatten>? pads = null, IReadOnlyList<SiteFlat>? sites = null)
    {
        planet = _content.GetPlanet(planetKey)!;
        string body = "sys1-p" + seed;
        planetSeed = seed ^ WorldGenerator.StableHash(planetKey) ^ WorldGenerator.StableHash(body);
        var gen = new WorldGenerator(seed, _content);
        gen.SetTerrainGeneration(generation);
        gen.SetWorldMode(circumference, false, pads, body, 1.0, sites);
        return gen;
    }

    // --- The mask ---

    [Theory]
    [InlineData("savanna")]
    [InlineData("rocky")]
    [InlineData("jungle")]
    [InlineData("meadowlands")]
    public void TheMask_IsHalfOnAverage_AndHasOpenGroundAndThickets(string planetKey)
    {
        for (long seed = 1; seed <= 3; seed++)
        {
            var gen = World(planetKey, seed * 7919, Gen, out var planet, out long planetSeed);
            var stands = new List<double>();
            double factors = 0;
            for (int x = 0; x < WorldConstants.Circumference; x += 23)
            {
                for (int z = -1488; z < 1488; z += 19)
                {
                    stands.Add(gen.LandStandAt(planetSeed, x, z));
                    factors += gen.LandStandFactor(planetSeed, x, z, 0.25);
                }
            }

            double open = stands.Count(s => s < 0.05) / (double)stands.Count, thick = stands.Count(s => s > 0.95) / (double)stands.Count;
            _output.WriteLine($"{planetKey} {seed} ({gen.LandscapeOf(planet)}): mean {stands.Average():0.000}, open {open:0.00}, thick {thick:0.00}");
            Assert.All(stands, s => Assert.InRange(s, 0.0, 1.0));
            Assert.InRange(stands.Average(), WorldGenerator.LandStandMean - 0.03, WorldGenerator.LandStandMean + 0.03);
            Assert.InRange(factors / stands.Count, 0.95, 1.05); // what stands in the thickets is what the open ground lacks
            Assert.True(open > 0.25 && thick > 0.25, $"open {open:0.00}, thick {thick:0.00}");
        }
    }

    [Theory]
    [InlineData(WorldConstants.Circumference)]
    [InlineData(5472)]
    [InlineData(5476)] // no multiple of the group cell
    public void TheMask_ClosesAtBothSeams(int circumference)
    {
        var gen = World("savanna", 31, Gen, out _, out long planetSeed, circumference);
        int lat = WorldConstants.LatitudePeriodFor(circumference);
        var seen = new HashSet<double>();
        for (int i = 0; i < 1200; i++)
        {
            int x = (i * 37 % 512) - 256, z = (lat / 2) - 256 + (i * 23 % 512); // round the corner where both seams meet, wider than a stand
            double here = gen.LandStandAt(planetSeed, x, z);
            Assert.Equal(here, gen.LandStandAt(planetSeed, x + circumference, z), 6);
            Assert.Equal(here, gen.LandStandAt(planetSeed, x, z - lat), 6);
            Assert.Equal(gen.FloraZoneForTest(planetSeed, x, z), gen.FloraZoneForTest(planetSeed, WorldConstants.WrapX(x, circumference), z - lat));
            seen.Add(here);
        }

        Assert.True(seen.Count > 50, "the mask is flat here: nothing was compared");
    }

    // --- The plants' balance ---

    /// <summary>The shares of the ground the densities are balanced with, on a dry world of average size: that the harvest stays
    /// hangs on them. What the shores add, the strip behind them gives back (<see cref="GrowthWorldTests"/> picks real land).</summary>
    [Fact]
    public void TheZones_HaveTheSharesTheirDensitiesCountOn()
    {
        var share = new double[4];
        int columns = 0;
        for (long seed = 1; seed <= 3; seed++)
        {
            var gen = new WorldGenerator(seed, _content);
            gen.SetTerrainGeneration(Gen);
            gen.SetWorldMode(WorldConstants.Circumference, false, null, "land-groups-test");
            for (int x = 0; x < WorldConstants.Circumference; x += 11)
            {
                for (int z = -1488; z < 1488; z += 7)
                {
                    share[gen.FloraZoneForTest(seed * 31, x, z)]++; // the seed of no type: no water, no landscape
                    columns++;
                }
            }
        }

        double mean = 0;
        for (int zone = 0; zone < share.Length; zone++)
        {
            share[zone] /= columns;
            mean += share[zone] * WorldGenerator.LandZoneFactor[zone];
        }

        _output.WriteLine($"open {share[0]:0.000}, ring {share[1]:0.000}, inside {share[2]:0.000}, gap {share[3]:0.000}; mean factor {mean:0.000}");
        for (int zone = 0; zone < share.Length; zone++)
        {
            Assert.InRange(share[zone], WorldGenerator.LandZoneShare[zone] - 0.015, WorldGenerator.LandZoneShare[zone] + 0.015);
        }

        Assert.InRange(mean, 0.95, 1.05);
    }

    [Theory]
    [InlineData(0.02)] // no cap bites
    [InlineData(0.1)]
    [InlineData(0.2)] // the cap bites in the groups: the excess goes on to the rings
    [InlineData(0.4)]
    [InlineData(0.6)]
    [InlineData(0.8)] // and to the open ground last
    [InlineData(1.5)] // over the cap itself: every zone is full
    public void TheDensityOfTheZones_KeepsTheMean_HoweverLushTheGround(double raw)
    {
        double mean = 0;
        var density = new double[4];
        for (int zone = 0; zone < density.Length; zone++)
        {
            density[zone] = WorldGenerator.StandFloraDensity(raw, zone);
            mean += density[zone] * WorldGenerator.LandZoneShare[zone];
        }

        Assert.Equal(System.Math.Min(raw, 0.95), mean, 6);
        Assert.All(density, d => Assert.InRange(d, 0.0, 0.95));
        Assert.True(density[WorldGenerator.FloraZoneInside] >= density[WorldGenerator.FloraZoneGap]
            && density[WorldGenerator.FloraZoneGap] >= density[WorldGenerator.FloraZoneOpen], string.Join(", ", density));
    }

    // --- What stands on the land ---

    private LandSurvey Survey(string planetKey, long seed, int generation)
        => new(World(planetKey, seed, generation, out var planet, out _), planet, _content);

    /// <summary>The same places of the same worlds in both generations: the plants and the set dressing gather, there is more open
    /// ground, and there is about as much of everything.</summary>
    [Theory]
    [Trait("Category", "Slow")] // two worlds in two generations
    [InlineData("savanna")]
    [InlineData("desert")]
    public void OnNewLand_ThingsGather_AndAreAboutAsMany(string planetKey)
    {
        var before = new[] { Survey(planetKey, 7919, Gen - 1).Spread(9), Survey(planetKey, 2 * 7919, Gen - 1).Spread(9) };
        var after = new[] { Survey(planetKey, 7919, Gen).Spread(9), Survey(planetKey, 2 * 7919, Gen).Spread(9) };
        double Of(LandSurvey[] worlds, System.Func<LandSurvey, double> what) => worlds.Average(what);
        double plants = Of(after, s => LandSurvey.Clump(s.Plants)) / Of(before, s => LandSurvey.Clump(s.Plants));
        double props = Of(after, s => LandSurvey.Clump(s.Props)), propsBefore = Of(before, s => LandSurvey.Clump(s.Props));
        double open = Of(after, s => LandSurvey.Open(s.Plants)), openBefore = Of(before, s => LandSurvey.Open(s.Plants));
        double count = Of(after, s => s.Props.Average()) / Of(before, s => s.Props.Average());
        _output.WriteLine($"{planetKey}: plants clump {plants:0.00} times as much, props {propsBefore:0.00} -> {props:0.00}, "
            + $"open {openBefore:0.00} -> {open:0.00}, props {count:0.00} times as many");
        Assert.True(plants >= 1.2, $"the plants clump {plants:0.00} times as much");
        Assert.InRange(propsBefore, 0.7, 1.3); // an even scatter
        Assert.True(props >= 1.35, $"the props clump {props:0.00}");
        Assert.True(open >= openBefore + 0.05, $"open ground {openBefore:0.00} -> {open:0.00}");
        Assert.InRange(count, 0.7, 1.4);
    }

    /// <summary>Three whole squares of land in each of two worlds.</summary>
    private LandSurvey[] Squares(string planetKey, int generation)
        => new[] { 7919L, 2 * 7919L }.Select(seed => Survey(planetKey, seed, generation)
            .Square(400, 192, 10).Square(2304, -896, 10).Square(-1504, 688, 10)).ToArray();

    /// <summary>One kind of thing on the same squares in both generations: how many times as many neighbours of its own kind it has within
    /// 12 blocks as an even scatter would give it, and how many times as many there are. Gives the new squares as well.</summary>
    private (double Before, double After, double Times, LandSurvey[] Now) Clumping(string planetKey, System.Func<LandSurvey, List<(string Row, int X, int Z)>> things)
    {
        var both = new[] { Squares(planetKey, Gen - 1), Squares(planetKey, Gen) };
        double Of(LandSurvey[] worlds) => worlds.Sum(s => s.Neighbours(things(s)).Found) / worlds.Sum(s => s.Neighbours(things(s)).Even);
        int[] count = both.Select(worlds => worlds.Sum(s => things(s).Count)).ToArray();
        var (before, after, times) = (Of(both[0]), Of(both[1]), count[1] / (double)count[0]);
        _output.WriteLine($"{planetKey}: clump {before:0.00} -> {after:0.00}, {count[0]} -> {count[1]} = {times:0.00} times as many");
        Assert.True(count[0] >= 80, $"{planetKey}: {count[0]} are too few to say anything");
        return (before, after, times, both[1]);
    }

    /// <summary>Dead trees and fallen logs alone, without the boulders that gather anyway: in the thick one of them has two or three of its
    /// kind round it.</summary>
    [Theory]
    [Trait("Category", "Slow")] // two worlds in two generations
    [InlineData("savanna")]
    [InlineData("desert")]
    [InlineData("boreal")]
    public void DeadTreesAndLogs_StandInGroups(string planetKey)
    {
        var (before, after, times, _) = Clumping(planetKey, s => s.Roots.Where(r => r.Row is "dead-tree" or "fallen-log").ToList());
        Assert.InRange(before, 0.6, 1.5); // strewn evenly
        Assert.True(after >= 2.5, $"they clump {after:0.00}"); // 3.7 to 4.3 on these worlds
        Assert.InRange(times, 0.7, 1.35);
    }

    /// <summary>The giant plants alone. They grow on their own ground only, which gathers them a little on every world, so the older
    /// generation is the measure.</summary>
    [Theory]
    [Trait("Category", "Slow")] // two worlds in two generations
    [InlineData("desert")] // cacti
    [InlineData("crystal")]
    public void GiantPlants_StandInGroups_AndNeverInEachOther(string planetKey)
    {
        var (before, after, times, now) = Clumping(planetKey, s => s.Giants);
        Assert.True(after >= 1.5 * before, $"they clump {before:0.00} -> {after:0.00}"); // 2.3 and 1.9 times as much on these worlds
        Assert.InRange(times, 0.7, 1.35);
        foreach (var survey in now)
        {
            foreach (var a in survey.Giants)
            {
                Assert.DoesNotContain(survey.Giants, b => b != a && System.Math.Abs(a.X - b.X) <= 3 && System.Math.Abs(a.Z - b.Z) <= 3);
            }
        }
    }

    /// <summary>Of the stones, bones and crystals with a wall or an edge within four blocks, more lie right at it than did: each looks
    /// for the best spot near the place it was rolled at.</summary>
    [Fact]
    [Trait("Category", "Slow")] // three worlds in two generations
    public void StonesAndCrystals_LieAtWallsAndEdges()
    {
        (int Near, int At) Count(int generation)
        {
            int near = 0, at = 0;
            foreach (string planetKey in new[] { "desert", "arch_lands", "rocky" })
            {
                var land = Survey(planetKey, 7919, generation).Spread(9);
                var roots = land.Roots.Where(r => r.Row is "boulder" or "lava-spatter" or "bone-pile" or "crystal-shard" && land.WallWithin(r.X, r.Z, 4)).ToList();
                (near, at) = (near + roots.Count, at + roots.Count(r => land.WallWithin(r.X, r.Z, 1)));
            }

            return (near, at);
        }

        var (before, after) = (Count(Gen - 1), Count(Gen));
        _output.WriteLine($"at a wall: {before.At} of {before.Near} -> {after.At} of {after.Near}");
        Assert.True(before.Near >= 40 && after.Near >= 40, "too few to say anything");
        Assert.True(after.At / (double)after.Near >= (before.At / (double)before.Near) + 0.12, $"{before} -> {after}");
    }

    /// <summary>The banks of rivers, ponds and seas are greener than they were.</summary>
    [Fact]
    public void AShore_IsGreenerThanBefore()
    {
        double before = 0, after = 0;
        foreach (string planetKey in new[] { "savanna", "rocky", "meadowlands" })
        {
            var (was, columns) = Survey(planetKey, 7919, Gen - 1).AtTheShore(60);
            var now = Survey(planetKey, 7919, Gen).AtTheShore(60);
            _output.WriteLine($"{planetKey}: {was:0.000} -> {now.Plants:0.000} plants a column at the water, {columns} columns");
            Assert.True(columns > 500 && now.Plants > was, $"{planetKey}: {was:0.000} -> {now.Plants:0.000}");
            (before, after) = (before + was, after + now.Plants);
        }

        Assert.True(after > before * 1.05, $"{before / 3:0.000} -> {after / 3:0.000}");
    }

    /// <summary>The rolls of the prop table over a whole stretch of land: about as many as before (a few less, because plants hide none
    /// of them any more), fewer on open ground and more in the thick. The finds lie where they lay.</summary>
    [Theory]
    [InlineData("boulder", true)]
    [InlineData("dead-tree", true)]
    [InlineData("monolith", false)]
    [InlineData("stone-circle", false)]
    public void ANaturalRow_RollsAsOftenAsBefore_MostlyInTheThick(string row, bool gathers)
    {
        var older = World("savanna", 7919, Gen - 1, out var planet, out long planetSeed);
        var newer = World("savanna", 7919, Gen, out _, out _);
        int before = 0, after = 0, moved = 0, open = 0, thick = 0, openRolls = 0, thickRolls = 0;
        for (int x = 0; x < 2000; x++)
        {
            for (int z = -1000; z < 480; z++)
            {
                bool was = older.PropRollForTest(row, planet, x, z), now = newer.PropRollForTest(row, planet, x, z);
                (before, after, moved) = (before + (was ? 1 : 0), after + (now ? 1 : 0), moved + (was != now ? 1 : 0));
                double stand = ((x + z) & 3) == 0 || now ? newer.LandStandAt(planetSeed, x, z) : 0.5;
                if (((x + z) & 3) == 0)
                {
                    (open, thick) = (open + (stand < 0.05 ? 4 : 0), thick + (stand > 0.95 ? 4 : 0));
                }

                (openRolls, thickRolls) = (openRolls + (now && stand < 0.05 ? 1 : 0), thickRolls + (now && stand > 0.95 ? 1 : 0));
            }
        }

        _output.WriteLine($"{row}: {before} -> {after}, {moved} columns differ; a million columns of open ground {1e6 * openRolls / open:0}, of thicket {1e6 * thickRolls / thick:0}");
        Assert.True(before > 100, "too few rolls to say anything");
        if (!gathers)
        {
            Assert.Equal(0, moved);
            return;
        }

        Assert.InRange(after / (double)before, 0.87, 1.05);
        Assert.True((double)thickRolls / thick > 4.0 * openRolls / open, $"{thickRolls} in the thick, {openRolls} on open ground");
    }

    // --- The eye-catchers ---

    /// <summary>All eye-catchers of a world.</summary>
    private static List<(string Kind, int X, int Z, int Cells)> EyeCatchers(WorldGenerator gen, PlanetType planet)
    {
        var all = new List<(string Kind, int X, int Z, int Cells)>();
        for (int i = 0; i < 32; i++)
        {
            all.AddRange(gen.EyeCatchersIn(planet, i % 8 * 750, (i / 8 * 744) - 1488, 750).Where(e => e.Z < ((i / 8) + 1) * 744 - 1488));
        }

        return all;
    }

    [Theory]
    [InlineData("savanna")]
    [InlineData("rocky")]
    [InlineData("desert")]
    [InlineData("jungle")]
    [InlineData("archipelago")]
    public void AnEyeCatcher_StandsOnDryLand_AwayFromShrinesAndFromTheNext(string planetKey)
    {
        var gen = World(planetKey, 7919, Gen, out var planet, out _);
        var all = EyeCatchers(gen, planet);
        _output.WriteLine($"{planetKey}: " + string.Join(", ", all.GroupBy(e => e.Kind).Select(g => $"{g.Count()} {g.Key}")));
        Assert.True(all.Count >= 60, $"only {all.Count} in the whole world");
        foreach (var e in all)
        {
            Assert.False(gen.IsSurfaceWater(planet, e.X, e.Z) || gen.IsSurfaceLava(planet, e.X, e.Z), $"{e}: in a sea, a pond or a river");
            Assert.True(gen.SurfaceHeight(planet, e.X, e.Z) + 1 > gen.SeaLevel(planet), $"{e}: under the sea level");
            Assert.False(gen.RuneShrineClaimsForTest(planet, e.X, e.Z, 8), $"{e}: on a rune shrine");
            Assert.False(gen.BlowholeForTest(planet, e.X, e.Z) || gen.TunnelOpensGroundForTest(planet, e.X, e.Z, gen.SurfaceHeight(planet, e.X, e.Z)), $"{e}: over a hole");
            Assert.DoesNotContain(all, o => o != e && System.Math.Abs(WorldConstants.WrapDeltaX(o.X - e.X, WorldConstants.Circumference)) < 48
                && System.Math.Abs(WorldConstants.WrapDeltaZ(o.Z - e.Z, WorldConstants.Circumference)) < 48);
        }
    }

    /// <summary>What the list names is what the chunks hold: a trunk, a tall rock, crystals.</summary>
    [Theory]
    [InlineData("savanna")]
    [InlineData("crystal_living")]
    [InlineData("fungal")] // no giant mushroom in a tor
    public void WhatTheListNames_IsThere_AndHigherThanAMan(string planetKey)
    {
        var gen = World(planetKey, 7919, Gen, out var planet, out _);
        var probe = new WorldProbe(gen, planet);
        ushort log = _content.GetBlock("giant_log")!.NumericId.Value, crystal = _content.GetBlock("crystal")!.NumericId.Value;
        foreach (var kind in EyeCatchers(gen, planet).GroupBy(e => e.Kind))
        {
            foreach (var e in kind.Take(6))
            {
                int ground = gen.SurfaceHeight(planet, e.X, e.Z), high = 0;
                for (int row = 1; row < 12; row++)
                {
                    // Row by row over the whole foot: a crystal shaft leans, so no column of it reaches from the ground to its tip.
                    bool there = Enumerable.Range(0, 25).Select(i => probe.At(e.X - 2 + (i % 5), ground + row, e.Z - 2 + (i / 5)).Value)
                        .Any(b => kind.Key == "Tree" ? b == log : kind.Key == "Crystals" ? b == crystal : b != 0);
                    if (!there)
                    {
                        break;
                    }

                    high = row;
                }

                Assert.True(high >= 4, $"{planetKey}: {e} is {high} blocks high");
            }
        }
    }

    /// <summary>Mushrooms and giant plants are written before the rock, which fills only air: one in its foot would stand in the stone.</summary>
    [Theory]
    [InlineData("fungal")]
    [InlineData("desert")]
    public void NoGiantPlant_StandsInTheFootOfARock(string planetKey)
    {
        var gen = World(planetKey, 7919, Gen, out var planet, out _);
        var probe = new WorldProbe(gen, planet);
        var plants = new[] { "mushroom_stem", "mushroom_cap", "saguaro", "tree_leaves" }.Select(k => _content.GetBlock(k)?.NumericId.Value).ToHashSet();
        int looked = 0;
        foreach (var e in EyeCatchers(gen, planet).Where(e => e.Kind == "Tor").Take(12))
        {
            for (int i = 0; i < 25; i++)
            {
                int x = e.X - 2 + (i % 5), z = e.Z - 2 + (i / 5);
                Assert.False(plants.Contains(probe.At(x, gen.SurfaceHeight(planet, x, z) + 2, z).Value), $"{planetKey}: a giant plant in {e} at {x},{z}");
                looked++;
            }
        }

        Assert.True(looked >= 150, $"{planetKey}: only {looked} columns looked at");
    }

    [Fact]
    public void OnAPadOrAReservedSite_NoneStands_AndNoOtherMoves()
    {
        var free = World("savanna", 7919, Gen, out var planet, out _);
        var all = EyeCatchers(free, planet);
        var (pad, site) = (all[all.Count / 3], all[2 * all.Count / 3]);
        int Ground(int x, int z) => free.SurfaceHeight(planet, x, z);
        var built = World("savanna", 7919, Gen, out _, out _,
            pads: new[] { new LandingPadFlatten(pad.X, pad.Z, Ground(pad.X, pad.Z), 8) },
            sites: new[] { new SiteFlat(site.X - 10, site.Z - 10, 20, 20, Ground(site.X, site.Z), 6, 6, 6) });
        var left = EyeCatchers(built, planet);
        Assert.DoesNotContain(left, e => (e.X, e.Z) == (pad.X, pad.Z) || (e.X, e.Z) == (site.X, site.Z));
        Assert.Equal(all.Where(e => e != pad && e != site), left);
    }

    /// <summary>A type with a look of its own keeps it, and so does every older world.</summary>
    [Theory]
    [InlineData("savanna", Gen - 1)]
    [InlineData("scrapyard", Gen)]
    [InlineData("gamer_hills", Gen)]
    [InlineData("asteroid", Gen)]
    [InlineData("sounder_world", Gen)]
    public void SomeWorlds_HaveNoEyeCatchers(string planetKey, int generation)
    {
        var gen = World(planetKey, 7919, generation, out var planet, out _);
        Assert.Empty(EyeCatchers(gen, planet));
    }

    // --- One answer for every chunk ---

    /// <summary>The chunks round eye-catchers, asked one after the other by one generator and each alone by one that knows no
    /// neighbour. The places nearest to the seams come first: there a thing reaches round the world.</summary>
    [Theory]
    [InlineData("savanna")]
    [InlineData("rocky")]
    [InlineData("desert")]
    [InlineData("jungle")]
    [InlineData("lava")]
    [InlineData("fungal")]
    public void AChunk_IsTheSame_WhicheverIsAskedFirst(string planetKey)
    {
        var gen = World(planetKey, 7919, Gen, out var planet, out _);
        var spots = EyeCatchers(gen, planet).OrderBy(e => System.Math.Min(System.Math.Min(e.X, WorldConstants.Circumference - e.X), 1488 - System.Math.Abs(e.Z)))
            .Take(3).Select(e => (e.X, e.Z)).Append((0, 1488)).ToList();
        int compared = 0;
        foreach (var (x, z) in spots)
        {
            var together = new Dictionary<ChunkCoord, ushort[]>();
            for (int i = 0; i < 9; i++)
            {
                int cx = WorldConstants.WorldToChunk(x) - 1 + (i % 3), cz = WorldConstants.WorldToChunk(z) - 1 + (i / 3);
                int cy = WorldConstants.WorldToChunk(gen.SurfaceHeight(planet, (cx * Size) + 8, (cz * Size) + 8) + 1);
                var coord = WorldConstants.CanonicalChunk(new ChunkCoord(cx, cy, cz), WorldConstants.Circumference);
                together[coord] = gen.Generate(planet, coord).ToArray();
            }

            foreach (var (coord, cells) in together.Reverse())
            {
                Assert.Equal(cells, World(planetKey, 7919, Gen, out _, out _).Generate(planet, coord).ToArray());
                compared++;
            }
        }

        Assert.True(compared >= 30, $"{compared} chunks compared");
    }
}
