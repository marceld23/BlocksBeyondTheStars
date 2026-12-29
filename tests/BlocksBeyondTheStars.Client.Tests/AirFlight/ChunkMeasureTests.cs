// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4791: how the client measures which chunks stay, and for how long the wider measure lasts.</summary>
public sealed class ChunkMeasureTests
{
    private const int Circ = 4096;

    [Fact]
    public void OnFoot_IsTheDistanceInSpace()
    {
        var measure = new ChunkMeasure();
        Assert.False(measure.MapOnly(0));
        Assert.Equal(9f + 16f + 144f, measure.KeepDistanceSquared(3f, 4f, 12f, 0));
        Assert.False(measure.TargetKeeps(new ChunkCoord(0, 0, 0), Circ, 0));
    }

    [Fact]
    public void InTheAir_HeightDoesNotCount_AndAWhileAfter()
    {
        var measure = new ChunkMeasure();
        measure.SetFlying(true, 100);
        Assert.Equal(25f, measure.KeepDistanceSquared(3f, 150f, 4f, 100));
        measure.SetFlying(false, 200);
        Assert.False(measure.Flying);
        Assert.Equal(25f, measure.KeepDistanceSquared(3f, 150f, 4f, 214.9));

        // The server says "on foot" again and again: that does not start the time anew.
        measure.SetFlying(false, 210);
        Assert.True(measure.MapOnly(214.9));
        Assert.False(measure.MapOnly(215));
    }

    [Fact]
    public void EveryTargetGivenUp_CountsOnForAWhile()
    {
        var measure = new ChunkMeasure();
        measure.SetFlying(true, 0);
        measure.SetTarget(100, 100, 0);
        measure.SetTarget(1000, 100, 10);
        measure.SetTarget(1000, 100, 12); // the same again changes nothing
        measure.SetTarget(2000, 100, 14);
        Assert.True(At(100, 24.9));
        Assert.False(At(100, 25));
        Assert.True(At(1000, 28.9));
        Assert.False(At(1000, 29));
        Assert.True(At(2000, 1000));

        measure.SetFlying(false, 1000); // nobody on foot lands
        Assert.True(At(2000, 1014.9));
        Assert.False(At(2000, 1015));

        bool At(int x, double now) => measure.TargetKeeps(WorldConstants.WorldToChunk(new Vector3i(x, 0, 100)), Circ, now);
    }

    [Fact]
    public void ATarget_KeepsMoreThanTheServerDoes_AtEveryHeight_AcrossBothSeams()
    {
        var measure = new ChunkMeasure();
        double pole = WorldConstants.LatitudePeriodFor(Circ) / 2.0;
        measure.SetTarget(3, pole - 2, 0);
        var target = WorldConstants.CanonicalChunk(WorldConstants.WorldToChunk(new Vector3i(3, 0, (int)pole - 2)), Circ);
        var viewer = new ChunkViewer(new ChunkCoord(100, 0, 0), 3, flying: true, target);
        int kept = 0;
        for (int dx = -9; dx <= 9; dx++)
        {
            for (int dz = -9; dz <= 9; dz++)
            {
                var chunk = WorldConstants.CanonicalChunk(new ChunkCoord(target.X + dx, 20, target.Z + dz), Circ);
                bool here = measure.TargetKeeps(chunk, Circ, 0);
                Assert.Equal((dx * dx) + (dz * dz) <= 36, here);
                Assert.True(here || !ChunkKeepRules.Keeps(chunk, viewer, Circ));
                kept += here ? 1 : 0;
            }
        }

        Assert.True(kept > 100);
    }

    [Fact]
    public void AnotherWorld_ForgetsAllOfIt()
    {
        var measure = new ChunkMeasure();
        measure.SetFlying(true, 0);
        measure.SetTarget(100, 100, 0);
        measure.SetTarget(500, 100, 1);
        measure.Reset(flying: false);
        Assert.False(measure.MapOnly(1));
        Assert.False(measure.TargetKeeps(new ChunkCoord(6, 0, 6), Circ, 1));
        Assert.False(measure.TargetKeeps(new ChunkCoord(31, 0, 6), Circ, 1));

        measure.Reset(flying: true); // a dive: the new world begins in the air
        Assert.True(measure.MapOnly(1));
    }
}
