// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>Taking back a whole body (#4789) — the in-memory side of what the SQL repositories do table by table.</summary>
public sealed partial class MemoryWorldRepository
{
    public void DeleteBody(string location)
    {
        lock (_gate)
        {
            _dirty = true;
            RemoveCells(_blockEdits, location);
            foreach (var chunk in _blockEditsByChunk.Keys.Where(k => k.Planet == location).ToList())
            {
                _blockEditsByChunk.Remove(chunk);
            }

            RemoveCells(_doors, location);
            RemoveCells(_beacons, location);
            RemoveCells(_beams, location);
            RemoveCells(_crystalCells, location);
            RemoveCells(_flora, location);
            RemoveCells(_deposits, location);
            RemoveCells(_fluidCells, location);
            _fluidSources.RemoveWhere(k => k.Planet == location);
            RemoveCells(_fireCells, location);
            RemoveCells(_soundCells, location);
            RemoveCells(_lightSwitches, location);
            foreach (var id in _containers.Where(kv => JsonSerializer.Deserialize<StoredContainer>(kv.Value, JsonOptions)!.Planet == location)
                         .Select(kv => kv.Key).ToList())
            {
                _containers.Remove(id);
            }

            foreach (var key in _structureOverlays.Keys.Where(k => k.Planet == location).ToList())
            {
                _structureOverlays.Remove(key);
            }

            foreach (var key in _posters.Keys.Where(k => k.Scope == location).ToList())
            {
                _posters.Remove(key);
            }
        }
    }

    private static void RemoveCells<T>(Dictionary<(string Planet, int X, int Y, int Z), T> cells, string location)
    {
        foreach (var key in cells.Keys.Where(k => k.Planet == location).ToList())
        {
            cells.Remove(key);
        }
    }
}
