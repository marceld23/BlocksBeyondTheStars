// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Globalization;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The parcel station (#4198): every player has ONE personal locker (<see cref="State.PlayerState.ParcelLocker"/>,
/// <see cref="Slots"/> slots) that opens at ANY parcel station of the world — put something in at one, take it out at another.
/// The locker lives with the player (saved with the player record), never with the block: mining a station loses nothing, and
/// another player at the same station sees their own locker.
/// <para>No message of its own: the crate screen's messages carry it (open, move, put all in, take all), addressed with a
/// pseudo container id that names the station's cell — <c>parcel:&lt;x&gt;,&lt;y&gt;,&lt;z&gt;</c> (<see cref="IdFor"/>). The server
/// reads the cell from it, checks that a parcel station stands there within reach, and serves the asking player's locker.
/// A parcel station is no container: no Crystal Net device, sensor, sorter or explosion ever sees what a locker holds.</para>
/// </summary>
public static class ParcelLockers
{
    /// <summary>The block key of the parcel station.</summary>
    public const string BlockKey = "parcel_station";

    /// <summary>How many slots a locker has; each slot holds up to one full stack of its item.</summary>
    public const int Slots = 12;

    /// <summary>How far from the station's cell centre the locker works — a crate's reach (the server's loot reach).</summary>
    public const float Reach = 6f;

    /// <summary>The prefix of a locker's pseudo container id.</summary>
    public const string IdPrefix = "parcel:";

    /// <summary>The locker id for the parcel station at the canonical cell (<paramref name="x"/>, <paramref name="y"/>,
    /// <paramref name="z"/>).</summary>
    public static string IdFor(int x, int y, int z)
        => IdPrefix + x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + ","
           + z.ToString(CultureInfo.InvariantCulture);

    /// <summary>The locker id for a station at a cell read off the scene (unbounded): wrapped into the canonical domain of a
    /// world of <paramref name="circumference"/> first (0 or less: no wrapping).</summary>
    public static string IdForSceneCell(int x, int y, int z, int circumference)
    {
        if (circumference > 0)
        {
            x = World.WorldConstants.WrapX(x, circumference);
            z = World.WorldConstants.WrapZ(z, circumference);
        }

        return IdFor(x, y, z);
    }

    /// <summary>Whether <paramref name="containerId"/> names a locker (not a real container).</summary>
    public static bool IsLockerId(string? containerId)
        => containerId != null && containerId.StartsWith(IdPrefix, StringComparison.Ordinal);

    /// <summary>Reads the station's cell out of a locker id. False for anything that is not a well-formed locker id.</summary>
    public static bool TryParseId(string? containerId, out int x, out int y, out int z)
    {
        x = y = z = 0;
        if (!IsLockerId(containerId))
        {
            return false;
        }

        var parts = containerId!.Substring(IdPrefix.Length).Split(',');
        return parts.Length == 3
               && int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out x)
               && int.TryParse(parts[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out y)
               && int.TryParse(parts[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out z);
    }
}
