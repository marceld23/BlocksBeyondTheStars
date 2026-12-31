// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4855: the ship with the open cockpit is called Guard Fighter, and VEGA says once where it comes from.</summary>
public sealed class GuardFighterTests
{
    private const string Pilot = "Ada";
    private const string Line = "vega.hint.guard_fighter";
    private const string Told = "vega:hint:guard_fighter";

    private static IncidentTestWorld World(string name, Action<ServerConfig>? more = null) => new(name, c =>
    {
        c.PlaceStarterShip = true;
        more?.Invoke(c);
    });

    /// <summary>A pilot in the first ship, with a client of today.</summary>
    private static PlayerSession InTheFirstShip(IncidentTestWorld w)
    {
        var s = w.OnFoot(Pilot);
        s.ClientFeatures.Add(ClientFeatures.Goals1);
        s.State.Position = w.Server.HealTank;
        s.State.AboardShip = true;
        return s;
    }

    /// <summary>A quiet minute; VEGA gets its last seconds.</summary>
    private static void Wait(SvGameServer server)
    {
        server.AdvanceUptimeForTest(60);
        for (int i = 0; i < 25; i++)
        {
            server.Tick(0.1);
        }
    }

    private static int Said(IncidentTestWorld w, PlayerSession s) => w.Transport.LineKeys(s).Count(k => k == Line);

    [Theory]
    [InlineData(GameMode.Survival)]
    [InlineData(GameMode.Creative)]
    public void SheSaysItOnce_InTheParkedShip(GameMode mode)
    {
        using var w = World("guard_" + mode, c => c.Rules.GameMode = mode);
        var s = InTheFirstShip(w);
        Wait(w.Server);
        Assert.Equal(0, Said(w, s)); // the first ship is none

        string first = StarDart.Fly(w.Server, s);
        Wait(w.Server);
        Assert.Equal(1, Said(w, s));
        Assert.Contains(Told, s.State.Milestones);

        string own = s.ActiveShipId;
        Assert.True(w.Server.SwitchShip(first));
        Wait(w.Server);
        Assert.True(w.Server.SwitchShip(own));
        Wait(w.Server);
        w.Fly(s);
        Wait(w.Server);
        Assert.Equal(1, Said(w, s));
    }

    [Fact]
    public void OwningOneIsNotEnough_AndNeitherIsStandingBesideIt()
    {
        using var w = World("guard_beside");
        var s = InTheFirstShip(w);
        StarDart.Build(w.Server, s);
        Wait(w.Server);
        Assert.Equal(0, Said(w, s)); // it is in the fleet, the first ship is flown

        StarDart.Fly(w.Server, s);
        var place = s.State.Position;
        s.State.Position = new Vector3f(place.X + 30f, place.Y, place.Z);
        s.State.AboardShip = false;
        Wait(w.Server);
        Assert.Equal(0, Said(w, s));

        s.State.Position = place;
        s.State.AboardShip = true;
        Wait(w.Server);
        Assert.Equal(1, Said(w, s));
    }

    [Fact]
    public void InFlight_SheSaysItToo_ButNotIntoAFight()
    {
        using var w = World("guard_flight");
        var s = InTheFirstShip(w);
        StarDart.Fly(w.Server, s);
        w.Fly(s);
        Assert.True(w.Server.InSpace(Pilot));
        s.LastCombatAt = double.PositiveInfinity; // a fight that does not end by itself
        Wait(w.Server);
        Assert.Equal(0, Said(w, s));
        Assert.DoesNotContain(Told, s.State.Milestones);

        s.LastCombatAt = double.NegativeInfinity;
        Wait(w.Server);
        Assert.Equal(1, Said(w, s));
    }

    [Fact]
    public void SheDoesNotTalkOverHerself()
    {
        using var w = World("guard_pause");
        var s = InTheFirstShip(w);
        StarDart.Fly(w.Server, s);
        w.Server.ShipAiHintOnceForTest(s, "night");
        Assert.Contains("vega.hint.night", w.Transport.LineKeys(s));
        for (int i = 0; i < 25; i++)
        {
            w.Server.Tick(0.1);
        }

        Assert.Equal(0, Said(w, s));
        Wait(w.Server);
        Assert.Equal(1, Said(w, s));
    }

    [Fact]
    public void WithTheHintsOff_ItIsKeptForLater()
    {
        using var w = World("guard_muted");
        var s = InTheFirstShip(w);
        s.Vega.VegaHintsMuted = true;
        StarDart.Fly(w.Server, s);
        Wait(w.Server);
        Assert.Equal(0, Said(w, s));
        Assert.DoesNotContain(Told, s.State.Milestones);

        s.Vega.VegaHintsMuted = false;
        Wait(w.Server);
        Assert.Equal(1, Said(w, s));
    }

    /// <summary>The owner of an older save has the ship and was never told. The basic training, which runs here, does not hold it
    /// back either.</summary>
    [Fact]
    public void AnOwnerFromAnOlderSave_HearsItOnce_TheNextTimeAboard()
    {
        using var arena = new FlightArena();
        var before = arena.Ada;
        before.State.GodMode = true;
        before.Vega.VegaHintsMuted = true; // so nothing of it is in the save
        before.State.AboardShip = true;
        arena.Server.ServeForTest(before);
        StarDart.Fly(arena.Server, before);
        Assert.DoesNotContain(Told, before.State.Milestones);

        var back = arena.Restart(crash: false);
        Assert.Equal(StarDart.Key, StarDart.ShipOf(back).ShipType);
        for (int i = 0; i < 20; i++)
        {
            Wait(arena.Server);
        }

        Assert.Equal(1, arena.Transport.LineKeys(back).Count(k => k == Line));

        back = arena.Restart(crash: false);
        for (int i = 0; i < 20; i++)
        {
            Wait(arena.Server);
        }

        Assert.Equal(0, arena.Transport.LineKeys(back).Count(k => k == Line));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOlderClient_GetsTheSentence(bool current)
    {
        using var w = World("guard_client_" + current);
        var s = InTheFirstShip(w);
        if (!current)
        {
            s.ClientFeatures.Remove(ClientFeatures.Goals1);
        }

        StarDart.Fly(w.Server, s);
        Wait(w.Server);
        string text = Assert.Single(w.Transport.Lines(s, Line)).Text;
        Assert.Equal(current ? string.Empty : w.Server.ComposeLegacyTextForTest("en", Line), text);
    }

    // ---------------- The texts ----------------

    [Theory]
    [InlineData("en", "Guard Fighter", "Star Dart")]
    [InlineData("de", "Wachjäger", "Sternflitzer")]
    public void EveryTextUsesTheNewName(string code, string name, string former)
    {
        var loc = TestContent.Shared.CreateLocalizer(code == "de" ? GameLocale.German : GameLocale.English);
        Assert.Equal(name, loc.Get("ship.star_dart.name"));
        Assert.Equal(name, loc.Get("blueprint.ship_star_dart.name"));
        foreach (string key in new[] { "ship.star_dart.desc", "blueprint.ship_star_dart.desc", Line })
        {
            Assert.Contains(name, loc.Get(key), StringComparison.Ordinal);
        }

        Assert.Contains("SPS", loc.Get("ship.star_dart.desc"), StringComparison.Ordinal);
        Assert.Contains("SPS", loc.Get(Line), StringComparison.Ordinal);

        var files = new[] { "locales", Path.Combine("wiki", "locales") }
            .Concat(Directory.GetDirectories(Path.Combine(TestPaths.DataDir(), "stories")).Select(d => Path.Combine(d, "locales")))
            .Select(d => Path.Combine(TestPaths.DataDir(), d, code + ".json"))
            .Where(File.Exists)
            .ToList();
        Assert.True(files.Count >= 4, $"only {files.Count} text files found");
        foreach (string file in files)
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file))!;
            Assert.DoesNotContain(texts, t => t.Value.Contains(former, StringComparison.OrdinalIgnoreCase));
        }
    }
}
