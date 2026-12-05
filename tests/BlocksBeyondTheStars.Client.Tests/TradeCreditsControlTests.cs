// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4237: the credits control of the player-to-player trade window (<see cref="TradeCreditsControl"/>) — −10 / −1 / +1 /
/// +10 / All between 0 and the wallet, and the two lines that name my offer and the partner's.
/// </summary>
public sealed class TradeCreditsControlTests
{
    private static readonly Dictionary<string, string> Texts = new(StringComparer.Ordinal)
    {
        [CreditsText.UnitKey] = "Cr",
        [TradeCreditsControl.MineKey] = "You give: {0}",
        [TradeCreditsControl.TheirsKey] = "{0} gives you {1}",
    };

    private static string Localize(string key) => Texts.TryGetValue(key, out var t) ? t : "[" + key + "]";

    [Theory]
    [InlineData(0, 10, 120, 10)]
    [InlineData(10, 1, 120, 11)]
    [InlineData(11, -1, 120, 10)]
    [InlineData(115, 10, 120, 120)] // capped at the wallet
    [InlineData(5, -10, 120, 0)]    // never below 0
    [InlineData(0, -1, 120, 0)]
    [InlineData(80, 1, 50, 50)]     // the wallet shrank meanwhile: the offer comes down to it
    [InlineData(0, 10, 0, 0)]       // an empty wallet offers nothing
    [InlineData(0, 10, -5, 0)]      // a nonsense wallet too
    public void AStep_StaysBetweenZeroAndTheWallet(int offered, int delta, int wallet, int expected)
        => Assert.Equal(expected, TradeCreditsControl.Step(offered, delta, wallet));

    [Fact]
    public void AStep_NearTheIntegerLimit_DoesNotOverflow()
    {
        Assert.Equal(int.MaxValue, TradeCreditsControl.Step(int.MaxValue - 3, TradeCreditsControl.BigStep, int.MaxValue));
        Assert.Equal(0, TradeCreditsControl.Step(int.MinValue + 3, -TradeCreditsControl.BigStep, 100));
    }

    [Fact]
    public void All_IsTheWholeWallet()
    {
        Assert.Equal(1250, TradeCreditsControl.All(1250));
        Assert.Equal(0, TradeCreditsControl.All(0));
        Assert.Equal(0, TradeCreditsControl.All(-3));
    }

    [Fact]
    public void TheSteps_AreOneAndTen()
    {
        Assert.Equal(1, TradeCreditsControl.SmallStep);
        Assert.Equal(10, TradeCreditsControl.BigStep);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void TheControl_OffersOnlyFromAWalletWithCredits(int wallet, bool expected)
        => Assert.Equal(expected, TradeCreditsControl.CanOffer(wallet));

    [Fact]
    public void MyLine_NamesMyOffer()
    {
        Assert.Equal("You give: " + CreditsText.Amount(35, "Cr"), TradeCreditsControl.MineLine(35, Localize));
        Assert.Equal("You give: " + CreditsText.Amount(0, "Cr"), TradeCreditsControl.MineLine(-4, Localize));
    }

    [Fact]
    public void ThePartnersLine_NamesThemAndTheirOffer_AndIsEmptyWithoutOne()
    {
        Assert.Equal("Ana gives you " + CreditsText.Amount(120, "Cr"), TradeCreditsControl.TheirsLine("Ana", 120, Localize));
        Assert.Equal(string.Empty, TradeCreditsControl.TheirsLine("Ana", 0, Localize));
        Assert.Equal(" gives you " + CreditsText.Amount(5, "Cr"), TradeCreditsControl.TheirsLine(null, 5, Localize));
    }
}
