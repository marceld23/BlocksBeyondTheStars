// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The rescue under "Keep ship on death" (school playtest 2026-12-17: "I crashed, but when I was on the planet I could
/// fly on at once"). The ship came home whole, so being shot down was the cheapest repair in the game (#4427), and the
/// HUD's repair card kept the damage from before the rescue — "hull 32/100, iron plate ×7" beside a hull bar that read
/// 100/100 — because the rescue never sent a fresh readout (#4428).
/// </summary>
public sealed class ShipRescueTests : IDisposable
{
    private const string Alice = "Alice";
    private const string Bob = "Bob";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_rescue_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();
    private readonly List<SvGameServer> _servers = new();

    public void Dispose()
    {
        foreach (var server in _servers)
        {
            server.Stop();
        }

        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a temp folder the OS still holds — the next run uses a new one
        }
    }

    /// <summary>A server whose pilots fly in one instance, their starter ships parked on the start world (the repair
    /// readout needs the hull that stands there): PvE on, no ambient hostiles, no story.</summary>
    private (SvGameServer Server, RecordingTransport Transport, Dictionary<string, PlayerSession> Pilots) Flying(string name,
        params string[] pilots)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = name, Seed = 1, StartPlanet = "rocky", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = true };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceCombat = SpaceCombatMode.PvE;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        config.Rules.Bandits = AlienActivity.Off;
        config.Rules.StoryId = StoryRegistry.NoneStoryId;
        var transport = new RecordingTransport();
        var server = new SvGameServer(config, TestContent.Shared, transport, repo);
        server.Start();
        _servers.Add(server);
        var sessions = new Dictionary<string, PlayerSession>();
        for (int i = 0; i < pilots.Length; i++)
        {
            sessions[pilots[i]] = server.AddLocalPlayer(pilots[i]);
            server.EnterSpace(pilots[i]);
            Assert.True(server.InSpace(pilots[i]));
            server.ShipMove(pilots[i], 0f, 0f, i * 600f);
        }

        return (server, transport, sessions);
    }

    private static ShipState ShipOf(PlayerSession s) => s.Ships[s.ActiveShipId];

    /// <summary>Leaves the pilot's ship one breath from defeat, puts a drone beside it and lets the fight end.</summary>
    private static void ShootDown(SvGameServer server, PlayerSession s, string pilot, float z = 0f)
    {
        ShipOf(s).Hull = 0.5f;
        ShipOf(s).Shield = 0f;
        server.SpawnSpaceHostileForTest(pilot, EnemyCatalog.SpaceDrone, CombatEntityKind.Drone, new Vector3f(12f, 0f, z));
        for (int i = 0; i < 10; i++)
        {
            server.Tick(0.1);
        }

        Assert.False(server.InSpace(pilot));
    }

    [Fact]
    public void ARescuedShip_ComesHomeWithHalfItsHull_ItsShieldBack_AndFliesAgainAtOnce()
    {
        var (server, _, pilots) = Flying("half", Alice);
        var (_, hullMax) = server.ShipHullForTest(Alice);
        var (_, shieldMax) = server.ShipShieldForTest(Alice);

        ShootDown(server, pilots[Alice], Alice);

        Assert.Equal(0.5f, SvGameServer.RescuedHullFraction);
        Assert.Equal(hullMax * 0.5f, ShipOf(pilots[Alice]).Hull, 3);
        Assert.Equal(shieldMax, ShipOf(pilots[Alice]).Shield, 3);
        Assert.False(ShipOf(pilots[Alice]).Downed);

        server.EnterSpace(Alice); // the safety net stays: nothing is lost, and the ship is not grounded
        Assert.True(server.InSpace(Alice));
    }

    [Fact]
    public void TheRepairCard_AfterARescue_IsTheRescuedShips_NotTheOneFromBeforeTheLoss()
    {
        var (server, transport, pilots) = Flying("card", Alice);
        var (_, hullMax) = server.ShipHullForTest(Alice);
        int before = transport.Sent.Count;

        ShootDown(server, pilots[Alice], Alice);

        var sent = transport.Sent.Skip(before).Where(x => x.Conn == pilots[Alice].ConnectionId).Select(x => x.Msg).ToList();
        int closed = sent.FindIndex(m => m is SpaceClosed { ShipDisabled: true });
        int card = sent.FindLastIndex(m => m is ShipRepairStatus);
        Assert.True(closed >= 0 && card > closed, "a fresh repair readout follows the rescue");

        var status = (ShipRepairStatus)sent[card];
        Assert.Equal(hullMax * 0.5f, status.Hull, 3);
        Assert.Equal(hullMax, status.HullMax, 3);
        Assert.True(status.NeedsRepair);
        Assert.Equal(0, status.MissingCells); // rescued, not wrecked: no hull block is gone
        Assert.Equal("iron_plate:" + (int)Math.Ceiling(hullMax * 0.5f / 10f), status.Needs);
    }

    /// <summary>#4892 (a player, after a take-off by hand: "I can't repair my ship at the console, there is none any more"). The take-off
    /// empties the client's list of stations, so the rescue has to bring a new one — for a ship left a wreck as well.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ALostShip_ComesHomeWithItsStations(bool keepShip)
    {
        var (server, transport, pilots) = Flying("stations", Alice);
        server.RulesForTest.KeepShipOnDeath = keepShip;
        int before = transport.Sent.Count;

        ShootDown(server, pilots[Alice], Alice);

        var sent = transport.Sent.Skip(before).Where(x => x.Conn == pilots[Alice].ConnectionId).Select(x => x.Msg).ToList();
        int reset = sent.FindLastIndex(m => m is WorldReset);
        int list = sent.FindLastIndex(m => m is ShipStations);
        Assert.True(reset >= 0 && list > reset, "the stations of the parked ship follow the way home");
        var cockpit = Assert.Single(((ShipStations)sent[list]).Stations, s => s.Type == "cockpit");
        var (origin, size) = server.LandedShipBoundsForTest(Alice);
        Assert.InRange(cockpit.X, origin.X, origin.X + size.X);
        Assert.InRange(cockpit.Y, origin.Y, origin.Y + size.Y);
        Assert.InRange(cockpit.Z, origin.Z, origin.Z + size.Z);
    }

    [Fact]
    public void WithAnotherPilotInTheFlight_TheDownedPilot_GetsTheSameRescueAndReadout()
    {
        var (server, transport, pilots) = Flying("shared", Alice, Bob);
        var (_, hullMax) = server.ShipHullForTest(Alice);
        float bobBefore = ShipOf(pilots[Bob]).Hull;
        int before = transport.Sent.Count;

        ShootDown(server, pilots[Alice], Alice);

        Assert.True(server.InSpace(Bob));
        Assert.Equal(bobBefore, ShipOf(pilots[Bob]).Hull, 3);
        Assert.Equal(hullMax * 0.5f, ShipOf(pilots[Alice]).Hull, 3);

        var status = transport.Sent.Skip(before).Where(x => x.Conn == pilots[Alice].ConnectionId).Select(x => x.Msg)
            .OfType<ShipRepairStatus>().Last();
        Assert.Equal(hullMax * 0.5f, status.Hull, 3);
        Assert.DoesNotContain(transport.Sent.Skip(before), x => x.Conn == pilots[Bob].ConnectionId && x.Msg is ShipRepairStatus);
    }

    [Fact]
    public void WithKeepShipOff_TheLostShip_IsStillAWreckWithItsRepairJob()
    {
        var (server, transport, pilots) = Flying("wreck", Alice);
        server.RulesForTest.KeepShipOnDeath = false;
        int before = transport.Sent.Count;

        ShootDown(server, pilots[Alice], Alice);

        Assert.True(ShipOf(pilots[Alice]).Downed);
        Assert.Equal(0f, ShipOf(pilots[Alice]).Hull);
        var status = transport.Sent.Skip(before).Where(x => x.Conn == pilots[Alice].ConnectionId).Select(x => x.Msg)
            .OfType<ShipRepairStatus>().Last();
        Assert.True(status.NeedsRepair);
        Assert.True(status.MissingCells > 0);
    }
}
