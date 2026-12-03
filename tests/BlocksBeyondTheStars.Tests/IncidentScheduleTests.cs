// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4152 — the random mini events' schedule: rolled per player on play time, never in the first eight minutes, every 30–45
/// minutes on Normal and 60–90 on Rare, nothing on an Off world or for a Creative player, a refused roll tried again after
/// 45 s, one open incident per place, and a key that started for a player is not picked again for two full intervals.
/// </summary>
public sealed class IncidentScheduleTests
{
    [Fact]
    public void TheStartBody_IsAPlanetPlace()
    {
        using var w = new IncidentTestWorld("inc_place");
        var s = w.OnFoot("Ada");

        var place = w.Server.IncidentPlaceForTest(s);

        Assert.Equal(IncidentPlaceKind.Planet, place.Kind);
        Assert.Equal(s.CurrentLocationId, place.Id);
        Assert.True(w.Server.IncidentAllowedForTest(s, out string reason), reason);
    }

    [Fact]
    public void TheFirstRoll_ComesEightToTwelveMinutesAfterTheJoin_AndNothingBefore()
    {
        using var w = new IncidentTestWorld("inc_first");
        var s = w.OnFoot("Ada");
        Assert.Null(w.Server.DueIncidentRollForTest(s));

        double joinedAt = w.Server.UptimeForTest;
        w.Server.TickIncidentsForTest();
        double due = w.Server.DueIncidentRollForTest(s)!.Value;
        Assert.InRange(due - joinedAt, SvGameServer.IncidentFirstRollMin, SvGameServer.IncidentFirstRollMax);

        w.Server.AdvanceUptimeForTest(due - joinedAt - 1);
        w.Server.TickIncidentsForTest();
        Assert.Empty(w.Server.OpenIncidentsForTest);

        w.Server.AdvanceUptimeForTest(2);
        w.Server.TickIncidentsForTest();
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    [Theory]
    [InlineData(IncidentFrequency.Normal, SvGameServer.IncidentNormalMin, SvGameServer.IncidentNormalMax)]
    [InlineData(IncidentFrequency.Rare, SvGameServer.IncidentRareMin, SvGameServer.IncidentRareMax)]
    public void AfterAStart_TheNextRoll_IsOneIntervalOfTheRule(IncidentFrequency frequency, double min, double max)
    {
        using var w = new IncidentTestWorld("inc_interval_" + frequency, c => c.Rules.Incidents = frequency);
        var s = w.OnFoot("Ada");
        double now = w.Server.UptimeForTest;
        w.Server.SetIncidentRollForTest(s, now);

        w.Server.TickIncidentsForTest();

        Assert.Single(w.Server.OpenIncidentsForTest);
        Assert.InRange(w.Server.DueIncidentRollForTest(s)!.Value - now, min, max);
    }

    [Fact]
    public void AnOffWorld_StartsNothing_AndRearmsAFullInterval()
    {
        using var w = new IncidentTestWorld("inc_off", c => c.Rules.Incidents = IncidentFrequency.Off);
        var s = w.OnFoot("Ada");
        double now = w.Server.UptimeForTest;
        w.Server.SetIncidentRollForTest(s, now);

        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal("rule_off", s.Incidents.LastRefusal);
        Assert.InRange(w.Server.DueIncidentRollForTest(s)!.Value - now, SvGameServer.IncidentNormalMin, SvGameServer.IncidentNormalMax);
    }

    [Fact]
    public void ACreativePlayer_GetsNothing_AndAFullInterval()
    {
        using var w = new IncidentTestWorld("inc_creative");
        var s = w.OnFoot("Ada");
        s.State.ModeOverride = PlayerModeOverride.Creative;
        double now = w.Server.UptimeForTest;
        w.Server.SetIncidentRollForTest(s, now);

        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal("creative", s.Incidents.LastRefusal);
        Assert.True(w.Server.DueIncidentRollForTest(s)!.Value - now >= SvGameServer.IncidentNormalMin);
    }

    [Fact]
    public void ARollTheQuietCheckRefuses_TriesAgainIn45Seconds()
    {
        using var w = new IncidentTestWorld("inc_retry");
        var s = w.OnFoot("Ada");
        s.State.Health = 10f;
        double now = w.Server.UptimeForTest;
        w.Server.SetIncidentRollForTest(s, now);

        w.Server.TickIncidentsForTest();

        Assert.Empty(w.Server.OpenIncidentsForTest);
        Assert.Equal("health", s.Incidents.LastRefusal);
        Assert.Equal(now + SvGameServer.IncidentRetrySeconds, w.Server.DueIncidentRollForTest(s)!.Value, 3);
    }

    [Fact]
    public void OnePlace_HoldsOneIncident_SharedByEveryoneThere()
    {
        using var w = new IncidentTestWorld("inc_one");
        var a = w.OnFoot("Ada");
        var b = w.OnFoot("Bo");

        string? first = w.Server.StartIncidentForTest(a, "vega_hiccup");
        Assert.NotNull(first);
        Assert.Null(w.Server.StartIncidentForTest(a, "vega_hiccup"));
        Assert.Null(w.Server.StartIncidentForTest(b, "vega_hiccup"));
        Assert.Equal(first, w.Server.IncidentOf(b)?.Id); // shared: Bo stands at the same place

        w.Server.SetIncidentRollForTest(b, w.Server.UptimeForTest);
        w.Server.TickIncidentsForTest();
        Assert.Equal("place_busy", b.Incidents.LastRefusal);
        Assert.Single(w.Server.OpenIncidentsForTest);
    }

    [Fact]
    public void AKeyThatStartedForAPlayer_IsNotPickedForThemForTwoFullIntervals()
    {
        using var w = new IncidentTestWorld("inc_cooldown");
        var s = w.OnFoot("Ada");
        double now = w.Server.UptimeForTest;
        w.Server.SetIncidentRollForTest(s, now);
        w.Server.TickIncidentsForTest();
        string key = Assert.Single(w.Server.OpenIncidentsForTest).Key;
        Assert.Equal(now + SvGameServer.IncidentCooldownIntervals * SvGameServer.IncidentNormalMax, s.Incidents.CooldownUntil[key], 3);

        w.Server.EndIncidentForTest(w.Server.OpenIncidentsForTest[0].Id, completed: false);
        w.Server.SetIncidentRollForTest(s, w.Server.UptimeForTest);
        w.Server.TickIncidentsForTest();

        var second = w.Server.OpenIncidentsForTest.SingleOrDefault();
        Assert.True(second is null || second.Key != key, "the key on cooldown came again");
    }
}
