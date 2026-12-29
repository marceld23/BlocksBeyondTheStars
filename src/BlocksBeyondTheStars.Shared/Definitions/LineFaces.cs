// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// #4781: the face that goes with a written line, where the line does not say it by itself. A question mark, an exclamation mark and
/// three dots are enough for most lines, in every language, and the client reads them; "My hammer broke again." needs a mark in the
/// data (<c>village_life.json</c>, <c>faces</c>: locale key to name). On the wire it is one number, 0 = no mark, the client decides.
/// The numbers of the moods are those of the client's <c>FaceMood</c>.
/// </summary>
public static class LineFaces
{
    /// <summary>No mark.</summary>
    public const byte None = 0;

    /// <summary>A friendly no: the head shakes, the face stays calm.</summary>
    public const byte No = 12;

    /// <summary>A no the speaker is sorry about.</summary>
    public const byte Sorry = 13;

    private static readonly Dictionary<string, byte> Names = new(StringComparer.Ordinal)
    {
        ["smile"] = 1,
        ["joy"] = 2,
        ["surprised"] = 3,
        ["curious"] = 4,
        ["thinking"] = 5,
        ["worried"] = 6,
        ["sad"] = 7,
        ["annoyed"] = 8,
        ["tired"] = 9,
        ["focused"] = 10,
        ["no"] = No,
        ["sorry"] = Sorry,
    };

    /// <summary>Every name a line may be marked with.</summary>
    public static IReadOnlyCollection<string> All => Names.Keys;

    /// <summary>The number of a mark; <see cref="None"/> for a name nobody knows.</summary>
    public static byte Of(string? name) => name != null && Names.TryGetValue(name, out byte face) ? face : None;
}
