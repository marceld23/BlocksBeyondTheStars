// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How the loot line names its control (#4565). The keyboard has a key for looting (G). A pad and a tablet have none: the
    /// line read "LS: loot", but LS only opens the Actions list, so a child pressed it, saw a list and reported that looting
    /// does not work. Now it names the use control wherever that loots (<see cref="InteractKind.Loot"/>), and else says that
    /// LS leads to a list.
    /// </summary>
    public static class LootPrompt
    {
        /// <summary>The token of the loot control in <c>ui.hud.loot</c>.</summary>
        public const string LootToken = "{key:LootContainer}";

        private const string UseToken = "{key:Interact}";
        private const string ListToken = "{key:ContextActions}";

        /// <summary>The line's template (<c>ui.hud.loot</c>) with the control that works. <paramref name="ownControl"/>: the
        /// device in hand has a control of its own for looting (a key, or a pad button the player bound);
        /// <paramref name="useLoots"/>: the use control loots here right now; <paramref name="pad"/>: a gamepad is in hand;
        /// <paramref name="listTitle"/>: the name of the Actions list.</summary>
        public static string Template(string? template, bool ownControl, bool useLoots, bool pad, string? listTitle)
        {
            string text = template ?? string.Empty;
            if (ownControl)
            {
                return text;
            }

            if (useLoots)
            {
                return text.Replace(LootToken, UseToken);
            }

            return pad && !string.IsNullOrEmpty(listTitle)
                ? text.Replace(LootToken, ListToken + " → " + listTitle)
                : text; // a tablet's token already reads "ACT", the button that opens the list
        }
    }
}
