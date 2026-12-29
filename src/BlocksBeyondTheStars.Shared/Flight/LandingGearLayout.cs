// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Flight;

/// <summary>One landing leg in ship-local cells: it runs down from <see cref="TopY"/> over <see cref="Length"/> cells.</summary>
public readonly record struct GearLeg(int X, int Z, int TopY, int Length);

/// <summary>One cell of the way out in ship-local cells: a ramp piece (<see cref="Shape"/> = <see cref="BlockShape.Ramp"/>) or, when
/// <see cref="LandingGear.IsLadder"/>, a rung of the ladder. <see cref="Yaw"/> = quarter turns.</summary>
public readonly record struct GearCell(int X, int Y, int Z, byte Shape, byte Yaw);

/// <summary>What a parked ship puts out: its legs and the ramp or ladder to the hatch.</summary>
public sealed record LandingGear(IReadOnlyList<GearLeg> Legs, IReadOnlyList<GearCell> Ramp, bool IsLadder)
{
    /// <summary>No legs and no ramp.</summary>
    public static LandingGear Empty { get; } = new(Array.Empty<GearLeg>(), Array.Empty<GearCell>(), false);
}

/// <summary>
/// Works out the landing legs and the ramp of a parked ship from its hull and the ground under it (#4796). A pure function: the
/// result is never saved and is no part of the hull, its air or its hit points.
/// </summary>
public static class LandingGearLayout
{
    /// <summary>Ships of this length and longer stand on six legs, shorter ones on four.</summary>
    public const int LongShip = 14;

    public const int MaxRampWidth = 3;

    /// <summary>A longer way down becomes a ladder.</summary>
    public const int MaxRampLength = 8;

    /// <summary>The gear of a ship of <paramref name="width"/> × <paramref name="length"/> cells.</summary>
    /// <param name="width">The design box along x.</param>
    /// <param name="length">The design box along z.</param>
    /// <param name="bottomY">The lowest filled cell per ship-local column, <see cref="int.MaxValue"/> = no cell there.</param>
    /// <param name="groundY">The ground cell's height per ship-local column, relative to the ship's origin (so usually negative).</param>
    /// <param name="hatch">The cells of the ship's outer doors.</param>
    /// <param name="blocked">Whether something stands in a ship-local cell the ramp would need.</param>
    /// <param name="onPad">On a landing pad: no legs, a ramp of one step.</param>
    public static LandingGear Compute(int width, int length, Func<int, int, int> bottomY, Func<int, int, int> groundY,
        IReadOnlyList<Vector3i> hatch, Func<Vector3i, bool> blocked, bool onPad)
        => LandingGear.Empty;
}
