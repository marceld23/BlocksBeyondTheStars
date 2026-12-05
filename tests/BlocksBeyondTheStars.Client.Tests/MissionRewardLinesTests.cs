// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4238/#4239: what a mission pays, as the Missions tab writes it (<see cref="MissionRewardText"/>) — the credits first,
/// then each item reward with its count; no line for what is zero, and the board card's status names the credits.
/// </summary>
public sealed class MissionRewardLinesTests
{
    private static string Name(string key) => key switch
    {
        "iron_plate" => "Iron plate",
        "crystal" => "Crystal",
        _ => key,
    };

    private static NetMission Mission(int credits, params (string Item, int Count)[] rewards) => new()
    {
        Id = "m1",
        CreditReward = credits,
        Rewards = rewards.Select(r => new NetReward { Item = r.Item, Count = r.Count }).ToArray(),
    };

    [Fact]
    public void CreditsAndItems_AreListed_CreditsFirst()
    {
        var lines = MissionRewardText.Lines(Mission(35, ("iron_plate", 3), ("crystal", 1)), Name, "Cr");
        Assert.Equal(new[] { CreditsText.Amount(35, "Cr"), "Iron plate ×3", "Crystal ×1" }, lines);
    }

    [Fact]
    public void NoCredits_GiveNoCreditLine()
    {
        var lines = MissionRewardText.Lines(Mission(0, ("iron_plate", 2)), Name, "Cr");
        Assert.Equal(new[] { "Iron plate ×2" }, lines);
        Assert.Equal(string.Empty, MissionRewardText.CreditsLine(Mission(0), "Cr"));
    }

    [Fact]
    public void CreditsOnly_GiveOneLine()
        => Assert.Equal(new[] { CreditsText.Amount(200, "Cr") }, MissionRewardText.Lines(Mission(200), Name, "Cr"));

    [Fact]
    public void AMissionThatPaysNothing_GivesNoLine()
    {
        Assert.Empty(MissionRewardText.Lines(Mission(0), Name, "Cr"));
        Assert.Empty(MissionRewardText.Lines(null, Name, "Cr"));
        Assert.False(MissionRewardText.PaysAnything(Mission(0)));
        Assert.False(MissionRewardText.PaysAnything(null));
    }

    [Fact]
    public void ItemRewardsWithoutACountOrAKey_AreSkipped()
    {
        var m = Mission(0, ("iron_plate", 0), (string.Empty, 4), ("crystal", -1), ("crystal", 2));
        Assert.Equal(new[] { "Crystal ×2" }, MissionRewardText.Lines(m, Name, "Cr"));
        Assert.Single(MissionRewardText.ItemRewards(m));
    }

    [Fact]
    public void ANullRewardList_GivesNoItemLine()
    {
        var m = new NetMission { CreditReward = 10, Rewards = null! };
        Assert.Equal(new[] { CreditsText.Amount(10, "Cr") }, MissionRewardText.Lines(m, Name, "Cr"));
    }

    [Fact]
    public void KnowledgeAlone_StillCountsAsAReward()
        => Assert.True(MissionRewardText.PaysAnything(new NetMission { KnowledgeReward = 5 }));

    [Fact]
    public void TheBoardCard_NamesTheCredits_AfterItsStatus()
    {
        Assert.Equal("0/5  ·  " + CreditsText.Amount(35, "Cr"), MissionRewardText.CardStatus("0/5", Mission(35), "Cr"));
        Assert.Equal("0/5", MissionRewardText.CardStatus("0/5", Mission(0), "Cr"));
        Assert.Equal(CreditsText.Amount(35, "Cr"), MissionRewardText.CardStatus(string.Empty, Mission(35), "Cr"));
        Assert.Equal(string.Empty, MissionRewardText.CardStatus(null, Mission(0), "Cr"));
    }
}
