// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text;
using BlocksBeyondTheStars.Shared.Posters;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// The door key item (#4620). A blank key is the plain <see cref="Item"/>; linked to a door it carries the id of the door's
/// lock behind its key (<c>door_key#x1a2b3c4d</c>, <see cref="ItemKey.WithSeed"/>), so a key travels through crates, trades
/// and saves like any other item. The id says which lock a key fits and nothing more: a client may know every id, because
/// the server only believes the key it finds in the player's inventory.
/// </summary>
public static class DoorKeys
{
    /// <summary>The key's item (data/items.json), blank or linked.</summary>
    public const string Item = "door_key";

    /// <summary>The longest name a door takes: it floats over the door and stands in the key's name.</summary>
    public const int NameMaxChars = 24;

    /// <summary>True for a door key, blank or linked.</summary>
    public static bool IsKey(string? itemKey) => !string.IsNullOrEmpty(itemKey) && ItemKey.Base(itemKey!) == Item;

    /// <summary>True for a key that fits no door yet.</summary>
    public static bool IsBlank(string? itemKey) => IsKey(itemKey) && ItemKey.Seed(itemKey) == 0;

    /// <summary>The lock a key fits, or 0 for a blank key and for anything that is no key.</summary>
    public static uint LockOf(string? itemKey) => IsKey(itemKey) ? ItemKey.Seed(itemKey) : 0u;

    /// <summary>The key of a lock.</summary>
    public static string KeyFor(uint lockId) => ItemKey.WithSeed(Item, lockId);

    /// <summary>A key handed out by name (the Sandbox catalog, an admin's give) is always a blank one: otherwise anybody
    /// could ask for the key of somebody else's door. Every other item comes back unchanged.</summary>
    public static string WithoutLock(string itemKey) => IsKey(itemKey) ? Item : itemKey;

    /// <summary>A door's name as it is stored: one line like a sign's text, no angle brackets (some labels read them as
    /// markup), at most <see cref="NameMaxChars"/> characters without cutting a surrogate pair in half.</summary>
    public static string CleanName(string? raw)
    {
        var sb = new StringBuilder();
        foreach (char c in raw ?? string.Empty)
        {
            if (c != '<' && c != '>')
            {
                sb.Append(c);
            }
        }

        string name = SignFormat.Normalize(sb.ToString());
        if (name.Length <= NameMaxChars)
        {
            return name;
        }

        int cut = char.IsHighSurrogate(name[NameMaxChars - 1]) ? NameMaxChars - 1 : NameMaxChars;
        return name.Substring(0, cut).TrimEnd();
    }
}
