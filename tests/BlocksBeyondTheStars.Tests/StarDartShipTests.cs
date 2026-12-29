// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4783: the Star Dart is the easy first ship to build, and every other ship stays better at something.</summary>
public sealed class StarDartShipTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_stardartship_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    private ShipDefinition Jet => _content.GetShip("star_dart")!;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    [Fact]
    public void ItIsCrafted_WithItsBlueprint_ForItsCost()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "jet"));
        var config = new ServerConfig { WorldName = "jet", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        var pilot = server.AddLocalPlayer("Pilot");
        foreach (var part in Jet.CraftCost)
        {
            pilot.State.Inventory.Add(part.Item, part.Count, 99);
        }

        Assert.False(server.CraftShip("Pilot", "star_dart").Ok); // the blueprint comes first
        pilot.State.UnlockedBlueprints.Add("ship_star_dart");
        Assert.True(server.CraftShip("Pilot", "star_dart").Ok);

        Assert.Contains(pilot.Ships.Values, s => s.ShipType == "star_dart");
        Assert.All(Jet.CraftCost, part => Assert.Equal(0, pilot.State.Inventory.CountOf(part.Item)));
    }

    [Fact]
    public void ItIsTheCheapestShip_RightAfterTheDockingModule()
    {
        var blueprint = _content.GetBlueprint("ship_star_dart")!;
        Assert.Equal(new[] { "docking_module" }, blueprint.Prerequisites);
        int parts = Jet.CraftCost.Sum(c => c.Count);
        foreach (var other in _content.Ships.Values.Where(s => s.Key != Jet.Key && !string.IsNullOrEmpty(s.RequiredBlueprint)))
        {
            Assert.True(parts < other.CraftCost.Sum(c => c.Count), $"{other.Key} is no dearer");
            Assert.True(blueprint.KnowledgeCost < _content.GetBlueprint(other.RequiredBlueprint!)!.KnowledgeCost, $"the blueprint of {other.Key} is no dearer");
        }
    }

    [Fact]
    public void EveryOtherShip_StaysBetterAtSomething()
    {
        var others = _content.Ships.Values.Where(s => s.Key != Jet.Key && !s.WreckOnly).ToList();
        Assert.All(others, s => Assert.True(s.BaseHull + s.BaseShield > Jet.BaseHull + Jet.BaseShield && _content.StartCargoSlots(s) > _content.StartCargoSlots(Jet), s.Key));
        Assert.True(_content.GetShip("scout")!.FlightSpeed > Jet.FlightSpeed);
        Assert.True(_content.GetShip("courier")!.FlightSpeed > Jet.FlightSpeed);
        Assert.All(others, s => Assert.True(s.Handling < Jet.Handling, s.Key)); // and this is what the jet is for
        Assert.DoesNotContain(Jet.StartModules, m => m is "workshop" or "medbay" or "quarters");
        Assert.True(Jet.OpenCockpit);
    }
}
