// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>
/// The one place that knows what a poster picture is (#4140): a camera photo, reduced by the client to
/// <see cref="CellPixels"/> pixels per block face and to a palette of its own, hung flat on a wall.
/// <para>
/// A picture is two strings. The <b>palette</b> is exactly <see cref="PaletteColours"/> colours as six hex digits
/// each (<c>rrggbb</c>). The <b>pixels</b> are one symbol per pixel in the alphabet every player-drawn bitmap uses
/// (<see cref="PaintPayload"/>, <c>0-9a-v</c>), row 0 at the TOP, exactly <c>w·64 × h·64</c> symbols. Unlike a paint
/// design, symbol 0 is an ordinary colour here: a photo has no "unpainted".
/// </para>
/// <para>
/// Text rather than bytes and an exact length rather than a container format, for the reasons the world textures
/// give: the dedicated server has no image library, every registry payload in a save is text, and the browser
/// client's JSON path would base64 a byte array anyway. So the server validates a picture a modified client sent
/// with plain length and charset checks — and it never needs to understand it.
/// </para>
/// </summary>
public static class PosterFormat
{
    /// <summary>Pixels per block face, along each edge — the size of a block texture tile.</summary>
    public const int CellPixels = 64;

    /// <summary>Colours in a poster's own palette (the size of the pixel alphabet).</summary>
    public const int PaletteColours = PaintPayload.PaletteSize;

    /// <summary>Length of the palette string: six hex digits per colour.</summary>
    public const int PaletteChars = PaletteColours * 6;

    /// <summary>Most block faces one poster covers.</summary>
    public const int MaxCells = 6;

    /// <summary>The sizes a poster comes in, as block faces wide × high, in the order the picker offers them.</summary>
    public static readonly IReadOnlyList<(int W, int H)> Sizes = new[]
    {
        (1, 1), (2, 1), (1, 2), (2, 2), (3, 2), (2, 3),
    };

    /// <summary>True when <paramref name="w"/> × <paramref name="h"/> is one of <see cref="Sizes"/>.</summary>
    public static bool IsValidSize(int w, int h)
    {
        foreach (var (sw, sh) in Sizes)
        {
            if (sw == w && sh == h)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Number of pixels (= symbols) of a poster of that size.</summary>
    public static int PixelCount(int w, int h) => w * CellPixels * h * CellPixels;

    /// <summary>True when the face is one of the four side faces (numbered like <c>ShapeCode.FaceFromDirection</c>:
    /// 2 = +X, 3 = −X, 4 = +Z, 5 = −Z). Posters hang on walls only.</summary>
    public static bool IsWallFace(int face) => face is >= 2 and <= 5;

    /// <summary>True when the palette is exactly <see cref="PaletteChars"/> hex digits.</summary>
    public static bool IsValidPalette(string? palette)
    {
        if (palette is null || palette.Length != PaletteChars)
        {
            return false;
        }

        foreach (char c in palette)
        {
            bool hex = c is (>= '0' and <= '9') or (>= 'a' and <= 'f') or (>= 'A' and <= 'F');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when size, palette and pixels together are a well-formed poster picture. The check the
    /// server runs on everything a client sends and on everything it loads from a save.</summary>
    public static bool IsValid(int w, int h, string? palette, string? pixels)
        => IsValidSize(w, h)
           && IsValidPalette(palette)
           && pixels is not null
           && pixels.Length == PixelCount(w, h)
           && PaintPayload.IsValidSymbols(pixels);
}
