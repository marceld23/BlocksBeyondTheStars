// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4617: a door a player hung is as protected as the walls around it. Before, one swing of a drill gave anybody the
/// door of somebody else's base.</summary>
public sealed class DoorProtectionTests : IDisposable
{
    private static readonly Vector3i DoorCell = DoorKeyWorld.Spot;
    private static readonly Vector3i Core = new(DoorCell.X + 3, DoorCell.Y, DoorCell.Z);

    private readonly DoorKeyWorld _w = new();

    public void Dispose() => _w.Dispose();

    [Theory]
    [InlineData("door_wood")]
    [InlineData("door_hinge")]
    [InlineData("door_slide")]
    [InlineData("door_energy")]
    public void AStranger_TakesNoDoorOutOfABase(string item)
    {
        var owner = _w.Join("Owner");
        var stranger = _w.Join("Stranger");
        _w.FoundBase(owner, Core);
        _w.Hang(owner, DoorCell, item);

        DoorKeyWorld.Hold(stranger, null);
        Assert.Equal("@srv.protect.base", _w.Mine(stranger, DoorCell));
        Assert.Equal("@srv.protect.base", _w.Mine(stranger, new Vector3i(DoorCell.X, DoorCell.Y + 2, DoorCell.Z))); // the lintel end too
        Assert.Equal(1, _w.Server.DoorCount);
        Assert.Equal(0, stranger.State.Inventory.CountOf(item));
        Assert.Single(_w.Repo.ListDoors(_w.Server.ActiveLocationId));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("ally")]
    [InlineData("admin")]
    public void OwnerAllyAndAdmin_TakeADoorOutOfABase(string who)
    {
        var owner = _w.Join("Owner");
        var other = _w.Join("Other");
        _w.FoundBase(owner, Core);
        _w.Hang(owner, DoorCell);
        if (who == "ally")
        {
            _w.Ally(owner, other);
        }
        else if (who == "admin")
        {
            other.State.Role = BlocksBeyondTheStars.Shared.State.PlayerRole.Admin;
        }

        var miner = who == "owner" ? owner : other;
        Assert.Null(_w.Mine(miner, DoorCell));
        Assert.Equal(0, _w.Server.DoorCount);
        Assert.Equal(1, miner.State.Inventory.CountOf("door_wood"));
    }

    [Fact]
    public void ADoorOnALandingPadOfABase_IsProtectedToo()
    {
        var owner = _w.Join("Owner");
        var stranger = _w.Join("Stranger");
        var core = new Vector3i(DoorCell.X + 20, DoorCell.Y, DoorCell.Z);
        _w.FoundBase(owner, core);
        _w.Hang(owner, DoorCell);
        DoorKeyWorld.Hold(owner, null);
        Assert.Null(_w.Server.PlaceBasePadForTest(owner, DoorCell));

        Assert.Equal("@srv.protect.base", _w.Mine(stranger, DoorCell));
        Assert.Equal(1, _w.Server.DoorCount);
        Assert.Null(_w.Mine(owner, DoorCell));
        Assert.Equal(0, _w.Server.DoorCount);
    }

    [Fact]
    public void OutsideEveryZone_AnybodyTakesADoor_AsBefore()
    {
        var owner = _w.Join("Owner");
        var stranger = _w.Join("Stranger");
        _w.Hang(owner, DoorCell);

        Assert.Null(_w.Mine(stranger, DoorCell));
        Assert.Equal(1, stranger.State.Inventory.CountOf("door_wood"));
    }

    [Fact]
    public void OutOfReach_IsStillTheFirstAnswer()
    {
        var owner = _w.Join("Owner");
        var stranger = _w.Join("Stranger");
        _w.FoundBase(owner, Core);
        _w.Hang(owner, DoorCell);
        stranger.State.Position = new Vector3f(DoorCell.X + 40, DoorCell.Y, DoorCell.Z);
        Assert.Equal("@out_of_reach", _w.Mine(stranger, DoorCell));
    }
}
