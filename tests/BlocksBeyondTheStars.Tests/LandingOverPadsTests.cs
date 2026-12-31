// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>A pilot low over a landing pad asks to land: the ring and "land here" mean the pad, not the open ground around it. A city's
/// fields lie in the box of the city, so open ground is refused there with "too close to a building" — a player could land on none of
/// them.</summary>
public sealed class LandingOverPadsTests : IDisposable
{
    private const string Taken = "@srv.land.pad_taken";

    private readonly LandingBench _w = new();

    private PlayerSession? _ada;

    private PlayerSession Ada => _ada ??= _w.Server.AddLocalPlayer("Ada");

    public void Dispose() => _w.Dispose();

    // ---------------- The fields of a city ----------------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryFreeFieldOfACity_TakesThePilotAboveIt_WhetherTheyWereThereOrNot(bool visited)
    {
        var fields = City((-19, -10), (0, -10), (19, -10), (-19, 9), (0, 9), (19, 9));
        string port = _w.Server.CityPadSnapshots[0].Port;
        foreach (var field in fields)
        {
            Ada.State.DiscoveredBases.Remove(port);
            if (visited)
            {
                Ada.State.DiscoveredBases.Add(port);
            }

            Assert.Equal(LandingRefusal.Structure, _w.Check(Ada, field.X, field.Z).Refusal); // no open ground

            var ring = Ring(Ada, field.X + 3, field.Y + 24, field.Z - 4);
            Assert.Equal((field.X, field.Y + 1, field.Z, LandingGrades.Good), (ring.X, ring.DeckY, ring.Z, ring.Grade));
            var guide = _w.Ask(Ada, ring.X, ring.Z);
            Assert.Equal((LandingGuideKinds.Pad, string.Empty, field), (guide.Kind, guide.Reason, CellOf(guide)));

            TouchDown(Ada, guide);
            Assert.False(Ada.Flight.Airborne);
            Assert.Equal(field, _w.Server.HeldBasePadForTest(Ada));
            Assert.True(Ada.State.AboardShip);
            _w.Server.TickCityPortVisitsForTest();
            Assert.Contains(port, Ada.State.DiscoveredBases);
        }
    }

    [Fact]
    public void BetweenTheHouses_NobodyLands_AndNoFieldFarAwayIsPromised()
    {
        var field = City((-19, -10)).Single();
        var ring = Ring(Ada, field.X + 36, field.Y + 24, field.Z + 10);
        Assert.Equal((LandingGrades.No, (byte)LandingRefusal.Structure), (ring.Grade, ring.Reason));
    }

    [Fact]
    public void BesideAField_WithoutOpenGroundNearBy_TheFieldIsTheBestPlace()
    {
        var field = City((0, 0)).Single();
        var ring = Ring(Ada, field.X + 17, field.Y + 24, field.Z);
        Assert.Equal((field.X, field.Z, LandingGrades.Good), (ring.X, ring.Z, ring.Grade));
        Assert.Equal(field, CellOf(_w.Ask(Ada, field.X + 17, field.Z)));
    }

    [Fact]
    public void ATakenField_LeadsToTheFreeOneBesideIt()
    {
        var fields = City((-10, 0), (9, 0));
        Occupy(fields[0]);

        var ring = Ring(Ada, fields[0].X, fields[0].Y + 24, fields[0].Z);
        Assert.Equal((fields[1].X, fields[1].Z, LandingGrades.Good), (ring.X, ring.Z, ring.Grade));
        Assert.Equal(string.Empty, _w.Ask(Ada, ring.X, ring.Z).Reason);
        var guide = _w.Ask(Ada, fields[0].X, fields[0].Z); // the outline was still on the taken one
        Assert.Equal((fields[1], Taken), (CellOf(guide), guide.Reason));
        TouchDown(Ada, guide);
        Assert.Equal(fields[1], _w.Server.HeldBasePadForTest(Ada));
    }

    [Fact]
    public void WhenNoFieldIsFree_ThePilotHearsThatItIsTaken_AndIsLedElsewhere()
    {
        var field = City((0, 0)).Single();
        var ben = Occupy(field);

        var ring = Ring(Ada, field.X, field.Y + 24, field.Z);
        Assert.Equal((LandingGrades.No, (byte)LandingRefusal.Ship), (ring.Grade, ring.Reason));
        var guide = _w.Ask(Ada, field.X, field.Z);
        Assert.NotEqual(LandingGuideKinds.None, guide.Kind);
        Assert.Equal((Taken, false), (guide.Reason, guide.HasPadCell));
        Assert.Equal(field, _w.Server.HeldBasePadForTest(ben));
    }

    [Fact]
    public void SomebodyOnTheField_IsShownInTheRing_AndTheLandingWaitsForNobody()
    {
        var field = City((0, 0)).Single();
        var ben = _w.Server.AddLocalPlayer("Ben");
        ben.State.AboardShip = false;
        ben.State.Position = new Vector3f(field.X + 0.5f, field.Y + 1f, field.Z + 0.5f);

        var ring = Ring(Ada, field.X, field.Y + 24, field.Z);
        Assert.Equal((LandingGrades.No, (byte)LandingRefusal.People), (ring.Grade, ring.Reason));
        TouchDown(Ada, _w.Ask(Ada, field.X, field.Z));
        Assert.Equal(field, _w.Server.HeldBasePadForTest(Ada));
        var (origin, size) = _w.Server.LandedShipBoundsForTest("Ada");
        var at = ben.State.Position;
        Assert.False(at.X > origin.X && at.X < origin.X + size.X && at.Z > origin.Z && at.Z < origin.Z + size.Z);
    }

    /// <summary>The square of a pad is kept free, the ground beside it is not: a ship its owner built on to at one side only reaches out
    /// over it.</summary>
    [Fact]
    public void AWingBeyondTheSquare_NeedsRoomThere()
    {
        var field = City((0, 0)).Single();
        Ring(Ada, field.X, field.Y + 24, field.Z);
        TouchDown(Ada, _w.Ask(Ada, field.X, field.Z));
        int beyond = field.X + BuildOutToTheSide(field);
        Assert.True(beyond > field.X + BasePadRules.HalfSize);
        _w.Tick(1, 31); // the ship is measured again

        var ring = Ring(Ada, field.X, field.Y + 24, field.Z);
        Assert.Equal((field.X, LandingGrades.Good), (ring.X, ring.Grade));
        for (int dz = -8; dz <= 8; dz++)
        {
            for (int up = 1; up <= 8; up++)
            {
                _w.Set(beyond, field.Y + up, field.Z + dz, "stone");
            }
        }

        ring = Ring(Ada, field.X, field.Y + 24, field.Z);
        Assert.Equal((LandingGrades.No, (byte)LandingRefusal.Structure), (ring.Grade, ring.Reason));
        Assert.False(_w.Ask(Ada, field.X, field.Z).HasPadCell);
    }

    /// <summary>The client says the same wish again to stay the holder: nobody sees the field free in between.</summary>
    [Fact]
    public void TheSameWishAgain_KeepsTheField()
    {
        var field = City((0, 0)).Single();
        Ring(Ada, field.X, field.Y + 24, field.Z);
        _w.Ask(Ada, field.X, field.Z);
        double until = Ada.Flight.ReservedUntil;
        _w.Tick(1, 30);
        _w.Wire.Sent.Clear();

        Assert.Equal(field, CellOf(_w.Ask(Ada, field.X, field.Z)));
        Assert.True(Ada.Flight.ReservedUntil > until);
        Assert.Empty(_w.Told<LandingPadList>(Ada));
    }

    // ---------------- The other pads ----------------

    [Fact]
    public void AnOldPad_TakesThePilotAboveIt_AndNotTheGroundBesideIt()
    {
        int free = Enumerable.Range(0, _w.Server.LandingPadCenters.Count).First(i => i != Ada.AssignedPadIndex);
        var pad = _w.Server.LandingPadForTest(free);
        _w.Load(pad.X, pad.Z, 24);
        Assert.False(_w.Check(Ada, pad.X, pad.Z).Ok); // no open ground

        var ring = Ring(Ada, pad.X + 5, pad.Y + 24, pad.Z + 5);
        Assert.Equal((pad.X, pad.Z, LandingGrades.Good), (ring.X, ring.Z, ring.Grade));
        var guide = _w.Ask(Ada, ring.X, ring.Z);
        Assert.Equal((LandingGuideKinds.Pad, free, false), (guide.Kind, guide.PadIndex, guide.HasPadCell));
        TouchDown(Ada, guide);
        Assert.Equal(free, Ada.AssignedPadIndex);
    }

    [Fact]
    public void ABasePad_TakesItsOwner_AndTellsAStrangerWhyNot()
    {
        var (x, z) = _w.Place;
        int top = _w.Field(x, z, 30);
        Ada.State.Role = PlayerRole.Player; // an admin lands everywhere
        var ben = _w.Server.AddLocalPlayer("Ben");
        var pad = new Vector3i(x, top, z);
        var core = new Vector3i(x + 20, top + 1, z);
        _w.Server.ServeForTest(ben);
        _w.Server.PlaceBaseForTest(ben, core);
        _w.Server.World.SetBlock(core, LandingBench.Block("base_core"));
        Assert.Null(_w.Server.PlaceBasePadForTest(ben, pad));
        _w.Server.SetBasePadForTest(ben, pad, "Pad", BasePadAccess.Owner);

        var beside = Ring(Ada, x, top + 24, z); // open ground close by is fine for a stranger, the pad is not
        Assert.True(beside.Grade == LandingGrades.Good && _w.Check(Ada, beside.X, beside.Z).Ok);
        foreach (int dz in new[] { -LandingSpotRules.NearRadius, LandingSpotRules.NearRadius })
        {
            for (int up = 1; up <= 6; up++)
            {
                _w.Set(x, top + up, z + dz, "stone");
            }
        }

        var refused = Ring(Ada, x, top + 24, z);
        Assert.Equal((LandingGrades.No, (byte)LandingRefusal.StrangersBase), (refused.Grade, refused.Reason));
        var elsewhere = _w.Ask(Ada, x, z);
        Assert.Equal(("@srv.basepad.locked", false), (elsewhere.Reason, elsewhere.HasPadCell));

        var ring = Ring(ben, x, top + 24, z);
        Assert.Equal((x, z, LandingGrades.Good), (ring.X, ring.Z, ring.Grade));
        TouchDown(ben, _w.Ask(ben, x, z));
        Assert.Equal(pad, _w.Server.HeldBasePadForTest(ben));
    }

    // ---------------- helpers ----------------

    /// <summary>A city on level stone, 57 blocks wide, with landing fields at these places around its middle. The seam of the map runs
    /// through it.</summary>
    private Vector3i[] City(params (int Dx, int Dz)[] at)
    {
        var (x, z) = _w.Place;
        x += 20;
        int top = _w.Field(x, z, 30);
        var fields = at.Select(o => WorldConstants.CanonicalBlock(new Vector3i(x + o.Dx, top, z + o.Dz), _w.Around)).ToArray();
        _w.Server.ServeForTest(Ada);
        _w.Server.RegisterSpaceportForTest("Port Vale", new Vector3i(x - 28, top, z - 28), 57, fields);
        return fields;
    }

    /// <summary>Ada builds a beam on to the side of the parked ship, as long as a ship may be; returns how far it reaches from the
    /// middle of the pad.</summary>
    private int BuildOutToTheSide(Vector3i field)
    {
        _w.Server.ServeForTest(Ada);
        Ada.State.InstantBuild = true;
        var cells = _w.Server.BuildShipStructureForTest("Ada").Cells.Where(c => c.Value.Value != 0).Select(c => c.Key).ToList();
        var tip = cells.OrderByDescending(c => c.X).ThenBy(c => c.Y).ThenBy(c => c.Z).First();
        int end = cells.Min(c => c.X) + 14;
        var (origin, _) = _w.Server.LandedShipBoundsForTest("Ada");
        Ada.State.Position = new Vector3f(origin.X + tip.X + 2f, field.Y + 1f, origin.Z + tip.Z + 2f);
        for (int x = tip.X + 1; x <= end; x++)
        {
            Assert.Null(DeviceTestWorlds.Edit(_w.Server, _w.Wire, Ada, new Vector3i(x, tip.Y, tip.Z), "iron_wall"));
        }

        return origin.X + end - field.X;
    }

    /// <summary>Ben's ship stands on a field.</summary>
    private PlayerSession Occupy(Vector3i field)
    {
        var ben = _w.Server.AddLocalPlayer("Ben");
        Ring(ben, field.X, field.Y + 24, field.Z);
        TouchDown(ben, _w.Ask(ben, field.X, field.Z));
        Assert.Equal(field, _w.Server.HeldBasePadForTest(ben));
        return ben;
    }

    /// <summary>What the ring shows a pilot who hovers there.</summary>
    private LandingSpotState Ring(PlayerSession who, int x, int y, int z)
    {
        who.Flight.RingSent = null;
        _w.Hover(who, x, z, y);
        _w.Tick(3);
        return _w.Told<LandingSpotState>(who)[^1];
    }

    private void TouchDown(PlayerSession who, LandingGuide to)
    {
        Assert.Equal(LandingGuideKinds.Pad, to.Kind);
        who.State.Position = new Vector3f(to.X, to.Y + 10f, to.Z);
        _w.Server.HandlePayloadForTest(who.ConnectionId, NetCodec.Encode(new PadApproachIntent
        {
            Kind = PadApproachKinds.TouchDown,
            PadIndex = to.PadIndex,
            HasPadCell = to.HasPadCell,
            PadCellX = to.PadCellX,
            PadCellY = to.PadCellY,
            PadCellZ = to.PadCellZ,
        }));
    }

    private static Vector3i CellOf(LandingGuide guide)
    {
        Assert.True(guide.HasPadCell, guide.Reason);
        return new Vector3i(guide.PadCellX, guide.PadCellY, guide.PadCellZ);
    }
}
