// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>What a thing on the poster board is (#4249): a camera photo (<see cref="Picture"/>, #4138), a wooden sign
/// with a player's text (<see cref="Sign"/>), a screen with a built-in channel or an own photo (<see cref="Screen"/>,
/// #4337), an item frame that shows one item (<see cref="ItemFrame"/>, #4338) or a pinboard with players' notes
/// (<see cref="Pinboard"/>, #4585). Stored as a number; a row written before
/// signs reads 0, a picture. A server or client that does not know a kind skips it.</summary>
public static class PosterKinds
{
    public const int Picture = 0;
    public const int Sign = 1;
    public const int Screen = 2;
    public const int ItemFrame = 3;
    public const int Pinboard = 4;

    /// <summary>True for a thing that takes exactly the one cell in front of its block (<see cref="SignFormat.Front"/>) —
    /// a sign, an item frame, a standing screen — rather than lying flat on a wall like a picture or a hung screen. Those
    /// share the sign's shape: 1 × 1, on a wall face or standing on the top face.</summary>
    public static bool TakesOneCell(int kind, int face)
        => kind == Sign || kind == ItemFrame || (kind == Screen && SignFormat.IsStanding(face));

    /// <summary>True for a thing that shows a picture a player supplied: a poster, or a screen without a channel (its own
    /// photo). Those follow the poster rule, count against the picture caps and are what <c>/reportposter</c> and
    /// <c>/posterwipe</c> mean. A screen on a channel and an item frame carry no player content.</summary>
    public static bool CarriesPlayerPicture(int kind, string? text)
        => kind == Picture || (kind == Screen && string.IsNullOrEmpty(text));
}

/// <summary>
/// The one place that knows what a sign is (#4249): a small wooden board with up to <see cref="MaxChars"/> characters of a
/// player's text, hung on a wall like a 1 × 1 poster or standing on top of a block on a post. It lives on the poster board
/// (same cells, same support rules, same lists), so this class only adds what a picture does not have — the standing form,
/// the way a standing sign faces, and the text.
/// <para>
/// <b>Where it is.</b> The anchor is the block that carries it. On a wall face (2..5, as <c>PosterGeometry</c> numbers them)
/// the board lies on that face, like a poster; on the top face (<see cref="TopFace"/>) it stands in the cell above, on a post,
/// and its text looks along <c>dir</c> (a wall face number again: the direction its front looks in). Either way the sign
/// takes exactly one cell in front of its block (<see cref="Front"/>): what fills that cell takes the sign down.
/// </para>
/// <para>
/// <b>Its text.</b> One line as typed — every input path (keyboard, the pad's on-screen keyboard, the browser's touch
/// prompt) is single-line — normalised by <see cref="Normalize"/> on both sides, and broken into at most
/// <see cref="MaxLines"/> lines for the board by <see cref="Wrap"/>, which the server never needs: it stores the line.
/// </para>
/// </summary>
public static class SignFormat
{
    /// <summary>Most characters a sign holds — four short lines on a board one block wide.</summary>
    public const int MaxChars = 60;

    /// <summary>Most lines the board shows.</summary>
    public const int MaxLines = 4;

    /// <summary>The narrowest line <see cref="Wrap"/> starts with: short words then stack into a sign-like block of text
    /// instead of one long line in a tiny font.</summary>
    public const int MinLineChars = 10;

    /// <summary>The face a standing sign is put on: the top of the block under it (numbered like
    /// <c>ShapeCode.FaceFromDirection</c>: 0 = +Y).</summary>
    public const int TopFace = 0;

    /// <summary>True for a face a sign goes on: a wall face (hung) or the top face (standing).</summary>
    public static bool IsSignFace(int face) => face == TopFace || PosterFormat.IsWallFace(face);

    /// <summary>True when a sign on this face stands on a post rather than hanging on a wall.</summary>
    public static bool IsStanding(int face) => face == TopFace;

    /// <summary>The cell a sign takes: in front of the wall face, or above the block it stands on.</summary>
    public static Vector3i Front(Vector3i anchor, int face)
        => face == TopFace ? new Vector3i(anchor.X, anchor.Y + 1, anchor.Z) : PosterGeometry.Front(anchor, face, 0, 0);

    /// <summary>The direction the sign's text looks in, as a wall face number: a hung sign's wall face, a standing sign's
    /// <paramref name="dir"/>.</summary>
    public static int Facing(int face, int dir) => face == TopFace ? dir : face;

    /// <summary>The way a standing sign put down by a player at offset (<paramref name="dx"/>, <paramref name="dz"/>) from it
    /// faces: toward the player along the longer axis (2 = +X, 3 = −X, 4 = +Z, 5 = −Z).</summary>
    public static int DirToward(float dx, float dz)
    {
        if (System.Math.Abs(dx) >= System.Math.Abs(dz))
        {
            return dx >= 0f ? 2 : 3;
        }

        return dz >= 0f ? 4 : 5;
    }

    /// <summary>The text as a sign stores it: every control character (line breaks too) a space, runs of white space one
    /// space, no white space at either end, at most <see cref="MaxChars"/> characters — never cutting a surrogate pair in
    /// half. Empty for null.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(System.Math.Min(text.Length, MaxChars));
        bool space = false;
        foreach (char raw in text)
        {
            char c = char.IsControl(raw) ? ' ' : raw;
            if (char.IsWhiteSpace(c))
            {
                space = sb.Length > 0;
                continue;
            }

            if (space)
            {
                sb.Append(' ');
                space = false;
            }

            sb.Append(c);
        }

        if (sb.Length > MaxChars)
        {
            int cut = MaxChars;
            if (char.IsLowSurrogate(sb[cut]) && cut > 0 && char.IsHighSurrogate(sb[cut - 1]))
            {
                cut--;
            }

            sb.Length = cut;
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>The board's lines for a normalised text: word by word into lines of a width that grows from
    /// <see cref="MinLineChars"/> until the text fits <see cref="MaxLines"/> lines (a word longer than the line is cut).
    /// The renderer then scales the font to the longest line, so a short text is big and a long one still fits.</summary>
    public static List<string> Wrap(string? text) => Wrap(text, MinLineChars, MaxLines);

    /// <summary>The same for a surface of another shape (a pinboard's note, #4585): lines of at least
    /// <paramref name="minLineChars"/> characters, at most <paramref name="maxLines"/> of them.</summary>
    public static List<string> Wrap(string? text, int minLineChars, int maxLines)
    {
        string t = Normalize(text);
        if (t.Length == 0)
        {
            return new List<string>();
        }

        for (int width = System.Math.Max(1, minLineChars); ; width++)
        {
            var lines = WrapAt(t, width);
            if (lines.Count <= maxLines || width >= t.Length)
            {
                return lines;
            }
        }
    }

    /// <summary>Greedy word wrap into lines of at most <paramref name="width"/> characters.</summary>
    private static List<string> WrapAt(string text, int width)
    {
        var lines = new List<string>();
        var line = new StringBuilder();
        foreach (string word in text.Split(' '))
        {
            string rest = word;
            while (rest.Length > width)
            {
                Flush(lines, line);
                lines.Add(rest.Substring(0, width));
                rest = rest.Substring(width);
            }

            if (line.Length > 0 && line.Length + 1 + rest.Length > width)
            {
                Flush(lines, line);
            }

            if (line.Length > 0)
            {
                line.Append(' ');
            }

            line.Append(rest);
        }

        Flush(lines, line);
        return lines;
    }

    private static void Flush(List<string> lines, StringBuilder line)
    {
        if (line.Length > 0)
        {
            lines.Add(line.ToString());
            line.Length = 0;
        }
    }
}
