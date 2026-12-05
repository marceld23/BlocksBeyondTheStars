// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #3292 on the client: the discount the server pushes (<see cref="TraderDiscountInfo"/>) arrives through the real wire —
/// the trade screen shows it as the flower badge. The prices themselves come discounted in the server's quote
/// (<c>MarketBuyServerTests.TheFlowerDiscount_LowersThePrice_TheFullPriceStaysBeside</c>, previews in
/// <c>MarketScreenTests</c>), so the crafting gate no longer prices anything with it (#4240).
/// </summary>
public sealed class TraderDiscountClientTests
{
    private static readonly GameContent Content = ContentLoader.LoadFromDirectory(ClientTestPaths.DataDir());

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // encoded like on a socket: the new tag must survive MessagePack
    public void TheServersPush_ReachesTheClient_AndAJoinStartsWithoutADiscount(bool passObjects)
    {
        using var h = new ClientServerHarness(Content, passObjects: passObjects);
        TraderDiscountInfo? pushed = null;
        h.Client.TraderDiscountReceived += m => pushed = m;
        h.Join();
        Assert.Equal(0, h.Client.TraderDiscountPercent);

        var me = h.Server.Sessions.Values.Single(s => s.State.PlayerId == h.JoinAccepted!.PlayerId).State;
        me.Equipment.SetSlot((int)EquipSlot.Head, new ItemStack("flower_wreath", 1));
        me.Equipment.SetSlot((int)EquipSlot.Chest, new ItemStack("flower_bracelets", 1));

        Assert.True(h.PumpUntil(() => pushed != null, 40), "the discount must be pushed within the 1 Hz check");
        Assert.Equal(25, h.Client.TraderDiscountPercent);
        Assert.Equal(0.25f, h.Client.TraderDiscount);
        Assert.Equal(string.Empty, h.Client.TraderDiscountFrom);
    }
}
