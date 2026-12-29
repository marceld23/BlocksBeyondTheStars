// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The legs and the ramp of a ship that stands on a real world (#4796): what is sent, what nobody can build on, and that they
/// follow the hull.</summary>
public sealed class LandingGearServerTests
{
    [Fact]
    public void AShipOnOpenGround_SendsItsLegsAndItsRamp()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        w.Land(ada, x, z, top);

        var ship = w.Told<LandedShipState>(ada).Last(m => m.PlayerId == "Ada" && !m.Removed);
        Assert.Equal(16, ship.GearLegs.Length);
        Assert.NotEmpty(ship.GearCells);
        Assert.Equal(0, ship.GearCells.Length % 5);
        Assert.False(ship.GearLadder);
        for (int i = 0; i < ship.GearLegs.Length; i += 4)
        {
            Assert.Equal((-1, 1), (ship.GearLegs[i + 2], ship.GearLegs[i + 3]));
        }
    }

    [Fact]
    public void OnAPad_ThereAreNoLegs_ButAStep()
    {
        using var w = new LandingBench();
        w.Server.AddLocalPlayer("Ada");

        var gear = w.Server.LandingGearForTest("Ada")!;

        Assert.Empty(gear.Legs);
        Assert.False(gear.IsLadder);
        Assert.All(gear.Ramp, c => Assert.Equal(0, c.Y));
        Assert.NotEmpty(gear.Ramp);
    }

    [Fact]
    public void NobodyBuildsOnTheRampOrTheLegs_ButBesideThem()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        w.Land(ada, x, z, top);
        var origin = w.Server.ShipOriginOf("Ada");
        var gear = w.Server.LandingGearForTest("Ada")!;
        var step = gear.Ramp[^1];
        ada.State.InstantBuild = true;
        ada.State.AboardShip = false;
        ada.State.Position = new Vector3f(origin.X + step.X + 0.5f, top + 1, origin.Z + step.Z - 2.5f);

        var cell = new Vector3i(origin.X + step.X, origin.Y + step.Y, origin.Z + step.Z);
        Assert.True(w.Server.IsGearCellForTest(cell));
        Assert.True(w.Server.IsGearCellForTest(new Vector3i(cell.X - w.Around, cell.Y, cell.Z + w.Period)));
        w.Server.PlaceBlock("Ada", cell.X, cell.Y, cell.Z, "stone");
        Assert.Equal(0, w.At(cell.X, cell.Y, cell.Z));
        Assert.Contains(w.Told<ActionRejected>(ada), r => r.Reason == "@srv.place.no_ship_interior");
        Assert.All(gear.Legs, l => Assert.True(w.Server.IsGearCellForTest(new Vector3i(origin.X + l.X, origin.Y + l.TopY, origin.Z + l.Z))));
        Assert.False(w.Server.IsGearCellForTest(new Vector3i(cell.X, cell.Y, cell.Z - 1)));
    }

    [Fact]
    public void WhoStandsOnTheRampOrClimbsBesideTheShip_StaysThere()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        w.Land(ada, x, z, top);
        var origin = w.Server.ShipOriginOf("Ada");
        ada.AwaitingSpawnAdopt = false;
        foreach (var cell in w.Server.LandingGearForTest("Ada")!.Ramp)
        {
            int notices = w.Told<RespawnNotice>(ada).Count;
            var at = new Vector3f(origin.X + cell.X + 0.5f, origin.Y + cell.Y + 0.5f, origin.Z + cell.Z + 0.5f);
            w.Server.HandlePayloadForTest(ada.ConnectionId, Networking.NetCodec.Encode(new MoveIntent { X = at.X, Y = at.Y, Z = at.Z, Climbing = true }));
            w.Tick(4);
            Assert.Equal(at, ada.State.Position);
            Assert.Equal(notices, w.Told<RespawnNotice>(ada).Count);
        }
    }

    [Fact]
    public void APitDugInFrontOfTheHatch_GetsALadder()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 16);
        w.Land(ada, x, z, top);
        var origin = w.Server.ShipOriginOf("Ada");
        for (int dx = -1; dx <= 5; dx++)
        {
            for (int dz = 1; dz <= 12; dz++)
            {
                for (int y = top - 9; y <= top; y++)
                {
                    w.Set(origin.X + dx, y, origin.Z - dz, string.Empty);
                }
            }
        }

        w.Reopen();
        w.Server.AddLocalPlayer("Ada");

        var gear = w.Server.LandingGearForTest("Ada")!;
        Assert.True(gear.IsLadder);
        Assert.Equal(12, gear.Ramp.Count); // from the doorstep two cells over the field down to the floor ten cells under it
    }

    [Fact]
    public void AKerbInFrontOfTheHatch_IsWhereTheRampEnds_AndItStays()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        var origin = w.Land(ada, x, z, top) is var spot ? new Vector3i(x - 2, spot.DeckY + 1, z - 3) : default;
        for (int dx = 0; dx < 5; dx++)
        {
            w.Set(origin.X + dx, top + 1, origin.Z - 2, "stone", owner: "Ada");
        }

        w.Reopen();
        w.Server.AddLocalPlayer("Ada");

        var gear = w.Server.LandingGearForTest("Ada")!;
        Assert.False(gear.IsLadder);
        Assert.All(gear.Ramp, c => Assert.Equal((0, -1), (c.Y, c.Z)));
        Assert.All(Enumerable.Range(0, 5), dx => Assert.Equal(LandingBench.Block("stone").Value, w.At(origin.X + dx, top + 1, origin.Z - 2)));
    }

    [Fact]
    public void AHullThatChanges_GetsNewGear_OnceItsOwnerIsDone()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (x, z) = w.Place;
        int top = w.Field(x, z, 14);
        w.Land(ada, x, z, top);
        int before = Ships();
        w.Tick(10);
        Assert.Equal(before, Ships());

        w.Server.TouchShipForTest("Ada", new Vector3i(1, -1, 1));
        w.Tick(1);
        Assert.Equal(before, Ships());
        w.Tick(6);

        Assert.Equal(before + 1, Ships());
        Assert.DoesNotContain(w.Server.LandingGearForTest("Ada")!.Legs, l => l.X == 1 && l.Z == 1); // it rests on the new block
        w.Tick(10);
        Assert.Equal(before + 1, Ships());

        int Ships() => w.Wire.Sent.Select(m => m.Msg).OfType<LandedShipState>().Count(m => m.PlayerId == "Ada" && !m.Removed);
    }

    [Fact]
    public void AShipInItsOwnInterior_HasNoGear()
    {
        using var w = new LandingBench();
        w.Server.AddLocalPlayer("Ada");
        w.Server.EnterSpace("Ada");
        w.Server.EnterShipInterior("Ada");

        Assert.Empty(w.Server.LandingGearForTest("Ada")!.Legs);
        Assert.Empty(w.Server.LandingGearForTest("Ada")!.Ramp);
    }
}
