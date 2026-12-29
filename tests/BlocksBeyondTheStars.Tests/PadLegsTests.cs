// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A ship on a landing pad stands on its legs like on open ground (#4797): how high, when it stays flat, and that whoever is in
/// it comes along.</summary>
public sealed class PadLegsTests
{
    private const int Raised = 1 + LandingSpotRules.StrutClearance;

    // ------------------------------------------------------------------ on every kind of pad

    [Fact]
    public void OnAnOldPad_TheShipStandsOnItsLegs_WithARampOfTwoSteps()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");

        Assert.Equal(PadOf(w, ada).Y + Raised, w.Server.ShipOriginOf("Ada").Y);
        AssertStandsOnLegs(w.Server);
        Assert.True(Stands(w, ada));
    }

    [Fact]
    public void EveryShipWithADoor_StandsOnItsLegs()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        ada.State.InstantBuild = true;
        var flat = new List<string>();
        foreach (var (key, def) in TestContent.Shared.Ships)
        {
            if (string.IsNullOrEmpty(def.RequiredBlueprint) || key == StarDart.Key)
            {
                continue;
            }

            Fly(w, ada, key);
            if (w.Server.ShipOriginOf("Ada").Y != PadOf(w, ada).Y + Raised || w.Server.LandingGearForTest("Ada") is not { IsLadder: false, Legs.Count: > 0, Ramp.Count: > 0 })
            {
                flat.Add(key);
            }
        }

        Assert.Empty(flat);
    }

    [Fact]
    public void OnTheWayToAPad_EveryHeightIsTheOneOfTheParkedShip()
    {
        using var arena = new FlightArena();
        arena.LiftOff(arena.Ada);
        arena.Server.ServeForTest(arena.Bea);
        int pad = Enumerable.Range(0, arena.Server.LandingPadCount).First(i => i != arena.Ada.AssignedPadIndex && i != arena.Bea.AssignedPadIndex
            && arena.Server.TryClaimPadForTest(arena.Bea, i).Reason.Length == 0);
        arena.Say(arena.Ada, new PadApproachIntent { Kind = PadApproachKinds.Reserve, PadIndex = pad });
        LandAndCompare(arena, new PadApproachIntent { Kind = PadApproachKinds.TouchDown, PadIndex = pad }, arena.Server.LandingPadForTest(pad).Y);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnABasePad_AndOnACityField_Too(bool city)
    {
        using var arena = new FlightArena();
        var bea = arena.Bea.State.Position.ToBlock();
        var core = new Vector3i(bea.X + 60, 220, bea.Z + 60);
        var pad = city ? new Vector3i(core.X + 10, core.Y, core.Z + 10) : new Vector3i(core.X + 20, core.Y, core.Z);
        for (int dx = -8; dx <= 8; dx++)
        {
            for (int dz = -8; dz <= 8; dz++)
            {
                arena.Server.World.SetBlock(new Vector3i(pad.X + dx, pad.Y, pad.Z + dz), LandingBench.Block("stone"));
            }
        }

        if (city)
        {
            arena.Server.ServeForTest(arena.Ada);
            arena.Server.RegisterSpaceportForTest("Port Vale", core, 60, pad);
            VisitCity(arena, core);
        }
        else
        {
            arena.Server.ServeForTest(arena.Bea);
            arena.Server.PlaceBaseForTest(arena.Bea, core);
            arena.Server.World.SetBlock(core, LandingBench.Block("base_core"));
            Assert.Null(arena.Server.PlaceBasePadForTest(arena.Bea, pad));
            arena.Server.SetBasePadForTest(arena.Bea, pad, "Pad", BasePadAccess.Everyone);
        }

        arena.LiftOff(arena.Ada);
        arena.Say(arena.Ada, new PadApproachIntent { HasPadCell = true, PadCellX = pad.X, PadCellY = pad.Y, PadCellZ = pad.Z, Kind = PadApproachKinds.Reserve });
        LandAndCompare(arena,
            new PadApproachIntent { HasPadCell = true, PadCellX = pad.X, PadCellY = pad.Y, PadCellZ = pad.Z, Kind = PadApproachKinds.TouchDown }, pad.Y);
    }

    /// <summary>The ground under the hull is free for the feet only: who gets off a vehicle beside the ship, or a guest, is never put there.</summary>
    [Fact]
    public void NobodyIsPutUnderTheHull()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (px, py, pz) = PadOf(w, ada);

        Assert.True(w.Server.World.GetBlock(new Vector3i(px, py + 1, pz)).IsAir);
        Assert.Null(w.Server.NpcStandableSpotForTest(px, py + 1, pz));
        var (origin, _) = w.Server.LandedShipBoundsForTest("Ada");
        Assert.NotNull(w.Server.NpcStandableSpotForTest(origin.X - 2, py + 1, pz)); // beside it as ever
    }

    [Fact]
    public void AnAdminsJumpToThePad_EndsOnTheDeck()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var target = w.Server.TeleportTargetsForTest("Ada").Single(t => t.Kind == "pad" && t.Number == ada.AssignedPadIndex + 1);

        Assert.Equal(w.Server.ShipOriginOf("Ada").Y + 1, target.Position.Y);
    }

    // ------------------------------------------------------------------ flat

    [Fact]
    public void ForAnOlderClient_TheShipStandsFlat()
    {
        using var w = new LandingBench();
        var ada = JoinOlder(w);

        Assert.Equal(PadOf(w, ada).Y + 1, w.Server.ShipOriginOf("Ada").Y);
        Assert.Empty(w.Server.LandingGearForTest("Ada")!.Legs);
        Assert.Equal(new[] { 0 }, w.Server.LandingGearForTest("Ada")!.Ramp.Select(c => c.Y).Distinct());
    }

    [Fact]
    public void AShipWithoutADoor_StandsAsItDid()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        StarDart.Fly(w.Server, ada);

        Assert.Equal(PadOf(w, ada).Y + 1, w.Server.ShipOriginOf("Ada").Y);
        var gear = w.Server.LandingGearForTest("Ada")!;
        Assert.NotEmpty(gear.Legs); // its belly is a block over the ground by itself
        Assert.All(gear.Legs, l => Assert.Equal(1, l.Length));
        Assert.Empty(gear.Ramp);
    }

    /// <summary>A beam right over a part of the hull that the ground is not read under.</summary>
    [Fact]
    public void UnderABeam_ThatTheRaisedHullWouldReach_TheShipStandsFlat()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        Fly(w, ada, "corvette");
        var (_, py, _) = PadOf(w, ada);
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        Assert.Equal(py + Raised, origin.Y);
        var top = Enumerable.Range(-6, size.X + 12).SelectMany(x => Enumerable.Range(-6, size.Z + 12).Select(z => (X: x, Z: z)))
            .Where(c => c.X < 0 || c.X >= size.X || c.Z >= size.Z) // not in front of the hatch
            .Select(c => (c.X, Y: TopOf(w, ada, c.X, c.Z), c.Z)).First(c => c.Y >= 0);

        w.Set(origin.X + top.X, origin.Y + top.Y, origin.Z + top.Z, "stone", owner: "Ada"); // right over it when it stands flat
        w.Server.ReparkForTest(ada);

        Assert.Equal(py + 1, w.Server.ShipOriginOf("Ada").Y);
    }

    [Fact]
    public void WithAWallBehindTheHatch_TheShipStandsFlat_AndRisesWhenItIsGone()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (_, py, _) = PadOf(w, ada);
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        Wall("stone");
        w.Server.ReparkForTest(ada);
        Assert.Equal(py + 1, w.Server.ShipOriginOf("Ada").Y);
        w.Server.ReparkForTest(ada);
        Assert.Equal(py + 1, w.Server.ShipOriginOf("Ada").Y);

        Wall(string.Empty);
        w.Server.ReparkForTest(ada);
        Assert.Equal(py + Raised, w.Server.ShipOriginOf("Ada").Y);

        void Wall(string block)
        {
            for (int x = -2; x < size.X + 2; x++)
            {
                for (int y = py + 1; y <= py + 4; y++)
                {
                    w.Set(origin.X + x, y, origin.Z - 2, block, owner: "Ada");
                }
            }
        }
    }

    // ------------------------------------------------------------------ the same height every time

    [Theory]
    [InlineData(0, 0, 2)] // a block under the belly fills the room there
    [InlineData(3, 1, 3)] // a yard paved one course high
    public void EveryJoin_FindsTheSameHeight(int half, int courses, int expected)
    {
        using var w = new LandingBench();
        var (px, py, pz) = PadOf(w, w.Server.AddLocalPlayer("Ada"));
        for (int dx = -half - 1; dx <= half + 1; dx++)
        {
            for (int dz = -half - 2; dz <= half + 2; dz++)
            {
                if (courses > 0 || (dx, dz) == (0, 0))
                {
                    w.Set(px + dx, py + 1, pz + dz, "stone", owner: "Ada");
                }
            }
        }

        for (int i = 0; i < 3; i++)
        {
            w.Reopen();
            var ada = w.Server.AddLocalPlayer("Ada");
            Assert.Equal(py + expected, w.Server.ShipOriginOf("Ada").Y);
            Assert.True(Stands(w, ada));
        }
    }

    // ------------------------------------------------------------------ who is in it

    /// <summary>Every save from before the legs, and one that an older client played last.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoWasSavedAboard_WakesUpOnTheSameDeck_WhenTheShipStandsHigherOrLower(bool higher)
    {
        using var w = new LandingBench();
        var before = higher ? JoinOlder(w) : w.Server.AddLocalPlayer("Ada");
        int was = w.Server.ShipOriginOf("Ada").Y;
        var saved = before.State.Position;
        Assert.True(before.State.AboardShip);
        Assert.True(Stands(w, before));

        w.Reopen();
        var now = higher ? w.Server.AddLocalPlayer("Ada") : JoinOlder(w);

        int up = w.Server.ShipOriginOf("Ada").Y - was;
        Assert.Equal(higher ? 1 : -1, up);
        Assert.Equal(new Vector3f(saved.X, saved.Y + up, saved.Z), now.State.Position);
        Assert.True(Stands(w, now));
    }

    [Fact]
    public void WhoWasSavedBesideTheShip_StaysThere_AndWhoStoodWhereTheRampComesOut_IsOnIt()
    {
        using var w = new LandingBench();
        var ada = JoinOlder(w);
        var origin = w.Server.ShipOriginOf("Ada");
        int feet = PadOf(w, ada).Y + 1;
        var beside = new Vector3f(origin.X - 2.5f, feet, origin.Z + 2.5f);
        Save(beside);
        Assert.Equal(beside, w.Server.AddLocalPlayer("Ada").State.Position);

        w.Reopen();
        ada = JoinOlder(w);
        Save(new Vector3f(origin.X + 2.5f, feet, origin.Z - 1.5f)); // the second step
        ada = w.Server.AddLocalPlayer("Ada");
        Assert.InRange(ada.State.Position.Y, feet + 0.5f, feet + 0.7f);
        Assert.Equal((origin.X + 2.5f, origin.Z - 1.5f), (ada.State.Position.X, ada.State.Position.Z));

        void Save(Vector3f at)
        {
            ada.State.AboardShip = false;
            ada.State.Position = at;
            w.Reopen();
        }
    }

    [Fact]
    public void WhenAShipRises_AVisitorComesAlong_AndNobodyBesideItMoves()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (bea, cleo) = (w.Server.AddLocalPlayer("Bea"), w.Server.AddLocalPlayer("Cleo"));
        ada.ClientFeatures.Remove(ClientFeatures.AtmosphereFlight1);
        w.Server.ReparkForTest(ada);
        var origin = w.Server.ShipOriginOf("Ada");
        var tank = w.Server.HealTank;
        var beside = new Vector3f(origin.X - 1.5f, origin.Y, origin.Z + 2.5f);
        (bea.State.Position, cleo.State.Position) = (tank, beside);
        int told = w.Told<RespawnNotice>(cleo).Count;

        ada.ClientFeatures.Add(ClientFeatures.AtmosphereFlight1);
        w.Server.ReparkForTest(ada);

        Assert.Equal(origin.Y + 1, w.Server.ShipOriginOf("Ada").Y);
        Assert.Equal(new Vector3f(tank.X, tank.Y + 1, tank.Z), bea.State.Position);
        Assert.Equal(bea.State.Position.Y, w.Told<RespawnNotice>(bea)[^1].Y);
        Assert.Equal(beside, cleo.State.Position);
        Assert.Equal(told, w.Told<RespawnNotice>(cleo).Count);
    }

    // ------------------------------------------------------------------ legs and weather

    /// <summary>A ship longer than its pad stands over lower ground there.</summary>
    [Fact]
    public void OverAnEdge_ALegReachesDownFourBlocks_AndNoFurther()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (_, py, _) = PadOf(w, ada);
        var origin = w.Server.ShipOriginOf("Ada");
        var legs = w.Server.LandingGearForTest("Ada")!.Legs;
        Assert.Equal(4, legs.Count);
        Dig(legs[0], LandingSpotRules.MaxStep);
        Dig(legs[1], LandingSpotRules.MaxStep + 1);

        w.Server.ReparkForTest(ada);

        Assert.Equal(origin, w.Server.ShipOriginOf("Ada"));
        Assert.Equal(new[] { legs[0] with { Length = LandingSpotRules.StrutClearance + LandingSpotRules.MaxStep }, legs[2], legs[3] },
            w.Server.LandingGearForTest("Ada")!.Legs);

        void Dig(GearLeg leg, int deep)
        {
            for (int y = py; y > py - deep; y--)
            {
                w.Set(origin.X + leg.X, y, origin.Z + leg.Z, string.Empty);
            }

            w.Set(origin.X + leg.X, py - deep, origin.Z + leg.Z, "stone");
        }
    }

    [Fact]
    public void NoSnowLies_UnderTheShip()
    {
        using var w = new LandingBench();
        var ada = w.Server.AddLocalPlayer("Ada");
        var (origin, size) = w.Server.LandedShipBoundsForTest("Ada");
        ada.State.AboardShip = false;
        ada.State.Position = new Vector3f(origin.X + 40.5f, origin.Y + 30f, origin.Z + 0.5f);

        Assert.False(w.Server.SnowSurfaceForTest(origin.X + (size.X / 2), origin.Y + 2, origin.Z + (size.Z / 2), out var under), $"snow at {under}");
    }

    // ------------------------------------------------------------------ helpers

    private static (int X, int Y, int Z) PadOf(LandingBench w, PlayerSession who) => w.Server.LandingPadForTest(who.AssignedPadIndex);

    /// <summary>A client from before the flight over planets: it says nothing about it when it joins.</summary>
    private static PlayerSession JoinOlder(LandingBench w)
    {
        w.Server.HandlePayloadForTest(77, NetCodec.Encode(new JoinRequest { ContentFingerprint = TestJoin.Fingerprint, PlayerName = "Ada" }));
        var ada = w.Server.Sessions.Values.Single(s => s.State.PlayerId == "Ada");
        Assert.False(ada.SupportsAtmosphereFlight);
        w.Server.ServeForTest(ada);
        return ada;
    }

    private static void Fly(LandingBench w, PlayerSession who, string ship)
    {
        who.State.UnlockedBlueprints.Add(TestContent.Shared.GetShip(ship)!.RequiredBlueprint!);
        who.State.InstantBuild = true;
        var (ok, id) = w.Server.CraftShip("Ada", ship);
        Assert.True(ok, id);
        Assert.True(w.Server.SwitchShip(id));
    }

    /// <summary>The highest cell of a hull over a column outside its design box, or −1.</summary>
    private static int TopOf(LandingBench w, PlayerSession who, int x, int z)
    {
        var cells = w.Told<LandedShipState>(who).Last(m => m.PlayerId == "Ada" && !m.Removed);
        int top = -1;
        for (int i = 0; i < cells.X.Length; i++)
        {
            top = cells.X[i] == x && cells.Z[i] == z ? Math.Max(top, cells.Y[i]) : top;
        }

        return top;
    }

    /// <summary>The player has a floor of their ship right under the feet and room for the body.</summary>
    private static bool Stands(LandingBench w, PlayerSession who)
    {
        w.Server.ServeForTest(who);
        var ship = w.Told<LandedShipState>(who).Last(m => m.PlayerId == "Ada" && !m.Removed);
        var cells = Enumerable.Range(0, ship.X.Length).Select(i => new Vector3i(ship.X[i], ship.Y[i], ship.Z[i])).ToHashSet();
        var origin = w.Server.ShipOriginOf("Ada");
        var at = who.State.Position.ToBlock();
        var feet = new Vector3i(WorldConstants.WrapDeltaX(at.X - origin.X, w.Around), at.Y - origin.Y, WorldConstants.WrapDeltaZ(at.Z - origin.Z, w.Around));
        return !cells.Contains(feet) && !cells.Contains(new Vector3i(feet.X, feet.Y + 1, feet.Z)) && cells.Contains(new Vector3i(feet.X, feet.Y - 1, feet.Z));
    }

    private static void AssertStandsOnLegs(GameServer.GameServer server)
    {
        var gear = server.LandingGearForTest("Ada")!;
        Assert.Equal(4, gear.Legs.Count);
        Assert.All(gear.Legs, l => Assert.Equal((-1, 1), (l.TopY, l.Length)));
        Assert.False(gear.IsLadder);
        Assert.Equal(new[] { (0, -1), (-1, -2) }, gear.Ramp.Select(c => (c.Y, c.Z)).Distinct());
    }

    /// <summary>The pilot goes where the reservation said and lands: the answer, the ship, and what the others are shown agree.</summary>
    private static void LandAndCompare(FlightArena arena, PadApproachIntent touchDown, int ground)
    {
        var rest = arena.Transport.To<PadReservation>(arena.Ada)[^1];
        Assert.True(rest.Ok, rest.Reason);
        Assert.Equal(ground + Raised, rest.Y);
        arena.Ada.State.Position = new Vector3f(rest.X, rest.Y + 20f, rest.Z);
        arena.Hush();
        arena.Say(arena.Ada, touchDown);

        Assert.Empty(arena.Log.Errors);
        Assert.False(arena.Ada.Flight.Airborne);
        arena.AssertAboardTheParkedShip(arena.Ada);
        Assert.Equal(rest.Y, arena.Server.ShipOriginOf("Ada").Y);
        var shown = Assert.Single(arena.Transport.To<ShipTransitFx>(arena.Bea), m => m.Landing && m.PlayerId == "Ada");
        Assert.Equal(rest.Y - 1f, shown.Y);
        AssertStandsOnLegs(arena.Server);
    }

    private static void VisitCity(FlightArena arena, Vector3i corner)
    {
        var walker = arena.Ada.State.Position;
        arena.Ada.State.Position = new Vector3f(corner.X + 5, corner.Y + 1, corner.Z + 5);
        arena.Server.TickCityPortVisitsForTest();
        arena.Ada.State.Position = walker;
    }
}
