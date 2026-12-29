// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>Client → server (#4789): the ship in space flies towards a body, so its world can be worked out ahead of time. Sent when
/// the body changes, then every 5 seconds; never while a dive runs or in the air. Only a wish: the server answers with
/// <see cref="BodyLandInfo"/> and <see cref="WorldLoadProgress"/> when it has something to say.</summary>
public sealed class AtmosphereApproachIntent
{
    /// <summary>The body ahead; empty = turned away.</summary>
    public string BodyId { get; set; } = string.Empty;

    /// <summary>The column the ship aims at.</summary>
    public int X { get; set; }
    public int Z { get; set; }
}

/// <summary>Server → client: what the client's generator needs to draw the land of a body before the player is there — to everybody
/// who approaches or enters it. Comes when the body's landing pads are known, and again when its world is ready, then with every
/// building site.</summary>
public sealed class BodyLandInfo
{
    /// <summary>The same facts as for the current world. <see cref="FarTerrainWorldInfo.LocationId"/> names the body;
    /// <see cref="FarTerrainWorldInfo.WorldId"/> has no meaning here.</summary>
    public FarTerrainWorldInfo Land { get; set; } = new();

    /// <summary>The world is ready: the building sites are complete.</summary>
    public bool GroundReady { get; set; }
}

/// <summary>Server → client: how far the world of a body is — to everybody who approaches or enters it or waits for its list of
/// landing pads. At once when he starts to watch, then on a change (at most 5 a second) and at least every 5 seconds, so the
/// client can tell a slow server from a silent one.</summary>
public sealed class WorldLoadProgress
{
    public string BodyId { get; set; } = string.Empty;

    /// <summary>The steps done, of <see cref="Steps"/>.</summary>
    public int Step { get; set; }
    public int Steps { get; set; }

    /// <summary>The load broke off; it can be tried again.</summary>
    public bool Failed { get; set; }
}
