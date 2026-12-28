// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>The door locks' facade (#4620): <see cref="DoorLockSystem"/> has the rules and the state.</summary>
public sealed partial class GameServer : IDoorLockHost
{
    private void HandleLinkDoorKey(PlayerSession session, LinkDoorKeyIntent intent) => _doorLockSystem.HandleLink(session, intent);

    IReadOnlyList<ServerDoor> IDoorLockHost.Doors => _doors;

    bool IDoorLockHost.InDoorReach(PlayerSession session, ServerDoor door) => InDoorReach(session, door);

    string? IDoorLockHost.ScreenDoorName(PlayerSession session, string? raw)
        => ScreenBoardText(session, DoorKeys.CleanName(raw), "door", "@srv.door_key.name_empty", "@srv.door_key.name_refused") is { } name
            ? DoorKeys.CleanName(name) // the screen's mask may have made it longer
            : null;

    string? IDoorLockHost.BuildRefusal(PlayerSession session, ServerDoor door) => PlayerDoorRefusal(session, door);

    bool IDoorLockHost.AreAllied(string a, string b) => AreAllied(a, b);

    void IDoorLockHost.StoreDoor(ServerDoor door) => StoreDoor(door);

    void IDoorLockHost.DoorStateChanged(ServerDoor door)
    {
        var cell = door.Pos.ToBlock();
        MarkBaseWallsDirty(_world, cell);
        MarkNpcPathsDirty(_worlds.Active, cell);
    }

    void IDoorLockHost.BroadcastDoors() => BroadcastDoors();

    /// <summary>Whether the player stands close enough to a door to press it or turn its lock.</summary>
    private bool InDoorReach(PlayerSession session, ServerDoor door)
        => WrapDistSq(session.State.Position, door.Pos) <= HingeDoorReach * HingeDoorReach;

    /// <summary>Saves a door a player hung, whole: every writer goes through here, so none forgets the lock.</summary>
    private void StoreDoor(ServerDoor door)
    {
        var at = WorldConstants.CanonicalBlock(door.Pos.ToBlock(), _world.Circumference);
        _repo.SaveDoor(new StoredDoor
        {
            Planet = _world.LocationId,
            X = at.X,
            Y = at.Y,
            Z = at.Z,
            Kind = door.Kind,
            AxisX = door.AxisX,
            Owner = door.Owner,
            LockId = door.LockId,
            Locked = door.Locked,
        });
    }

    /// <summary>#4617: why the player may not take down or claim this hung door: it belongs to the place it hangs in, like the
    /// walls around it. A player's station has no protected cells of its own, only a private door outside: whoever may not
    /// board it (an ally the owner parted from, still inside) takes nothing apart there.</summary>
    private string? PlayerDoorRefusal(PlayerSession session, ServerDoor door)
    {
        if (ActivePlayerStation() is { } station && !CanBoardStation(session, station.Id))
        {
            return "@srv.protect.station";
        }

        return ProtectedCellRefusal(session, door.Pos.ToBlock(), padCounts: false);
    }

    /// <summary>A locked door of a station is taken out from outside only by whoever may take it down from inside. The stored
    /// door is always up to date: every turn of a key is saved.</summary>
    private string? StationDoorLockRefusal(PlayerSession session, SpaceStructure s, Vector3i cell)
    {
        if (!_stationsById.TryGetValue(s.Id, out var station))
        {
            return null;
        }

        string loc = StationLocationIdPrefix + s.Id;
        var at = WorldConstants.CanonicalBlock(StationCellToWorld(station, cell), StationWorldCircumference(loc));
        return _repo.ListDoors(loc).FirstOrDefault(d => d.X == at.X && d.Y == at.Y && d.Z == at.Z) is { } door
            ? _doorLockSystem.TakeDownRefusal(session, door.Owner, door.LockId, door.Locked)
            : null;
    }

    private DoorList CreateDoorList() => new() { Doors = _doors.Select(ToNetDoor).ToArray(), Locks = _doorLockSystem.NetLocks() };

    /// <summary>Test seam: links the blank key in the player's hand (mirrors E and the name dialog).</summary>
    internal void LinkDoorKeyForTest(PlayerSession session, int doorId, string name)
        => HandleLinkDoorKey(session, new LinkDoorKeyIntent { DoorId = doorId, Name = name });

    /// <summary>Test seam: why the player may not take this station door out on a spacewalk because of its lock, or null.</summary>
    internal string? StationDoorLockRefusalForTest(PlayerSession session, string stationId, Vector3i cell)
        => StationDoorLockRefusal(session, new SpaceStructure { Id = stationId, Kind = "station" }, cell);

    /// <summary>Test seam: the live door with this id.</summary>
    internal ServerDoor DoorForTest(int doorId) => _doors.First(d => d.Id == doorId);
}
