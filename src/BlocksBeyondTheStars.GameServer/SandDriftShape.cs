// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// How the drifts of a sandstorm lie (#4677): small tongues, one block high, pointing with the wind. Most start in the lee of
/// something — a rise, a rock, a wall, a plant; a few lie on open ground. Which column may start a tongue, and how long it gets,
/// is fixed per column, so a long storm fills these places and no more: it leaves drifts, never an even blanket.
/// Pure arithmetic, no world and no state. The wind direction is the weather model's (radians, X = cos, Z = sin, blowing
/// towards).
/// </summary>
internal static class SandDriftShape
{
    /// <summary>The longest tongue, in blocks along the wind.</summary>
    internal const int MaxLength = 4;

    /// <summary>How many blocks behind an obstacle a probed column still finds it.</summary>
    internal const int LeeReach = 3;

    /// <summary>One open column in this many starts a tongue without anything to shelter it.</summary>
    private const int FreeOneIn = 97;

    /// <summary>The shortest and the longest calm (seconds) before the wind starts to take a drift's cells.</summary>
    private const double CalmMin = 50.0, CalmMax = 140.0;

    /// <summary>How much longer (seconds) a cell lasts for each cell of its tongue that lies further out: the tip goes first.</summary>
    private const double CalmPerStep = 25.0;

    /// <summary>The longest any cell lasts once the storm is over.</summary>
    internal const double MaxLifeSeconds = CalmMax + (MaxLength * CalmPerStep);

    /// <summary>The offset <paramref name="steps"/> blocks along the wind.</summary>
    internal static (int X, int Z) Along(float wind, int steps)
        => ((int)Math.Round(Math.Cos(wind) * steps), (int)Math.Round(Math.Sin(wind) * steps));

    /// <summary>Length of the tongue that starts in this column right behind an obstacle: 0 (none, so an edge gets ragged
    /// tongues and no even strip) to <see cref="MaxLength"/>.</summary>
    internal static int LeeLength(int x, int z) => Math.Max(0, (int)(Hash(x, z) % 6) - 1);

    /// <summary>Length of the tongue that starts in this column on open ground: 0 for almost every column, else 2 to 4.</summary>
    internal static int FreeLength(int x, int z)
    {
        uint h = Hash(x, z);
        return h % FreeOneIn == 0 ? 2 + (int)(h / FreeOneIn % 3) : 0;
    }

    /// <summary>The cells of a tongue as offsets from its first one, the sheltered end first; a long one is two wide behind
    /// its head.</summary>
    internal static IEnumerable<(int X, int Z)> Tongue(float wind, int length)
    {
        for (int i = 0; i < Math.Min(length, MaxLength); i++)
        {
            yield return Along(wind, i);
        }

        if (length >= 3)
        {
            var second = Along(wind, 1);
            bool alongX = Math.Abs(Math.Cos(wind)) >= Math.Abs(Math.Sin(wind));
            yield return alongX ? (second.X, second.Z + 1) : (second.X + 1, second.Z);
        }
    }

    /// <summary>Calm seconds a cell lasts: <paramref name="index"/> counts from the sheltered end, <paramref name="roll"/> is a
    /// random 0..1.</summary>
    internal static double LifeSeconds(int index, int length, double roll)
        => CalmMin + ((CalmMax - CalmMin) * roll) + (CalmPerStep * Math.Max(0, length - index));

    private static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = ((uint)x * 374761393u) + ((uint)z * 668265263u) + 0x5A4Du;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
}
