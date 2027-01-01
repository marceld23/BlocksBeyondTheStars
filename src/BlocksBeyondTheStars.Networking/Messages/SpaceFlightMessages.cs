// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>Client asks to launch into free space flight around its current location.</summary>
public sealed class EnterSpaceIntent
{
}

/// <summary>Client fires the ship's tractor beam as a manual sweep (quick-bar): pull nearby salvage in.</summary>
public sealed class TractorPullIntent
{
    /// <summary>The salvage drop the client auto-locked onto. When set, the server pulls THAT drop in from a
    /// generous range (depth is hard to judge in 3D flight, so the old blind radius sweep often missed drops
    /// that looked close). Empty = legacy radius sweep. Contractless-additive: old payloads default to empty.</summary>
    public string TargetEntityId { get; set; } = string.Empty;
}

/// <summary>Client asks to leave the space instance and return to the surface/base.</summary>
public sealed class LeaveSpaceIntent
{
    /// <summary>The body to land on. Empty (or the current body) = land back where you launched. A
    /// different body in the same system = land there (you flew to it in system-scale flight). Cross-
    /// system landing is not offered — use a hyperspace jump (the star map) instead.</summary>
    public string DestinationBodyId { get; set; } = string.Empty;

    /// <summary>Which fixed landing pad to touch down on (item 38); -1 = auto-pick the first free pad.</summary>
    public int PadIndex { get; set; } = -1;
    /// <summary>#3069: land on a player-built base pad instead — its cell on the destination body (<see cref="PadIndex"/> is
    /// then ignored). Appended contractless fields: an older server reads a communal landing.</summary>
    public bool HasPadCell { get; set; }
    public int PadCellX { get; set; }
    public int PadCellY { get; set; }
    public int PadCellZ { get; set; }
}

/// <summary>Client fires a built ship weapon at a space entity. The server validates and resolves the hit.
/// Contractless-additive aim fields (#693): the ship's forward direction at the moment of firing, so the
/// server can enforce a firing arc. An all-zero direction (older client) skips the arc check.</summary>
public sealed class FireWeaponIntent
{
    public string WeaponKey { get; set; } = string.Empty;
    public string TargetEntityId { get; set; } = string.Empty;
    public float DirX { get; set; }
    public float DirY { get; set; }
    public float DirZ { get; set; }
}

/// <summary>Client reports its ship's position while flying in space (server validates + checks collisions).</summary>
public sealed class ShipMoveIntent
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    /// <summary>Heading of the ship (or the floating EVA suit) so other players in the instance can see which
    /// way you face.</summary>
    public float Yaw { get; set; }
}

/// <summary>Client → server: the player starts (Active = true) or ends (Active = false) an EVA spacewalk —
/// floating outside the ship in space on foot. The server honours a start only while the player is actually
/// in a space instance; on EVA the suit's life support is off, so oxygen drains until they board again.</summary>
public sealed class SetEvaIntent
{
    public bool Active { get; set; }
}

/// <summary>Authoritative ship hull/shield, sent on join and whenever they change.</summary>
public sealed class ShipCombatStatus
{
    public float Hull { get; set; }
    public float HullMax { get; set; }
    public float Shield { get; set; }
    public float ShieldMax { get; set; }

    /// <summary>Space-radar range in world units (base + radar-module bonus); drives the HUD radar scale.</summary>
    public float RadarRange { get; set; } = 130f;

    /// <summary>The active ship's fitted module keys — lets the flight HUD build its ship-systems quick-bar
    /// (weapon, tractor beam, …) from what the ship actually carries.</summary>
    public string[] Modules { get; set; } = System.Array.Empty<string>();

    /// <summary>#3754: the factor on the top speed while the boost is on. Contractless-additive: an older server leaves
    /// the four manoeuvre values 0 and the client then flies by the defaults.</summary>
    public float BoostPower { get; set; }

    /// <summary>#3754: seconds a full boost charge lasts.</summary>
    public float BoostSeconds { get; set; }

    /// <summary>#3754: seconds an empty boost charge takes to fill.</summary>
    public float BoostRecharge { get; set; }

    /// <summary>#3753: seconds between two barrel rolls.</summary>
    public float RollCooldown { get; set; }

    /// <summary>#4434: the flown ship has no boost (<c>ShipDefinition.NoBoost</c>): <see cref="BoostSeconds"/> is 0 and
    /// <see cref="BoostPower"/> 1, and the client shows neither the boost bar nor its key. A flag of its own because a 0
    /// above alone reads as "an older server, fly by the defaults". Additive like the values above.</summary>
    public bool NoBoost { get; set; }

    /// <summary>#3758: the world lets this ship's combat weapons fire on hostiles (space combat on, ship weapons
    /// allowed) — the flight view draws the point-defence turret's shots only then. Additive like the values above.</summary>
    public bool CombatWeaponsOn { get; set; }
}

/// <summary>Client → server (#3753, #3754): the pilot rolls (<c>Kind</c> = <c>ShipManeuverKinds.Roll</c>) or switches
/// the boost on or off (<c>ShipManeuverKinds.Boost</c> with <see cref="On"/>). The server decides: a roll before the
/// cooldown has passed opens no evade window, and the boost runs only while the server's charge lasts.</summary>
public sealed class ShipManeuverIntent
{
    public byte Kind { get; set; }

    /// <summary>For the boost: on or off.</summary>
    public bool On { get; set; }
}

/// <summary>Server → client (#3756): a hostile's heavy shot. <c>Phase</c> is <c>SpaceCombatRules.HeavyPhaseCharge</c>
/// when the charge starts (it fires <see cref="Seconds"/> later — the warning to roll or fly clear), then
/// <c>HeavyPhaseHit</c> or <c>HeavyPhaseMiss</c> when it fires. Sent to every pilot of the flight instance; only the
/// one named in <see cref="TargetPlayerId"/> is aimed at.</summary>
public sealed class SpaceHeavyShot
{
    public string EntityId { get; set; } = string.Empty;
    public string TargetPlayerId { get; set; } = string.Empty;
    public byte Phase { get; set; }
    public float Seconds { get; set; }

    /// <summary>#3900: what to draw — empty = the classic heavy shot, <c>SpaceCombatRules.HeavyStyleMegaLaser</c>
    /// ("mega_laser") = the escort cruiser's mega laser: during the charge an aiming line from the barrel to the
    /// target, then one thick beam. Additive like the fields below: an older server leaves them empty / 0, and an older
    /// client draws its classic glow.</summary>
    public string Style { get; set; } = string.Empty;

    /// <summary>#3900: where the shot comes from — the firing hostile's centre at this moment, in the instance's flight
    /// coordinates (the client adds its model's barrel offset; the hostile keeps moving during the charge, so the line
    /// should follow the entity <see cref="EntityId"/> and use this only as the start).</summary>
    public float OriginX { get; set; }

    /// <inheritdoc cref="OriginX"/>
    public float OriginY { get; set; }

    /// <inheritdoc cref="OriginX"/>
    public float OriginZ { get; set; }

    /// <summary>#3900: where the shot points. Charge: the aimed pilot's ship at this moment (the aim follows that ship
    /// until it fires — draw the line to the ship of <see cref="TargetPlayerId"/> and use this as the start). Hit: the
    /// ship's position when it was hit. Miss: where the beam ended — the rock it hit (<see cref="Blocked"/>), else the
    /// spot it was last aimed at.</summary>
    public float TargetX { get; set; }

    /// <inheritdoc cref="TargetX"/>
    public float TargetY { get; set; }

    /// <inheritdoc cref="TargetX"/>
    public float TargetZ { get; set; }

    /// <summary>#3900: the shot's reach in flight units — a target further away than this when it fires is missed. 0
    /// from an older server (the classic reach then: the engage range times <c>HeavyReachFactor</c>).</summary>
    public float Range { get; set; }

    /// <summary>#3900: with a miss — the beam ended on an asteroid between the hostile and its target (the pilot hid
    /// behind a rock).</summary>
    public bool Blocked { get; set; }
}

/// <summary>Snapshot of the space instance a player is in (sent on entry and on change).</summary>
public sealed class SpaceState
{
    public string InstanceId { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public NetCombatEntity[] Entities { get; set; } = System.Array.Empty<NetCombatEntity>();

    /// <summary>True when the flight view should appear without the take-off sequence — you were already in
    /// space (e.g. taking the helm again from inside the ship), so there is no launch from a surface.</summary>
    public bool SkipLaunch { get; set; }

    /// <summary>#4790: this flight was opened by a climb from a flight over the planet; always together with
    /// <see cref="SkipLaunch"/>. Additive; an older client ignores it.</summary>
    public bool FromAir { get; set; }

    /// <summary>True when the player arrived in this flight via a hyperjump into a new star system — the
    /// client plays the warp VFX as the view opens (there is no surface take-off).</summary>
    public bool Hyperjump { get; set; }

    /// <summary>#2118: set when the flight resumes where the ship was left floating (taking the helm again from the
    /// ship interior, stepping out of its airlock, undocking back to an EVA): the ship's position in this instance's
    /// flight coordinates and its heading (degrees) — the view places the ship there instead of the launch point.
    /// Additive; an older client ignores it.</summary>
    public bool HasResumePose { get; set; }
    public float ResumeX { get; set; }
    public float ResumeY { get; set; }
    public float ResumeZ { get; set; }
    public float ResumeYaw { get; set; }

    /// <summary>#1614: this flight is an automatic transit from a parked ship. The client plays its stages
    /// hands-off — the take-off, or after a warp a short hold — and reports each one with
    /// <see cref="TransitLaunchDoneIntent"/>; the server answers with the next stage. Re-sent false when a transit
    /// ends in flight (a refused landing), so the client hands the controls back.</summary>
    public bool AutomaticTransit { get; set; } = false;

    /// <summary>#1614: the body the transit lands on, so the landing descent heads for it. Empty when the transit
    /// ends in flight or no transit runs. Additive; an older client ignores it.</summary>
    public string TransitDestinationBodyId { get; set; } = string.Empty;

    /// <summary>Friendly names of the star system and the body this flight is anchored on (#1565). An in-flight
    /// hyperjump never lands, so no <see cref="WorldReset"/> carries the new identity — the HUD, the F1 form and
    /// the orbit view kept the departure system's name until the next landing.</summary>
    public string SystemName { get; set; } = string.Empty;
    public string BodyName { get; set; } = string.Empty;

    /// <summary>The OTHER players sharing this space instance (excludes the recipient) — their ship or floating
    /// EVA suit, so everyone can see each other out here.</summary>
    public NetSpacePlayer[] Players { get; set; } = System.Array.Empty<NetSpacePlayer>();

    /// <summary>#2737: the players flying in the OTHER flight instances of this star system (they launched from another
    /// body), already converted into this instance's flight frame (the star-map offset of the two anchor bodies ×
    /// <c>SystemBodyLayout.FlightViewScale</c>, like the belt rocks and wrecks). Each carries
    /// <see cref="NetSpacePlayer.AnchorBodyId"/>. A navigation target only: the client offers them in the target lock and
    /// on the radar, never as a ship in the scene (no docking, no collision). Additive; an older client ignores it.</summary>
    public NetSpacePlayer[] SystemPilots { get; set; } = System.Array.Empty<NetSpacePlayer>();

    /// <summary>#2238: the entities of this instance the RECIPIENT has already read with the ship scanner (anomalies,
    /// wrecks, wormholes — the kinds the server remembers per object). The lock-on label shows "✓ scanned" and an
    /// anomaly stays calm across visits. Additive; an older client ignores it.</summary>
    public string[] ScannedIds { get; set; } = System.Array.Empty<string>();

    /// <summary>#2242: true when the player arrived in this flight through a wormhole — the client plays the rift
    /// transit instead of the hyperspace warp. Additive.</summary>
    public bool Wormhole { get; set; }

    /// <summary>#2636: set when the flight opens on an EVA with the suit at a spot of its own — a derelict's boarder who
    /// fell out through its hull floats next to the hole, not beside the ship (which waits at the resume pose). The suit's
    /// eye position in this instance's flight coordinates and its heading (degrees); the view starts the spacewalk there
    /// once the server reports the EVA. Additive; an older client starts the suit beside the ship.</summary>
    public bool HasEvaStart { get; set; }
    public float EvaStartX { get; set; }
    public float EvaStartY { get; set; }
    public float EvaStartZ { get; set; }
    public float EvaStartYaw { get; set; }

    /// <summary>#4922: <see cref="Entities"/> leaves out the rocks (kind Asteroid) the recipient already has and that did not
    /// change; <see cref="RocksGone"/> names the ones that are no more. Sent only to a client with
    /// <see cref="ClientFeatures.Rocks1"/>, whose <c>NetworkClient</c> fills them in again before anyone sees the state.
    /// Additive.</summary>
    public bool RocksKept { get; set; }
    public string[]? RocksGone { get; set; }
}

/// <summary>A remote player's presence in a space instance: their ship (or floating EVA suit) position +
/// heading, for the flight view to render. Server → client, inside <see cref="SpaceState"/>.</summary>
public sealed class NetSpacePlayer
{
    public string PlayerId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }

    /// <summary>True = a floating suit on an EVA; false = piloting a ship.</summary>
    public bool Eva { get; set; }

    /// <summary>Ship hull colour (packed 0xRRGGBB) so other players see this pilot's ship in their colour
    /// (item 32). 0 = unset → the client falls back to the default steel tint.</summary>
    public int Hull { get; set; }

    /// <summary>#2431: the ship floats parked while its pilot walks inside it — other clients keep drawing the hull,
    /// engines off. It used to vanish for everyone the moment the pilot left the helm. Additive; an older client
    /// ignores it and draws the ship as flying.</summary>
    public bool Parked { get; set; }

    /// <summary>#2709: on a spacewalk (<see cref="Eva"/>) the X/Y/Z/Yaw above are the suit — this pose is the pilot's
    /// ship floating where they stepped out, so the others keep seeing it (it used to vanish while its pilot was
    /// outside). Only meaningful with <see cref="HasShipPose"/>. Additive; an older client ignores it.</summary>
    public bool HasShipPose { get; set; }

    public float ShipX { get; set; }
    public float ShipY { get; set; }
    public float ShipZ { get; set; }
    public float ShipYaw { get; set; }

    /// <summary>#2709: the pilot's suit colours (packed 0xRRGGBB, as in <see cref="PlayerPresence"/>), so a spacewalking
    /// partner is drawn in their own spacesuit look. 0 = unset (an NPC trader's pose) → the client's default suit.</summary>
    public int Skin { get; set; }
    public int Torso { get; set; }
    public int Arms { get; set; }
    public int Legs { get; set; }

    /// <summary>#2737: on a <see cref="SpaceState.SystemPilots"/> entry, the body whose flight this pilot is in (the body
    /// they launched from) — the lock label reads "Flying near …", since you meet them by landing there and launching
    /// again. Empty on a <see cref="SpaceState.Players"/> entry. Additive; an older client ignores it.</summary>
    public string AnchorBodyId { get; set; } = string.Empty;
}

/// <summary>A space entity was destroyed (asteroid mined or enemy defeated).</summary>
public sealed class SpaceEntityDestroyed
{
    public string Id { get; set; } = string.Empty;
}

/// <summary>The player has left space (manually, or because the ship was disabled — no permanent loss).</summary>
public sealed class SpaceClosed
{
    public string Reason { get; set; } = string.Empty;

    /// <summary>True when the exit was forced by ship defeat (ship recovered to base, player respawned).</summary>
    public bool ShipDisabled { get; set; }
}
