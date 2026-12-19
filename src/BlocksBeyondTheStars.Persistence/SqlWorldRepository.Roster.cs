// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Persistence;

/// <summary>
/// The save's players for the <c>world.meta.json</c> sidecar (#4495, <see cref="WorldSaveSummary.Players"/>). The metadata
/// is saved dozens of times a session, so the player table is read once — the first time the sidecar is written, at most
/// one row more than the sidecar lists — and kept current by <see cref="SavePlayer"/> afterwards. A save with more players
/// than <see cref="WorldSaveSummary.MaxPlayers"/> stops tracking them and lists none.
/// </summary>
public abstract partial class SqlWorldRepository
{
    private SortedDictionary<string, string>? _roster; // player id → name-token hash; null until the first sidecar write
    private bool _rosterOverflow;

    /// <summary>Notes a saved player for the sidecar. Runs under <c>_gate</c>. Before the first read there is nothing to
    /// update: that read finds the row.</summary>
    private void NoteRosterPlayer(PlayerState player)
    {
        if (_roster is null || _rosterOverflow)
        {
            return;
        }

        _roster[player.PlayerId] = player.NameTokenHash ?? string.Empty;
        CheckRosterSize();
    }

    /// <summary>The sidecar's player list, or null when the save holds more players than the sidecar lists.</summary>
    private List<WorldSaveSummaryPlayer>? RosterForSidecar()
    {
        lock (_gate)
        {
            if (_roster is null)
            {
                ReadRoster();
            }

            if (_rosterOverflow)
            {
                return null;
            }

            var players = new List<WorldSaveSummaryPlayer>(_roster!.Count);
            foreach (var entry in _roster)
            {
                players.Add(new WorldSaveSummaryPlayer { Name = entry.Key, NameTokenHash = entry.Value });
            }

            return players;
        }
    }

    private void ReadRoster()
    {
        _roster = new SortedDictionary<string, string>(StringComparer.Ordinal);
        using (var cmd = Connection.CreateCommand())
        {
            cmd.CommandText = "SELECT id, json FROM player LIMIT " + (WorldSaveSummary.MaxPlayers + 1) + ";";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                _roster[reader.GetString(0)] = TokenHashOf(reader.GetString(1));
            }
        }

        CheckRosterSize();
    }

    private void CheckRosterSize()
    {
        if (_roster!.Count > WorldSaveSummary.MaxPlayers)
        {
            _rosterOverflow = true;
            _roster.Clear();
        }
    }

    /// <summary>The name-token hash of a stored player record (its snapshot JSON), empty when it has none or the record does
    /// not parse.</summary>
    private static string TokenHashOf(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty(nameof(PlayerSnapshot.NameTokenHash), out var hash)
                && hash.ValueKind == JsonValueKind.String
                ? hash.GetString() ?? string.Empty
                : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }
}
