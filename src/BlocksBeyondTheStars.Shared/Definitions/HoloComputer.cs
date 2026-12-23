// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The holo computer (#4583): a piece of furniture whose hologram screen shows one of four pictures — the game's title, "The
/// Floor Is Lava", a painting app and "Space GPT". They are pictures, no programs. Each display is a block of its own
/// (<see cref="Keys"/>), so the world itself keeps which one is showing: everybody sees the same, a restart keeps it and no
/// extra state exists. The use key swaps the block for the next one (<see cref="NextKey"/>) and keeps its front. Only the
/// first has an item; every display gives that item back when it is mined.
/// </summary>
public static class HoloComputer
{
    /// <summary>The block a player places and the item it is made as: the title display.</summary>
    public const string ItemKey = "holo_computer";

    /// <summary>The four display blocks in the order the use key steps through them; after the last comes the first.</summary>
    public static readonly string[] Keys = { ItemKey, "holo_computer_lava", "holo_computer_paint", "holo_computer_gpt" };

    /// <summary>True for a holo computer, whatever it shows.</summary>
    public static bool IsKey(string? key) => IndexOf(key) >= 0;

    /// <summary>The position of a display in <see cref="Keys"/>, or -1 for any other block.</summary>
    public static int IndexOf(string? key) => key is null ? -1 : Array.IndexOf(Keys, key);

    /// <summary>The block that shows the next display, or null for a block that is no holo computer.</summary>
    public static string? NextKey(string? key)
    {
        int index = IndexOf(key);
        return index < 0 ? null : Keys[(index + 1) % Keys.Length];
    }

    /// <summary>The locale key of what a display shows ("Space GPT"), named in the prompt line.</summary>
    public static string DisplayNameKey(string? key) => "ui.holo_computer.display." + Math.Max(0, IndexOf(key));
}
