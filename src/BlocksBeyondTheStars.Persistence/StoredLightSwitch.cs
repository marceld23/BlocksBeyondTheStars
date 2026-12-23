// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// The lamps one light switch works (#4587), keyed by the switch's cell in its scope: a world's location id with world
/// cells, or a ship's store id with ship-local cells (like a Crystal Net cell aboard). A switch without lamps has no row.
/// Also the row of the in-memory repository's snapshot.
/// </summary>
public sealed class StoredLightSwitch
{
    public string Planet { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public int Z { get; set; }

    /// <summary>The linked lamp cells as <c>x,y,z;x,y,z</c>, in the order they were picked.</summary>
    public string Lamps { get; set; } = string.Empty;

    /// <summary>Writes lamp cells into the stored form.</summary>
    public static string Pack(IReadOnlyList<Vector3i> lamps)
    {
        var sb = new StringBuilder();
        foreach (var lamp in lamps)
        {
            if (sb.Length > 0)
            {
                sb.Append(';');
            }

            sb.Append(lamp.X.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(lamp.Y.ToString(CultureInfo.InvariantCulture)).Append(',')
              .Append(lamp.Z.ToString(CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    /// <summary>Reads the stored form; an entry that does not read is skipped.</summary>
    public static List<Vector3i> Unpack(string? lamps)
    {
        var cells = new List<Vector3i>();
        foreach (string entry in (lamps ?? string.Empty).Split(';'))
        {
            string[] parts = entry.Split(',');
            if (parts.Length == 3 && Read(parts[0], out int x) && Read(parts[1], out int y) && Read(parts[2], out int z))
            {
                cells.Add(new Vector3i(x, y, z));
            }
        }

        return cells;
    }

    private static bool Read(string text, out int value)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
}
