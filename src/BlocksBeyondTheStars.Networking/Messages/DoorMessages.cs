// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// Snapshot of one door for the client to render + collide. Server-authoritative: the server owns
/// the open/closed state (slide doors auto-open near players; hinge doors toggle on interact) and the
/// client only mirrors it. A door fills a doorway opening that stays air in the voxel world — it is a
/// dynamic object with a toggleable collider, not a baked block.
/// </summary>
public sealed class NetDoor
{
    public int Id { get; set; }

    /// <summary>Door kind: "slide" (sci-fi auto doors for stations/cities) or "hinge" (manual village doors).</summary>
    public string Kind { get; set; } = "slide";

    /// <summary>Doorway-gap centre in world space (floor level).</summary>
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    /// <summary>True if the wall runs along the X axis (panels slide / the leaf swings along X); else along Z.</summary>
    public bool AxisX { get; set; }

    /// <summary>Gap width in blocks along the wall axis (the door is this wide; typically 2).</summary>
    public float Width { get; set; } = 2f;

    /// <summary>Whether the door is currently open (panels retracted / leaf swung; collider disabled).</summary>
    public bool Open { get; set; }

    /// <summary>The Crystal Net mode (#2048): 0 normal, 1 locked (a conduit beside it is OFF — never opens), 2 held
    /// open (the conduit is ON — never closes). The client shows a small red / green mode light on the frame.</summary>
    public int Mode { get; set; }
}

/// <summary>Full set of doors the client should currently render for its world (server → client).</summary>
public sealed class DoorList
{
    public NetDoor[] Doors { get; set; } = System.Array.Empty<NetDoor>();

    /// <summary>#4620: the hand doors players hung, the ones a key can be linked to. A list of its own, because a city has
    /// hundreds of doors that never take one. Empty from an older server.</summary>
    public NetDoorLock[] Locks { get; set; } = System.Array.Empty<NetDoorLock>();
}

/// <summary>#4620: what a hand door a player hung tells about its lock.</summary>
public sealed class NetDoorLock
{
    public int DoorId { get; set; }

    /// <summary>Who may link a key here: whoever linked the first one, else whoever hung the door (empty: nobody known,
    /// a door of an old save).</summary>
    public string Owner { get; set; } = string.Empty;

    /// <summary>The lock (0: none yet). A key fits when it carries this id.</summary>
    public uint LockId { get; set; }

    /// <summary>The door's name, empty without a lock.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Whether the lock is shut.</summary>
    public bool Locked { get; set; }
}

/// <summary>#4620: a player links the blank key in their hand to their own door (client → server). A door that has a lock
/// already gives a spare key and keeps its name.</summary>
public sealed class LinkDoorKeyIntent
{
    public int DoorId { get; set; }

    public string Name { get; set; } = string.Empty;
}

/// <summary>#4620: the names of door locks, so a key can be called after its door wherever it turns up (server → client):
/// all of them at the join, then each new one.</summary>
public sealed class DoorLockNames
{
    public uint[] Ids { get; set; } = System.Array.Empty<uint>();

    public string[] Names { get; set; } = System.Array.Empty<string>();
}

/// <summary>Player asks to toggle a (hinge) door they're standing at — press E (client → server).</summary>
public sealed class DoorInteractIntent
{
    public int DoorId { get; set; }
}
