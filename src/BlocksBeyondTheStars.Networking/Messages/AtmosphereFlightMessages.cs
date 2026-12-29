// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

// Flying over a planet (#4790). One pose for everybody: X and Z are the middle of the ship's design box (canonical), Y is the
// underside of the hull, yaw is in degrees with 0 = +Z, a positive pitch = nose down.

/// <summary>What a <see cref="PadApproachIntent"/> asks for.</summary>
public static class PadApproachKinds
{
    /// <summary>Reserve the pad, or renew the reservation.</summary>
    public const byte Reserve = 0;

    /// <summary>The ship hangs over the pad: put it down.</summary>
    public const byte TouchDown = 1;

    /// <summary>Ends every landing: held spot, reservation and search.</summary>
    public const byte Cancel = 2;
}

/// <summary>Where a dive stands (<see cref="AtmosphereEntryState.Phase"/>).</summary>
public static class EntryPhases
{
    public const byte Loading = 0;

    /// <summary>The player is being moved into the world: always the first message of the change of world.</summary>
    public const byte Switching = 1;

    public const byte Cancelled = 2;
    public const byte Refused = 3;
}

/// <summary>Why an <see cref="AirborneState"/> came.</summary>
public static class AirborneSources
{
    public const byte Dive = 0;
    public const byte LiftOff = 1;

    /// <summary>The server set the ship back.</summary>
    public const byte Correction = 2;

    public const byte Ended = 3;
}

/// <summary>Where a ship may land on this body (<see cref="AirborneState.LandingMode"/>).</summary>
public static class LandingModes
{
    public const byte None = 0;
    public const byte Anywhere = 1;

    /// <summary>A gas world: only on its landing decks.</summary>
    public const byte DecksOnly = 2;
}

/// <summary>The look of the landing ring (<see cref="LandingSpotState.Grade"/>).</summary>
public static class LandingGrades
{
    public const byte Hidden = 0;

    /// <summary>Level ground: a height difference of 0 or 1.</summary>
    public const byte Good = 1;

    /// <summary>The legs level the ship out: a height difference of 2 or 3.</summary>
    public const byte Legs = 2;

    public const byte No = 3;
}

/// <summary>What a <see cref="LandingGuide"/> leads to.</summary>
public static class LandingGuideKinds
{
    public const byte Spot = 0;
    public const byte Pad = 1;

    /// <summary>There is nowhere to land; <see cref="LandingGuide.Reason"/> says why.</summary>
    public const byte None = 2;
}

/// <summary>Client → server: dive from space into a body's atmosphere. The server answers with <see cref="AtmosphereEntryState"/>,
/// loads the world while the ship is still in space and moves the player in when both are ready.</summary>
public sealed class EnterAtmosphereIntent
{
    /// <summary>The body; empty = the home body of the flight.</summary>
    public string BodyId { get; set; } = string.Empty;

    /// <summary>The column under the nose of the ship.</summary>
    public int X { get; set; }
    public int Z { get; set; }

    /// <summary>The heading over the ground in degrees, 0 = +Z.</summary>
    public float Heading { get; set; }
}

/// <summary>Client → server: turn back from a dive that is still loading.</summary>
public sealed class CancelEntryIntent
{
}

/// <summary>Client → server, once per dive: the clouds around the ship are closed, the world may change now.</summary>
public sealed class EntryCoverClosedIntent
{
}

/// <summary>Client → server: take off with the parked ship and fly it by hand over the planet.</summary>
public sealed class LiftOffIntent
{
}

/// <summary>Client → server, unreliable: where the ship is while the player flies it over a planet (10 a second, 2 while it hovers).
/// The only movement message of a flight.</summary>
public sealed class FlightPoseIntent
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float Roll { get; set; }
    public float Speed { get; set; }

    /// <summary>The world the pose belongs to; a pose of another world is dropped.</summary>
    public int WorldId { get; set; }

    /// <summary>Grows for the whole connection; an older pose that arrives late is dropped.</summary>
    public int Sequence { get; set; }
}

/// <summary>Client → server: land on open ground, in two steps. First the server looks for the best place near the column, holds it
/// and answers with a <see cref="LandingGuide"/>; then, with <see cref="TouchDown"/>, the ship hangs over that place and is put
/// down.</summary>
public sealed class LandHereIntent
{
    public float X { get; set; }
    public float Z { get; set; }
    public bool TouchDown { get; set; }
}

/// <summary>Client → server: land on a landing pad from the air. A communal pad is named by <see cref="PadIndex"/>, a player's base
/// pad by its cell.</summary>
public sealed class PadApproachIntent
{
    /// <summary>See <see cref="PadApproachKinds"/>.</summary>
    public byte Kind { get; set; }

    public int PadIndex { get; set; } = -1;

    /// <summary>A base pad: <see cref="PadCellX"/>… name it.</summary>
    public bool HasPadCell { get; set; }
    public int PadCellX { get; set; }
    public int PadCellY { get; set; }
    public int PadCellZ { get; set; }
}

/// <summary>Client → server: leave the planet for orbit. The place in orbit is the client's proposal (only it knows how the drawn
/// globe is turned); the server holds it to a shell around the body.</summary>
public sealed class ClimbToOrbitIntent
{
    /// <summary>False = no proposal: the server takes the place straight above.</summary>
    public bool HasOrbitPose { get; set; }

    /// <summary>In units of the space scene.</summary>
    public float OrbitX { get; set; }
    public float OrbitY { get; set; }
    public float OrbitZ { get; set; }
    public float OrbitYaw { get; set; }
}

/// <summary>Server → client: where a dive stands.</summary>
public sealed class AtmosphereEntryState
{
    public string BodyId { get; set; } = string.Empty;

    /// <summary>See <see cref="EntryPhases"/>.</summary>
    public byte Phase { get; set; }

    /// <summary>A server text (<c>@srv…</c>) for the player, or empty.</summary>
    public string Reason { get; set; } = string.Empty;

    /// <summary>The dive goes back into the world the client still has: no <see cref="WorldReset"/> follows.</summary>
    public bool SameWorld { get; set; }
}

/// <summary>Server → client: the player flies his ship over a planet, or does so no longer. The only word that begins or ends a
/// flight on the client; it also sets the ship to a pose.</summary>
public sealed class AirborneState
{
    public bool Active { get; set; }

    /// <summary>See <see cref="AirborneSources"/>.</summary>
    public byte Source { get; set; }

    /// <summary>A server text (<c>@srv…</c>) for the player, or empty.</summary>
    public string Reason { get; set; } = string.Empty;

    public int WorldId { get; set; }
    public string BodyId { get; set; } = string.Empty;

    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public float Speed { get; set; }

    /// <summary>The highest the ship flies here (a world height).</summary>
    public float Ceiling { get; set; }

    /// <summary>What this ship makes of the top speed (<c>AtmosphereFlightRules.ShipFactor</c>).</summary>
    public float ShipFactor { get; set; } = 1f;

    /// <summary>A small body: flown over slowly.</summary>
    public bool SmallBody { get; set; }

    /// <summary>See <see cref="LandingModes"/>.</summary>
    public byte LandingMode { get; set; }
}

/// <summary>One ship in the air. Its colours come from the ship's design.</summary>
public sealed class NetFlyingShip
{
    public string PlayerId { get; set; } = string.Empty;

    /// <summary>The pilot's name: a receiver who never met them on this world has no presence to read it from. Empty = unknown.</summary>
    public string Name { get; set; } = string.Empty;

    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    public float Roll { get; set; }
    public float Speed { get; set; }
}

/// <summary>Server → client: every ship that flies over this world, the receiver's own included (10 a second while there is one; one
/// empty list when the last is gone).</summary>
public sealed class FlyingShips
{
    public int WorldId { get; set; }
    public NetFlyingShip[] Ships { get; set; } = System.Array.Empty<NetFlyingShip>();
}

/// <summary>Server → client: the best landing place near a low and slow ship, or why there is none. The server sends it by itself
/// when it changes.</summary>
public sealed class LandingSpotState
{
    public int X { get; set; }
    public int Z { get; set; }

    /// <summary>The deck height, as of a landing pad: the hull stands one block above it.</summary>
    public int DeckY { get; set; }

    /// <summary>See <see cref="LandingGrades"/>.</summary>
    public byte Grade { get; set; }

    /// <summary>The number of a <c>LandingRefusal</c>.</summary>
    public byte Reason { get; set; }
}

/// <summary>Server → client: where the ship flies to for the landing the pilot asked for with <see cref="LandHereIntent"/>.</summary>
public sealed class LandingGuide
{
    /// <summary>See <see cref="LandingGuideKinds"/>.</summary>
    public byte Kind { get; set; }

    /// <summary>The pose of the ship at rest.</summary>
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    public int PadIndex { get; set; } = -1;

    /// <summary>A base pad: <see cref="PadCellX"/>… name it.</summary>
    public bool HasPadCell { get; set; }
    public int PadCellX { get; set; }
    public int PadCellY { get; set; }
    public int PadCellZ { get; set; }

    /// <summary>A server text (<c>@srv…</c>) for the player, or empty.</summary>
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Server → client: the answer to a <see cref="PadApproachIntent"/>, or the word that a reservation is lost.</summary>
public sealed class PadReservation
{
    public bool Ok { get; set; }

    /// <summary>A server text (<c>@srv…</c>) for the player, or empty.</summary>
    public string Reason { get; set; } = string.Empty;

    public int PadIndex { get; set; } = -1;

    /// <summary>A base pad: <see cref="PadCellX"/>… name it.</summary>
    public bool HasPadCell { get; set; }
    public int PadCellX { get; set; }
    public int PadCellY { get; set; }
    public int PadCellZ { get; set; }

    /// <summary>The pose of the ship at rest.</summary>
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    public float SecondsLeft { get; set; }
}

/// <summary>Server → client: which cells of a body's map this player has seen from the air, on the grid of
/// <see cref="ExploredMapData"/>. Either the whole map (<see cref="Cells"/>) or what is new (<see cref="Added"/>).</summary>
public sealed class SeenFromAirData
{
    public string BodyId { get; set; } = string.Empty;
    public int Cols { get; set; }
    public int Rows { get; set; }

    /// <summary>One bit per cell; empty when the message only adds cells.</summary>
    public byte[] Cells { get; set; } = System.Array.Empty<byte>();

    /// <summary>The indexes of the cells that are new since the last message.</summary>
    public int[] Added { get; set; } = System.Array.Empty<int>();
}
