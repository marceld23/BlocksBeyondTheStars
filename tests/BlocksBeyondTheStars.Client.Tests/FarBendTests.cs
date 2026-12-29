// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.FarTerrain;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4792: how the land far away sinks behind the horizon, and when a near chunk hides it.</summary>
[Trait("Suite", "ClientCore")]
public sealed class FarBendTests
{
    [Fact]
    public void NearChunk_InTheAir_NeedsTheGround()
    {
        const int surface = 70;
        Assert.True(FarBend.NearChunkCovers(true, 64, surface));   // the chunk that holds the surface
        Assert.True(FarBend.NearChunkCovers(true, 80, surface));   // and one above it
        Assert.False(FarBend.NearChunkCovers(true, 176, surface)); // beside a high ship there is only air
        Assert.True(FarBend.NearChunkCovers(false, 176, surface)); // on foot every loaded chunk counts
    }

    [Fact]
    public void OnFoot_NothingBends()
    {
        var flat = FarBend.For(height: 2f, drawEdge: 256f, readyRadius: 1024f, strength: FarBend.Strength(2f));
        Assert.Equal((0f, 0f, 0f), (flat.Curve, flat.DipSine, flat.DipSlope));
        Assert.Equal(1024f, flat.Horizon);
        Assert.Equal(0f, FarBend.Drop(flat, 1000f));
    }
}
