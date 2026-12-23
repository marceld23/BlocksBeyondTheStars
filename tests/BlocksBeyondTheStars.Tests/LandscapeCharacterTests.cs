// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4548 (terrain generation 59): the landscape character — calm, average and exciting worlds. The roll and its limits
/// (#4549, #4555), the biome shares (#4551), the relief regions (#4552, #4554), the landform frequency (#4553).</summary>
public sealed class LandscapeCharacterTests
{
    private const int Gen = WorldDescription.LandscapeCharacterGeneration;
    private const int Circumference = 5472;

    private static readonly GameContent Content = TestContent.Shared;

    private static IEnumerable<PlanetType> Characters() => Content.Planets.Values.Where(p => p.Landscapes.Count > 0);

    private static LandscapeKind Roll(PlanetType planet, long seed, bool start = false, int generation = Gen, bool cratered = false)
        => LandscapeCharacter.For(planet, WorldGenerator.RosterSeedFor(seed, "sys1-p1"), generation, cratered, start);

    /// <summary>A generator of the first world whose character is the wanted one.</summary>
    private static (WorldGenerator Gen, PlanetType Planet) World(string type, LandscapeKind kind, int skip = 0)
    {
        var planet = Content.GetPlanet(type)!;
        for (long seed = 1; seed < 5000; seed++)
        {
            if (Roll(planet, seed) == kind && skip-- == 0)
            {
                return (Generator(planet, seed), planet);
            }
        }

        throw new InvalidOperationException($"no {kind} on {type}");
    }

    private static WorldGenerator Generator(PlanetType planet, long seed, string? startBody = null, int generation = Gen)
    {
        var gen = new WorldGenerator(seed, Content);
        gen.SetContinentsEnabled(true);
        gen.SetTerrainGeneration(generation);
        gen.SetStartBody(startBody);
        gen.SetWorldMode(Circumference, cratered: false, null, "sys1-p1");
        return gen;
    }

    private static IEnumerable<(int X, int Z)> Grid(int step)
    {
        int period = WorldConstants.LatitudePeriodFor(Circumference);
        for (int z = -period / 2; z < period / 2; z += step)
        {
            for (int x = 0; x < Circumference; x += step)
            {
                yield return (x, z);
            }
        }
    }

    // ---------------- the roll (#4549) ----------------

    [Fact]
    public void Thirty_Fifty_Twenty_IsHowWorldsAreRolled()
    {
        var planet = Content.GetPlanet("desert")!; // allows all nine
        Assert.Equal(LandscapeKinds.Count, planet.Landscapes.Count);
        const int n = 20000;
        var rolled = Enumerable.Range(1, n).Select(s => Roll(planet, s)).ToList();
        double Share(LandscapeLevel level) => rolled.Count(k => LandscapeKinds.LevelOf(k) == level) / (double)n;

        Assert.InRange(Share(LandscapeLevel.Calm), 0.285, 0.315);
        Assert.InRange(Share(LandscapeLevel.Average), 0.485, 0.515);
        Assert.InRange(Share(LandscapeLevel.Exciting), 0.185, 0.215);
        Assert.Equal(LandscapeKinds.Count, rolled.Distinct().Count());
        Assert.DoesNotContain(LandscapeKind.None, rolled);
    }

    [Fact]
    public void TheStartPlanet_AlwaysRollsAnAverageWorld_AndEveryOtherTypeStaysInItsList()
    {
        foreach (var planet in Characters())
        {
            var allowed = planet.Landscapes.ToHashSet();
            for (long seed = 1; seed <= 300; seed++)
            {
                var start = Roll(planet, seed, start: true);
                Assert.Equal(LandscapeLevel.Average, LandscapeKinds.LevelOf(start));
                Assert.Contains(LandscapeKinds.KeyOf(start), allowed);
                Assert.Contains(LandscapeKinds.KeyOf(Roll(planet, seed)), allowed);
            }
        }
    }

    [Fact]
    public void OlderWorlds_CrateredBodies_AndAuthoredGround_HaveNoCharacter()
    {
        foreach (var planet in Content.Planets.Values)
        {
            Assert.Equal(LandscapeKind.None, Roll(planet, 5, generation: Gen - 1));
            Assert.Equal(LandscapeKind.None, Roll(planet, 5, cratered: true));
        }

        foreach (string key in new[] { "gas_giant", "skylands", "corrupted", "rainbow_sea", "sounder_world", "asteroid", "asteroid_kuba_w", "sol_earth", "sol_mars" })
        {
            Assert.Equal(LandscapeKind.None, Roll(Content.GetPlanet(key)!, 5));
        }
    }

    // ---------------- a type keeps its identity (#4555) ----------------

    [Fact]
    public void EveryRolledPlanetType_NamesItsLandscapes()
    {
        var silent = Content.Planets.Values.Where(p => p is { SpawnWeight: > 0, Void: false, IsGasWorld: false, FloatingIslands: false, BuoyantIslands: false }
            && !p.HasTerrainMap && !WorldConstants.IsAsteroidType(p.Key) && p.Landscapes.Count == 0).Select(p => p.Key);
        Assert.Empty(silent);
        Assert.All(Characters(), p => Assert.Contains("colourful_mix", p.Landscapes)); // the classic ground is every type's own
    }

    [Fact]
    public void MountainTypes_NeverTurnIntoAPlain_AndFlatTypes_NeverIntoMountains()
    {
        foreach (string key in new[] { "highland", "hollow_world", "glacier", "icecap", "ashen", "tablelands", "badlands" })
        {
            var planet = Content.GetPlanet(key)!;
            Assert.DoesNotContain("wide_plain", planet.Landscapes);
            Assert.DoesNotContain("lone_mountains", planet.Landscapes);
            Assert.True(planet.LandscapeReliefMin >= 0.5, key);
        }

        foreach (string key in new[] { "salt_flats", "river_lowlands", "valuma", "dust_bowl", "swamp", "gds_desert", "flower_fields", "titas" })
        {
            var levels = Content.GetPlanet(key)!.Landscapes.Select(l => LandscapeKinds.TryParse(l, out var k) ? LandscapeKinds.LevelOf(k) : LandscapeLevel.Exciting);
            Assert.DoesNotContain(LandscapeLevel.Exciting, levels);
        }
    }

    [Fact]
    public void AHighland_StaysRugged_OnItsCalmestWorld()
    {
        var (gen, planet) = World("highland", LandscapeKind.GentleCountry);
        var (salt, flats) = World("salt_flats", LandscapeKind.LoneMountains);
        Assert.True(MeanStep(gen, planet, _ => true) > 3.0 * MeanStep(salt, flats, _ => true));
    }

    [Fact]
    public void AnUnknownLandscape_OrABrokenReliefRange_IsReported()
    {
        var content = TestContent.Fresh();
        var planet = content.GetPlanet("desert")!;
        planet.Landscapes.Add("moon_cheese");
        planet.LandscapeReliefMin = 3.0;
        string problems = Assert.Throws<ContentValidationException>(content.Validate).Message;
        Assert.Contains("moon_cheese", problems, StringComparison.Ordinal);
        Assert.Contains("landscape relief range", problems, StringComparison.Ordinal);
    }

    // ---------------- biome shares (#4551) ----------------

    [Theory]
    [InlineData("desert", LandscapeKind.WidePlain)]
    [InlineData("jungle", LandscapeKind.ScatteredPatches)]
    [InlineData("tundra", LandscapeKind.BroadRegions)]
    [InlineData("rocky", LandscapeKind.GreatMountains)]
    [InlineData("varied", LandscapeKind.TwoHalves)]
    public void TheRolledBiomeShares_AreTheSharesOnTheGround(string type, LandscapeKind kind)
    {
        for (int i = 0; i < 2; i++)
        {
            var (gen, planet) = World(type, kind, skip: i);
            var land = gen.LandscapeForTest(planet);
            if (land.Shares is not { } shares)
            {
                continue; // a world that rolled a single biome
            }

            Assert.Equal(1.0, shares.Sum(), 6);
            var counts = new int[gen.BiomeCount(planet)];
            int n = 0;
            foreach (var (x, z) in Grid(48))
            {
                counts[gen.BiomeIndexAt(planet, x, z)]++;
                n++;
            }

            for (int b = 0; b < shares.Length; b++)
            {
                Assert.InRange(counts[land.Mixed[b]] / (double)n, shares[b] - 0.05, shares[b] + 0.05);
            }
        }
    }

    [Fact]
    public void OnlyABiomeOfTheTypesOwnGround_CoversMostOfAWorld()
    {
        foreach (var planet in Characters())
        {
            for (long seed = 1; seed <= 8; seed++)
            {
                var gen = Generator(planet, seed);
                if (gen.LandscapeForTest(planet) is not { Shares: { } shares } land)
                {
                    continue;
                }

                Assert.All(shares, s => Assert.InRange(s, 0.0399, 0.95));
                int lead = Array.IndexOf(shares, shares.Max());
                if (shares[lead] > 0.61 && shares.Length > 2)
                {
                    Assert.Equal(Content.GetBlock(planet.SurfaceBlock)!.NumericId, gen.BiomeSurfaceForTest(planet, land.Mixed[lead]));
                }
            }
        }
    }

    // ---------------- calm and wild land (#4552, #4554) ----------------

    [Fact]
    public void WidePlains_AreMuchFlatterThanGreatMountains()
    {
        var (plain, desert) = World("desert", LandscapeKind.WidePlain);
        var (mountains, _) = World("desert", LandscapeKind.GreatMountains);
        Assert.True(MeanStep(mountains, desert, _ => true) > 2.0 * MeanStep(plain, desert, _ => true));
    }

    [Theory]
    [InlineData(LandscapeKind.WidePlain, 0.03, 0.15)]
    [InlineData(LandscapeKind.LoneMountains, 0.02, 0.11)]
    [InlineData(LandscapeKind.TwoHalves, 0.42, 0.58)]
    [InlineData(LandscapeKind.GreatMountains, 0.40, 0.70)]
    [InlineData(LandscapeKind.TornCountry, 0.40, 0.65)]
    public void TheWildLand_HasItsShare_AndIsWilder(LandscapeKind kind, double low, double high)
    {
        var (gen, planet) = World("desert", kind);
        var wild = Grid(48).Select(c => gen.WildWeightForTest(planet, c.X, c.Z)).ToList();
        Assert.InRange(wild.Count(w => w >= 0.5) / (double)wild.Count, low, high);
        Assert.All(wild, w => Assert.InRange(w, 0.0, 1.0));
        Assert.True(MeanStep(gen, planet, w => w > 0.8) > 2.0 * MeanStep(gen, planet, w => w < 0.05), kind.ToString());
    }

    [Fact]
    public void TheLoneRange_IsOneRange()
    {
        for (int i = 0; i < 6; i++)
        {
            var (gen, planet) = World("savanna", LandscapeKind.LoneMountains, skip: i);
            var core = Grid(48).Where(c => gen.WildWeightForTest(planet, c.X, c.Z) > 0.95).ToList();
            Assert.NotEmpty(core);
            var start = core[0];
            int period = WorldConstants.LatitudePeriodFor(Circumference);
            Assert.All(core, c => Assert.True(Math.Abs(WorldConstants.WrapDeltaX(c.X - start.X, Circumference)) < Circumference * 0.45
                || Math.Abs(WorldConstants.WrapDeltaZ(c.Z - start.Z, Circumference)) < period * 0.45));
        }
    }

    [Fact]
    public void NoCharacter_ShowsASeam()
    {
        int period = WorldConstants.LatitudePeriodFor(Circumference);
        foreach (var kind in Enum.GetValues<LandscapeKind>().Where(k => k != LandscapeKind.None))
        {
            var (gen, planet) = World("desert", kind);
            for (int i = 0; i < 40; i++)
            {
                int x = i * 131, z = i * 61 - period / 2;
                Assert.InRange(Math.Abs(gen.WildWeightForTest(planet, Circumference - 1, z) - gen.WildWeightForTest(planet, 0, z)), 0.0, 0.12);
                Assert.InRange(Math.Abs(gen.WildWeightForTest(planet, x, period / 2 - 1) - gen.WildWeightForTest(planet, x, -period / 2)), 0.0, 0.12);
                Assert.Equal(gen.SurfaceHeight(planet, x, z), gen.SurfaceHeight(planet, x + Circumference, z));
            }
        }
    }

    // ---------------- landforms (#4553) ----------------

    [Fact]
    public void LargeLandforms_AreRareOnACalmWorld_AndFrequentOnATornOne()
    {
        double Frequency(LandscapeKind kind) => Enumerable.Range(0, 5).Average(i =>
        {
            var (gen, planet) = World("desert", kind, skip: i);
            return gen.LandscapeForTest(planet).Landforms;
        });

        Assert.InRange(Frequency(LandscapeKind.LoneMountains), 0.0, 0.4);
        Assert.InRange(Frequency(LandscapeKind.WidePlain), 0.3, 0.6);
        Assert.InRange(Frequency(LandscapeKind.TornCountry), 1.7, 2.2);

        int Tables(LandscapeKind kind) => Enumerable.Range(0, 4).Sum(i =>
        {
            var (gen, planet) = World("desert", kind, skip: i);
            return Grid(48).Count(c => gen.LandmarkOffsetForTest("table-mountain", planet, c.X, c.Z) > 4.0);
        });

        Assert.True(Tables(LandscapeKind.TornCountry) > 2 * Tables(LandscapeKind.LoneMountains));
    }

    // ---------------- the start body (#4549, #4550) ----------------

    [Fact]
    public void TheStartBody_IsAnotherWorld_ForGroundAndCaches()
    {
        var planet = Content.GetPlanet("desert")!;
        long seed = Enumerable.Range(1, 500).Select(s => (long)s).First(s => Roll(planet, s) == LandscapeKind.GreatMountains);
        var elsewhere = Generator(planet, seed);
        var start = Generator(planet, seed, startBody: "sys1-p1");
        var other = Generator(planet, seed, startBody: "sys9-p9");

        Assert.Equal(LandscapeKind.GreatMountains, elsewhere.LandscapeOf(planet));
        Assert.Equal(LandscapeKind.GreatMountains, other.LandscapeOf(planet));
        Assert.Equal(LandscapeLevel.Average, LandscapeKinds.LevelOf(start.LandscapeOf(planet)));
        Assert.Contains(Grid(400), c => start.SurfaceHeight(planet, c.X, c.Z) != elsewhere.SurfaceHeight(planet, c.X, c.Z));
        Assert.All(Grid(400), c => Assert.Equal(elsewhere.SurfaceHeight(planet, c.X, c.Z), other.SurfaceHeight(planet, c.X, c.Z)));

        Assert.False(start.SharesGlobalSettingsWith(elsewhere)); // a pooled sibling must not serve the other galaxy
        Assert.True(start.OnStartBody);
        Assert.True(start.CreateSibling().SharesGlobalSettingsWith(start));
    }

    [Fact]
    public void BelowGeneration59_TheStartBodyChangesNothing()
    {
        var planet = Content.GetPlanet("rocky")!;
        var plain = Generator(planet, 77, generation: Gen - 1);
        var start = Generator(planet, 77, startBody: "sys1-p1", generation: Gen - 1);
        Assert.Equal(LandscapeKind.None, start.LandscapeOf(planet));
        Assert.All(Grid(300), c => Assert.Equal(plain.NaturalSurfaceHeight(planet, c.X, c.Z), start.NaturalSurfaceHeight(planet, c.X, c.Z)));
    }

    /// <summary>The mean height difference over 16 blocks, over the columns whose wild weight passes.</summary>
    private static double MeanStep(WorldGenerator gen, PlanetType planet, Func<double, bool> where)
    {
        double sum = 0.0;
        int n = 0;
        foreach (var (x, z) in Grid(96))
        {
            if (where(gen.WildWeightForTest(planet, x, z)))
            {
                sum += Math.Abs(gen.NaturalSurfaceHeight(planet, x + 16, z) - gen.NaturalSurfaceHeight(planet, x, z));
                n++;
            }
        }

        return n > 0 ? sum / n : 0.0;
    }
}
