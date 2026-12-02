// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// The size half of a player-painted BLOCK design (the charset half is <see cref="PaintPayload"/>): a square
/// palette-index bitmap, one symbol per pixel, row 0 at the top. Faces and body paintings have their own sizes
/// and are not covered here.
/// <para>
/// Designs are <see cref="Side"/>×<see cref="Side"/> since #4139 — the size of every block texture tile, so a
/// painted pixel is one texture pixel instead of four. Every design drawn before that is
/// <see cref="LegacySide"/>×<see cref="LegacySide"/> and stays valid as it is: the server stores it unchanged,
/// the client doubles it into its atlas slot exactly as it always did, and the editor opens it upscaled.
/// </para>
/// </summary>
public static class PaintDesignFormat
{
    /// <summary>Side length of a design in pixels (the block texture tile size).</summary>
    public const int Side = 64;

    /// <summary>Side length of a design drawn before #4139.</summary>
    public const int LegacySide = 32;

    /// <summary>Symbols in a full-size design payload.</summary>
    public const int PixelCount = Side * Side;

    /// <summary>Symbols in a legacy design payload.</summary>
    public const int LegacyPixelCount = LegacySide * LegacySide;

    /// <summary>True for the two payload lengths a design may have.</summary>
    public static bool IsValidLength(int length) => length == PixelCount || length == LegacyPixelCount;

    /// <summary>True when the payload is a legal design: empty ("not painted"), or one of the two sizes made of
    /// palette symbols only. The server persists and rebroadcasts designs, so it checks both before anything else.</summary>
    public static bool IsValid(string? pixels)
        => string.IsNullOrEmpty(pixels) || (IsValidLength(pixels!.Length) && PaintPayload.IsValidSymbols(pixels));

    /// <summary>
    /// The one spelling of a design the registry dedups on: a full-size payload that is an exact 2× upscale of a
    /// legacy one (every 2×2 block a single symbol) collapses to that legacy payload; anything else comes back
    /// unchanged. Without it an old design re-opened in the 64×64 editor and applied again — unedited, or edited
    /// in whole 2×2 blocks — would register as a second design that looks identical and costs another of the
    /// save's slots. Expects a valid payload (see <see cref="IsValid"/>); case is compared exactly, so lower-case
    /// it first, as the server does.
    /// </summary>
    public static string Canonical(string pixels)
    {
        if (pixels is null || pixels.Length != PixelCount)
        {
            return pixels ?? string.Empty;
        }

        var legacy = new char[LegacyPixelCount];
        for (int y = 0; y < LegacySide; y++)
        {
            for (int x = 0; x < LegacySide; x++)
            {
                int top = (2 * y * Side) + (2 * x);
                char c = pixels[top];
                if (pixels[top + 1] != c || pixels[top + Side] != c || pixels[top + Side + 1] != c)
                {
                    return pixels; // real 64×64 detail somewhere: keep the full-size design
                }

                legacy[(y * LegacySide) + x] = c;
            }
        }

        return new string(legacy);
    }
}
