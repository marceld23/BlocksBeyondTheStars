// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>
/// What a sign looks like (#4258): <see cref="Wood"/>, the wooden board of #4249, or one of <see cref="HoloCount"/> holo
/// colours (1 cyan, 2 green, 3 amber, 4 magenta, 5 white) — the high-tech variant with the same text, place and rules, made
/// from its own item. Stored as a number next to the sign's kind; a row or a message without it reads 0, wood. The colour
/// table lives here so the client's renderer, its dialog and the tests share one list.
/// </summary>
public static class SignStyles
{
    /// <summary>The wooden sign.</summary>
    public const int Wood = 0;

    /// <summary>How many holo colours there are (styles 1..<see cref="HoloCount"/>).</summary>
    public const int HoloCount = 5;

    /// <summary>The colour a new holo sign starts with: cyan.</summary>
    public const int DefaultHolo = 1;

    /// <summary>The holo colours as 0xRRGGBB, style 1 first: cyan, green, amber, magenta, white.</summary>
    private static readonly int[] HoloColours = { 0x4FE3FF, 0x5CFF8A, 0xFFB347, 0xFF5CE1, 0xF2F8FF };

    /// <summary>True for a holo colour (1..<see cref="HoloCount"/>).</summary>
    public static bool IsHolo(int style) => style >= 1 && style <= HoloCount;

    /// <summary>The style as it is stored and drawn: a holo colour stays, anything else (an unknown number from a newer or
    /// broken client) is wood.</summary>
    public static int Normalize(int style) => IsHolo(style) ? style : Wood;

    /// <summary>The glow colour of a holo style as 0xRRGGBB; a wooden or unknown style reads the first colour (cyan), so a
    /// caller never meets a missing entry.</summary>
    public static int HoloRgb(int style) => HoloColours[IsHolo(style) ? style - 1 : 0];
}
