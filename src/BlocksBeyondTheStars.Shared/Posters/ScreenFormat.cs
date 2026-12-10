// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.Posters;

/// <summary>The two looks of a screen (#4337), stored as the board entry's style: a flat screen (a thin dark frame and a
/// self-lit face) and a holo screen (the holo sign's glowing frame and a translucent picture). Each look is made from its
/// own item; only the holo screen may also stand on a projector on top of a block.</summary>
public static class ScreenStyles
{
    public const int Flat = 1;
    public const int Holo = 2;

    /// <summary>True for a known look.</summary>
    public static bool IsValid(int style) => style == Flat || style == Holo;
}

/// <summary>
/// The built-in channels a screen can show (#4337) — the one table the server checks a channel key against (a screen's
/// text is a channel key, never a player's words, so it does not go through the chat filter) and the client draws from.
/// An empty key means the screen shows its owner's own photo instead. A channel carries no player content, so a screen
/// on a channel is allowed on every world.
/// </summary>
public static class ScreenChannels
{
    /// <summary>The star system with its planets moving (the cockpit hologram's model laid flat).</summary>
    public const string SystemMap = "system_map";

    /// <summary>The current weather of this world: symbol, wind, season.</summary>
    public const string Weather = "weather";

    /// <summary>The world's time of day as a dial with sun and moon — the game's wall clock.</summary>
    public const string Clock = "clock";

    /// <summary>A fire, drawn by rule.</summary>
    public const string Fireplace = "fireplace";

    /// <summary>Fish, drawn by rule.</summary>
    public const string Aquarium = "aquarium";

    /// <summary>Every channel in the order the dialog offers them.</summary>
    public static readonly IReadOnlyList<string> All = new[] { SystemMap, Weather, Clock, Fireplace, Aquarium };

    /// <summary>True for a key of the table (ordinal: keys are lower-case ASCII).</summary>
    public static bool IsKnown([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        foreach (string channel in All)
        {
            if (string.Equals(channel, key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The locale key of a channel's name in the dialog (<c>ui.screen.channel.&lt;key&gt;</c>).</summary>
    public static string NameKey(string key) => "ui.screen.channel." + key;
}

/// <summary>
/// The shape rules of the two board kinds of the furnishing package (#4337, #4338). A screen hangs on a wall face in one of
/// the six poster sizes (<see cref="PosterFormat.Sizes"/>), or — the holo look only — stands 1 × 1 on a projector on top
/// of a block, looking along its direction like a standing sign. An item frame is always 1 × 1: a small frame on a wall
/// (<see cref="ItemFrameStyles.Wall"/>) or a pedestal standing on top of a block (<see cref="ItemFrameStyles.Pedestal"/>).
/// The server checks every placement and every loaded row against these.
/// </summary>
public static class BoardFurnishing
{
    /// <summary>Most characters of an item key an item frame stores — far more than any key the game makes.</summary>
    public const int MaxItemKeyChars = 200;

    /// <summary>Whether a screen of this look may take this place and size: a wall face with a poster size, or a holo
    /// screen standing 1 × 1 on the top face with a wall face as its direction.</summary>
    public static bool IsScreenShape(int style, int face, int w, int h, int dir)
    {
        if (!ScreenStyles.IsValid(style))
        {
            return false;
        }

        if (PosterFormat.IsWallFace(face))
        {
            return PosterFormat.IsValidSize(w, h);
        }

        return style == ScreenStyles.Holo && SignFormat.IsStanding(face) && w == 1 && h == 1 && PosterFormat.IsWallFace(dir);
    }

    /// <summary>Whether an item frame of this style may take this place: a wall frame on a wall face, a pedestal on the
    /// top face with a wall face as its direction; always 1 × 1.</summary>
    public static bool IsItemFrameShape(int style, int face, int w, int h, int dir)
        => w == 1 && h == 1 && style switch
        {
            ItemFrameStyles.Wall => PosterFormat.IsWallFace(face),
            ItemFrameStyles.Pedestal => SignFormat.IsStanding(face) && PosterFormat.IsWallFace(dir),
            _ => false,
        };

    /// <summary>Whether a text is an item key an item frame may store: empty (nothing shown) or at most
    /// <see cref="MaxItemKeyChars"/> characters without control characters or white space.</summary>
    public static bool IsStorableItemKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return true;
        }

        if (key.Length > MaxItemKeyChars)
        {
            return false;
        }

        foreach (char c in key)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                return false;
            }
        }

        return true;
    }
}

/// <summary>The two forms of an item frame (#4338), stored as the board entry's style.</summary>
public static class ItemFrameStyles
{
    /// <summary>A small frame on a wall.</summary>
    public const int Wall = 1;

    /// <summary>A pedestal standing on top of a block.</summary>
    public const int Pedestal = 2;
}
