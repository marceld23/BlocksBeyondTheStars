// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>Server → client on arriving on a body (#1113): the receiver's PERSISTED explored-map cells
/// for that body, so the planet map's fog stays lifted across sessions. One bit per 8×8-chunk cell
/// (<c>ExploredMap</c> in Shared derives the grid from the circumference on both sides); the client
/// overlays it with the live-streamed chunks. Empty <see cref="Cells"/> = nothing explored yet.</summary>
public sealed class ExploredMapData
{
    public string BodyId { get; set; } = string.Empty;
    public int Cols { get; set; }
    public int Rows { get; set; }
    public byte[] Cells { get; set; } = System.Array.Empty<byte>();
}

/// <summary>A point of interest on the current planet (for the world map): settlement, wreck, …</summary>
public sealed class NetPoi
{
    /// <summary>settlement / settlement_ruin / wreck / landing … #4800, only to clients that know flights over planets: <c>unknown</c>
    /// = a place seen from the air (<see cref="Name"/> is empty), <c>place</c> = one the player has been to (<see cref="Name"/> = its
    /// kind in the player's language, <see cref="State"/> = the kind).</summary>
    public string Type { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public float X { get; set; }
    public float Z { get; set; }

    /// <summary>#3676: the state of a marker whose type has several looks — a guardian giant is <c>lying</c>, <c>awake</c> or
    /// <c>defeated</c> (<c>GuardianGiantRules.Poi*</c>). Empty for every other type. Additive: an older client ignores it.</summary>
    public string State { get; set; } = string.Empty;

    /// <summary>#4723: the height, where the server gives one (<see cref="HasY"/>) — a net fragment's signal does. Additive: an
    /// older client ignores both fields, and an older server leaves <see cref="HasY"/> false.</summary>
    public float Y { get; set; }

    /// <summary>Whether <see cref="Y"/> is known.</summary>
    public bool HasY { get; set; }
}

/// <summary>The known points of interest on the current planet, sent on join + world switch.</summary>
public sealed class PlanetPoiList
{
    public NetPoi[] Pois { get; set; } = System.Array.Empty<NetPoi>();

    /// <summary>#4894: the mission boards of the settlements in <see cref="Pois"/>, each with its height; type
    /// <c>mission_board</c>, <see cref="NetPoi.Name"/> = the settlement. They are no places of their own: a client shows the
    /// ones around the player. Additive, and apart from <see cref="Pois"/>, where an older client would draw a type it does
    /// not know as a station.</summary>
    public NetPoi[] Boards { get; set; } = System.Array.Empty<NetPoi>();
}
