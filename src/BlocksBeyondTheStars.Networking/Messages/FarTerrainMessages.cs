// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Networking.Messages;

/// <summary>Server → client (#1820): everything the client's own generator needs to draw THIS world's far terrain
/// exactly as the server generates it — sent after every JoinAccepted / WorldReset. The preview generators (minimap,
/// orbit sphere) approximate; the far view sits next to real chunks, so it must match them.</summary>
public sealed class FarTerrainWorldInfo
{
    public int WorldId { get; set; }
    public string LocationId { get; set; } = string.Empty;
    public string PlanetType { get; set; } = string.Empty;
    public int Circumference { get; set; }
    public bool Cratered { get; set; }
    public bool ContinentsEnabled { get; set; }
    public bool LavaCoreVolcanoes { get; set; }
    public int TerrainGeneration { get; set; }

    /// <summary>Whether this is the world's start planet (#4550): from terrain generation 59 its landscape always rolls an average
    /// character. Additive: an older server leaves it false.</summary>
    public bool StartBody { get; set; }

    /// <summary>Whether the world was made with the option for plant life off: no tree stands anywhere, so none may show on the
    /// horizon. Additive: an older server leaves it false.</summary>
    public bool NoPlants { get; set; }

    /// <summary>A void world (station, ship interior) has no terrain: the far view switches off.</summary>
    public bool Void { get; set; }

    /// <summary>The world's flattened landing pads, <see cref="PadStride"/> ints each: centreX, centreZ, surfaceY,
    /// radius, islet (0/1), plateauRadius, isletRadius, classicShape (0/1).</summary>
    public int[] Pads { get; set; } = System.Array.Empty<int>();

    public const int PadStride = 8;

    /// <summary>#3570 (terrain generation 40): the ground the world's structures reserved — <see cref="SiteStride"/> ints each:
    /// minX, minZ, width, length, floorY, radius, maxCut, maxFill. The client's generator levels and grades it exactly as the
    /// server's does, so the far view meets the real chunks around a town. Additive (contractless): an older server sends none.</summary>
    public int[] Sites { get; set; } = System.Array.Empty<int>();

    public const int SiteStride = 8;

    /// <summary>#3059: the farthest tile centre (blocks from the player, wrap-aware) this server answers
    /// <see cref="FarTerrainTileRequest"/>s for; the client asks for nothing beyond it. Additive (contractless): an
    /// older client ignores it, and an older server leaves it 0, which means <see cref="LegacyMaxTileRangeBlocks"/>.</summary>
    public int MaxTileRangeBlocks { get; set; }

    /// <summary>The slack a server adds to the largest far view it serves: the streamed view (16 chunks) plus one tile —
    /// room for a requested tile's own extent and for the player's position lagging behind on the server.</summary>
    public const int TileRangeSlackBlocks = 16 * 16 + FarTerrainTile.TileBlocks;

    /// <summary>What a server from before #3059 answers: the old largest far view (1024 blocks) plus the slack.</summary>
    public const int LegacyMaxTileRangeBlocks = 1024 + TileRangeSlackBlocks;
}

/// <summary>Client → server (#1821): which far-terrain tiles the client's far view needs. Tiles are
/// <see cref="FarTerrainTile.TileBlocks"/>-block squares on the canonical block grid; the server answers each with a
/// <see cref="FarTerrainTile"/> and re-sends it when an edit changes it.</summary>
public sealed class FarTerrainTileRequest
{
    /// <summary>The world the client asks about (the WorldId of its last JoinAccepted / WorldReset).</summary>
    public int WorldId { get; set; }

    /// <summary>Flat (tileX, tileZ) pairs, canonical tile indices. The server serves at most
    /// <see cref="FarTerrainTile.MaxTilesPerRequest"/> pairs per request.</summary>
    public int[] Tiles { get; set; } = System.Array.Empty<int>();
}

/// <summary>Server → client (#1821): the persisted builds of one far-terrain tile — cities, settlements, ruins and
/// player builds, which the client's seed-based far terrain cannot know. One entry per
/// <see cref="CellBlocks"/>×<see cref="CellBlocks"/> cell that holds any non-air edit: the highest such edit's height,
/// block and tint. The four arrays run in step; an empty tile has empty arrays.</summary>
public sealed class FarTerrainTile
{
    public const int TileBlocks = 64;
    public const int CellBlocks = 4;
    public const int CellsPerSide = TileBlocks / CellBlocks;
    public const int MaxTilesPerRequest = 48;

    public int WorldId { get; set; }
    public int TileX { get; set; }
    public int TileZ { get; set; }

    /// <summary>Bumped whenever an edit inside the tile changes it (the client keeps the newest).</summary>
    public int Version { get; set; }

    /// <summary>Cell index within the tile: cellZ × <see cref="CellsPerSide"/> + cellX.</summary>
    public byte[] Cells { get; set; } = System.Array.Empty<byte>();
    public short[] TopY { get; set; } = System.Array.Empty<short>();
    public ushort[] Blocks { get; set; } = System.Array.Empty<ushort>();
    public int[] Tints { get; set; } = System.Array.Empty<int>();
}
