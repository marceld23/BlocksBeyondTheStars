// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4582: the column memos of a generator and all its siblings share one memory budget — and a small budget never
/// changes a block.</summary>
public sealed class ColumnMemoBudgetTests
{
    private const long Megabyte = 1L << 20;

    /// <summary>The smallest tables of one generator's five memos, which it gets whatever the budget says.</summary>
    private const long Floor = 2 * Megabyte;

    private static readonly GameContent Content = TestContent.Shared;

    private static WorldGenerator Family(long budget)
    {
        var template = new WorldGenerator(424242, Content);
        template.SetTerrainGeneration(WorldDescription.CurrentTerrainGeneration);
        template.SetColumnMemoBudget(budget);
        return template;
    }

    private static WorldGenerator Sibling(WorldGenerator template, string body)
    {
        var sibling = template.CreateSibling();
        sibling.SetWorldMode(5472, cratered: false, landingPads: null, locationId: body);
        return sibling;
    }

    [Fact]
    public void SeveralGeneratorsAtWork_StayWithinTheSharedBudget()
    {
        const long budget = 8 * Megabyte; // small, so its limits are met after a few columns
        const int workers = 5;
        var planet = Content.GetPlanet("varied")!;
        var template = Family(budget);
        var crew = Enumerable.Range(0, workers).Select(i => Sibling(template, "memo-test:" + i)).ToList();
        var starved = Sibling(Family(0), "memo-test:0");
        starved.SurfaceHeight(planet, 0, 0);
        starved.Generate(planet, new ChunkCoord(0, 4, 0));
        long smallest = starved.ColumnMemoUse.Own; // what a generator holds that was never allowed to grow

        // Not awaited: an awaiting test queues for a free test slot again and counts that wait as its own time (#1362).
        Parallel.ForEach(crew, gen =>
        {
            for (int x = 0; x < 320; x++)
            {
                for (int z = 0; z < 100; z++)
                {
                    gen.SurfaceHeight(planet, x, z); // 32 000 columns each: more than its share holds
                }
            }

            for (int cx = 0; cx < 4; cx++)
            {
                gen.Generate(planet, new ChunkCoord(cx, 4, 0));
            }
        });

        var (used, limit, _) = template.ColumnMemoUse;
        Assert.Equal(budget, limit);
        Assert.Equal(crew.Sum(g => g.ColumnMemoUse.Own), used); // nothing is counted twice, nothing is forgotten
        Assert.InRange(smallest, 1, Floor);
        Assert.True(used > workers * smallest, $"no memo grew ({used} bytes)");
        Assert.True(used <= budget + (workers * smallest), $"{used} bytes for a budget of {budget}");
        Assert.All(crew, g => Assert.InRange(g.ColumnMemoUse.Own, smallest, (budget / 4) + smallest));
    }

    [Fact]
    public void AnotherWorld_GivesTheGrownTablesBack()
    {
        var planet = Content.GetPlanet("varied")!;
        var gen = Sibling(Family(64 * Megabyte), "memo-test:first");
        for (int x = 0; x < 400; x++)
        {
            for (int z = 0; z < 100; z++)
            {
                gen.SurfaceHeight(planet, x, z);
            }
        }

        long grown = gen.ColumnMemoUse.Own;
        gen.SetWorldMode(5472, cratered: false, landingPads: null, locationId: "memo-test:second");

        Assert.True(gen.ColumnMemoUse.Own < grown, "the grown tables stayed");
        Assert.True(gen.ColumnMemoUse.Own <= Floor);
        Assert.Equal(gen.ColumnMemoUse.Own, gen.ColumnMemoUse.Used);
    }

    /// <summary>With no budget at all a generator works in its smallest tables and overwrites columns all the time: the ground
    /// and the chunks are those of a generator with plenty.</summary>
    [Fact]
    public void AStarvedGenerator_MakesTheSameWorld()
    {
        foreach (string key in new[] { "varied", "ocean" })
        {
            var planet = Content.GetPlanet(key)!;
            var starved = Sibling(Family(0), "memo-test:same");
            var rich = Sibling(Family(256 * Megabyte), "memo-test:same");
            for (int pass = 0; pass < 2; pass++)
            {
                for (int x = -96; x < 160; x++)
                {
                    for (int z = -40; z < 40; z++)
                    {
                        Assert.Equal(rich.SurfaceHeight(planet, x, z), starved.SurfaceHeight(planet, x, z));
                    }
                }
            }

            for (int cx = 0; cx < 10; cx++)
            {
                var coord = new ChunkCoord(cx - 4, 4, cx % 3);
                Assert.Equal(WorldGenerationGoldenTests.HashChunk(rich.Generate(planet, coord)), WorldGenerationGoldenTests.HashChunk(starved.Generate(planet, coord)));
            }

            Assert.True(starved.ColumnMemoUse.Own <= Floor);
        }
    }

    /// <summary>One generator may be asked about several planet types without a mode change, and about columns beyond what a memo
    /// key can hold: no answer may come from another planet or another column.</summary>
    [Fact]
    public void PlanetsAndFarColumns_NeverAnswerForEachOther()
    {
        var warm = new WorldGenerator(77, Content);
        var planets = new[] { "varied", "rocky", "ocean" }.Select(k => Content.GetPlanet(k)!).ToList();
        var columns = new List<(int X, int Z)> { (0, 0), (5, -7), (-1, -1), (3000, 900), (int.MaxValue - 9, 4), (4, int.MinValue + 9) };
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (var (x, z) in columns)
            {
                foreach (var planet in planets)
                {
                    Assert.Equal(new WorldGenerator(77, Content).SurfaceHeight(planet, x, z), warm.SurfaceHeight(planet, x, z));
                }
            }
        }
    }

    [Theory]
    [InlineData(422 * Megabyte, 422 * Megabyte / 8)] // a hosted world's heap
    [InlineData(100 * Megabyte, 24 * Megabyte)]
    [InlineData(32_000 * Megabyte, 64 * Megabyte)]
    [InlineData(0, 48 * Megabyte)]
    public void TheServersBudget_FollowsTheMemoryItMayUse(long available, long expected)
        => Assert.Equal(expected, TerrainMemory.BytesFor(available));
}
