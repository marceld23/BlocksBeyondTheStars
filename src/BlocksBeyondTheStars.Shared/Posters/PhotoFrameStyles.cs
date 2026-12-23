// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>
/// What a camera photo on a wall hangs in (#4584): <see cref="None"/>, the bare poster of #4138, or one of
/// <see cref="Count"/> photo frames (1 wood, 2 brass, 3 dark metal, 4 white). Stored as the style of a picture
/// (<see cref="PosterKinds.Picture"/>): a row or a message without the number reads 0, so every older poster stays bare, and
/// a client from before frames never reads it and draws the bare picture. A framed photo is made from its own item; in every
/// other way — rule, caps, protection, report, wipe — it is a poster. The frame lies inside the picture's cells
/// (<see cref="Rim"/>), so two framed photos fit side by side.
/// </summary>
public static class PhotoFrameStyles
{
    /// <summary>A bare poster.</summary>
    public const int None = 0;

    public const int Wood = 1;
    public const int Brass = 2;
    public const int DarkMetal = 3;
    public const int White = 4;

    /// <summary>How many frames there are (styles 1..<see cref="Count"/>).</summary>
    public const int Count = 4;

    /// <summary>The width of the frame's bars in block faces, taken from the picture's own cells on every side.</summary>
    public const float Rim = 0.07f;

    /// <summary>The frames' colours as 0xRRGGBB, style 1 first.</summary>
    private static readonly int[] Colours = { 0x8A5A2E, 0xC9A045, 0x33373D, 0xEDEFF2 };

    private static readonly string[] Names = { "wood", "brass", "dark_metal", "white" };

    /// <summary>True for a frame (1..<see cref="Count"/>).</summary>
    public static bool IsFramed(int style) => style >= 1 && style <= Count;

    /// <summary>The style as it is stored and drawn: a frame stays, anything else is a bare poster.</summary>
    public static int Normalize(int style) => IsFramed(style) ? style : None;

    /// <summary>A frame's colour as 0xRRGGBB (wood for a style without a frame, so no caller meets a missing entry).</summary>
    public static int Rgb(int style) => Colours[IsFramed(style) ? style - 1 : 0];

    /// <summary>The locale key of a frame's name in the picker (<c>ui.photo_frame.style.&lt;name&gt;</c>).</summary>
    public static string NameKey(int style) => "ui.photo_frame.style." + Names[IsFramed(style) ? style - 1 : 0];
}
