// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>The light switches' links (#4587) in the in-memory save: one entry per switch, carried in the snapshot blob as
/// <see cref="MemoryWorldSnapshot.LightSwitches"/> — the SQLite twin's rules.</summary>
public sealed partial class MemoryWorldRepository
{
    private readonly Dictionary<(string Planet, int X, int Y, int Z), string> _lightSwitches = new();

    public void SaveLightSwitch(StoredLightSwitch row)
    {
        lock (_gate)
        {
            _dirty = true;
            _lightSwitches[(row.Planet, row.X, row.Y, row.Z)] = row.Lamps ?? string.Empty;
        }
    }

    public IReadOnlyList<StoredLightSwitch> ListLightSwitches(string planet)
    {
        lock (_gate)
        {
            return _lightSwitches.Where(kv => kv.Key.Planet == planet).Select(kv => SwitchRow(kv.Key, kv.Value)).ToList();
        }
    }

    public void DeleteLightSwitch(string planet, Vector3i cell)
    {
        lock (_gate)
        {
            _dirty |= _lightSwitches.Remove((planet, cell.X, cell.Y, cell.Z));
        }
    }

    private static StoredLightSwitch SwitchRow((string Planet, int X, int Y, int Z) key, string lamps)
        => new() { Planet = key.Planet, X = key.X, Y = key.Y, Z = key.Z, Lamps = lamps };

    private List<StoredLightSwitch> SnapshotLightSwitchesLocked() => _lightSwitches.Select(kv => SwitchRow(kv.Key, kv.Value)).ToList();

    private void RestoreLightSwitchesLocked(List<StoredLightSwitch>? rows)
    {
        _lightSwitches.Clear();
        foreach (var row in rows ?? new List<StoredLightSwitch>())
        {
            _lightSwitches[(row.Planet, row.X, row.Y, row.Z)] = row.Lamps ?? string.Empty;
        }
    }
}
