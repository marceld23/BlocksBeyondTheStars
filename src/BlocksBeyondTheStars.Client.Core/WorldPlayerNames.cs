// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using BlocksBeyondTheStars.Shared.Security;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Whether to ask before a saved world starts under the current player name (#4495). The server knows a player only by
    /// name: a name the world has no player for gets a brand-new character (home planet, starter kit, starter ship) while
    /// the old one waits in the save under its old name — to the player that looks exactly like lost progress. The server
    /// lists each world's players in its <c>world.meta.json</c> sidecar (<c>WorldSaveSummary.Players</c>); this reads that
    /// list and names the players this install may continue instead.
    /// <para>Pure System.IO (no Unity): the menu and the picker ask it, the headless tests pin it.</para>
    /// </summary>
    public static class WorldPlayerNames
    {
        /// <summary>The players of a world folder's sidecar as (name, name-token hash) pairs, in the sidecar's order. Empty when
        /// there is no sidecar, it lists no players (written before #4495, or a save with too many players) or it does not
        /// parse.</summary>
        public static IReadOnlyList<(string Name, string TokenHash)> Read(string worldDirectory)
        {
            var players = new List<(string, string)>();
            try
            {
                string path = Path.Combine(worldDirectory, WorldListCache.SidecarFile);
                if (!File.Exists(path))
                {
                    return players;
                }

                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.ValueKind == JsonValueKind.Object && FindArray(doc.RootElement, "Players") is { } list)
                {
                    foreach (var entry in list.EnumerateArray())
                    {
                        if (entry.ValueKind == JsonValueKind.Object && StringOf(entry, "Name") is { Length: > 0 } name)
                        {
                            players.Add((name, StringOf(entry, "NameTokenHash") ?? string.Empty));
                        }
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                players.Clear();
            }

            return players;
        }

        /// <summary>The names to offer instead of <paramref name="playerName"/>, or an empty list when there is nothing to ask:
        /// the world has a player of exactly that name (the server matches names exactly, so "layex" is not "Layex"), or it
        /// has no player this install may continue. A player is offered when its name is unclaimed or claimed by this
        /// install's token; a name another computer claimed is not, because the server would refuse it.</summary>
        public static IReadOnlyList<string> NamesToOffer(IReadOnlyList<(string Name, string TokenHash)> players, string playerName,
            string installToken)
        {
            var offer = new List<string>();
            foreach (var player in players)
            {
                if (string.Equals(player.Name, playerName, StringComparison.Ordinal))
                {
                    return Array.Empty<string>();
                }
            }

            string mine = NameTokens.Hash(installToken);
            foreach (var player in players)
            {
                if (player.TokenHash.Length == 0 || string.Equals(player.TokenHash, mine, StringComparison.OrdinalIgnoreCase))
                {
                    offer.Add(player.Name);
                }
            }

            return offer;
        }

        /// <summary><see cref="NamesToOffer(IReadOnlyList{ValueTuple{string, string}}, string, string)"/> for a world folder.</summary>
        public static IReadOnlyList<string> NamesToOffer(string worldDirectory, string playerName, string installToken)
            => NamesToOffer(Read(worldDirectory), playerName, installToken);

        private static JsonElement? FindArray(JsonElement root, string name)
        {
            foreach (var property in root.EnumerateObject())
            {
                // PascalCase from the server (WorldSaveSummary), read case-blind like the other sidecar readers.
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.Array)
                {
                    return property.Value;
                }
            }

            return null;
        }

        private static string? StringOf(JsonElement entry, string name)
        {
            foreach (var property in entry.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase) && property.Value.ValueKind == JsonValueKind.String)
                {
                    return property.Value.GetString();
                }
            }

            return null;
        }
    }
}
