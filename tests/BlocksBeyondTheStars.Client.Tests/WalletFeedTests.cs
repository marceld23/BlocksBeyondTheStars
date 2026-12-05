// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4236: a wallet change in the HUD's pickup feed (<see cref="WalletFeed"/>) — "+35 Cr" / "−60 Cr", gains and losses in
/// rows of their own, nothing while a menu is open (the item rule of the feed), and row keys no item can have.
/// </summary>
public sealed class WalletFeedTests
{
    [Theory]
    [InlineData(35, false, true)]
    [InlineData(-60, false, true)]
    [InlineData(0, false, false)]
    [InlineData(35, true, false)] // the open screen shows the balance; a mission toast names its credits
    [InlineData(-60, true, false)]
    public void AChange_GoesToTheFeed_OnlyOutsideAMenu(int delta, bool menuOpen, bool expected)
        => Assert.Equal(expected, WalletFeed.ShouldAnnounce(delta, menuOpen));

    [Fact]
    public void GainsAndLosses_MergeInRowsOfTheirOwn()
    {
        Assert.Equal(WalletFeed.GainKey, WalletFeed.RowKey(35));
        Assert.Equal(WalletFeed.GainKey, WalletFeed.RowKey(1));
        Assert.Equal(WalletFeed.LossKey, WalletFeed.RowKey(-60));
        Assert.NotEqual(WalletFeed.GainKey, WalletFeed.LossKey);
    }

    [Fact]
    public void TheRowKeys_AreWalletKeys_AndNoItemKeyIs()
    {
        Assert.True(WalletFeed.IsWalletKey(WalletFeed.GainKey));
        Assert.True(WalletFeed.IsWalletKey(WalletFeed.LossKey));
        Assert.False(WalletFeed.IsWalletKey("iron_ore"));
        Assert.False(WalletFeed.IsWalletKey(null));
        Assert.Contains('#', WalletFeed.GainKey); // item keys are lower-case words with underscores and colons
    }

    [Fact]
    public void TheLabel_IsSigned_WithARealMinus()
    {
        Assert.Equal(CreditsText.Signed(35, "Cr"), WalletFeed.Label(35, "Cr"));
        Assert.StartsWith("+35", WalletFeed.Label(35, "Cr"), StringComparison.Ordinal);
        Assert.StartsWith("−60", WalletFeed.Label(-60, "Cr"), StringComparison.Ordinal);
        Assert.EndsWith("Cr", WalletFeed.Label(-60, "Cr"), StringComparison.Ordinal);
    }

    [Fact]
    public void MergedChanges_ReadAsTheirSum()
    {
        int total = 0;
        foreach (int delta in new[] { 10, 15, 10 })
        {
            total += delta; // the HUD adds each change of a sign into its row
        }

        Assert.Equal(CreditsText.Signed(35, "Cr"), WalletFeed.Label(total, "Cr"));
    }

    [Fact]
    public void TheIcon_IsTheCreditToken()
    {
        string icon = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "icons", WalletFeed.IconName + ".png");
        Assert.True(File.Exists(icon), $"{WalletFeed.IconName}.png is missing");
    }
}
