// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.Shared.Flight;

/// <summary>
/// A place on open ground where a ship stands without a landing pad (#4795): the centre column and the deck height, which means
/// the same as a pad's height — the hull's lowest cell stands at <see cref="DeckY"/> + 1. Saved with the player as text
/// (<c>PlayerState.LandingFreeSpot</c>).
/// </summary>
public readonly record struct FreeLandingSpot(string BodyId, int X, int DeckY, int Z)
{
    /// <summary>Reads the text <see cref="ToString"/> writes; null for anything else.</summary>
    public static FreeLandingSpot? Parse(string? text)
    {
        int bar = text?.LastIndexOf('|') ?? -1;
        if (bar <= 0)
        {
            return null;
        }

        string[] cell = text!.Substring(bar + 1).Split(',');
        return cell.Length == 3 && TryRead(cell[0], out int x) && TryRead(cell[1], out int deckY) && TryRead(cell[2], out int z)
            ? new FreeLandingSpot(text.Substring(0, bar), x, deckY, z)
            : null;
    }

    /// <summary><c>&lt;bodyId&gt;|x,y,z</c>, y = the deck height.</summary>
    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}|{1},{2},{3}", BodyId, X, DeckY, Z);

    private static bool TryRead(string text, out int value)
        => int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
