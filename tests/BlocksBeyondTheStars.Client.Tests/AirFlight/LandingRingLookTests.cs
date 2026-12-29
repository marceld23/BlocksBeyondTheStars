// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4795: what the ring on the ground says.</summary>
[Trait("Suite", "ClientCore")]
public sealed class LandingRingLookTests
{
    private static LandingRingLook Of(byte grade, LandingRefusal reason = LandingRefusal.None)
        => LandingRingLook.Of(new LandingSpotState { Grade = grade, Reason = (byte)reason });

    [Fact]
    public void EveryWord_HasASignAndAColourOfItsOwn()
    {
        var looks = new[] { Of(LandingGrades.Good), Of(LandingGrades.Legs), Of(LandingGrades.No, LandingRefusal.Water), LandingRingLook.Of(null) };
        Assert.Equal(new[] { LandingRingSign.Good, LandingRingSign.Legs, LandingRingSign.No, LandingRingSign.Wait }, looks.Select(l => l.Sign));
        Assert.Equal(4, looks.Select(l => l.Rgb).Distinct().Count());
        Assert.Equal(new[] { "ui.air.land_here", "ui.air.land_legs", "ui.air.land_next", "" }, looks.Select(l => l.TextKey));
        Assert.Equal(new[] { "", "", "srv.flight.reason.water", "" }, looks.Select(l => l.ReasonKey));
    }

    [Fact]
    public void ANewerServersReason_IsSaidWithoutAReason()
        => Assert.Equal(string.Empty, LandingRingLook.ReasonKeyOf(250));

    /// <summary>The player always learns why, in both languages every text must exist in.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryRefusal_HasItsWords(string language)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", language + ".json")));
        foreach (var refusal in Enum.GetValues<LandingRefusal>().Where(r => r != LandingRefusal.None))
        {
            string key = LandingRingLook.ReasonKeyOf((byte)refusal);
            Assert.True(file.RootElement.TryGetProperty(key, out var text) && text.GetString()!.Length > 0, key);
        }
    }
}
