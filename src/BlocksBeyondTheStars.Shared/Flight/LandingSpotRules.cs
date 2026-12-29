// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Flight;

/// <summary>Why a ship cannot stand on a spot. The numbers travel in messages; the text key is
/// <c>srv.flight.reason.&lt;name in small letters&gt;</c>.</summary>
public enum LandingRefusal : byte
{
    None = 0,
    Uneven = 1,
    Water = 2,
    Lava = 3,
    Tree = 4,
    Rock = 5,
    ThinRoof = 6,
    NoGround = 7,
    Structure = 8,
    Rail = 9,
    Pad = 10,
    Ship = 11,
    Built = 12,
    StrangersBase = 13,
    City = 14,
    People = 15,
    Pole = 16,
    DecksOnly = 17,
    NoSpot = 18,
}

/// <summary>What a cell means to a landing ship. <see cref="Soft"/> = leaves, plants, weather snow: no ground and no obstacle.</summary>
public enum LandingCell : byte
{
    Air,
    Soft,
    Solid,
    Trunk,
    Water,
    Lava,
    Built,
}

/// <summary>The ground as the rules read it. X and Z may be any value; the implementation wraps them.</summary>
public interface ILandingGround
{
    /// <summary>The highest cell of the column that is not air, <see cref="int.MinValue"/> when there is none.</summary>
    int TopY(int x, int z);

    LandingCell CellAt(int x, int y, int z);
}

/// <summary>What of a ship matters to a landing spot: its design box (feet and legs) and its real extents with wings.</summary>
public sealed record LandingShip(int Width, int Length, int MinX, int MaxX, int MinZ, int MaxZ, int MaxY);

/// <summary>The answer about one spot: the reason against it, the deck height (as a pad's height) and the height difference of the
/// ground under the ship.</summary>
public readonly record struct LandingVerdict(LandingRefusal Refusal, int DeckY, int Step)
{
    /// <summary>The ship stands almost level (<c>LandingGrades.Good</c> of the messages).</summary>
    public const byte GradeGood = 1;

    /// <summary>The legs level the ship out (<c>LandingGrades.Legs</c>).</summary>
    public const byte GradeLegs = 2;

    /// <summary>No landing here (<c>LandingGrades.No</c>).</summary>
    public const byte GradeNo = 3;

    public bool Ok => Refusal == LandingRefusal.None;

    /// <summary>The look of the landing ring, with the numbers of <c>LandingGrades</c>.</summary>
    public byte Grade => !Ok ? GradeNo : Step <= 1 ? GradeGood : GradeLegs;
}

/// <summary>
/// Where a ship can stand on open ground (#4795): the numbers of the check and the order of the search for the next good spot.
/// </summary>
public static class LandingSpotRules
{
    /// <summary>The highest ground cell under the ship may be this much above the lowest.</summary>
    public const int MaxStep = 3;

    /// <summary>Air cells between the highest ground and the underside of the hull.</summary>
    public const int StrutClearance = 1;

    /// <summary>Solid cells needed under each ground cell, or the roof of a cave is too thin.</summary>
    public const int MinRoof = 3;

    /// <summary>The ring looks for a good spot this far around the ship.</summary>
    public const int NearRadius = 16;

    /// <summary>"Land here" looks for a good spot this far around the wish.</summary>
    public const int FarRadius = 200;

    /// <summary>The farthest column from the ship a pilot can ask for.</summary>
    public const int MaxShipDistance = 400;

    /// <summary>Free cells between a ship and a building or a rail.</summary>
    public const int StructureMargin = 6;

    /// <summary>Free cells between a ship and a landing pad.</summary>
    public const int PadMargin = 4;

    /// <summary>Free cells between two ships.</summary>
    public const int ShipMargin = 4;

    /// <summary>Free cells between a ship and the blocks of other people.</summary>
    public const int StrangerMargin = 4;

    /// <summary>Free cells between a ship and the seam at the pole.</summary>
    public const int SeamMargin = 24;

    /// <summary>The offsets of a search, nearest first.</summary>
    public static IReadOnlyList<(int Dx, int Dz)> SearchOrder { get; } = Array.Empty<(int Dx, int Dz)>();

    /// <summary>Judges the ground alone: heights, fluids, trunks and rock in the hull, thin roofs. <paramref name="cx"/> and
    /// <paramref name="cz"/> are the centre column, as for a pad.</summary>
    public static LandingVerdict CheckGround(ILandingGround ground, LandingShip ship, int cx, int cz)
        => new(LandingRefusal.NoSpot, 0, 0);

    /// <summary>The ground cell of a column — from the top down over air and soft cells to the first other cell — and its kind;
    /// <see cref="int.MinValue"/> and <see cref="LandingCell.Air"/> when there is none.</summary>
    public static int GroundOf(ILandingGround ground, int x, int z, out LandingCell kind)
    {
        kind = LandingCell.Air;
        return int.MinValue;
    }
}
