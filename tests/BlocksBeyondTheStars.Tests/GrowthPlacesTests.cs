// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The growth forms with places of their own (generation 62): the ledge vines before walls (<c>WorldGenerator.LedgeVineGen62</c>),
/// the corals at the sea, on its floor and beside lava (<c>CoralGen62</c>) and the blossom vines under crowns
/// (<c>BlossomVineGen62</c>). What a hectare gives and that no chunk depends on its neighbours: <see cref="GrowthWorldTests"/>.
/// </summary>
public sealed class GrowthPlacesTests
{
    private const int Size = WorldConstants.ChunkSize;

    private static readonly Vector3i Up = new(0, 1, 0);
    private static readonly Vector3i[] Sides = { new(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1) };

    private readonly GameContent _content = TestContent.Shared;
    private readonly ITestOutputHelper _output;

    public GrowthPlacesTests(ITestOutputHelper output) => _output = output;

    /// <summary>One world, looked at in a few squares of chunks that lie far apart.</summary>
    private sealed class Place
    {
        public required WorldGenerator Gen;
        public required WorldProbe Probe;
        public required PlanetType Planet;
        public readonly List<Vector3i> Found = new();
    }

    private Place Look(string planetKey, string form, int squares, int chunks, int above, System.Action<WorldGenerator>? prepare = null)
    {
        var planet = _content.GetPlanet(planetKey)!;
        var gen = new WorldGenerator(7919, _content);
        gen.SetTerrainGeneration(WorldDescription.GrowthFormsGeneration);
        prepare?.Invoke(gen);
        var place = new Place { Gen = gen, Probe = new WorldProbe(gen, planet), Planet = planet };
        var id = _content.GetBlock(form)!.NumericId;
        for (int n = 0; n < squares * chunks * chunks; n++)
        {
            int square = n / (chunks * chunks), i = n % (chunks * chunks);
            int x0 = ((-150 + (square * 61)) + (i % chunks)) * Size, z0 = ((-70 + (square * 23)) + (i / chunks)) * Size;
            var grounds = Enumerable.Range(0, Size * Size).Select(c => gen.SurfaceHeight(planet, x0 + (c / Size), z0 + (c % Size))).ToArray();
            for (int c = 0; c < grounds.Length; c++)
            {
                for (int y = grounds.Min() - 1; y <= grounds.Max() + above; y++)
                {
                    var cell = new Vector3i(x0 + (c / Size), y, z0 + (c % Size));
                    if (place.Probe.At(cell.X, cell.Y, cell.Z) == id)
                    {
                        place.Found.Add(cell);
                    }
                }
            }
        }

        _output.WriteLine($"{planetKey}: {place.Found.Count} {form} in {squares * chunks * chunks} chunk columns");
        return place;
    }

    private BlockDefinition? Block(Place w, Vector3i c) => _content.BlockById(w.Probe.At(c.X, c.Y, c.Z));

    private bool Holds(Place w, Vector3i c) => PropShapes.HoldsLight(Block(w, c));

    [Theory]
    [InlineData("jungle", 20)]
    [InlineData("karst", 200)]
    [InlineData("skylands", 60)]
    public void ALedgeVine_HoldsOnToTheBlockBesideIt_AndEndsAboveTheGround(string planetKey, int atLeast)
    {
        var props = new HashSet<Vector3i>();
        var w = Look(planetKey, GrowthForms.LedgeVineKey, 5, 8, 24, gen => gen.PropCellWrittenForTest = (_, _, _, cell) => props.Add(cell));
        var vines = w.Found.ToHashSet();
        Assert.True(vines.Count >= atLeast, $"{planetKey}: only {vines.Count} cells of ledge vine");
        foreach (var c in vines)
        {
            Assert.True(Sides.Any(s => Holds(w, c + s)), $"{c}: nothing beside it holds it");
            if (vines.Contains(c - Up) || props.Contains(c - Up))
            {
                continue; // a boulder may reach up to it, whatever stone it is of
            }

            // A tree may reach up to it, the ground and the water never do.
            string below = Block(w, c - Up)?.Key ?? "air";
            Assert.False(FloraCatalog.Find(GrowthForms.LedgeVineKey)!.Hosts.Contains(below) || below is "water" or "lava", $"{c}: ends on {below}");
            int length = 1;
            while (vines.Contains(c + new Vector3i(0, length, 0)))
            {
                length++;
            }

            Assert.InRange(length, 1, 4);
        }
    }

    /// <summary>A curtain is at most eight columns wide, and it ends where its hash says — not where a chunk ends.</summary>
    [Theory]
    [InlineData("karst")]
    [InlineData("skylands")]
    public void ACurtain_IsUpToEightWide_AndNoChunksEdgeCutsIt(string planetKey)
    {
        var w = Look(planetKey, GrowthForms.LedgeVineKey, 5, 8, 24);
        // The strands before a wall that faces east or west; a corner may belong to the curtain round it.
        var columns = w.Found.Where(c => (Holds(w, c + Sides[0]) || Holds(w, c + Sides[1])) && !Holds(w, c + Sides[2]) && !Holds(w, c + Sides[3]))
            .Select(c => (c.X, c.Z)).ToHashSet();
        var runs = columns.Where(c => !columns.Contains((c.X, c.Z - 1))).Select(c =>
        {
            int width = 1;
            while (columns.Contains((c.X, c.Z + width)))
            {
                width++;
            }

            return (From: c.Z, Width: width);
        }).ToList();
        int atEdge = runs.Count(r => (r.From & (Size - 1)) == 0) + runs.Count(r => ((r.From + r.Width) & (Size - 1)) == 0);
        _output.WriteLine($"{runs.Count} runs, mean width {runs.Average(r => r.Width):0.0}, {atEdge} ends at a chunk's edge");
        Assert.All(runs, r => Assert.InRange(r.Width, 1, 8));
        Assert.True(runs.Count >= 20, $"only {runs.Count} runs");
        Assert.Contains(runs, r => r.Width >= 4);
        Assert.True(atEdge <= 2 * runs.Count * 0.2, $"{atEdge} of {2 * runs.Count} ends lie at a chunk's edge"); // one in 16 by chance
    }

    /// <summary>The same squares as in <see cref="ACoral_StandsAtTheEdgeOfTheSea_OrOnItsFloor"/>, in a world made with the option for
    /// plant life off.</summary>
    [Fact]
    public void AWorldMadeWithoutPlants_HasNoCoral()
        => Assert.Empty(Look("archipelago", GrowthForms.FingerCoralKey, 5, 8, 2, gen => gen.SetWorldOptionFactors(floraFactor: 0.0, oreFactor: 1.0)).Found);

    [Theory]
    [InlineData("archipelago")]
    [InlineData("jungle")]
    public void ACoral_StandsAtTheEdgeOfTheSea_OrOnItsFloor(string planetKey)
    {
        var w = Look(planetKey, GrowthForms.FingerCoralKey, 5, 8, 2);
        int sea = w.Gen.SeaLevel(w.Planet), reef = 0, shore = 0;
        var hosts = FloraCatalog.Find(GrowthForms.FingerCoralKey)!.Hosts;
        foreach (var c in w.Found)
        {
            Assert.Contains(Block(w, c - Up)!.Key, hosts);
            if (Block(w, c + Up)?.Key == "water")
            {
                reef++;
                Assert.True(c.Y < sea, $"{c}: the water over it is less than two deep");
                continue;
            }

            shore++;
            Assert.InRange(c.Y - sea, -1, 3);
            Assert.True(Near(w, c, sea, "water"), $"{c}: no sea within four blocks");
        }

        _output.WriteLine($"{reef} on the sea floor, {shore} at the shore");
        Assert.True(reef >= 5 && shore >= 5, $"{reef} on the sea floor, {shore} at the shore");
    }

    [Theory]
    [InlineData("lava")]
    [InlineData("ashen_ocean")]
    public void OnVolcanoRock_ACoral_StandsBesideLava(string planetKey)
    {
        var w = Look(planetKey, GrowthForms.FingerCoralKey, 5, 8, 2);
        Assert.True(w.Found.Count >= 5, $"only {w.Found.Count} corals");
        Assert.All(w.Found, c => Assert.True(Enumerable.Range(-3, 6).Any(dy => Near(w, c, c.Y + dy, "lava")), $"{c}: no lava near"));
    }

    private bool Near(Place w, Vector3i c, int y, string key)
        => Enumerable.Range(0, 81).Any(i => Block(w, new Vector3i(c.X - 4 + (i % 9), y, c.Z - 4 + (i / 9)))?.Key == key);

    [Theory]
    [InlineData("jungle")]
    [InlineData("savanna")]
    public void ABlossomVine_HangsUnderACrown_AndOnlySomeTreesBearThem(string planetKey)
    {
        var trees = new HashSet<(int X, int Z)>();
        var w = Look(planetKey, GrowthForms.BlossomVineKey, 5, 8, 26, gen => gen.TreeStampedForTest = (kind, x, z) =>
        {
            if (kind is TreeKind.Blossom or TreeKind.Willow or TreeKind.Jungle or TreeKind.Umbrella)
            {
                trees.Add((x, z));
            }
        });
        var hosts = FloraCatalog.Find(GrowthForms.BlossomVineKey)!.Hosts;
        foreach (var c in w.Found)
        {
            string over = Block(w, c + Up)?.Key ?? "air"; // a fruit that a neighbour's crown hung there bears no strand
            Assert.True(hosts.Contains(over), $"{c}: hangs from {over}");
            Assert.True(c.Y >= w.Gen.SurfaceHeight(w.Planet, c.X, c.Z) + 3, $"{c}: too close to the ground");
        }

        double each = w.Found.Count / (double)System.Math.Max(1, trees.Count);
        _output.WriteLine($"{w.Found.Count} strands, {trees.Count} trees of the four kinds: {each:0.00} a tree");
        Assert.True(trees.Count >= 40, $"only {trees.Count} trees");
        Assert.InRange(each, 0.2, 1.75); // a quarter of the trees (two in five in a jungle) with 3 to 7 strands, less what a neighbour's crown takes: 0.26 in the jungle, 1.1 on a savanna
    }
}
