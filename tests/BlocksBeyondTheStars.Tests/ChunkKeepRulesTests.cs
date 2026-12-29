// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The one rule for keeping chunks (#4791), used by the server's sent list, the server's memory and the client.</summary>
public sealed class ChunkKeepRulesTests
{
    private const int Circumference = 6000;

    private static ChunkCoord Random(Random random)
        => WorldConstants.CanonicalChunk(new ChunkCoord(random.Next(-400, 400), random.Next(-8, 20), random.Next(-400, 400)), Circumference);

    /// <summary>Near the viewer more often than not, so both answers come up; both seams are crossed all the time.</summary>
    private static ChunkCoord Near(Random random, ChunkCoord viewer)
        => WorldConstants.CanonicalChunk(new ChunkCoord(viewer.X + random.Next(-24, 25), viewer.Y + random.Next(-24, 25), viewer.Z + random.Next(-24, 25)), Circumference);

    [Fact]
    public void OnFoot_SameAnswerAsBefore()
    {
        var random = new Random(4791);
        int kept = 0;
        for (int i = 0; i < 20000; i++)
        {
            int view = random.Next(1, 17);
            var viewer = Random(random);
            var chunk = Near(random, viewer);
            int radius = Math.Min(view + 4, 20);
            bool before = WorldConstants.WrappedChunkDistanceSquared(chunk, viewer, Circumference) <= radius * radius;
            Assert.Equal(before, ChunkKeepRules.Keeps(chunk, new ChunkViewer(viewer, view), Circumference));
            Assert.Equal(before, ChunkKeepRules.KeepsInMemory(chunk, new ChunkViewer(viewer, view), Circumference));
            kept += before ? 1 : 0;
        }

        Assert.InRange(kept, 1000, 19000);
    }

    [Fact]
    public void InTheAir_HeightDoesNotCount_AndAWalkersChunksAllStay()
    {
        var random = new Random(4792);
        for (int i = 0; i < 20000; i++)
        {
            int view = random.Next(1, 17);
            var at = Random(random);
            var chunk = Near(random, at);
            var walker = new ChunkViewer(at, view);
            var flyer = new ChunkViewer(at, view, flying: true);
            bool kept = ChunkKeepRules.Keeps(chunk, flyer, Circumference);
            Assert.Equal(ChunkKeepRules.Keeps(new ChunkCoord(chunk.X, at.Y, chunk.Z), walker, Circumference), kept);
            Assert.True(kept || !ChunkKeepRules.Keeps(chunk, walker, Circumference), "a lift-off must not drop anything");
        }
    }

    [Fact]
    public void TheLandingTarget_IsKept_AtEveryHeight_AcrossTheSeam()
    {
        var flyer = new ChunkViewer(new ChunkCoord(100, 10, 0), 3, flying: true, target: new ChunkCoord(0, 0, 40));
        int around = WorldConstants.ChunksAroundOf(Circumference);
        Assert.True(ChunkKeepRules.Keeps(new ChunkCoord(around - 5, -3, 40), flyer, Circumference));
        Assert.True(ChunkKeepRules.Keeps(new ChunkCoord(3, 12, 44), flyer, Circumference));
        Assert.False(ChunkKeepRules.Keeps(new ChunkCoord(around - 6, 0, 40), flyer, Circumference));
        Assert.False(ChunkKeepRules.Keeps(new ChunkCoord(0, 0, 40), new ChunkViewer(flyer.Chunk, 3, flying: true), Circumference));
    }

    [Fact]
    public void EveryStreamedColumn_IsKept()
    {
        for (int view = 2; view <= 16; view++)
        {
            var flyer = new ChunkViewer(new ChunkCoord(0, 12, 0), view, flying: true);
            for (int dx = -view - 1; dx <= view + 1; dx++)
            {
                for (int dz = -view - 1; dz <= view + 1; dz++)
                {
                    if (SvGameServer.IsColumnInStreamDisc(dx, dz, view + 1))
                    {
                        var chunk = WorldConstants.CanonicalChunk(new ChunkCoord(dx, 0, dz), Circumference);
                        Assert.True(ChunkKeepRules.Keeps(chunk, flyer, Circumference), $"view {view}: column ({dx}, {dz}) would be sent again and again");
                    }
                }
            }
        }
    }

    [Fact]
    public void AHostsWiderView_StaysInMemory()
    {
        var viewer = new ChunkViewer(new ChunkCoord(0, 0, 0), 24);
        Assert.True(ChunkKeepRules.KeepsInMemory(new ChunkCoord(28, 0, 0), viewer, Circumference));
        Assert.False(ChunkKeepRules.Keeps(new ChunkCoord(28, 0, 0), viewer, Circumference));
    }
}
