// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The mayor of a city (#4209): the resident at the desk of the Bürgerhaus, recognised by the nameplate key
    /// <see cref="CityPosts.MayorNameKey"/>. Talking to the mayor opens the game's feedback form (the one the feedback key —
    /// F1, F2 in the browser — opens) instead of a dialogue line: the mayor passes the player's wishes, ideas and problems on
    /// to the people who build the world. When the form cannot open right now, E falls back to the ordinary talk. Unity-free,
    /// so the headless tests pin the rule; the player rig and the HUD's prompt both ask it.
    /// </summary>
    public static class MayorTalk
    {
        /// <summary>Whether the person with the nameplate key <paramref name="nameKey"/> is a mayor.</summary>
        public static bool IsMayor(string? nameKey) => nameKey == CityPosts.MayorNameKey;

        /// <summary>Whether talking to the person with the nameplate key <paramref name="nameKey"/> opens the feedback form.</summary>
        public static bool OpensFeedback(string? nameKey) => IsMayor(nameKey);

        /// <summary>Whether E at the person opens the feedback form right now: a mayor, and the form can open
        /// (<paramref name="formCanOpen"/>: a world is loaded and no menu, chat, death prompt or cutscene owns the screen). Else
        /// E is the ordinary talk.</summary>
        public static bool OpensFeedback(string? nameKey, bool formCanOpen) => formCanOpen && IsMayor(nameKey);
    }
}
