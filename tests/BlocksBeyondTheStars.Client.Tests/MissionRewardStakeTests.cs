// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4238: the credits stake of the "post a mission" form (<see cref="MissionRewardText"/>) — 0 by default, steps of 10,
/// never more than the wallet holds nor the world's cap per mission.
/// </summary>
public sealed class MissionRewardStakeTests
{
    [Theory]
    [InlineData(1000, 200, 200)] // the cap
    [InlineData(70, 200, 70)]    // the wallet
    [InlineData(0, 200, 0)]
    [InlineData(-5, 200, 0)]
    [InlineData(500, 0, 0)]      // content not loaded yet: no stake
    public void TheMostAPosterCanStake_IsTheSmallerOfWalletAndCap(int wallet, int cap, int expected)
        => Assert.Equal(expected, MissionRewardText.StakeMax(wallet, cap));

    [Theory]
    [InlineData(0, 10, 1000, 10)]
    [InlineData(190, 10, 1000, 200)]
    [InlineData(200, 10, 1000, 200)] // at the cap
    [InlineData(60, 10, 65, 65)]     // the wallet's last credits
    [InlineData(10, -10, 1000, 0)]
    [InlineData(0, -10, 1000, 0)]
    public void AStep_StaysBetweenZeroAndTheMost(int stake, int delta, int wallet, int expected)
        => Assert.Equal(expected, MissionRewardText.StepStake(stake, delta, wallet, 200));

    [Fact]
    public void TheStep_IsTen() => Assert.Equal(10, MissionRewardText.StakeStep);

    [Theory]
    [InlineData(150, 1000, 150)]
    [InlineData(150, 90, 90)] // spent meanwhile: the stake comes down to the wallet
    [InlineData(0, 1000, 0)]
    [InlineData(-20, 1000, 0)]
    public void TheStakeSent_IsCutToWhatIsAllowedNow(int stake, int wallet, int expected)
        => Assert.Equal(expected, MissionRewardText.StakeToSend(stake, wallet, 200));
}
