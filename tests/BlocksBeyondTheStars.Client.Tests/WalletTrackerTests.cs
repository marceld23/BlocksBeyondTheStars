// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4236: which balance the server sends is a wallet change worth announcing (<see cref="WalletTracker"/>) — the first of a
/// session never is (joining must not read "+1250 Cr"), the first after a re-join neither, every later different one is.
/// </summary>
public sealed class WalletTrackerTests
{
    [Fact]
    public void TheFirstBalanceOfASession_IsSilent()
    {
        var wallet = new WalletTracker();
        Assert.False(wallet.Observe(1250, out _));
        Assert.Equal(1250, wallet.Balance);
    }

    [Fact]
    public void ALaterDifferentBalance_IsAChange_WithThePreviousBalance()
    {
        var wallet = new WalletTracker();
        wallet.Observe(100, out _);

        Assert.True(wallet.Observe(135, out int before));
        Assert.Equal(100, before);
        Assert.Equal(135, wallet.Balance);

        Assert.True(wallet.Observe(75, out before));
        Assert.Equal(135, before);
    }

    [Fact]
    public void TheSameBalanceAgain_IsNoChange()
    {
        var wallet = new WalletTracker();
        wallet.Observe(100, out _);
        Assert.False(wallet.Observe(100, out _)); // every inventory update carries the wallet, most change nothing
    }

    [Fact]
    public void AReJoin_MakesTheNextBalanceABaselineAgain()
    {
        var wallet = new WalletTracker();
        wallet.Observe(100, out _);
        wallet.Reset();

        Assert.False(wallet.Observe(4000, out _)); // another world, another wallet — not "+3900 Cr"
        Assert.True(wallet.Observe(4010, out int before));
        Assert.Equal(4000, before);
    }

    [Fact]
    public void ABalanceOfZero_AfterTheBaseline_IsAChangeToo()
    {
        var wallet = new WalletTracker();
        wallet.Observe(60, out _);
        Assert.True(wallet.Observe(0, out int before));
        Assert.Equal(60, before);
    }
}
