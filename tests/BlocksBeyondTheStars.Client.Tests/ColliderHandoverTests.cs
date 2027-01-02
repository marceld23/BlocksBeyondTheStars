// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4911: a chunk that is rebuilt while its collision is being baked keeps that bake when the geometry is the same.</summary>
public sealed class ColliderHandoverTests
{
    private sealed class Bake
    {
    }

    /// <summary>Arriving land: the neighbours come in one after the other and each re-builds the chunk. Its floor used to be
    /// started anew every time and was there only after the last of them.</summary>
    [Fact]
    public void ARebuildOfTheSameGeometry_LetsTheRunningBakeGoOn()
    {
        var chunk = new ColliderHandover<Bake>();
        var bake = new Bake();
        Assert.Equal(ColliderRebuild.Build, chunk.Rebuilt(sameGeometry: false, waits: false, carries: false));
        chunk.Started(bake);
        for (int neighbour = 0; neighbour < 5; neighbour++)
        {
            Assert.Equal(ColliderRebuild.OnItsWay, chunk.Rebuilt(sameGeometry: true, waits: false, carries: false));
        }

        Assert.Equal(ColliderBakeUse.Take, chunk.Finished(bake, waits: false, carries: false));
        Assert.Equal(ColliderRebuild.Carried, chunk.Rebuilt(sameGeometry: true, waits: false, carries: true));
    }

    /// <summary>An edit, and a rebuild for another reason before its bake is done: the old collision must not be taken for the
    /// new one, and the bake must not be thrown away.</summary>
    [Fact]
    public void AnEditsBake_SurvivesARebuild_WhileTheOldCollisionIsStillCarried()
    {
        var chunk = new ColliderHandover<Bake>();
        var edited = new Bake();
        chunk.Started(edited);
        Assert.Equal(ColliderRebuild.OnItsWay, chunk.Rebuilt(sameGeometry: true, waits: false, carries: true));
        Assert.Equal(ColliderBakeUse.Take, chunk.Finished(edited, waits: false, carries: true));
    }

    [Fact]
    public void ASupersededBake_ServesOnlyAChunkWithoutAnyCollision()
    {
        var chunk = new ColliderHandover<Bake>();
        var first = new Bake();
        var second = new Bake();
        chunk.Started(first);
        chunk.Started(second);
        Assert.Equal(ColliderBakeUse.TakeForNow, chunk.Finished(first, waits: false, carries: false));
        Assert.Equal(ColliderBakeUse.Take, chunk.Finished(second, waits: false, carries: true));

        chunk.Started(first);
        chunk.Started(second);
        Assert.Equal(ColliderBakeUse.Drop, chunk.Finished(first, waits: false, carries: true));
    }

    /// <summary>The chunk was dug out to nothing, or its new collision waits un-baked beyond the collider range.</summary>
    [Fact]
    public void ABakeNobodyWaitsFor_IsDropped_OrBridgesTheWait()
    {
        var chunk = new ColliderHandover<Bake>();
        var bake = new Bake();
        chunk.Started(bake);
        chunk.Superseded();
        Assert.Equal(ColliderBakeUse.TakeForNow, chunk.Finished(bake, waits: true, carries: false));
        Assert.Equal(ColliderBakeUse.Drop, chunk.Finished(bake, waits: false, carries: false));
        Assert.Equal(ColliderRebuild.OnItsWay, chunk.Rebuilt(sameGeometry: true, waits: true, carries: false));
    }
}
