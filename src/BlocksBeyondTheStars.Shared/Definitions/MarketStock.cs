// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// From how far a counter trades (#2626, #2629) — THE reaches the server's market check and the client's trade screen both
/// call, so the screen never stays open where the server refuses. What a counter sells and buys is
/// <see cref="MarketCounters"/> (epic #4243; until v2026.12.3 this class also listed the barter recipes of a vendor).
/// <list type="bullet">
/// <item><b>Reach.</b> A counter is in reach while the player stands within <see cref="TradeReach"/> of a trading post, or
/// within <see cref="VendorReach"/> of a vendor. Both measured the short way round the world's seams.</item>
/// <item><b>Trade machines (#4194–#4196).</b> A block with a <see cref="BlockDefinition.TradeTheme"/> (the vending, return and
/// poster machines, the order kiosk) is a counter of that theme for a player within <see cref="MachineInReach"/> — no
/// vendor, no shop rule, any time of day.</item>
/// <item><b>The mixed stock.</b> The travelling merchant's theme is <see cref="MixedTheme"/>: lots from
/// <see cref="MixedThemeCount"/> themes, picked afresh every in-game day (<see cref="MarketCounters.MixedOffers"/>).</item>
/// </list>
/// </summary>
public static class MarketStock
{
    /// <summary>The theme of a vendor with a bit of everything (the travelling merchant, #2630).</summary>
    public const string MixedTheme = "mixed";

    /// <summary>How many themes the mixed stock draws one offer from each day.</summary>
    public const int MixedThemeCount = 4;

    /// <summary>The trading reach around a post (a settlement stall, a base or station post) — and the client's "Trade"
    /// prompt reach around a vendor: a counter is always in reach from there.</summary>
    public const float TradeReach = 4f;

    /// <summary>How far the vendor itself may stand from the player: the 4-block stall reach plus room for the keeper's
    /// post leash. The server trades with a vendor within this reach; the client keeps an open trade screen bound to its
    /// vendor while it stays this close.</summary>
    public const float VendorReach = 6f;

    /// <summary>Whether <paramref name="theme"/> is the mixed stock of <see cref="MixedTheme"/>.</summary>
    public static bool IsMixed(string? theme) => string.Equals(theme, MixedTheme, StringComparison.OrdinalIgnoreCase);

    // ---------------- trade machines (#4194–#4196) ----------------

    /// <summary>How far a trade machine (<see cref="BlockDefinition.TradeTheme"/>) serves, sideways: the player's cell may be
    /// this many cells off the machine's along X and along Z — the same box the crafting stations use (workbench, forge).</summary>
    public const int MachineReach = 3;

    /// <summary>How far a trade machine serves up and down: the machine's cell this many cells above or below the player's
    /// (feet) cell.</summary>
    public const int MachineReachUp = 2;

    /// <summary>Whether a trade machine at cell (<paramref name="cellX"/>, <paramref name="cellY"/>, <paramref name="cellZ"/>)
    /// serves a player standing at (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) — THE reach the server's
    /// market check scans and the client's machine screen keeps its list for. Measured cell to cell, the short way round both
    /// seams of a world of <paramref name="circumference"/> (0 or less: no wrapping).</summary>
    public static bool MachineInReach(double x, double y, double z, int cellX, int cellY, int cellZ, int circumference)
    {
        int dx = cellX - (int)Math.Floor(x);
        int dz = cellZ - (int)Math.Floor(z);
        if (circumference > 0)
        {
            dx = World.WorldConstants.WrapDeltaX(dx, circumference);
            dz = World.WorldConstants.WrapDeltaZ(dz, circumference);
        }

        int dy = cellY - (int)Math.Floor(y);
        return Math.Abs(dx) <= MachineReach && Math.Abs(dz) <= MachineReach && Math.Abs(dy) <= MachineReachUp;
    }
}
