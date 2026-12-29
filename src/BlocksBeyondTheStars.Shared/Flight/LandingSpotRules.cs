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

/// <summary>What of a ship matters to a landing spot: its design box (feet and legs) and its real extents with wings. A hull that was
/// extended under its floor has a negative <paramref name="MinY"/>; it stands that much higher.</summary>
public sealed record LandingShip(int Width, int Length, int MinX, int MaxX, int MinZ, int MaxZ, int MaxY, int MinY = 0);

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

    /// <summary>The search looks at every other column within <see cref="NearRadius"/> …</summary>
    public const int NearStep = 2;

    /// <summary>… and at every eighth from there to <see cref="FarRadius"/>.</summary>
    public const int FarStep = 8;

    /// <summary>So far down <see cref="GroundOf"/> looks for the ground under a crown.</summary>
    private const int MaxDescent = 256;

    /// <summary>The offsets of a search, nearest first: fine within <see cref="NearRadius"/>, coarse out to <see cref="FarRadius"/>.
    /// The first one is the wish itself.</summary>
    public static IReadOnlyList<(int Dx, int Dz)> SearchOrder { get; } = BuildSearchOrder();

    /// <summary>Judges the ground alone: heights, fluids, trunks and rock in the hull, thin roofs. <paramref name="cx"/> and
    /// <paramref name="cz"/> are the centre column, as for a pad.</summary>
    public static LandingVerdict CheckGround(ILandingGround ground, LandingShip ship, int cx, int cz)
    {
        if (ship.Width <= 0 || ship.Length <= 0)
        {
            return new LandingVerdict(LandingRefusal.NoGround, 0, 0); // a ship without a design has nothing to stand on
        }

        int x0 = cx - (ship.Width / 2), z0 = cz - (ship.Length / 2);
        var heights = new int[ship.Width * ship.Length];
        int min = int.MaxValue, max = int.MinValue;
        for (int i = 0; i < heights.Length; i++)
        {
            int y = GroundOf(ground, x0 + (i % ship.Width), z0 + (i / ship.Width), out var kind);
            if (AgainstGround(kind) is var refusal && refusal != LandingRefusal.None)
            {
                return new LandingVerdict(refusal, 0, 0);
            }

            heights[i] = y;
            min = Math.Min(min, y);
            max = Math.Max(max, y);
        }

        int deckY = DeckOver(max, ship), step = max - min;
        if (step > MaxStep)
        {
            return new LandingVerdict(LandingRefusal.Uneven, deckY, step);
        }

        for (int i = 0; i < heights.Length; i++)
        {
            if (!Carries(ground, x0 + (i % ship.Width), heights[i], z0 + (i / ship.Width)))
            {
                return new LandingVerdict(LandingRefusal.ThinRoof, deckY, step);
            }
        }

        return new LandingVerdict(InTheHull(ground, ship, x0, deckY + 1, z0), deckY, step);
    }

    /// <summary>The deck height over the highest ground under the ship.</summary>
    public static int DeckOver(int highestGround, LandingShip ship) => highestGround + StrutClearance - Math.Min(0, ship.MinY);

    /// <summary>The ground cell of a column — from the top down over air and soft cells to the first other cell — and its kind;
    /// <see cref="int.MinValue"/> and <see cref="LandingCell.Air"/> when there is none.</summary>
    public static int GroundOf(ILandingGround ground, int x, int z, out LandingCell kind)
    {
        int top = ground.TopY(x, z);
        if (top != int.MinValue)
        {
            for (int y = top; y > top - MaxDescent; y--)
            {
                kind = ground.CellAt(x, y, z);
                if (kind is not (LandingCell.Air or LandingCell.Soft))
                {
                    return y;
                }
            }
        }

        kind = LandingCell.Air;
        return int.MinValue;
    }

    private static LandingRefusal AgainstGround(LandingCell kind) => kind switch
    {
        LandingCell.Water => LandingRefusal.Water,
        LandingCell.Lava => LandingRefusal.Lava,
        LandingCell.Trunk => LandingRefusal.Tree,
        LandingCell.Air => LandingRefusal.NoGround,
        _ => LandingRefusal.None,
    };

    /// <summary>Whether the ground is thick enough: <see cref="MinRoof"/> solid cells under its top.</summary>
    private static bool Carries(ILandingGround ground, int x, int groundY, int z)
    {
        for (int below = 1; below <= MinRoof; below++)
        {
            if (ground.CellAt(x, groundY - below, z) is not (LandingCell.Solid or LandingCell.Built))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>What stands where the hull would be, wings included. A column whose top lies lower is not looked at.</summary>
    private static LandingRefusal InTheHull(ILandingGround ground, LandingShip ship, int x0, int floorY, int z0)
    {
        for (int x = x0 + ship.MinX; x <= x0 + ship.MaxX; x++)
        {
            for (int z = z0 + ship.MinZ; z <= z0 + ship.MaxZ; z++)
            {
                int top = Math.Min(ground.TopY(x, z), floorY + ship.MaxY);
                for (int y = floorY + ship.MinY; y <= top; y++)
                {
                    var kind = ground.CellAt(x, y, z);
                    if (kind is LandingCell.Air or LandingCell.Soft)
                    {
                        continue;
                    }

                    return kind is LandingCell.Solid or LandingCell.Built ? LandingRefusal.Rock : AgainstGround(kind);
                }
            }
        }

        return LandingRefusal.None;
    }

    private static List<(int Dx, int Dz)> BuildSearchOrder()
    {
        var order = new List<(int Dx, int Dz)>();
        Add(NearStep, -1, NearRadius);
        Add(FarStep, NearRadius, FarRadius);
        order.Sort((a, b) =>
        {
            int byDistance = ((a.Dx * a.Dx) + (a.Dz * a.Dz)).CompareTo((b.Dx * b.Dx) + (b.Dz * b.Dz));
            return byDistance != 0 ? byDistance : a.Dx != b.Dx ? a.Dx.CompareTo(b.Dx) : a.Dz.CompareTo(b.Dz);
        });
        return order;

        void Add(int step, int over, int upTo)
        {
            int reach = upTo / step * step;
            for (int dx = -reach; dx <= reach; dx += step)
            {
                for (int dz = -reach; dz <= reach; dz += step)
                {
                    int sq = (dx * dx) + (dz * dz);
                    if (sq <= upTo * upTo && (over < 0 || sq > over * over))
                    {
                        order.Add((dx, dz));
                    }
                }
            }
        }
    }
}
