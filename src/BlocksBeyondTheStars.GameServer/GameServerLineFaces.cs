// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>#4781: the face marked for a line in <c>data/village_life.json</c> (<see cref="VillageLifeDefinition.Faces"/>).</summary>
public sealed partial class GameServer
{
    /// <summary>The mark of the line with this locale key; 0 = none, the client reads the punctuation.</summary>
    private byte FaceOfLine(string lineKey)
        => _content.VillageLife.Faces.TryGetValue(lineKey, out string? face) ? LineFaces.Of(face) : LineFaces.None;

    /// <summary>The mark of an answer as the player reads it. The dialogue may have put another line in place of the written one (the
    /// bag is full, nothing to tell today) and only the words are left then, so the answer is compared with the marked lines, a few
    /// dozen, once for every answer.</summary>
    private byte FaceOfSaid(PlayerSession session, string text)
    {
        foreach (var mark in _content.VillageLife.Faces)
        {
            string line = Localize(session.Locale, mark.Key);
            if (line.Length > 0 && text.StartsWith(line, StringComparison.Ordinal))
            {
                return LineFaces.Of(mark.Value);
            }
        }

        return LineFaces.None;
    }
}
