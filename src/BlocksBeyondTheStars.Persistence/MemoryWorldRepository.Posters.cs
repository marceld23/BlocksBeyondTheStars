// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Persistence;

/// <summary>Posters (#4141, #4142) in the in-memory save: one entry per poster keyed by (scope, id), carried in the
/// snapshot blob as <see cref="MemoryWorldSnapshot.Posters"/> — the SQLite twin's rules. Rows are copied on write and on
/// read, so no caller aliases repository state.</summary>
public sealed partial class MemoryWorldRepository
{
    private readonly Dictionary<(string Scope, int Id), StoredPoster> _posters = new();

    public void SavePoster(StoredPoster poster)
    {
        lock (_gate)
        {
            _dirty = true;
            _posters[(poster.Scope, poster.Id)] = poster.Clone();
        }
    }

    public IReadOnlyList<StoredPoster> ListPosters(string scope)
    {
        lock (_gate)
        {
            return _posters
                .Where(kv => kv.Key.Scope == scope)
                .OrderBy(kv => kv.Key.Id)
                .Select(kv => kv.Value.Clone())
                .ToList();
        }
    }

    public void DeletePoster(string scope, int id)
    {
        lock (_gate)
        {
            _dirty |= _posters.Remove((scope, id));
        }
    }

    private List<StoredPoster> SnapshotPostersLocked() => _posters.Values.Select(p => p.Clone()).ToList();

    private void RestorePostersLocked(List<StoredPoster>? rows)
    {
        _posters.Clear();
        foreach (var row in rows ?? new List<StoredPoster>())
        {
            _posters[(row.Scope ?? string.Empty, row.Id)] = row.Clone();
        }
    }
}
