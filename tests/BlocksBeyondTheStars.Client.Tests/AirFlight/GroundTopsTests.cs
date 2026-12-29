// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The top of a square of ground (#4794) from blocks, trees, parked ships and far tiles.</summary>
public sealed class GroundTopsTests
{
    private const int World = 6000;

    private static ClientWorld Loaded(ChunkCoord at, params (int X, int Y, int Z)[] blocks)
    {
        var world = new ClientWorld();
        world.SetCircumference(World);
        var raw = new ushort[WorldConstants.BlocksPerChunk];
        foreach (var (x, y, z) in blocks)
        {
            raw[WorldConstants.LocalIndex(x, y, z)] = 7;
        }

        world.StoreChunk(at, raw);
        return world;
    }

    [Theory]
    [InlineData(4, 4, true)]
    [InlineData(12, 4, false)]
    [InlineData(4, 12, false)]
    public void ALoadedBlock_CountsForItsOwnSquare(int x, int z, bool found)
    {
        var world = Loaded(new ChunkCoord(0, 3, 0), (7, 5, 7), (0, 2, 0));
        Assert.Equal(found, GroundTops.TryLoaded(world, x, z, 200, 0, out float top));
        Assert.Equal(found ? 3 * 16 + 5 + 1 : 0, top);
    }

    [Fact]
    public void TheHighestLoadedChunk_Wins_AndNothingIsReadAboveOrBelowTheRange()
    {
        var world = Loaded(new ChunkCoord(0, 3, 0), (1, 5, 1));
        var raw = new ushort[WorldConstants.BlocksPerChunk];
        raw[WorldConstants.LocalIndex(3, 0, 3)] = 7;
        world.StoreChunk(new ChunkCoord(0, 9, 0), raw);

        Assert.True(GroundTops.TryLoaded(world, 4, 4, 200, 0, out float top));
        Assert.Equal(145f, top);
        Assert.True(GroundTops.TryLoaded(world, 4, 4, 100, 0, out top));
        Assert.Equal(54f, top);
        Assert.False(GroundTops.TryLoaded(world, 4, 4, 100, 64, out _));
    }

    [Fact]
    public void ChunksAtBothSeams_AreRead()
    {
        int half = WorldConstants.LatitudePeriodFor(World) / 2;
        var world = Loaded(new ChunkCoord((World / 16) - 1, 0, -half / 16), (15, 9, 0));
        Assert.True(GroundTops.TryLoaded(world, World - 4, -half + 4, 50, 0, out float top));
        Assert.Equal(10f, top);
        Assert.True(GroundTops.TryLoaded(world, -4, half + 4, 50, 0, out _)); // the same square, a lap away
    }

    [Fact]
    public void AGreatTree_CountsAsFarAsItsCrownReaches()
    {
        var trees = new List<LoneGreatTree> { new LoneGreatTree(100, 100, 40, GreatTreeForm.Broadleaf, new GreatTreeSize(45, 3, 20, 10)) };
        Assert.InRange(GroundTops.Trees(trees, 116, 100), 95f, 100f);
        Assert.Equal(float.NegativeInfinity, GroundTops.Trees(trees, 140, 100));
        Assert.Equal(float.NegativeInfinity, GroundTops.Trees(new List<LoneGreatTree>(), 100, 100));
    }

    [Fact]
    public void AParkedShip_CoversItsBox_AcrossTheSeam()
    {
        Assert.True(GroundTops.Covers(-6, 10, 12, 20, 4, 12, World));
        Assert.True(GroundTops.Covers(-6, 10, 12, 20, World - 4, 28, World));
        Assert.False(GroundTops.Covers(-6, 10, 12, 20, 12, 12, World));
        Assert.False(GroundTops.Covers(-6, 10, 12, 20, 4, 36, World));
    }

    [Fact]
    public void AFarTile_IsAnswered_AlsoWhenNothingIsBuiltThere()
    {
        var overlay = new FarTerrainOverlay();
        overlay.Reset(World, 1024);
        Assert.False(overlay.Answered(10, 10));
        overlay.NextRequest(10f, 10f, 1024, 48, 1.0);
        Assert.False(overlay.Answered(10, 10)); // asked for, on its way
        overlay.Apply(new FarTerrainTile { TileX = 0, TileZ = 0, Version = 1 });
        Assert.True(overlay.Answered(10, 10));
        Assert.True(overlay.Answered(World + 10, 10));
        Assert.False(overlay.Answered(70, 10));
    }
}
