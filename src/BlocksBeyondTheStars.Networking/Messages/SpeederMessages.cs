// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>
/// Hover speeders (craftable single-seat surface vehicles). A speeder is a server-authoritative entity the
/// owner deploys from the <c>speeder</c> hotbar item (via the existing <see cref="UseGadgetIntent"/> path),
/// boards, and drives across a planet surface. It hovers over the terrain, runs on its own energy cell and can
/// be damaged + destroyed. The server owns position, hull, fuel and the driver bond; the client renders what
/// these messages describe and predicts its own driving locally. While a speeder is driven its live position
/// follows the driver's presence stream, so no high-rate movement message is needed — only the discrete state
/// snapshot below plus collision reports.
/// </summary>
public sealed class NetSpeeder
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Owning player (only the owner can board, pack up or refuel it).</summary>
    public string OwnerId { get; set; } = string.Empty;

    /// <summary>Player currently piloting it, or empty when parked. When set, the client anchors the speeder to
    /// that player's presence pose so it moves smoothly without a dedicated movement channel.</summary>
    public string DriverId { get; set; } = string.Empty;

    /// <summary>Parked world position (authoritative when not driven).</summary>
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    /// <summary>Heading in degrees.</summary>
    public float Yaw { get; set; }

    public float Hull { get; set; }
    public float HullMax { get; set; }
    public float Fuel { get; set; }
    public float FuelMax { get; set; }

    /// <summary>Hull paint as 0xRRGGBB (0 = default).</summary>
    public int HullColor { get; set; }

    /// <summary>Vehicle kind: <c>"speeder"</c> (hover, ground) or <c>"boat"</c> (floats on water, #1215).
    /// Additive — an older client ignores it and renders a speeder. Empty reads as a speeder.</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>The owner's own design, built at a vehicle workshop (#4260): a
    /// <see cref="Shared.Definitions.VehicleDesign"/> code. Empty = the standard design. Additive — a client that does
    /// not know it draws the standard design.</summary>
    public string Design { get; set; } = string.Empty;
}

/// <summary>Full set of speeders the client should show on its world (server → client). Sent on join and on any
/// discrete change (deploy / board / exit / pack up / refuel / damage / destroy), and to the driver periodically
/// while driving so their HUD hull + energy gauges stay current.</summary>
public sealed class SpeederList
{
    public NetSpeeder[] Speeders { get; set; } = System.Array.Empty<NetSpeeder>();
}

/// <summary>The player asks to board a parked speeder they own (client → server). The server validates ownership,
/// proximity and that it isn't already driven, then bonds the player as its driver.</summary>
public sealed class EnterSpeederIntent
{
    public string SpeederId { get; set; } = string.Empty;
}

/// <summary>The driving player asks to dismount (client → server). The server parks the speeder where it is and
/// places the player back on foot beside it (#1662 — before that the player stayed on the seat, inside the hull).</summary>
public sealed class ExitSpeederIntent
{
}

/// <summary>The owner, standing at their landed ship's cockpit or console, asks the ship to bring one of their
/// deployed vehicles back (client → server, #1661): a speeder sunk on the seabed or wedged in a hillside, a boat
/// left on the far shore. The server parks the vehicle beside the ship — a speeder on the nearest dry standable
/// cell off the pad, a boat on the nearest waterline — and refuses while it is driven, when the ship is not landed
/// here, or when the vehicle lives on another world. Bound to the ship on purpose: it is a recovery, not a free
/// teleport across the map.</summary>
public sealed class RecallVehicleIntent
{
    public string VehicleId { get; set; } = string.Empty;
}

/// <summary>The owner asks to pack a deployed speeder back into the <c>speeder</c> item (client → server). The
/// server removes the entity, returns one item and forgets the record. Refused if someone is driving it.</summary>
public sealed class StowSpeederIntent
{
    public string SpeederId { get; set; } = string.Empty;
}

/// <summary>The owner asks to refuel a speeder from an energy cell in their inventory (client → server).</summary>
public sealed class RefuelSpeederIntent
{
    public string SpeederId { get; set; } = string.Empty;
}

/// <summary>The driving client reports a hard collision (it owns the hover physics, like on-foot fall damage):
/// the speed at which the speeder slammed into terrain/structure. The server computes + applies the hull damage
/// (and a small jolt to the driver), so the magnitude stays authoritative.</summary>
public sealed class SpeederImpactIntent
{
    public string SpeederId { get; set; } = string.Empty;
    public float Speed { get; set; }
}

/// <summary>The driver of an armed vehicle pulls the trigger (client → server, #4504, the Guardian speeder's laser). The
/// client names only the vehicle: the server checks that the sender drives it and that its item carries a weapon, keeps
/// the weapon's cooldown, picks the target itself (the nearest hostile in a cone in front of the vehicle) and pays the
/// shot from the vehicle's own cell. A press with nothing to hit, or inside the cooldown, is silently ignored.</summary>
public sealed class VehicleFireIntent
{
    public string SpeederId { get; set; } = string.Empty;
}

/// <summary>
/// The player, standing at a vehicle workshop block, asks to turn what stands in its build box into their own design
/// for a vehicle kind — or, with <see cref="Reset"/>, to go back to the standard design (client → server, #4260). The
/// server reads the box itself: the client names only the workshop's cell and the kind. A build uses the blocks up (they
/// leave the world); the blocks the previous design held come back. Refused as a whole, with the reason, or carried out
/// as a whole.
/// </summary>
public sealed class BuildVehicleDesignIntent
{
    /// <summary>The workshop block's cell.</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary><c>"speeder"</c> or <c>"boat"</c> (anything else reads as a speeder).</summary>
    public string Kind { get; set; } = string.Empty;

    /// <summary>True = give the kind its standard design back (the box is not read).</summary>
    public bool Reset { get; set; }
}

/// <summary>The receiving player's own vehicle designs (server → client, #4260): on join and after every build or
/// reset. Parallel arrays — <see cref="Kinds"/>[i] has the design <see cref="Codes"/>[i]; a kind that is not listed has
/// the standard design. The client needs them where no live vehicle carries them: the miniature held in the hand and
/// the workshop's window.</summary>
public sealed class VehicleDesignList
{
    public string[] Kinds { get; set; } = System.Array.Empty<string>();
    public string[] Codes { get; set; } = System.Array.Empty<string>();
}

/// <summary>A one-shot speeder effect broadcast to everyone on the world (server → client): a deploy shimmer or a
/// destruction explosion at a position, so other players see it too.</summary>
public sealed class SpeederFx
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    /// <summary>"deploy" (materialise shimmer) or "explode" (destruction burst).</summary>
    public string Kind { get; set; } = string.Empty;
}
