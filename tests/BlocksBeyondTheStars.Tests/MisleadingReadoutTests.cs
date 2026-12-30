// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4850: three lines the player saw that were not meant for them or not true — the debug line after a report, repair
/// costs where nothing costs anything, and "Shield 0/55" on a ship that stands on its pad.</summary>
public sealed class MisleadingReadoutTests
{
    private static AdminTestWorld World(Action<ServerConfig>? more = null) => new(TestContent.Shared, configure: c =>
    {
        c.PlaceStarterShip = true;
        c.Rules.FreeSpaceFlight = true;
        more?.Invoke(c);
    });

    private static void Send(AdminTestWorld w, PlayerSession who, object message)
        => w.Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(message));

    [Fact]
    public void AReportFromTheForm_GetsNoSecondLine_TheFormThanksItself()
    {
        using var w = World();
        var player = w.Join("Justus");
        w.Transport.Sent.Clear();

        Send(w, player, new BumpReport { Description = "[feedback] Door stuck", FeedbackTitle = "Door stuck" });

        Assert.Equal(1, w.Server.BumpsWritten);
        Assert.Empty(w.Said(player));
    }

    [Theory]
    [InlineData("en", "Thanks! Your report no. 1 is saved.")]
    [InlineData("de", "Danke! Deine Meldung Nr. 1 ist gespeichert.")]
    public void ABumpTypedIntoTheChat_IsConfirmedInPlainWords(string locale, string expected)
    {
        using var w = World();
        var player = w.Join("Justus");
        player.Locale = locale;
        w.Transport.Sent.Clear();

        Send(w, player, new BumpReport { Description = "door stuck" });

        Assert.Equal(expected, Assert.Single(w.Said(player)));
    }

    [Fact]
    public void AShipOnItsPad_ShowsItsShieldUp_AndAFlightShowsTheRealOne()
    {
        using var w = World();
        var pilot = w.Join("Justus");
        var (_, max) = w.Server.ShipShieldForTest("Justus");
        Assert.True(max > 0f);
        w.Server.SetShipShieldForTest("Justus", 0f); // what a fresh ship starts with

        w.Server.SendShipCombatStatusForTest(pilot);
        var parked = w.To<ShipCombatStatus>(pilot).Last();
        Assert.Equal(max, parked.ShieldMax);
        Assert.Equal(max, parked.Shield);

        pilot.State.AboardShip = true;
        w.Server.EnterSpace("Justus");
        Assert.True(w.Server.InSpace("Justus"));
        Assert.Equal(max, w.To<ShipCombatStatus>(pilot).Last().Shield); // the launch keeps what the pad promised
        w.Server.SetShipShieldForTest("Justus", 5f);
        w.Server.SendShipCombatStatusForTest(pilot);
        Assert.Equal(5f, w.To<ShipCombatStatus>(pilot).Last().Shield);
    }

    [Fact]
    public void WhileTheShieldRecharges_ThePilotSeesItRise_AtMostOnceASecond_AndOnceFull()
    {
        using var w = World(c => c.Rules.SpaceCombat = SpaceCombatMode.Off);
        var pilot = w.Join("Justus");
        var (_, max) = w.Server.ShipShieldForTest("Justus");
        pilot.State.AboardShip = true;
        w.Server.EnterSpace("Justus");
        w.Server.SetShipShieldForTest("Justus", 1f);
        w.Transport.Sent.Clear();

        for (int i = 0; i < 40; i++)
        {
            w.Server.Tick(0.1);
        }

        var seen = w.To<ShipCombatStatus>(pilot).Select(s => s.Shield).ToList();
        Assert.InRange(seen.Count, 2, 5); // four seconds
        Assert.Equal(seen.OrderBy(s => s), seen);
        Assert.Equal(seen.Count, seen.Select(s => System.Math.Round(s)).Distinct().Count());

        w.Server.SetShipShieldForTest("Justus", max - 0.01f);
        w.Transport.Sent.Clear();
        for (int i = 0; i < 20; i++)
        {
            w.Server.Tick(0.1);
        }

        Assert.Equal(max, Assert.Single(w.To<ShipCombatStatus>(pilot)).Shield); // full: told at once, then silence
    }

    [Fact]
    public void ADownedWreck_HasNoShield()
    {
        using var w = World();
        var pilot = w.Join("Justus");
        w.Server.SetShipShieldForTest("Justus", 0f);
        w.Server.Ship.Downed = true;

        w.Server.SendShipCombatStatusForTest(pilot);

        Assert.Equal(0f, w.To<ShipCombatStatus>(pilot).Last().Shield);
    }

    [Fact]
    public void WhereNothingCostsAnything_TheRepairCardNamesNoMaterial()
    {
        using var w = World(c => c.Rules.GameMode = GameMode.Creative);
        w.Join("Justus");
        var (_, hullMax) = w.Server.ShipHullForTest("Justus");
        w.Server.SetShipHullForTest("Justus", hullMax - 30f);

        var free = w.Server.ShipRepairStatusForTest("Justus")!;
        Assert.True(free.NeedsRepair);
        Assert.True(free.CanAfford);
        Assert.Equal(string.Empty, free.Needs);

        using var paid = World();
        paid.Join("Justus");
        paid.Server.SetShipHullForTest("Justus", hullMax - 30f);
        Assert.Contains("iron_plate:3", paid.Server.ShipRepairStatusForTest("Justus")!.Needs);
    }
}
