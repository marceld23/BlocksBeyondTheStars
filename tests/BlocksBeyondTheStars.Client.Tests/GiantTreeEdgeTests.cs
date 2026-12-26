// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// A giant tree at the edge of the drawn chunks: the trunk's chunk lies just outside the draw distance, a ball of its crown
/// just inside. The ball hung in the air alone; now the tree is drawn to its end, or the ball is left out.
/// </summary>
public sealed class GiantTreeEdgeTests
{
    private const ushort Ground = 1, Log = 2, Leaves = 3, Vine = 4;
    private const int Around = 6400;
    private const float Draw = 256f;

    private readonly Dictionary<ChunkCoord, ChunkData> _chunks = new();
    private readonly GiantTreeEdge _edge = new(Log, Leaves);

    [Fact]
    public void ACrownBall_WhoseTrunkNeverCameIn_IsNotDrawn()
    {
        PlantBall();
        Assert.True(Look(-240f));

        Assert.Equal(new ChunkCoord(0, 2, 0), Assert.Single(_edge.Loose));
        Assert.Empty(_edge.Kept);
    }

    [Fact]
    public void ALoadedTrunk_BeyondTheDrawDistance_IsDrawnWithItsCrown()
    {
        PlantBall();
        PlantTrunk();
        Put(24, 40, 72, Leaves); // another tree out there, which nothing drawn touches
        Assert.True(Look(-240f));

        Assert.Empty(_edge.Loose);
        Assert.Equal(3, _edge.Kept.Count);
        for (int y = 0; y < 3; y++)
        {
            Assert.Contains(new ChunkCoord(1, y, 0), _edge.Kept);
        }
    }

    [Fact]
    public void ABranchThatLeadsToNoTrunk_IsNotDrawnBeyondTheEdge()
    {
        PlantBall();
        for (int x = 16; x < 32; x++)
        {
            Put(x, 40, 8, Log); // on through the next chunk, and the one after that never came in
        }

        Assert.True(Look(-240f));
        Assert.Empty(_edge.Kept);
        Assert.Equal(new ChunkCoord(0, 2, 0), Assert.Single(_edge.Loose));
    }

    [Fact]
    public void WhenTheTrunkComesIn_TheBallIsDrawnAgain()
    {
        PlantBall();
        Assert.True(Look(-240f));
        Assert.Single(_edge.Loose);

        PlantTrunk();
        Assert.True(Look(-220f)); // near enough for both
        Assert.Empty(_edge.Loose);
        Assert.Empty(_edge.Kept);
    }

    [Fact]
    public void ATree_IsFollowedAcrossTheSeamOfTheWorld()
    {
        int last = (Around / WorldConstants.ChunkSize) - 1;
        PlantBall(last * WorldConstants.ChunkSize);
        PlantTrunk(0);
        Assert.True(_edge.Evaluate(_chunks, c => c.X == last ? 250f * 250f : 260f * 260f, Draw, Around, int.MaxValue));

        Assert.Empty(_edge.Loose);
        Assert.Contains(new ChunkCoord(0, 0, 0), _edge.Kept);
    }

    [Fact]
    public void WhatStandsNearThePlayer_IsAlwaysDrawn()
    {
        PlantBall();
        Assert.True(Look(-50f, draw: 64f));
        Assert.Empty(_edge.Loose);
    }

    [Fact]
    public void AChunkThatHoldsMoreThanTheTree_IsNeverHidden()
    {
        PlantBall();
        Put(2, 34, 2, Vine);
        Assert.True(Look(-240f));
        Assert.Empty(_edge.Loose);
    }

    [Fact]
    public void ACrownThatEndsInTheOpen_WasBuiltThatWay()
    {
        PlantBall(branch: false);
        Assert.True(Look(-240f));
        Assert.Empty(_edge.Loose);
    }

    [Fact]
    public void AFreshWorld_IsReadInPortions_AndNothingChangesUntilItIsRead()
    {
        PlantBall();
        PlantTrunk();
        Assert.Equal(5, _chunks.Count);
        Assert.False(Look(-240f, reads: 2));
        Assert.Empty(_edge.Kept);
        Assert.False(Look(-240f, reads: 2));
        Assert.True(Look(-240f, reads: 2));
        Assert.Equal(3, _edge.Kept.Count);
        Assert.True(Look(-240f, reads: 0)); // nothing new to read

        Put(24, 5, 8, 0); // the trunk is cut through at its foot: the changed chunk is read again
        Assert.False(Look(-240f, reads: 0));
        Assert.True(Look(-240f, reads: 1));
    }

    [Fact]
    public void TheClient_AppliesIt_OnADesktopFromMediumUp()
    {
        string view = Script("GiantTreeEdgeView.cs");
        Assert.Contains("HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium", view, StringComparison.Ordinal);
        Assert.Contains("Game.ChunkDrawDistanceNow", view, StringComparison.Ordinal); // the distance the chunk pass culls by
        Assert.Contains("AddComponent<GiantTreeEdgeView>().Game = Game;", Script("FarTerrainView.cs"), StringComparison.Ordinal);

        string chunk = Script("GameBootstrap.GiantTreeEdge.cs");
        Assert.Contains("view.AtEdge = shown;", chunk, StringComparison.Ordinal);
        Assert.Contains("view.DistanceVisible = view.AtEdge ?? distSq <= cullSq;", Script("GameBootstrap.ChunkStreaming.cs"), StringComparison.Ordinal); // or every chunk pass undid it
        Assert.Contains("ApplyRendererState(", chunk, StringComparison.Ordinal);
    }

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    /// <summary>Evaluates for a player at (x, 40, 8), so the ball's chunk is 8 − x blocks away and the trunk's 24 − x.</summary>
    private bool Look(float x, float draw = Draw, int reads = int.MaxValue)
        => _edge.Evaluate(_chunks, c =>
        {
            float dx = (c.X * 16f) + 8f - x, dy = (c.Y * 16f) + 8f - 40f, dz = c.Z * 16f;
            return (dx * dx) + (dy * dy) + (dz * dz);
        }, draw, Around, reads);

    /// <summary>A ball of leaves in the chunk (0, 2, 0) with its branch to the next chunk, and the ground under it.</summary>
    private void PlantBall(int x0 = 0, bool branch = true)
    {
        Put(x0 + 8, 0, 8, Ground);
        for (int x = 4; x <= 11; x++)
            for (int y = 36; y <= 43; y++)
                for (int z = 4; z <= 11; z++)
                {
                    Put(x0 + x, y, z, Leaves);
                }

        for (int x = 8; branch && x < 16; x++)
        {
            Put(x0 + x, 40, 8, Log);
        }
    }

    /// <summary>The trunk eight blocks into the next chunk, from the ground up to the branch, and the rest of the branch.</summary>
    private void PlantTrunk(int x0 = 16)
    {
        Put(x0 + 8, 3, 8, Ground);
        for (int y = 4; y <= 40; y++)
        {
            Put(x0 + 8, y, 8, Log);
        }

        for (int x = 0; x < 8; x++)
        {
            Put(x0 + x, 40, 8, Log);
        }
    }

    private void Put(int x, int y, int z, ushort block)
    {
        var at = WorldConstants.WorldToChunk(new Vector3i(x, y, z));
        if (!_chunks.TryGetValue(at, out var chunk))
        {
            _chunks[at] = chunk = new ChunkData(at);
        }

        chunk.Set(x & 15, y & 15, z & 15, new BlockId(block));
    }
}
