// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A pilot in the air chooses an old pad, a base pad or a city field (#4797): it is kept for them while they fly there,
/// players and traders find it taken, and it is given back when they do not come.</summary>
public sealed class PadApproachTests : IDisposable
{
    private const string Taken = "@srv.land.pad_taken";

    private readonly FlightArena _arena = new();

    private PlayerSession Ada => _arena.Ada;

    private PlayerSession Bea => _arena.Bea;

    public void Dispose() => _arena.Dispose();

    // ------------------------------------------------------------------ the reservation

    [Fact]
    public void AReservedPad_IsTaken_ForPlayersAndTraders_AndEverybodySeesWhose()
    {
        _arena.LiftOff(Ada);
        Assert.True(_arena.Server.LandTraderForTest(_arena.Home));
        int pad = _arena.Server.LandedTraderPadForTest(_arena.Home); // where a trader goes when nobody else wants the pad
        Assert.True(_arena.Server.ReleaseLandedTraderRecordForTest(_arena.Home));
        _arena.Hush();

        var answer = Reserve(pad);
        Assert.True(answer.Ok, answer.Reason);
        Assert.Equal((pad, false, 90f), (answer.PadIndex, answer.HasPadCell, answer.SecondsLeft));

        _arena.Server.ServeForTest(Bea);
        Assert.Equal((-1, Taken), _arena.Server.TryClaimPadForTest(Bea, pad));
        Assert.True(_arena.Server.LandTraderForTest(_arena.Home));
        Assert.NotEqual(pad, _arena.Server.LandedTraderPadForTest(_arena.Home));

        var seen = PadIn(Bea, pad);
        Assert.Equal((true, false, "Ada"), (seen.Occupied, seen.Mine, seen.Occupant));
        var own = PadIn(Ada, pad);
        Assert.Equal((false, true), (own.Occupied, own.Mine));
    }

    [Fact]
    public void AReservation_RunsOutAfter90Seconds_WithoutAWord()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        Assert.True(Reserve(pad).Ok);
        _arena.Hush();
        _arena.Tick(89, 0.5);
        Assert.Empty(_arena.Transport.To<PadReservation>(Ada));
        Assert.Equal(Taken, Claim(Bea, pad));

        _arena.Tick(2, 0.5);
        var lost = Assert.Single(_arena.Transport.To<PadReservation>(Ada));
        Assert.Equal((false, string.Empty, pad), (lost.Ok, lost.Reason, lost.PadIndex));
        Assert.False(PadIn(Bea, pad).Occupied);
        Assert.Equal(string.Empty, Claim(Bea, pad));
        Assert.True(Ada.Flight.Airborne);
    }

    [Fact]
    public void ARenewedReservation_GoesOn_AndTellsNobodyAgain()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        Assert.True(Reserve(pad).Ok);
        for (int i = 0; i < 4; i++)
        {
            _arena.Tick(AtmosphereFlightRules.ReservationRenewSeconds, 0.5);
            _arena.Hush();
            Assert.Equal(90f, Reserve(pad).SecondsLeft);
            Assert.Empty(_arena.Transport.To<LandingPadList>(Bea));
        }

        Assert.Equal(Taken, Claim(Bea, pad));
    }

    [Fact]
    public void AnotherPad_ReplacesTheFirst_AndARefusalLeavesNone()
    {
        _arena.LiftOff(Ada);
        int first = FreePad(), second = FreePad(1);
        Assert.True(Reserve(first).Ok);
        Assert.True(Reserve(second).Ok);
        Assert.Equal(string.Empty, Claim(Bea, first));
        Assert.Equal(Taken, Claim(Bea, second));

        var refused = Reserve(Bea.AssignedPadIndex);
        Assert.Equal((false, Taken), (refused.Ok, refused.Reason));
        Assert.Equal(string.Empty, Claim(Bea, second));
        Assert.Equal("@srv.land.no_pad", Reserve(-1).Reason);
        Assert.Equal("@srv.land.no_pad", Reserve(999).Reason);
    }

    [Fact]
    public void Cancel_FreesThePad_AndTheHeldSpot()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        Assert.True(Reserve(pad).Ok);
        Ada.Flight.HeldSpot = new FreeLandingSpot(_arena.Home, 10, 80, 10);
        _arena.Hush();
        Say(PadApproachKinds.Cancel, pad);
        Assert.Null(Ada.Flight.HeldSpot);
        Assert.False(PadIn(Bea, pad).Occupied);
        Assert.Equal(string.Empty, Claim(Bea, pad));
        Assert.True(Ada.Flight.Airborne);
    }

    [Fact]
    public void APad_TakesThePlaceOfAHeldSpot()
    {
        _arena.LiftOff(Ada);
        Ada.Flight.HeldSpot = new FreeLandingSpot(_arena.Home, 10, 80, 10);
        Assert.True(Reserve(FreePad()).Ok);
        Assert.Null(Ada.Flight.HeldSpot);
    }

    /// <summary>The pilot has a pad reserved and then wants down on open ground: the others see at once that the pad is free.</summary>
    [Fact]
    public void AskingForOpenGround_FreesThePad_ForTheOthersAtOnce()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        Assert.True(Reserve(pad).Ok);
        Assert.True(PadIn(Bea, pad).Occupied);
        _arena.Hush();
        var away = Site(); // over a pad they would mean the pad
        Ada.State.Position = new Vector3f(away.X, Ada.State.Position.Y, away.Z);
        _arena.Say(Ada, new LandHereIntent { X = Ada.State.Position.X, Z = Ada.State.Position.Z });

        Assert.Empty(_arena.Log.Errors);
        Assert.Equal(-1, Ada.Flight.ReservedPadIndex);
        Assert.False(PadIn(Bea, pad).Occupied);
        Assert.Equal(string.Empty, Claim(Bea, pad));
    }

    /// <summary>The pilot climbs into orbit with a pad reserved: the others see at once that it is free.</summary>
    [Fact]
    public void TheEndOfTheFlight_FreesThePad()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        Assert.True(Reserve(pad).Ok);
        _arena.Hush();
        FlightArena.Lift(Ada, Ada.Flight.Ceiling);
        _arena.Say(Ada, new ClimbToOrbitIntent());
        Assert.True(_arena.Server.InSpace("Ada"));
        Assert.False(PadIn(Bea, pad).Occupied);
        Assert.Equal(string.Empty, Claim(Bea, pad));
    }

    [Fact]
    public void WhoDoesNotFly_ReservesNothing()
    {
        int pad = FreePad();
        Say(PadApproachKinds.Reserve, pad);
        Assert.Empty(_arena.Transport.To<PadReservation>(Ada));
        Assert.Equal(string.Empty, Claim(Bea, pad));
    }

    // ------------------------------------------------------------------ the touchdown

    [Fact]
    public void TouchDown_PutsTheShipWhereTheAnswerSaid()
    {
        int home = Ada.AssignedPadIndex;
        _arena.LiftOff(Ada);
        int pad = FreePad();
        var rest = Reserve(pad);
        Assert.Equal(Taken, Claim(Bea, home)); // the place they come from is theirs until they are down
        Above(rest, 40f);
        _arena.Events.Events.Clear();
        Say(PadApproachKinds.TouchDown, pad);

        Assert.False(Ada.Flight.Airborne);
        Assert.Equal(pad, Ada.AssignedPadIndex);
        _arena.AssertAboardTheParkedShip(Ada);
        var (origin, size) = _arena.Server.LandedShipBoundsForTest("Ada");
        Assert.Equal((origin.X + (size.X / 2f), (float)origin.Y, origin.Z + (size.Z / 2f)), (rest.X, rest.Y, rest.Z));
        Assert.Equal(GameEventKeys.AirLandedPad, Assert.Single(_arena.Events.Of(GameEventKeys.AirLanded)).Arg);
        Assert.Equal(string.Empty, Claim(Bea, home));
        Assert.Equal(Taken, Claim(Bea, pad));
    }

    [Fact]
    public void TouchDown_FromTooFarAway_IsRefused_AndThePadStaysReserved()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        var rest = Reserve(pad);
        foreach (var (aside, up) in new[] { (AtmosphereFlightRules.PadTouchdownRange + 2f, 20f), (0f, AtmosphereFlightRules.TouchdownHeight + 5f) })
        {
            Above(rest, up, aside);
            _arena.Hush();
            Say(PadApproachKinds.TouchDown, pad);
            var said = Assert.Single(_arena.Transport.To<PadReservation>(Ada));
            Assert.Equal((false, "@srv.flight.too_far"), (said.Ok, said.Reason));
            Assert.True(Ada.Flight.Airborne);
            Assert.Equal(Taken, Claim(Bea, pad));
        }
    }

    /// <summary>The reservation is over: a pad that is still free takes the ship all the same, one that somebody has now does
    /// not.</summary>
    [Fact]
    public void TouchDown_WithoutAReservation_DependsOnThePad()
    {
        _arena.LiftOff(Ada);
        int pad = FreePad();
        var rest = Reserve(pad);
        Say(PadApproachKinds.Cancel, pad);
        int beas = Bea.AssignedPadIndex;
        Bea.HoldPad(pad);
        Above(rest, 30f);
        _arena.Hush();
        Say(PadApproachKinds.TouchDown, pad);
        Assert.Equal((false, Taken), (_arena.Transport.To<PadReservation>(Ada).Single().Ok, _arena.Transport.To<PadReservation>(Ada).Single().Reason));
        Assert.True(Ada.Flight.Airborne);

        Bea.HoldPad(beas);
        Say(PadApproachKinds.TouchDown, pad);
        Assert.False(Ada.Flight.Airborne);
        Assert.Equal(pad, Ada.AssignedPadIndex);
    }

    // ------------------------------------------------------------------ base pads and city fields

    [Fact]
    public void ABasePad_IsReservedAndLandedOnTheSameWay()
    {
        var core = Site();
        var pad = new Vector3i(core.X + 20, core.Y, core.Z);
        FoundBase(Bea, core, pad, BasePadAccess.Everyone);
        _arena.LiftOff(Ada);
        var rest = Reserve(pad);
        Assert.True(rest.Ok, rest.Reason);
        Assert.Equal((-1, true, pad), (rest.PadIndex, rest.HasPadCell, new Vector3i(rest.PadCellX, rest.PadCellY, rest.PadCellZ)));
        Assert.Equal(pad.Y + 1f, rest.Y);
        var beas = _arena.Server.BasePadListForTest(Bea, _arena.Home).Single();
        Assert.Equal((true, false, "Ada"), (beas.Occupied, beas.Mine, beas.Occupant));
        var adas = _arena.Server.BasePadListForTest(Ada, _arena.Home).Single();
        Assert.Equal((false, true), (adas.Occupied, adas.Mine));

        // The owner shuts the pad while the pilot is on the way: what was promised holds.
        _arena.Server.SetBasePadForTest(Bea, pad, "Pad", BasePadAccess.Owner);
        Above(rest, 25f);
        Say(PadApproachKinds.TouchDown, pad);
        Assert.False(Ada.Flight.Airborne);
        Assert.Equal(pad, _arena.Server.HeldBasePadForTest(Ada));
        _arena.AssertAboardTheParkedShip(Ada);
        Assert.Equal(GameEventKeys.AirLandedBase, _arena.Events.Of(GameEventKeys.AirLanded).Last().Arg);
    }

    /// <summary>A long way to a base pad: its owner shuts it meanwhile. The client renews the reservation every 30 seconds, and what was
    /// promised still holds; for everybody else the pad is shut.</summary>
    [Fact]
    public void ABasePad_ThatIsShutOnTheWay_IsKept_WhenTheReservationIsRenewed()
    {
        var core = Site();
        var pad = new Vector3i(core.X + 20, core.Y, core.Z);
        FoundBase(Bea, core, pad, BasePadAccess.Everyone);
        var (cleo, dora) = (_arena.Join("Cleo"), _arena.Join("Dora")); // no admins: those land everywhere
        _arena.LiftOff(cleo);
        _arena.LiftOff(dora);
        Assert.True(Reserve(pad, cleo).Ok);
        _arena.Server.ServeForTest(Bea);
        _arena.Server.SetBasePadForTest(Bea, pad, "Pad", BasePadAccess.Owner);
        for (int i = 0; i < 4; i++)
        {
            _arena.Tick(AtmosphereFlightRules.ReservationRenewSeconds, 0.5);
            var renewed = Reserve(pad, cleo);
            Assert.True(renewed.Ok, renewed.Reason);
        }

        Assert.False(Reserve(pad, dora).Ok);
        var rest = Reserve(pad, cleo);
        cleo.State.Position = new Vector3f(rest.X, rest.Y + 25f, rest.Z);
        Say(PadApproachKinds.TouchDown, pad, cleo);
        Assert.False(cleo.Flight.Airborne);
        Assert.Equal(pad, _arena.Server.HeldBasePadForTest(cleo));
    }

    [Fact]
    public void ABasePad_RefusesStrangers_AndOneThatIsGone()
    {
        var core = Site();
        var pad = new Vector3i(core.X + 20, core.Y, core.Z);
        FoundBase(Bea, core, pad, BasePadAccess.Owner);
        var stranger = _arena.Join("Cleo"); // the arena's Ada is an admin, and admins land everywhere
        _arena.LiftOff(stranger);
        Assert.Equal("@srv.basepad.locked", Reserve(pad, stranger).Reason);
        Assert.Equal("@srv.basepad.gone", Reserve(new Vector3i(pad.X + 1, pad.Y, pad.Z), stranger).Reason);
    }

    [Fact]
    public void ACityField_OnlyForWhoWasInTheCity()
    {
        var corner = Site();
        var field = new Vector3i(corner.X + 10, corner.Y, corner.Z + 10);
        _arena.Server.ServeForTest(Ada);
        _arena.Server.RegisterSpaceportForTest("Port Vale", corner, 60, field);
        _arena.LiftOff(Ada);
        Assert.Equal("@srv.cityport.unknown", Reserve(field).Reason);

        Ada.State.DiscoveredBases.UnionWith(KeysOfACityVisit(corner));
        var answer = Reserve(field);
        Assert.True(answer.Ok, answer.Reason);
        Assert.True(_arena.Server.CityPadListForTest(Ada, _arena.Home).Single().Mine);
        Assert.Null(_arena.Server.CityFieldForTraderForTest(Bea)); // no trader goes there now
    }

    // ------------------------------------------------------------------ helpers

    private PadReservation Reserve(int pad)
    {
        int before = _arena.Transport.To<PadReservation>(Ada).Count;
        Say(PadApproachKinds.Reserve, pad);
        Assert.Empty(_arena.Log.Errors);
        var said = _arena.Transport.To<PadReservation>(Ada);
        Assert.Equal(before + 1, said.Count);
        return said[^1];
    }

    private PadReservation Reserve(Vector3i cell, PlayerSession? who = null)
    {
        Say(PadApproachKinds.Reserve, cell, who);
        Assert.Empty(_arena.Log.Errors);
        return _arena.Transport.To<PadReservation>(who ?? Ada)[^1];
    }

    private void Say(byte kind, int pad) => _arena.Say(Ada, new PadApproachIntent { Kind = kind, PadIndex = pad });

    private void Say(byte kind, Vector3i cell, PlayerSession? who = null)
        => _arena.Say(who ?? Ada, new PadApproachIntent { Kind = kind, HasPadCell = true, PadCellX = cell.X, PadCellY = cell.Y, PadCellZ = cell.Z });

    private void Above(PadReservation rest, float up, float aside = 0f) => Ada.State.Position = new Vector3f(rest.X + aside, rest.Y + up, rest.Z);

    /// <summary>A pad of the home body nobody holds.</summary>
    private int FreePad(int index = 0)
    {
        _arena.Server.ServeForTest(Bea);
        return Enumerable.Range(0, _arena.Server.LandingPadCount)
            .Where(i => i != Ada.AssignedPadIndex && i != Bea.AssignedPadIndex && Claim(Bea, i).Length == 0).ElementAt(index);
    }

    /// <summary>Whether a player could land on a pad now: empty, or the reason why not.</summary>
    private string Claim(PlayerSession who, int pad)
    {
        _arena.Server.ServeForTest(who);
        return _arena.Server.TryClaimPadForTest(who, pad).Reason;
    }

    /// <summary>A pad in the last list a player was sent.</summary>
    private NetLandingPad PadIn(PlayerSession who, int pad) => _arena.Transport.To<LandingPadList>(who)[^1].Pads.Single(p => !p.Base && p.Index == pad);

    /// <summary>A place high over the land, not far from the players.</summary>
    private Vector3i Site()
    {
        var at = Bea.State.Position.ToBlock();
        return new Vector3i(at.X + 60, 220, at.Z + 60);
    }

    private void FoundBase(PlayerSession owner, Vector3i core, Vector3i pad, BasePadAccess access)
    {
        _arena.Server.ServeForTest(owner);
        _arena.Server.PlaceBaseForTest(owner, core);
        _arena.Server.World.SetBlock(core, TestContent.Shared.GetBlock("base_core")!.NumericId);
        Assert.Null(_arena.Server.PlaceBasePadForTest(owner, pad));
        _arena.Server.SetBasePadForTest(owner, pad, "Pad", access);
    }

    /// <summary>What a walk through the city leaves in a player's log.</summary>
    private HashSet<string> KeysOfACityVisit(Vector3i corner)
    {
        var walker = Bea.State.Position;
        Bea.State.Position = new Vector3f(corner.X + 5, corner.Y + 1, corner.Z + 5);
        _arena.Server.ServeForTest(Bea);
        _arena.Server.TickCityPortVisitsForTest();
        Bea.State.Position = walker;
        Assert.Contains(Bea.State.DiscoveredBases, key => key.StartsWith(CityLandingFields.KeyPrefix, StringComparison.Ordinal));
        return Bea.State.DiscoveredBases.ToHashSet(StringComparer.Ordinal);
    }
}
