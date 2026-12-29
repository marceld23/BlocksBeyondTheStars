// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A ship on open ground (#4795) stands where its pilot set it down: after every way the server places a ship again — a join, a
/// death, another ship from the fleet, a home in a heal tank, a walk through the ship in orbit — its hull is at the deck height of
/// the spot, and what is built beside it stays.
/// </summary>
public sealed class FreeSpotPlacementTests : IDisposable
{
    private readonly MemoryWorldRepository _repo = new(new SaveGamePaths(Path.GetTempPath(), "bbts_freespot_" + Guid.NewGuid().ToString("N")));
    private SvGameServer _server;

    public FreeSpotPlacementTests() => _server = Open();

    public void Dispose() => _repo.Dispose();

    [Fact]
    public void AfterAJoin_TheShipStandsOnItsSpot()
    {
        var spot = Land(_server.AddLocalPlayer("Ada"), 60);
        AssertShipOn("Ada", spot);

        _server.Stop();
        _server = Open();
        var ada = _server.AddLocalPlayer("Ada");

        Assert.Equal(spot, ada.AssignedFreeSpot);
        AssertShipOn("Ada", spot);
        AssertAtTheShip(ada);
    }

    [Theory]
    [InlineData("on foot")]
    [InlineData("in space")]
    [InlineData("inside the ship")]
    public void AfterADeath_TheShipStandsOnItsSpot(string where)
    {
        var ada = _server.AddLocalPlayer("Ada");
        var spot = Land(ada, 60);
        if (where != "on foot")
        {
            _server.EnterSpace("Ada");
        }

        if (where == "inside the ship")
        {
            _server.EnterShipInterior("Ada");
            Assert.True(_server.InShipInterior("Ada"));
        }

        _server.KillPlayerForTest("Ada");

        Assert.Equal(spot.BodyId, ada.CurrentLocationId);
        AssertShipOn("Ada", spot);
        AssertAtTheShip(ada);
    }

    [Fact]
    public void AnotherShipOfTheFleet_StandsOnTheSameSpot()
    {
        var ada = _server.AddLocalPlayer("Ada");
        ada.State.InstantBuild = true;
        ada.State.UnlockedBlueprints.Add("ship_hauler");
        var spot = Land(ada, 60);
        var before = _server.LandedShipBoundsForTest("Ada").Size;
        var (ok, hauler) = _server.CraftShip("Ada", "hauler");
        Assert.True(ok);

        Assert.True(_server.SwitchShip(hauler));

        Assert.NotEqual(before, _server.LandedShipBoundsForTest("Ada").Size);
        AssertShipOn("Ada", spot);
    }

    [Fact]
    public void WakingUpInAHomeOnTheSameBody_LeavesTheShipOnItsSpot()
    {
        var ada = _server.AddLocalPlayer("Ada");
        var spot = Land(ada, 60);
        MakeHome(ada, spot);
        _server.EnterSpace("Ada"); // the way back is a whole world change, which places the ship again

        _server.KillPlayerForTest("Ada");
        _server.ChooseRespawn("Ada", useCustomSpawn: true);

        Assert.Equal(ada.State.CustomSpawnPoint, ada.State.Position);
        AssertShipOn("Ada", spot);
    }

    [Fact]
    public void WakingUpInAHomeOnAnotherBody_BringsTheShipThere_AndGivesTheSpotUp()
    {
        var ada = _server.AddLocalPlayer("Ada");
        string home = ada.CurrentLocationId;
        MakeHome(ada, new FreeLandingSpot(home, Beside(60), 0, 0));
        var other = _server.Galaxy.AllBodies().First(b => b.Id != home && b.Kind == CelestialKind.Planet
            && b.SystemId == _server.Galaxy.FindBody(home)!.SystemId && !string.IsNullOrEmpty(b.PlanetType));
        _server.Travel("Ada", other.Id);
        Assert.Equal(other.Id, ada.CurrentLocationId);
        Land(ada, 60);
        ada.State.AboardShip = false;

        _server.KillPlayerForTest("Ada");
        _server.ChooseRespawn("Ada", useCustomSpawn: true);

        Assert.Equal(home, ada.CurrentLocationId);
        Assert.Null(ada.AssignedFreeSpot);
        Assert.InRange(ada.AssignedPadIndex, 0, _server.LandingPadCenters.Count - 1);
        var pad = _server.LandingPadForTest(ada.AssignedPadIndex);
        var anchor = _server.ShipAnchorOf("Ada");
        Assert.Equal((pad.X, pad.Z), (anchor.X, anchor.Z));
    }

    [Fact]
    public void AWalkThroughTheShipInOrbit_KeepsTheSpot()
    {
        var ada = _server.AddLocalPlayer("Ada");
        var spot = Land(ada, 60);
        _server.EnterSpace("Ada");

        _server.EnterShipInterior("Ada");
        Assert.Equal(spot, ada.AssignedFreeSpot);
        _server.ExitShipToFlight("Ada");
        Assert.True(_server.InSpace("Ada"));
        Assert.Equal(spot, ada.AssignedFreeSpot);
        _server.KillPlayerForTest("Ada");
        AssertShipOn("Ada", spot);
    }

    [Fact]
    public void ATripThatNeverTakesOff_LeavesTheShipOnItsSpot()
    {
        var ada = _server.AddLocalPlayer("Ada");
        var spot = Land(ada, 60);
        string system = _server.Galaxy.FindBody(spot.BodyId)!.SystemId;
        var other = _server.Galaxy.AllBodies().First(b => b.Id != spot.BodyId && b.SystemId == system && !string.IsNullOrEmpty(b.PlanetType));
        ada.State.LandedBodies.Add(other.Id);
        ada.State.AboardShip = false; // the map trip claims a pad over there first, and then nobody is at the helm

        _server.HandlePayloadForTest(ada.ConnectionId, NetCodec.Encode(new TravelIntent { DestinationBodyId = other.Id }));

        Assert.False(_server.InSpace("Ada"));
        Assert.Equal(spot.BodyId, ada.CurrentLocationId);
        AssertShipOn("Ada", spot);
    }

    [Fact]
    public void LandingOnAPad_GivesTheSpotUp()
    {
        var ada = _server.AddLocalPlayer("Ada");
        var spot = Land(ada, 60);
        _server.EnterSpace("Ada");

        _server.LandOnBody("Ada", string.Empty, 1);

        Assert.Equal(new PadClaim(1, string.Empty, string.Empty), ada.Claim);
        var pad = _server.LandingPadForTest(1);
        Assert.Equal((pad.X, pad.Z), (_server.ShipAnchorOf("Ada").X, _server.ShipAnchorOf("Ada").Z));
        Assert.NotEqual(spot.X, pad.X);
    }

    [Fact]
    public void ASpotWithAnotherHullOnIt_SendsTheShipSomewhereElse()
    {
        var spot = Land(_server.AddLocalPlayer("Ada"), 60);
        var ben = _server.AddLocalPlayer("Ben");
        ben.HoldFreeSpot(spot);

        _server.LandFromAirForTest(ben, Shared.Story.GameEventKeys.AirLandedFree);

        AssertShipOn("Ada", spot);
        Assert.NotEqual(spot, ben.AssignedFreeSpot);
        Assert.True(ben.AssignedFreeSpot is not null || ben.AssignedPadIndex >= 0);
        var (a, size) = _server.LandedShipBoundsForTest("Ada");
        var (b, _) = _server.LandedShipBoundsForTest("Ben");
        Assert.True(Math.Abs(a.X - b.X) >= size.X || Math.Abs(a.Z - b.Z) >= size.Z);
    }

    [Fact]
    public void TwoPlayers_StandAtTheirOwnHeights()
    {
        var ada = _server.AddLocalPlayer("Ada");
        var low = Land(ada, 60);
        var ben = _server.AddLocalPlayer("Ben");
        var high = Land(ben, 100, raise: 6);

        AssertShipOn("Ada", low);
        AssertShipOn("Ben", high);
        AssertAtTheShip(ada);
        AssertAtTheShip(ben);
        _server.EnterSpace("Ada");
        _server.KillPlayerForTest("Ada"); // placed while Ben's spot is known too
        AssertShipOn("Ada", low);
    }

    [Fact]
    public void ASpotOnTheSeamOfTheMap_IsOneSpot()
    {
        var ada = _server.AddLocalPlayer("Ada");
        int around = _server.World.Circumference;
        var spot = LandAt(ada, around - 2, 80, raise: 3);

        AssertShipOn("Ada", spot);
        ada.HoldFreeSpot(spot with { X = -2 }); // the same column, written the other way round
        _server.EnterSpace("Ada");
        _server.KillPlayerForTest("Ada");

        Assert.Equal(spot.DeckY + 1, _server.LandedShipBoundsForTest("Ada").Origin.Y);
        AssertAtTheShip(ada);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)] // a save from when ships were stamped into the ground: its one-time cleaning must not start here
    public void WhatIsBuiltBesideTheShip_Stays(bool oldSave)
    {
        var ada = _server.AddLocalPlayer("Ada");
        var spot = Land(ada, 60);
        var (origin, size) = _server.LandedShipBoundsForTest("Ada");
        var stone = TestContent.Shared.GetBlock("stone")!.NumericId;
        var wall = new Vector3i(origin.X + size.X + 2, spot.DeckY + 1, origin.Z + 1);
        var under = new Vector3i(spot.X, spot.DeckY - 1, spot.Z);
        _server.World.SetBlock(wall, stone, owner: "Ada");
        Assert.False(_server.World.GetBlock(under).IsAir);
        _server.Metadata.CreatedWithShipObjects = !oldSave;

        _server.Stop();
        _server = Open();
        _server.AddLocalPlayer("Ada");
        _server.EnterSpace("Ada");
        _server.KillPlayerForTest("Ada");

        AssertShipOn("Ada", spot);
        Assert.Equal(stone.Value, _server.World.GetBlock(wall).Value);
        Assert.Equal(stone.Value, _server.World.GetBlock(under).Value);
    }

    private SvGameServer Open()
    {
        var config = new ServerConfig
        {
            WorldName = "freespot",
            Seed = 3,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            ViewDistanceChunks = 1,
        }.Lean();
        config.Rules.FreeSpaceFlight = true;
        var server = new SvGameServer(config, TestContent.Shared, new RecordingTransport(), _repo);
        server.Start();
        return server;
    }

    /// <summary>A column so far beside the first pad.</summary>
    private int Beside(int dx) => _server.LandingPadForTest(0).X + dx;

    private FreeLandingSpot Land(PlayerSession who, int dx, int raise = 1) => LandAt(who, Beside(dx), _server.LandingPadForTest(0).Z, raise);

    /// <summary>Lays a flat stone field above the ground, clears the air over it and lands the player's ship there.</summary>
    private FreeLandingSpot LandAt(PlayerSession who, int cx, int cz, int raise)
    {
        const int half = 9;
        int top = Field(who, cx, cz, half, raise);
        var spot = new FreeLandingSpot(who.CurrentLocationId, cx, top + 1, cz);
        who.HoldFreeSpot(spot);
        _server.LandFromAirForTest(who, Shared.Story.GameEventKeys.AirLandedFree);
        return spot;
    }

    private int Field(PlayerSession who, int cx, int cz, int half, int raise)
    {
        _server.ServeForTest(who);
        int top = int.MinValue;
        for (int dx = -half; dx <= half; dx += 3)
        {
            for (int dz = -half; dz <= half; dz += 3)
            {
                top = Math.Max(top, _server.SurfaceHeightForTest(cx + dx, cz + dz) + raise);
            }
        }

        var stone = TestContent.Shared.GetBlock("stone")!.NumericId;
        for (int dx = -half; dx <= half; dx++)
        {
            for (int dz = -half; dz <= half; dz++)
            {
                for (int y = top - 3; y <= top + 10; y++)
                {
                    _server.World.SetBlock(new Vector3i(cx + dx, y, cz + dz), y <= top ? stone : Shared.Primitives.BlockId.Air);
                }
            }
        }

        return top;
    }

    /// <summary>A heal tank as home, a few steps beside the ship's spot (on a field of its own when no ship stands there yet).</summary>
    private void MakeHome(PlayerSession who, FreeLandingSpot near)
    {
        int y = near.DeckY > 0 ? near.DeckY : Field(who, near.X, _server.LandingPadForTest(0).Z, 9, 1) + 1;
        int z = near.DeckY > 0 ? near.Z : _server.LandingPadForTest(0).Z;
        var cell = new Vector3i(near.X + 8, y, z);
        _server.World.SetBlock(cell, TestContent.Shared.GetBlock("heal_tank")!.NumericId);
        who.State.AboardShip = false;
        who.State.Position = new Vector3f(cell.X - 0.5f, y, cell.Z + 0.5f);
        _server.SetSpawnPoint(who.State.PlayerId, cell.X, cell.Y, cell.Z);
        Assert.Equal(who.CurrentLocationId, who.State.CustomSpawnBodyId);
        who.State.AboardShip = true;
    }

    private void AssertShipOn(string player, FreeLandingSpot spot)
    {
        var who = _server.Sessions.Values.Single(s => s.State.PlayerId == player);
        Assert.Equal(spot, who.AssignedFreeSpot);
        _server.ServeForTest(who);
        Assert.Contains(player, _server.PlacedHullOwnersForTest());
        var (origin, size) = _server.LandedShipBoundsForTest(player);
        Assert.Equal(new Vector3i(spot.X - size.X / 2, spot.DeckY + 1, spot.Z - size.Z / 2), origin);
    }

    private void AssertAtTheShip(PlayerSession who)
    {
        _server.ServeForTest(who);
        var (origin, size) = _server.LandedShipBoundsForTest(who.State.PlayerId);
        var p = who.State.RespawnPoint;
        Assert.InRange(p.X, origin.X, origin.X + size.X);
        Assert.InRange(p.Y, origin.Y, origin.Y + size.Y);
        Assert.InRange(p.Z, origin.Z, origin.Z + size.Z);
        Assert.Equal(p, who.State.Position);
    }
}
