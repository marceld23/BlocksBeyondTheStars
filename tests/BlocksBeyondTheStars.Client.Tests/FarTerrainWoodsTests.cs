// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The trees on the horizon stand where the generator's woods are, on worlds of every generation, and never cost more than the
/// even scatter they replace: a wood must not vanish where the real chunks end, and open land must not grow trees there.
/// </summary>
public sealed class FarTerrainWoodsTests
{
    private const long Seed = 424242;
    private const long MildSeed = 777; // the seed rolls a world's temperature: this boreal one lies above the tree line
    private const int Circumference = 6000;
    private const uint Trunk = 0x00010203u;
    private const int Old = WorldDescription.GrowthFormsGeneration - 1;
    private const int New = WorldDescription.GrowthFormsGeneration;
    private static readonly GameContent Content = TestContent.Shared;

    private static FarTerrainSource Source(string planet, int generation, long seed = Seed) => FarTerrainSource.Create(Content, seed, new FarTerrainWorldInfo
    {
        WorldId = 1,
        LocationId = "sys0-p1",
        PlanetType = planet,
        Circumference = Circumference,
        TerrainGeneration = generation,
    })!;

    /// <summary>The generator of the same world, to ask it without the far view in between.</summary>
    private static WorldGenerator Generator(int generation)
    {
        var generator = new WorldGenerator(Seed, Content);
        generator.SetTerrainGeneration(generation);
        generator.SetWorldMode(Circumference, false, new List<LandingPadFlatten>(), "sys0-p1");
        return generator;
    }

    private static FarTreePlan Plan(string planet, bool inWoods, double? density = null)
    {
        var type = Content.GetPlanet(planet)!;
        var ground = FarTreePlan.GroundKeys(type).Select(k => Content.GetBlock(k)!.NumericId.Value).ToArray();
        return new FarTreePlan(density ?? type.TreeDensity ?? 0.012, ground, 0x0030A040u, Trunk, 7, inWoods: inWoods);
    }

    private static FarPatchGeometry Build(FarTerrainSource source, FarPatchKey key, FarTreePlan? sampled, FarTreePlan? drawn)
    {
        var overlay = new FarTerrainOverlay();
        overlay.Reset(Circumference);
        return new FarPatchBuilder(key, 1024, source, 0, sampled).BuildGeometry(overlay, (s, e, t) => 0xFF808080u, drawn, stepped: true);
    }

    /// <summary>The columns the near level's trees of a patch stand on: a stem is two upright faces in the trunk's colour.</summary>
    private static List<(int X, int Z)> TreesOf(FarPatchKey key, FarPatchGeometry geo)
    {
        var trees = new List<(int X, int Z)>();
        for (int v = geo.TreeVertexStart; v < geo.VertexCount; v += 4)
        {
            if (geo.Colors[v] == Trunk && geo.Normals[(v * 3) + 2] < -0.5f)
            {
                float x = (geo.Positions[v * 3] + geo.Positions[(v + 2) * 3]) / 2f;
                trees.Add((key.OriginX + (int)Math.Floor(x + 0.001f), key.OriginZ + (int)Math.Floor(geo.Positions[(v * 3) + 2] + 0.001f)));
            }
        }

        return trees;
    }

    /// <summary>The columns the coarse level's groves of a patch stand on: two boxes of five faces each, the top face of the lower one first.</summary>
    private static List<(int X, int Z)> GrovesOf(FarPatchKey key, FarPatchGeometry geo)
    {
        var groves = new List<(int X, int Z)>();
        for (int v = geo.TreeVertexStart; v < geo.VertexCount; v += 40)
        {
            Assert.True(geo.Normals[(v * 3) + 1] > 0.5f, "a grove begins with the top of its lower box");
            groves.Add((key.OriginX + (int)Math.Floor(((geo.Positions[v * 3] + geo.Positions[(v + 2) * 3]) / 2f) + 0.001f),
                key.OriginZ + (int)Math.Floor(((geo.Positions[(v * 3) + 2] + geo.Positions[((v + 2) * 3) + 2]) / 2f) + 0.001f)));
        }

        return groves;
    }

    /// <summary>Trees per hectare of ground a tree can root in, in the woods and on open land, over 8 × 8 patches.</summary>
    private static (double Woods, double Open) PerHectare(string planet, int generation, bool inWoods)
    {
        var source = Source(planet, generation);
        var plan = Plan(planet, inWoods);
        double woodTrees = 0, openTrees = 0, wood = 0, open = 0;
        for (int px = 0; px < 8; px++)
        {
            for (int pz = -4; pz < 4; pz++)
            {
                var key = new FarPatchKey(0, px, pz);
                foreach (var (x, z) in TreesOf(key, Build(source, key, plan, plan)).Where(t => source.RootsAt(t.X, t.Z, plan.Ground, detail: true)))
                {
                    double factor = source.TreeFactor(x, z, woodsOnly: false);
                    woodTrees += factor > 5.0 ? 1 : 0;
                    openTrees += factor < 1.0 ? 1 : 0;
                }

                for (int x = key.OriginX; x < key.OriginX + 128; x += 8)
                {
                    for (int z = key.OriginZ; z < key.OriginZ + 128; z += 8)
                    {
                        if (source.RootsAt(x + 4, z + 4, plan.Ground, detail: true))
                        {
                            double factor = source.TreeFactor(x + 4, z + 4, woodsOnly: false);
                            wood += factor > 5.0 ? 64 : 0;
                            open += factor < 1.0 ? 64 : 0;
                        }
                    }
                }
            }
        }

        Assert.True(wood > 20000 && open > 20000, $"{planet} {generation}: the field shows both, woods {wood} and open land {open} columns");
        return (woodTrees * 10000.0 / wood, openTrees * 10000.0 / open);
    }

    [Theory]
    [InlineData("savanna", Old)]
    [InlineData("savanna", New)]
    [InlineData("meadowlands", Old)]
    [InlineData("meadowlands", New)]
    public void FarTrees_StandInTheWoods_AndLeaveTheOpenLandOpen(string planet, int generation)
    {
        var (woods, open) = PerHectare(planet, generation, inWoods: true);
        var (evenWoods, evenOpen) = PerHectare(planet, generation, inWoods: false);

        Assert.True(woods > open * 3.0, $"woods {woods:0.0} against open land {open:0.0} trees per hectare");
        Assert.True(woods >= evenWoods * 0.95, $"a wood is no thinner than in the even scatter: {woods:0.0} against {evenWoods:0.0}");
        Assert.InRange(evenOpen / evenWoods, 0.7, 1.4); // the look switch: the same scatter in the woods and beside them
    }

    /// <summary>A cell is sampled at its corner and its tree stands anywhere in it. What the generator itself says of the very spot counts:
    /// no tree in a pond, a river or the sea, none on a beach whose theme grows neither palms nor dead snags.</summary>
    [Theory]
    [InlineData("savanna", Old)]
    [InlineData("savanna", New)]
    [InlineData("meadowlands", Old)]
    [InlineData("meadowlands", New)]
    public void AFarTree_StandsOnGroundThatBearsOne(string planet, int generation)
    {
        var source = Source(planet, generation);
        var plan = Plan(planet, inWoods: true);
        var generator = Generator(generation);
        var type = Content.GetPlanet(planet)!;
        int trees = 0;
        for (int px = 0; px < 8; px++)
        {
            for (int pz = -4; pz < 4; pz++)
            {
                var key = new FarPatchKey(0, px, pz);
                foreach (var (x, z) in TreesOf(key, Build(source, key, plan, plan)))
                {
                    trees++;
                    Assert.True(generator.SurfaceHeight(type, x, z) >= source.SeaLevel, $"in the sea at {x},{z}");
                    Assert.True(generator.SurfacePondDepth(type, x, z) == 0 && generator.SurfaceRiverDepth(type, x, z) == 0, $"in fresh water at {x},{z}");
                    string? theme = type.Biomes[generator.BiomePoolIndexAt(type, x, z)].FloraTheme;
                    var kinds = FloraThemes.Resolve(string.IsNullOrWhiteSpace(theme) ? type.FloraTheme : theme).Trees;
                    Assert.True(kinds.Contains(TreeKind.Palm) || kinds.Contains(TreeKind.Dead) || !generator.IsBeachColumn(type, x, z), $"on the beach at {x},{z}");
                }
            }
        }

        Assert.True(trees > 200, $"only {trees} trees");
    }

    /// <summary>More than half of the groves of an island world stood in its sea, for the corner of their cell was land.</summary>
    [Fact]
    public void AFarGrove_NeverStandsInTheSea()
    {
        var source = Source("rainbow_sea", New, MildSeed);
        var plan = Plan("rainbow_sea", inWoods: true);
        int groves = 0;
        for (int p = 0; p < 64; p++)
        {
            var key = new FarPatchKey(1, p % 8, (p / 8) - 4);
            foreach (var (x, z) in GrovesOf(key, Build(source, key, plan, plan)))
            {
                groves++;
                Assert.True(source.GroundHeight(x, z) >= source.SeaLevel, $"a grove in the sea at {x},{z}");
            }
        }

        Assert.True(groves > 0, "no grove on the whole field");
    }

    /// <summary>Palms, snags and saguaros root in sand. A desert had them near the player and none on the horizon.</summary>
    [Theory]
    [InlineData("desert", Old)]
    [InlineData("desert", New)]
    [InlineData("red_desert", New)]
    public void ADesert_HasItsTreesOnTheHorizon(string planet, int generation)
    {
        var source = Source(planet, generation, MildSeed);
        var plan = Plan(planet, inWoods: true);
        ushort sand = Content.GetBlock("sand")!.NumericId.Value;
        Assert.DoesNotContain(sand, plan.Ground);
        int onSand = 0;
        for (int p = 0; p < 64; p++)
        {
            var key = new FarPatchKey(0, p % 8, (p / 8) - 4);
            onSand += TreesOf(key, Build(source, key, plan, plan)).Count(t => source.Sample(t.X, t.Z, detail: true).Block == sand);
        }

        Assert.True(onSand > 20, $"{onSand} trees on the sand of {planet}");
    }

    /// <summary>A cold world's lowlands are wooded under snow, down to the tree line. The far view asked the snow and grew nothing there.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AWoodInTheSnow_IsSeenFromAfar(int level)
    {
        var source = Source("boreal", New, MildSeed);
        var plan = Plan("boreal", inWoods: true);
        ushort snow = Content.GetBlock("snow")!.NumericId.Value;
        Assert.DoesNotContain(snow, plan.Ground);
        int grown = 0;
        for (int px = 0; px < 8; px++)
        {
            for (int pz = -4; pz < 4; pz++)
            {
                var geo = Build(source, new FarPatchKey(level, px, pz), plan, plan);
                grown += geo.VertexCount - geo.TreeVertexStart;
            }
        }

        Assert.True(grown > 0, "no tree on the whole field");

        // The same land under another seed is colder than the tree line everywhere: no tree there, near or far.
        var cold = Source("boreal", New);
        var key = new FarPatchKey(level, 0, 0);
        var bare = Build(cold, key, plan, plan);
        Assert.Equal(bare.VertexCount, bare.TreeVertexStart);
    }

    [Theory]
    [InlineData(0, 2, 1, Old)]
    [InlineData(0, 2, 1, New)]
    [InlineData(1, 0, 0, New)]
    public void APatch_GrowsTheSameTrees_WhoeverAsksAndWhenever(int level, int patchX, int patchZ, int generation)
    {
        var plan = Plan("meadowlands", inWoods: true);
        var key = new FarPatchKey(level, patchX, patchZ);
        var alone = Build(Source("meadowlands", generation), key, plan, plan);
        var busy = Source("meadowlands", generation);
        for (int px = 4; px >= 0; px--)
        {
            Build(busy, new FarPatchKey(level, px, patchZ), plan, plan);
        }

        var again = Build(busy, key, plan, plan);
        Assert.True(alone.VertexCount > alone.TreeVertexStart, "the patch has trees");
        Assert.Equal(alone.TreeVertexStart, again.TreeVertexStart);
        Assert.Equal(alone.Positions, again.Positions);
        Assert.Equal(alone.Colors, again.Colors);
        Assert.Equal(alone.Indices, again.Indices);
    }

    /// <summary>However dense a wood is, its patch never gets more trees than the even scatter of a wooded world had.</summary>
    [Fact]
    public void AWood_NeverCostsMoreTrianglesThanTheEvenScatter()
    {
        var source = Source("meadowlands", New); // no sand, which the even scatter leaves bare
        FarTreePlan woods = Plan("meadowlands", inWoods: true, density: 1.0), even = Plan("meadowlands", inWoods: false, density: 1.0);
        int trees = 0;
        for (int px = 0; px < 8; px++)
        {
            var key = new FarPatchKey(0, px, 0);
            int now = Build(source, key, woods, woods).Indices.Length;
            Assert.True(now <= Build(source, key, even, even).Indices.Length, $"patch {key}");
            trees += TreesOf(key, Build(source, key, woods, woods)).Count;
        }

        Assert.True(trees > 0);
    }

    /// <summary>Low, Potato and the browser draw no far trees and hand no plan over: the generator is not asked for its woods. Nor
    /// is it for the even scatter, which looks as it did before the woods were sampled.</summary>
    [Fact]
    public void WithoutFarWoods_NothingIsLookedUp()
    {
        var source = Source("savanna", New);
        var key = new FarPatchKey(0, 2, 1);
        var even = Plan("savanna", inWoods: false);
        var bare = Build(source, key, null, null);
        var before = Build(source, key, null, even);
        var switchedOff = Build(source, key, even, even);
        Assert.Equal(0, source.TreeFactorsAsked);
        Assert.Equal(bare.VertexCount, bare.TreeVertexStart);
        Assert.Equal(before.Positions, switchedOff.Positions);
        Assert.Equal(before.Colors, switchedOff.Colors);

        var woods = Plan("savanna", inWoods: true);
        Build(source, key, woods, woods);
        Assert.InRange(source.TreeFactorsAsked, 1, (int)(16 * 16 * 0.7)); // only the cells whose roll can win a tree
    }

    /// <summary>The view walks past the seam of the world in unwrapped coordinates; the woods there are the ones on the other side.</summary>
    [Fact]
    public void TheWoods_GoOnPastTheSeam()
    {
        foreach (int generation in new[] { Old, New })
        {
            var source = Source("savanna", generation);
            for (int i = 0; i < 200; i++)
            {
                int x = i * 29, z = (i * 13) - 1300;
                double factor = source.TreeFactor(x, z, woodsOnly: false);
                Assert.Equal(factor, source.TreeFactor(x + Circumference, z, woodsOnly: false));
                Assert.Equal(factor, source.TreeFactor(x, z + source.LatitudePeriod, woodsOnly: false));
            }
        }
    }

    /// <summary>The view needs Unity and cannot load here: who gets the plan, and what the look switch does.</summary>
    [Fact]
    public void TheView_HandsItsPlanToTheSampler_AndFollowsTheSwitch()
    {
        string Script(string file) => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));
        string view = Script("FarTerrainView.cs");
        Assert.Contains("return new FarPatchBuilder(key, ActiveRange, source, _epoch, _trees);", view);
        Assert.Contains("if (planet == null || !_rich || _info is { NoPlants: true })", view); // no plan on Low, Potato and in the browser, nor for a world made without plants
        Assert.Contains("inWoods: !mushrooms && !_evenTrees", view);
        Assert.Contains("_evenTrees != LookProbe.FarGrovesOff", view); // a switch in play builds the patches anew
        Assert.Contains("case \"fargroves\": FarGrovesOff = true; return true;", Script("LookProbe.cs"));
    }
}
