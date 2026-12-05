// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Shared.World;

/// <summary>
/// The pure rules of the beehive (#4270): its two block states, how long an empty hive gathers before it is full, how
/// far it looks for flowers and when it may gather at all. The server's <c>GameServerHives</c> applies them to the world;
/// nothing here reads server state. See <c>docs/developer/HIVES_AND_HONEY.md</c>.
/// </summary>
public static class HiveRules
{
    /// <summary>The empty hive: it gathers, and breaking it gives the hive back as an item.</summary>
    public const string EmptyKey = "beehive";

    /// <summary>The full hive: breaking it is the harvest — its honey is banked and the empty hive stays standing.</summary>
    public const string FullKey = "beehive_full";

    /// <summary>Seconds of gathering an empty hive needs before it turns full (five minutes of good weather near flowers).</summary>
    public const int FillSeconds = 300;

    /// <summary>How far beside the hive (in cells, a square around it) a flower must stand to count.</summary>
    public const int BlossomReach = 6;

    /// <summary>How far above or below the hive (in cells) a flower must stand to count.</summary>
    public const int BlossomReachVertical = 3;

    /// <summary>The air temperature (°C) below which the honey insects stay home: at or above it they fly.</summary>
    public const float FrostBelowC = 0f;

    /// <summary>The most empty hives one world keeps on its gathering list; a hive beyond it stays empty until a place
    /// frees up (a hive turns full or goes).</summary>
    public const int MaxPerWorld = 4096;

    /// <summary>Whether a flora block counts as a flower for a hive: every species tagged <see cref="FloraTag.Floral"/>
    /// (the wild flowers, the bell bloom in both states, the echo flower …) and the planted marigold, which is a flower but
    /// carries no theme tag. A flower in a pot or on a hydro tray is the same flora block standing on its host, so it counts
    /// the same way.</summary>
    public static bool IsBlossomKey(string? key)
    {
        if (key is null)
        {
            return false;
        }

        if (key == FloraCatalog.MarigoldKey)
        {
            return true;
        }

        return FloraCatalog.Find(key) is { } species && (species.Tags & FloraTag.Floral) != 0;
    }

    /// <summary>Whether an empty hive gathers right now. Flowers are always needed. Then either the hive stands in a sealed
    /// room (a greenhouse — weather, night and an airless sky do not matter there), or the world has an atmosphere and it is
    /// day at the hive with no rain or snow falling and no frost.</summary>
    public static bool CanGather(bool blossomNear, bool sealedRoom, bool atmosphere, bool day, bool precipitation, bool freezing)
        => blossomNear && (sealedRoom || (atmosphere && day && !precipitation && !freezing));

    /// <summary>The gathering time left after <paramref name="seconds"/> more of gathering — never below zero.</summary>
    public static int Advance(int remaining, int seconds)
        => seconds <= 0 ? remaining : remaining <= seconds ? 0 : remaining - seconds;
}
