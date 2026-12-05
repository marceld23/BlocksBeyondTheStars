// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4239: the "complete" toast names the credits a turn-in paid (<see cref="MissionToast"/>, from
/// <see cref="MissionResult.Credits"/>) — and only a turn-in, only when it paid some.
/// </summary>
public sealed class MissionRewardToastTests
{
    private static readonly Dictionary<string, string> Texts = new(StringComparer.Ordinal)
    {
        [MissionToast.AcceptedKey] = "Mission accepted: {0}",
        [MissionToast.CompletedKey] = "Mission complete: {0}!",
        [MissionToast.PostedKey] = "Mission posted: {0}",
        [MissionToast.UpdatedKey] = "Mission updated: {0}",
        [MissionToast.UnnamedKey] = "(no name)",
        [CreditsText.UnitKey] = "Cr",
    };

    private static string Toast(MissionResult result)
        => MissionToast.Text(result, null, k => Texts.TryGetValue(k, out var t) ? t : "[" + k + "]", Texts.ContainsKey);

    private static MissionResult Result(string outcome, int credits, string thanks = "") => new()
    {
        Success = true,
        MissionId = "m1",
        Outcome = outcome,
        Title = "Iron for the smith",
        FreeText = true,
        Credits = credits,
        Thanks = thanks,
    };

    [Fact]
    public void ATurnInThatPaidCredits_NamesThem()
        => Assert.Equal("Mission complete: Iron for the smith! " + CreditsText.Signed(35, "Cr"),
            Toast(Result(MissionOutcomes.Completed, 35)));

    [Fact]
    public void TheThankYou_FollowsTheCredits()
        => Assert.Equal("Mission complete: Iron for the smith! " + CreditsText.Signed(35, "Cr") + " The forge burns again.",
            Toast(Result(MissionOutcomes.Completed, 35, "The forge burns again.")));

    [Fact]
    public void ATurnInWithoutCredits_StaysAsItWas()
        => Assert.Equal("Mission complete: Iron for the smith!", Toast(Result(MissionOutcomes.Completed, 0)));

    [Theory]
    [InlineData(MissionOutcomes.Accepted, "Mission accepted: Iron for the smith")]
    [InlineData(MissionOutcomes.Posted, "Mission posted: Iron for the smith")]
    public void OnlyATurnIn_NamesCredits(string outcome, string expected)
        => Assert.Equal(expected, Toast(Result(outcome, 35)));
}
