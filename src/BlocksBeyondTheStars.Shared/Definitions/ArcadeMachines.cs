// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The arcade machine (#4197): a city block that holds ONE minigame of the catalogue (<c>data/minigames/catalog.json</c>),
/// decided by the cell it stands on — a pure function, so the server, every client and the tests name the same game without
/// any message. Using the machine starts that game at once, whether or not the player owns its data cube; a completed run is
/// reported like any arcade run and banks its stars once per player and game.
/// <para>The game is <c>keys[(x + 3·z + 7·y) mod n]</c> over the keys it is given, in ordinal order (n = their count). Two
/// machines side by side along X differ by 1, along Z by 3, so a row of up to five machines along either axis holds five
/// different games as long as there are more than twelve. The client hands it the games a data cube can hold — the first 21
/// of the catalogue (<c>CityMachineAim.ArcadeGame</c>): the Start Sequence is its incident's reward (#4154), never a
/// machine's game.</para>
/// </summary>
public static class ArcadeMachines
{
    /// <summary>The block key of the arcade machine.</summary>
    public const string BlockKey = "arcade_machine";

    /// <summary>The game an arcade machine at the canonical cell (<paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/>) holds, or "" when <paramref name="catalogueKeys"/> is empty. The keys are taken in ordinal order,
    /// whatever order they come in.</summary>
    public static string GameFor(int x, int y, int z, IEnumerable<string> catalogueKeys)
    {
        var keys = new List<string>();
        foreach (var k in catalogueKeys ?? Array.Empty<string>())
        {
            if (!string.IsNullOrEmpty(k) && !keys.Contains(k))
            {
                keys.Add(k);
            }
        }

        if (keys.Count == 0)
        {
            return string.Empty;
        }

        keys.Sort(StringComparer.Ordinal);
        long mix = x + (3L * z) + (7L * y);
        int n = keys.Count;
        int index = (int)(((mix % n) + n) % n);
        return keys[index];
    }

    /// <summary>The game an arcade machine holds, from a cell read off the scene (unbounded): the cell is first wrapped into
    /// the canonical domain of a world of <paramref name="circumference"/> (0 or less: no wrapping, a ship or a station), so a
    /// machine across the seam holds the same game for every player.</summary>
    public static string GameForSceneCell(int x, int y, int z, int circumference, IEnumerable<string> catalogueKeys)
    {
        if (circumference > 0)
        {
            x = World.WorldConstants.WrapX(x, circumference);
            z = World.WorldConstants.WrapZ(z, circumference);
        }

        return GameFor(x, y, z, catalogueKeys);
    }
}
