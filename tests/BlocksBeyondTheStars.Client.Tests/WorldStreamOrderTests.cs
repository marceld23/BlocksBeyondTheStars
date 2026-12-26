// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4670: the limits of <see cref="WorldStreamOrder"/> — size, age, two journeys at once. The journeys
/// themselves are played through the real client in <see cref="ProtocolV5ClientOrderingTests"/>.</summary>
[Trait("Suite", "ClientCore")]
public sealed class WorldStreamOrderTests
{
    private static WorldStreamOrder In(int worldId)
    {
        var order = new WorldStreamOrder();
        order.Announce(worldId);
        return order;
    }

    private static void Wait(WorldStreamOrder order, double seconds)
    {
        for (double t = 0; t < seconds; t += WorldStreamOrder.LongestStepSeconds)
        {
            order.Advance(WorldStreamOrder.LongestStepSeconds);
        }
    }

    [Fact]
    public void TheParkedPieces_AreBounded_OldestOutFirst()
    {
        var order = In(2);
        for (int i = 0; i < WorldStreamOrder.MaxParked + 3; i++)
        {
            Assert.False(order.Accept(1, i));
        }

        Assert.Equal(WorldStreamOrder.MaxParked, order.ParkedCount);
        var early = order.Announce(1);
        Assert.Equal(Enumerable.Range(3, WorldStreamOrder.MaxParked), early.Cast<int>());
    }

    /// <summary>A world that sent nothing cannot prove what is a leftover — then its age does.</summary>
    [Fact]
    public void AnOldLeftover_IsNotHandedOnAfterALongStay()
    {
        var order = In(1);
        order.Announce(2);
        order.Accept(1, "old");
        Wait(order, WorldStreamOrder.LeftoverSeconds + 1);
        order.Accept(1, "early");

        Assert.Equal(new object[] { "early" }, order.Announce(1));
    }

    /// <summary>The piece and the announcement it overtook may lie on both sides of one long hitch (building a world).</summary>
    [Fact]
    public void AFrozenGame_AgesNothing()
    {
        var order = In(2);
        order.Accept(1, "early");
        order.Advance(600);

        Assert.Equal(new object[] { "early" }, order.Announce(1));
    }

    [Fact]
    public void TwoJourneysAhead_EachWorldGetsItsOwnPieces()
    {
        var order = In(1);
        Assert.True(order.Accept(1, "here"));
        order.Accept(2, "b");
        order.Accept(1, "back again");

        Assert.Equal(new object[] { "b" }, order.Announce(2));
        Assert.Equal(1, order.ParkedCount);
        Assert.Equal(new object[] { "back again" }, order.Announce(1));
    }

    [Fact]
    public void OnlyTheLastSeconds_AreHandedOnAgain_WhenTheSameWorldIsAnnouncedTwice()
    {
        var order = In(1);
        order.Accept(1, "long ago");
        Wait(order, WorldStreamOrder.RecentSeconds + 1);
        order.Accept(1, "just now");

        Assert.Equal(new object[] { "just now" }, order.Announce(1));
        Assert.Empty(order.Announce(2)); // another world: nothing of it
    }

    [Fact]
    public void AfterAReset_NothingIsLeft()
    {
        var order = In(1);
        order.Accept(1, "current");
        order.Accept(2, "parked");
        order.Reset();

        Assert.Equal(0, order.CurrentWorldId);
        Assert.Empty(order.Announce(1));
        Assert.Empty(order.Announce(2));
    }
}
