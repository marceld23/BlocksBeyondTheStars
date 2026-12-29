// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Film;

/// <summary>The world a film set was cut out of: what its generator, its sky and its colours need. Baked with the set, so a later
/// change to the colour rolls or the terrain leaves the film as it is.</summary>
public sealed class FilmWorld
{
    public int TerrainGeneration { get; set; }

    public long Seed { get; set; }

    public string PlanetType { get; set; } = string.Empty;

    public string BodyId { get; set; } = string.Empty;

    /// <summary>The "System · Body" name the colours of its plants are rolled with.</summary>
    public string FloraKey { get; set; } = string.Empty;

    public int Circumference { get; set; }

    public int SeaLevel { get; set; }

    public int SkyRgb { get; set; }

    public int CloudRgb { get; set; }

    public int FloraRgb { get; set; }

    public int WaterRgb { get; set; }

    public int WaterMode { get; set; }

    public int MistRgb { get; set; }

    public float CloudDensity { get; set; }

    public float AirDensity { get; set; }

    public float MistAmount { get; set; }

    public float MistWispiness { get; set; }

    public float CloudBaseY { get; set; }

    public float CloudTopY { get; set; }
}

/// <summary>What a chunk of a film set is for. One file holds both sizes of the set.</summary>
[Flags]
public enum FilmChunkUse : byte
{
    /// <summary>Only a neighbour: the mesher reads it, nothing of it is drawn.</summary>
    None = 0,

    /// <summary>Drawn in the full set (Medium and High).</summary>
    Full = 1,

    /// <summary>Drawn in the small set (Low).</summary>
    Small = 2,

    /// <summary>A neighbour the small set needs.</summary>
    SmallMargin = 4,
}

/// <summary>A cell that is not a plain cube of its block: form, dye and glow as the world stores them (0 = none).</summary>
public readonly struct FilmCellLook
{
    public FilmCellLook(int shape, int tint, int glow) => (Shape, Tint, Glow) = (shape, tint, glow);

    public int Shape { get; }

    public int Tint { get; }

    public int Glow { get; }

    public bool IsPlain => Shape == 0 && Tint == 0 && Glow == 0;
}

/// <summary>One chunk of a film set: per cell (<c>WorldConstants.LocalIndex</c>) an index into <see cref="FilmSet.Keys"/>.</summary>
public sealed class FilmChunk
{
    public FilmChunk(ChunkCoord coord, FilmChunkUse use, ushort[] cells, SortedDictionary<int, FilmCellLook> looks)
        => (Coord, Use, Cells, Looks) = (coord, use, cells, looks);

    public ChunkCoord Coord { get; }

    public FilmChunkUse Use { get; }

    public ushort[] Cells { get; }

    public SortedDictionary<int, FilmCellLook> Looks { get; }
}

/// <summary>A cell of the town, which stands on the set only while a shot asks for it.</summary>
public readonly struct FilmTownCell
{
    public FilmTownCell(Vector3i at, ushort key, ushort dark, byte step, FilmCellLook look)
        => (At, Key, Dark, Step, Look) = (at, key, dark, step, look);

    public Vector3i At { get; }

    /// <summary>The block (an index into <see cref="FilmSet.Keys"/>); 0 = the town clears this cell.</summary>
    public ushort Key { get; }

    /// <summary>What stands here before the light goes on.</summary>
    public ushort Dark { get; }

    /// <summary>The step at which the light of this cell goes on, from 1; 0 = it never changes.</summary>
    public byte Step { get; }

    public FilmCellLook Look { get; }
}

/// <summary>
/// The landscape of the first-start film: a piece of a real generated world, cut to what the cameras see, plus a small town that can
/// be put on it. Blocks are stored by name, so a new block or a new terrain generation never changes the film; a name that no longer
/// exists is replaced (<see cref="FilmSetBlocks"/>). <c>BlocksBeyondTheStars.Tools filmset bake</c> writes the file.
/// </summary>
public sealed class FilmSet
{
    /// <summary>The folder in the repository's <c>client/</c>, the one in <c>StreamingAssets</c>, and the file in both.</summary>
    public const string SourceFolder = "FilmSet", StreamingFolder = "film_set", FileName = "shore.bytes";

    public FilmSet(FilmWorld world, IReadOnlyList<string> keys, IReadOnlyList<FilmChunk> chunks, IReadOnlyList<FilmTownCell> town)
    {
        World = world;
        Keys = keys;
        Chunks = chunks;
        Town = town;
        foreach (var cell in town)
        {
            TownSteps = Math.Max(TownSteps, cell.Step);
        }
    }

    public FilmWorld World { get; }

    /// <summary>The names of the blocks; the first is empty and means air.</summary>
    public IReadOnlyList<string> Keys { get; }

    /// <summary>The chunks, column by column. A column has no gaps: below its lowest chunk the ground goes on, above its highest one
    /// there is only air.</summary>
    public IReadOnlyList<FilmChunk> Chunks { get; }

    public IReadOnlyList<FilmTownCell> Town { get; }

    /// <summary>How many times a light of the town goes on.</summary>
    public int TownSteps { get; }
}
