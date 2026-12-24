// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using Microsoft.Data.Sqlite;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4620: a blank key linked to the own hand door locks it; whoever holds the key gets in.</summary>
public sealed class DoorKeyTests : IDisposable
{
    private static readonly Vector3i Cell = DoorKeyWorld.Spot;
    private static readonly Vector3i Beside = new(Cell.X + 1, Cell.Y, Cell.Z);

    private readonly DoorKeyWorld _w = new();

    public void Dispose() => _w.Dispose();

    // ---------------- linking ----------------

    [Fact]
    public void LinkingABlank_NamesTheDoor_AndTurnsTheBlankIntoItsKey()
    {
        var p = _w.Join("Owner");
        int id = _w.Hang(p, Cell);
        DoorKeyWorld.Hold(p, DoorKeys.Item);
        Assert.Null(_w.Link(p, id, "  Den  "));

        uint lockId = DoorKeys.LockOf(DoorKeyWorld.Held(p));
        Assert.NotEqual(0u, lockId);
        Assert.Equal(0, p.State.Inventory.CountOf(DoorKeys.Item));
        Assert.Equal((lockId, false, false), (_w.Door(id).LockId, _w.Door(id).Locked, _w.Door(id).Open));

        var told = _w.Transport.To<DoorList>(p).Last().Locks.Single();
        Assert.Equal((id, "Owner", lockId, "Den", false), (told.DoorId, told.Owner, told.LockId, told.Name, told.Locked));
        var names = _w.Transport.To<DoorLockNames>(p).Last();
        Assert.Equal((lockId, "Den"), (names.Ids.Single(), names.Names.Single()));
        Assert.Contains(_w.Transport.To<ServerMessage>(p), m => m.Text == "@srv.door_key.linked:Den");
    }

    [Fact]
    public void FromAStackOfBlanks_TheKeyEndsUpInTheHand_SoTheNextPressLocks()
    {
        var p = _w.Join("Owner");
        int id = _w.Hang(p, Cell);
        DoorKeyWorld.Hold(p, DoorKeys.Item, 3);
        Assert.Null(_w.Link(p, id));
        Assert.NotEqual(0u, DoorKeys.LockOf(DoorKeyWorld.Held(p)));
        Assert.Equal(2, p.State.Inventory.CountOf(DoorKeys.Item));
        Assert.Null(_w.Press(p, id));
        Assert.True(_w.Door(id).Locked);
    }

    [Fact]
    public void WithoutRoomForTheOtherBlanks_NothingHappens()
    {
        var p = _w.Join("Owner");
        int id = _w.Hang(p, Cell);
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, new ItemStack("stone", 1));
        }

        DoorKeyWorld.Hold(p, DoorKeys.Item, 2);
        Assert.Equal("@inventory_full", _w.Link(p, id));
        Assert.Equal(2, p.State.Inventory.CountOf(DoorKeys.Item));
        Assert.Equal(0u, _w.Door(id).LockId);
    }

    [Theory]
    [InlineData("door_slide")]
    [InlineData("door_energy")]
    public void ADoorThatOpensByItself_TakesNoKey(string item)
    {
        var p = _w.Join("Owner");
        int id = _w.Hang(p, Cell, item);
        DoorKeyWorld.Hold(p, DoorKeys.Item);
        Assert.Equal("@srv.door_key.opens_itself", _w.Link(p, id));
        Assert.Equal(DoorKeys.Item, DoorKeyWorld.Held(p));
        Assert.Empty(_w.Transport.To<DoorList>(p).Last().Locks);
    }

    [Fact]
    public void SomebodyElsesDoor_TakesNoKey_NotEvenAnAlliesOne()
    {
        var owner = _w.Join("Owner");
        var other = _w.Join("Other");
        int id = _w.Hang(owner, Cell);
        DoorKeyWorld.Hold(other, DoorKeys.Item);
        Assert.Equal("@srv.door_key.not_yours", _w.Link(other, id));
        _w.Ally(owner, other);
        Assert.Equal("@srv.door_key.not_yours", _w.Link(other, id));
        Assert.Equal(DoorKeys.Item, DoorKeyWorld.Held(other));
    }

    [Fact]
    public void TheServerLooksIntoTheHand_AndMeasuresTheReach()
    {
        var p = _w.Join("Owner");
        int id = _w.Hang(p, Cell);
        DoorKeyWorld.Hold(p, "stone");
        p.State.Inventory.SetSlot(5, new ItemStack(DoorKeys.Item, 1)); // in the pack is not in the hand
        Assert.Equal("@srv.door_key.no_blank", _w.Link(p, id));

        DoorKeyWorld.Hold(p, DoorKeys.Item);
        p.State.Position = new Vector3f(Cell.X + 9, Cell.Y, Cell.Z);
        _w.Link(p, id);
        Assert.Equal(0u, _w.Door(id).LockId);
    }

    [Fact]
    public void TheName_IsScreenedLikeASign_AndCutToSize()
    {
        var p = _w.Join("Owner");
        int id = _w.Hang(p, Cell);
        DoorKeyWorld.Hold(p, DoorKeys.Item);
        Assert.Equal("@srv.door_key.name_empty", _w.Link(p, id, "   "));
        Assert.Equal("@srv.door_key.name_refused", _w.Link(p, id, "h.i.t.l.e.r fan club"));
        _w.Server.RulesForTest.ChatMode = ChatMode.Safe;
        Assert.Equal("@srv.door_key.name_refused", _w.Link(p, id, "you asshole"));
        Assert.Equal((0u, DoorKeys.Item), (_w.Door(id).LockId, DoorKeyWorld.Held(p)));

        Assert.Null(_w.Link(p, id, "<b>" + new string('a', 60)));
        string name = _w.Transport.To<DoorList>(p).Last().Locks.Single().Name;
        Assert.Equal("b" + new string('a', DoorKeys.NameMaxChars - 1), name);
    }

    [Fact]
    public void AnotherBlank_AtTheOwnDoor_IsASpare_WithoutANewName()
    {
        var p = _w.Join("Owner");
        int id = _w.HangLinked(p, Cell, "Den");
        string key = DoorKeyWorld.Held(p);
        _w.Press(p, id);
        Assert.True(_w.Door(id).Locked);

        DoorKeyWorld.Hold(p, DoorKeys.Item);
        Assert.Null(_w.Link(p, id, "Something else"));
        Assert.Equal(key, DoorKeyWorld.Held(p));
        Assert.Equal("Den", _w.Transport.To<DoorList>(p).Last().Locks.Single().Name);
        Assert.True(_w.Door(id).Locked); // a spare turns nothing
    }

    // ---------------- locking ----------------

    [Fact]
    public void TheKey_LocksAndUnlocks_AndNothingElseOpensALockedDoor()
    {
        var p = _w.Join("Owner");
        int id = _w.HangLinked(p, Cell, "Den");
        string key = DoorKeyWorld.Held(p);

        Assert.Null(_w.Press(p, id));
        Assert.Equal((true, false), (_w.Door(id).Locked, _w.Door(id).Open));

        DoorKeyWorld.Hold(p, "stone"); // the owner without the key stands outside too
        Assert.Equal("@srv.door_key.needs:Den", _w.Press(p, id));
        DoorKeyWorld.Hold(p, DoorKeys.KeyFor(DoorKeys.LockOf(key) ^ 1u));
        Assert.Equal("@srv.door_key.needs:Den", _w.Press(p, id));
        Assert.False(_w.Door(id).Open);

        DoorKeyWorld.Hold(p, key);
        Assert.Null(_w.Press(p, id));
        Assert.Equal((false, true), (_w.Door(id).Locked, _w.Door(id).Open)); // unlocked and open with one press

        DoorKeyWorld.Hold(p, null); // unlocked it is a door like any other
        Assert.Null(_w.Press(p, id));
        Assert.False(_w.Door(id).Open);
        Assert.Null(_w.Press(p, id));
        Assert.True(_w.Door(id).Open);
    }

    [Fact]
    public void AKeyGivenAway_WorksForWhoeverHoldsIt()
    {
        var owner = _w.Join("Owner");
        var friend = _w.Join("Friend");
        int id = _w.HangLinked(owner, Cell);
        string key = DoorKeyWorld.Held(owner);
        _w.Press(owner, id);

        DoorKeyWorld.Hold(friend, null);
        Assert.NotNull(_w.Press(friend, id));
        DoorKeyWorld.Hold(owner, null);
        DoorKeyWorld.Hold(friend, key);
        Assert.Null(_w.Press(friend, id));
        Assert.True(_w.Door(id).Open);
        Assert.Contains(_w.Transport.To<DoorLockNames>(friend), n => n.Ids.Contains(DoorKeys.LockOf(key))); // … and reads its name
    }

    [Fact]
    public void ADoubleDoor_SharesLockAndName()
    {
        var p = _w.Join("Owner");
        int left = _w.Hang(p, Cell);
        int right = _w.Hang(p, Beside);
        if (_w.Door(left).AxisX != _w.Door(right).AxisX)
        {
            throw new InvalidOperationException("the two leaves do not hang in one wall");
        }

        DoorKeyWorld.Hold(p, DoorKeys.Item);
        Assert.Null(_w.Link(p, right, "Gate"));
        Assert.Equal(_w.Door(left).LockId, _w.Door(right).LockId);
        Assert.Null(_w.Press(p, left));
        Assert.True(_w.Door(left).Locked && _w.Door(right).Locked);
        Assert.Null(_w.Press(p, right));
        Assert.True(_w.Door(left).Open && _w.Door(right).Open);
        Assert.All(_w.Transport.To<DoorList>(p).Last().Locks, l => Assert.Equal("Gate", l.Name));
    }

    [Fact]
    public void ASecondLeaf_HungBesideTheLockedDoor_JoinsIt_ButAStrangersLeafDoesNot()
    {
        var owner = _w.Join("Owner");
        var stranger = _w.Join("Stranger");
        int id = _w.HangLinked(owner, Cell);
        string key = DoorKeyWorld.Held(owner);
        _w.Press(owner, id);

        int foreign = _w.Hang(stranger, Beside);
        Assert.Equal(0u, _w.Door(foreign).LockId);
        DoorKeyWorld.Hold(stranger, null);
        Assert.Null(_w.Press(stranger, foreign));
        Assert.True(_w.Door(foreign).Open);
        Assert.False(_w.Door(id).Open); // their leaf does not swing the locked one along
        Assert.Null(_w.Mine(stranger, Beside));

        int own = _w.Hang(owner, Beside);
        Assert.Equal((_w.Door(id).LockId, true), (_w.Door(own).LockId, _w.Door(own).Locked));
        DoorKeyWorld.Hold(owner, key);
        _w.Press(owner, own);
        Assert.True(_w.Door(id).Open && _w.Door(own).Open);
    }

    // ---------------- the crystal cable ----------------

    [Fact]
    public void ACrystalCable_WinsOverTheLock_AndSaysSoToTheKey()
    {
        var p = _w.Join("Owner");
        int id = _w.HangLinked(p, Cell, "Den");
        string key = DoorKeyWorld.Held(p);
        _w.Press(p, id);

        var wire = Beside;
        var knob = new Vector3i(Beside.X + 1, Beside.Y, Beside.Z);
        Place(p, wire, "crystal_conduit");
        Place(p, knob, "crystal_switch");
        Ticks(0.5);
        DoorKeyWorld.Hold(p, key);
        Assert.Equal("@srv.door_key.cable", _w.Press(p, id));

        _w.Server.SetCrystalDeviceForTest(p, knob, action: 0);
        Ticks(0.5);
        Assert.Equal((true, true), (_w.Door(id).Open, _w.Door(id).Locked)); // the signal holds the locked door open
        Assert.Equal("@srv.door_key.cable", _w.Press(p, id));
        DoorKeyWorld.Hold(p, null);
        Assert.Equal("@srv.door.held_open", _w.Press(p, id));

        _w.Server.MineBlock("Owner", wire.X, wire.Y, wire.Z);
        Ticks(0.5);
        Assert.Equal((false, true), (_w.Door(id).Open, _w.Door(id).Locked)); // without the cable the lock counts again
        DoorKeyWorld.Hold(p, null);
        Assert.Equal("@srv.door_key.needs:Den", _w.Press(p, id));
    }

    private void Place(PlayerSession p, Vector3i cell, string item)
    {
        DoorKeyWorld.Hold(p, item);
        _w.Server.PlaceBlock(p.State.PlayerId, cell.X, cell.Y, cell.Z, item);
    }

    private void Ticks(double seconds)
    {
        for (double t = 0; t < seconds; t += 0.1)
        {
            _w.Server.TickForTest(0.1);
        }
    }

    // ---------------- taking it down ----------------

    [Fact]
    public void ALockedDoor_ComesOffOnlyForItsOwnerAndAnAdmin()
    {
        var owner = _w.Join("Owner");
        var friend = _w.Join("Friend");
        _w.Ally(owner, friend);
        int id = _w.HangLinked(owner, Cell, "Den");
        string key = DoorKeyWorld.Held(owner);
        _w.Press(owner, id);

        DoorKeyWorld.Hold(friend, key); // not even with the key: it opens the door, it does not make it theirs
        Assert.Equal("@srv.door_key.take_down:Den", _w.Mine(friend, Cell));
        Assert.Equal(1, _w.Server.DoorCount);

        friend.State.Role = BlocksBeyondTheStars.Shared.State.PlayerRole.Admin;
        Assert.Null(_w.Mine(friend, Cell));
        Assert.Equal(0, _w.Server.DoorCount);
        Assert.Equal(1, friend.State.Inventory.CountOf("door_wood"));
    }

    [Fact]
    public void AnUnlockedDoor_OutsideABase_ComesOffForAnybody_AsBefore()
    {
        var owner = _w.Join("Owner");
        var stranger = _w.Join("Stranger");
        _w.HangLinked(owner, Cell);
        Assert.Null(_w.Mine(stranger, Cell));
        Assert.Equal(1, stranger.State.Inventory.CountOf("door_wood"));
    }

    [Fact]
    public void AnOldKey_FitsNoNewDoor()
    {
        var p = _w.Join("Owner");
        int id = _w.HangLinked(p, Cell, "Den");
        string old = DoorKeyWorld.Held(p);
        _w.Press(p, id);
        Assert.Null(_w.Mine(p, Cell)); // the owner, without unlocking first

        int fresh = _w.Hang(p, Cell);
        Assert.Equal((0u, false), (_w.Door(fresh).LockId, _w.Door(fresh).Locked));
        DoorKeyWorld.Hold(p, old);
        Assert.Null(_w.Press(p, fresh));
        Assert.Equal((true, false), (_w.Door(fresh).Open, _w.Door(fresh).Locked)); // the old key is just something in the hand

        DoorKeyWorld.Hold(p, DoorKeys.Item);
        Assert.Null(_w.Link(p, fresh, "Den")); // the same name again is another lock
        Assert.NotEqual(old, DoorKeyWorld.Held(p));
        _w.Press(p, fresh);
        DoorKeyWorld.Hold(p, old);
        Assert.Equal("@srv.door_key.needs:Den", _w.Press(p, fresh));
    }

    // ---------------- save and load ----------------

    [Fact]
    public void TheLock_SurvivesARestart()
    {
        var p = _w.Join("Owner");
        int id = _w.HangLinked(p, Cell, "Den");
        string key = DoorKeyWorld.Held(p);
        _w.Press(p, id);

        _w.Restart();
        p = _w.Join("Owner");
        id = _w.Server.DoorSnapshots.Single().Id;
        Assert.Equal((DoorKeys.LockOf(key), true, false), (_w.Door(id).LockId, _w.Door(id).Locked, _w.Door(id).Open));
        DoorKeyWorld.Hold(p, null);
        Assert.Equal("@srv.door_key.needs:Den", _w.Press(p, id));
        DoorKeyWorld.Hold(p, key);
        Assert.Null(_w.Press(p, id));
        Assert.True(_w.Door(id).Open);
    }

    [Fact]
    public void ALeafStoredWhileNobodyWasThere_JoinsTheLock_AndIsSavedWithIt()
    {
        var p = _w.Join("Owner");
        int id = _w.HangLinked(p, Cell);
        _w.Press(p, id);
        string world = _w.Server.ActiveLocationId;
        _w.Repo.SaveDoor(new StoredDoor // as a spacewalk outside an empty station does it
        {
            Planet = world,
            X = Beside.X,
            Y = Beside.Y,
            Z = Beside.Z,
            Kind = "wood",
            AxisX = _w.Door(id).AxisX,
            Owner = "Owner",
        });

        _w.Restart();
        _w.Join("Owner");
        Assert.All(_w.Server.DoorSnapshots, d => Assert.True(_w.Door(d.Id).Locked));
        Assert.Equal(2, _w.Repo.ListDoors(world).Count(d => d.Locked && d.LockId != 0));
    }

    [Fact]
    public void ADoorOfAnOldSave_LoadsUnlocked_AndIsTakenOverByWhoeverMayBuildThere()
    {
        var p = _w.Join("Owner");
        _w.Hang(p, Cell);
        _w.Restart(() =>
        {
            // The table as it was before #4620, and a door without an owner as it was before #2253.
            using var connection = new SqliteConnection($"Data Source={_w.Paths.DatabaseFile};Pooling=False");
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "ALTER TABLE door DROP COLUMN lock_id; ALTER TABLE door DROP COLUMN locked; UPDATE door SET owner = '';";
            cmd.ExecuteNonQuery();
        });

        var other = _w.Join("Other");
        int id = _w.Server.DoorSnapshots.Single().Id;
        Assert.Equal((0u, false), (_w.Door(id).LockId, _w.Door(id).Locked));
        DoorKeyWorld.Hold(other, null);
        Assert.Null(_w.Press(other, id));

        var owner = _w.Join("Owner");
        _w.FoundBase(owner, new Vector3i(Cell.X + 3, Cell.Y, Cell.Z));
        DoorKeyWorld.Hold(other, DoorKeys.Item);
        Assert.Equal("@srv.protect.base", _w.Link(other, id)); // in somebody's base it is not theirs to take over

        DoorKeyWorld.Hold(owner, DoorKeys.Item);
        Assert.Null(_w.Link(owner, id));
        Assert.Equal("Owner", _w.Door(id).Owner);
    }

    [Fact]
    public void ALockNobodyKnows_LeavesTheDoorOpenable()
    {
        var p = _w.Join("Owner");
        _w.HangLinked(p, Cell);
        _w.Press(p, _w.Server.DoorSnapshots.Single().Id);
        _w.Repo.SaveNamedBlob("door_locks", "{ not json");
        _w.Restart();
        p = _w.Join("Owner");
        int id = _w.Server.DoorSnapshots.Single().Id;
        Assert.Equal((0u, false), (_w.Door(id).LockId, _w.Door(id).Locked));
        Assert.Equal("{ not json", _w.Repo.LoadNamedBlob("door_locks_unreadable"));
    }

    // ---------------- keys handed out by name ----------------

    [Theory]
    [InlineData("door_key", "door_key")]
    [InlineData("door_key#x0000002a", "door_key")]
    [InlineData("door_wood", "door_wood")]
    public void TheCatalogAndTheGiveCommand_HandOutBlanksOnly(string asked, string given) => Assert.Equal(given, DoorKeys.WithoutLock(asked));
}
