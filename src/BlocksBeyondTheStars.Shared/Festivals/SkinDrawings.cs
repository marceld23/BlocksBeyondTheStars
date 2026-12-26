// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Festivals;

/// <summary>
/// A new version of a skin template for the players who already wear it (#4686). Putting a template on copies its drawing into
/// the player's own look, so a changed file alone would reach nobody who wore the old one. The template therefore keeps the
/// fingerprints of its earlier drawings (<see cref="SkinDefinition.Replaces"/>), and a look that still is such a drawing,
/// pixel for pixel, gets the new one. A look the player has painted on is their own and stays as it is.
/// </summary>
public static class SkinDrawings
{
    /// <summary>The fingerprint of a drawing: FNV-1a (64 bit) over the four body paintings and the face, each closed with a
    /// <c>|</c>, as 16 lower-case hex digits. <c>tools/gen_festive_skins.py</c> writes the same.</summary>
    public static string Fingerprint(IReadOnlyList<string?>? paint, string? face)
    {
        ulong hash = 14695981039346656037UL;
        for (int part = 0; part < State.BodyPaint.PartCount; part++)
        {
            hash = Add(hash, paint != null && part < paint.Count ? paint[part] : null);
        }

        return Add(hash, face).ToString("x16", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The template whose earlier drawing this look still is, or null.</summary>
    public static SkinDefinition? NewVersionOf(IReadOnlyList<SkinDefinition>? skins, IReadOnlyList<string?> paint, string? face)
    {
        string? worn = null;
        foreach (var skin in skins ?? Array.Empty<SkinDefinition>())
        {
            if (skin.Replaces is { Length: > 0 } earlier && Array.IndexOf(earlier, worn ??= Fingerprint(paint, face)) >= 0)
            {
                return skin;
            }
        }

        return null;
    }

    private static ulong Add(ulong hash, string? pixels)
    {
        unchecked
        {
            foreach (char pixel in pixels ?? string.Empty)
            {
                hash = (hash ^ pixel) * 1099511628211UL;
            }

            return (hash ^ '|') * 1099511628211UL;
        }
    }
}
