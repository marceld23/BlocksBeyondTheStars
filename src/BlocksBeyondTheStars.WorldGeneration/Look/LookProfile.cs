// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>A kind of small part of a profile.</summary>
/// <param name="Form">The form: <see cref="BlockShape.HullVent"/>, <see cref="BlockShape.PipeRun"/> (laid two or three long),
/// <see cref="BlockShape.Antenna"/> or another that stands on a full block.</param>
/// <param name="Per100">How many per hundred free roof cells.</param>
/// <param name="Max">At most this many.</param>
/// <param name="Block">The block it is made of (null = plating).</param>
/// <param name="Walls">Also on walls (a hull), not only on roofs.</param>
internal sealed record LookPart(BlockShape Form, double Per100, int Max, string? Block = null, bool Walls = false);

/// <summary>What the look does to a kind of building (<see cref="StructureLook"/>). Everything is off by default, and a profile that
/// leaves it so changes nothing.</summary>
internal sealed record LookProfile
{
    // ---- edges

    /// <summary>Cut the edges of roofs and terraces: a ramp, at a corner the corner ramp, at an inner corner its counterpart.</summary>
    public bool RoofEdges { get; init; }

    /// <summary>Cut a rim one block thick (a parapet), the low side out.</summary>
    public bool ThinRims { get; init; }

    /// <summary>The share of buildings (0 to 1, by hash) that keep a plain rim and get a coping of slabs on it instead.</summary>
    public double PlainRimShare { get; init; }

    /// <summary>On a stepped roof whose steps are two deep, put a ramp in front of every step.</summary>
    public bool FillSteps { get; init; }

    /// <summary>The same on steps three or more deep (a roof with a flat course).</summary>
    public bool FillDeepTreads { get; init; }

    /// <summary>Cut upright edges.</summary>
    public bool UprightEdges { get; init; }

    /// <summary>Cut the lower edges of what hangs over.</summary>
    public bool UnderSides { get; init; }

    /// <summary>A sealed hollow under a roof counts as full behind the back of a ramp: nobody can be in there, and the ramp's back is
    /// closed. For roofs built as rings over an empty attic.</summary>
    public bool HollowRoofs { get; init; }

    /// <summary>An edge of this many cells is cut whatever lies at its ends.</summary>
    public int LongRun { get; init; } = 8;

    /// <summary>A shorter edge needs this many cells and must end well at both ends (a corner to another edge, a wall).</summary>
    public int ShortRun { get; init; } = 3;

    /// <summary>The scale of houses and huts: every edge of three cells is cut, and a free top two by two becomes a cap.</summary>
    public bool HouseRuns { get; init; }

    // ---- walls

    /// <summary>A row of slabs on a wall becomes a sloped awning.</summary>
    public bool Awnings { get; init; }

    /// <summary>Slabs in the gaps between merlons.</summary>
    public bool Battlements { get; init; }

    /// <summary>Sills under upper windows.</summary>
    public bool Sills { get; init; }

    /// <summary>A band of plates round the top course of a building whose rim cannot be cut.</summary>
    public bool Bands { get; init; }

    /// <summary>A canopy over the street doors.</summary>
    public bool Canopies { get; init; }

    /// <summary>A strut one block thick becomes a beam or a post.</summary>
    public bool StrutsAsBeams { get; init; }

    /// <summary>The form of a free column top (a palisade's point, a pillar's head); a cube = none.</summary>
    public BlockShape Tips { get; init; } = BlockShape.Cube;

    /// <summary>The dye of the lowest wall course where it is iron or steel; 0 = none.</summary>
    public int BaseDye { get; init; }

    /// <summary>The small parts.</summary>
    public IReadOnlyList<LookPart> Parts { get; init; } = Array.Empty<LookPart>();

    /// <summary>All parts of a building in one group beside each other; else spread, the same on both halves.</summary>
    public bool PartsInGroup { get; init; } = true;

    // ---- what is never touched

    /// <summary>This many rows above the floor stay as they are.</summary>
    public int KeepRows { get; init; } = 3;

    /// <summary>The same for <see cref="Tips"/>: a palisade is two high.</summary>
    public int TipRows { get; init; } = 3;

    /// <summary>This many cells round every marker stay as they are.</summary>
    public int MarkerRing { get; init; } = 2;

    /// <summary>The same round an entrance or a door.</summary>
    public int EntranceRing { get; init; } = 2;

    /// <summary>Block keys that may take a form although the general rule leaves them out (crystal, logs, carved stone, loose ground). In
    /// this building they also close a side like a wall.</summary>
    public IReadOnlyList<string> ExtraBlocks { get; init; } = Array.Empty<string>();

    /// <summary>Block keys that never take a form.</summary>
    public IReadOnlyList<string> NeverBlocks { get; init; } = Array.Empty<string>();

    // ---- ruins

    /// <summary>The share of a ruin's freshly broken top cells that get a smaller form.</summary>
    public double RuinEdges { get; init; }

    /// <summary>The share of a ruin's loose rubble cells that get a smaller form.</summary>
    public double Rubble { get; init; }

    /// <summary>This many rows above the floor get no broken edge (a labyrinth: 3, so nobody climbs its walls).</summary>
    public int RuinKeepRows { get; init; }

    // ---- limits

    /// <summary>A building below this many cells of the look gets a second band; 0 = none.</summary>
    public int MinCells { get; init; }

    /// <summary>At most this many cells of the look.</summary>
    public int MaxCells { get; init; } = int.MaxValue;

    /// <summary>At most this many added cells.</summary>
    public int MaxAdded { get; init; } = int.MaxValue;

    /// <summary>At most this many cells of the look in 16 by 16 by 16.</summary>
    public int MaxPerChunk { get; init; } = 256;

    /// <summary>Whether this profile changes nothing at all (a hand list may still do).</summary>
    public bool IsEmpty => !(RoofEdges || ThinRims || FillSteps || FillDeepTreads || UprightEdges || UnderSides || Awnings || Battlements
        || Sills || Bands || Canopies || StrutsAsBeams || Tips != BlockShape.Cube || BaseDye != 0 || Parts.Count > 0 || RuinEdges > 0
        || Rubble > 0);

    /// <summary>The runs an edge needs, long and short, with <see cref="HouseRuns"/> applied.</summary>
    public (int Long, int Short) Runs => HouseRuns ? (3, 3) : (LongRun, ShortRun);
}

/// <summary>One building of a grid (inclusive box) and how it is to look.</summary>
internal sealed class LookRegion
{
    private bool[]? _columns; // null = the whole box
    private int _length;

    public LookRegion(int x0, int y0, int z0, int x1, int y1, int z1, LookProfile profile, long seed, LookMask? mask = null)
    {
        (X0, Y0, Z0, X1, Y1, Z1) = (x0, y0, z0, x1, y1, z1);
        Profile = mask?.Off == true ? new LookProfile() : LookProfiles.Swap?.Invoke(profile) ?? profile;
        Seed = seed;
        Mask = mask;
    }

    public int X0 { get; }

    public int Y0 { get; }

    public int Z0 { get; }

    public int X1 { get; }

    public int Y1 { get; }

    public int Z1 { get; }

    public LookProfile Profile { get; }

    public long Seed { get; }

    public LookMask? Mask { get; }

    public bool ChangesNothing => Profile.IsEmpty && (Mask is null || Mask.Cells.Count == 0);

    public static LookRegion Whole(VoxelGrid grid, LookProfile profile, long seed, LookMask? mask = null)
        => new(0, 0, 0, grid.W - 1, grid.H - 1, grid.L - 1, profile, seed, mask);

    /// <summary>A square that has its look already, or is to have none.</summary>
    public static LookRegion Reserved(int x, int z, int size) => new(x, 0, z, x + size - 1, 0, z + size - 1, new LookProfile(), 0, LookMask.Nothing);

    /// <summary>Everything of a grid that is in none of <paramref name="others"/> (a city's wall and lamps between its houses). A
    /// region with an empty profile keeps its box out of it.</summary>
    public static LookRegion Rest(int w, int h, int l, IReadOnlyList<LookRegion> others, LookProfile profile, long seed)
    {
        var columns = new bool[w * l];
        Array.Fill(columns, true);
        foreach (var r in others)
        {
            for (int x = Math.Max(0, r.X0); x <= Math.Min(w - 1, r.X1); x++)
                for (int z = Math.Max(0, r.Z0); z <= Math.Min(l - 1, r.Z1); z++)
                {
                    columns[(x * l) + z] = false;
                }
        }

        return new LookRegion(0, 0, 0, w - 1, h - 1, l - 1, profile, seed) { _columns = columns, _length = l };
    }

    public bool Contains(int x, int y, int z) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1 && z >= Z0 && z <= Z1 && Owns(x, z);

    /// <summary>Whether a column of the box is the region's.</summary>
    public bool Owns(int x, int z) => _columns is null || _columns[(x * _length) + z];

    /// <summary>Whether a cell may be added here: a plate on a wall may stand one cell out of the box.</summary>
    public bool Reaches(int x, int y, int z) => y >= Y0 && y <= Y1 && (_columns is null
        ? x >= X0 - 1 && x <= X1 + 1 && z >= Z0 - 1 && z <= Z1 + 1
        : x >= X0 && x <= X1 && z >= Z0 && z <= Z1 && Owns(x, z));
}
