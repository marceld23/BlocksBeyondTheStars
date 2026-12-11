// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4340: E at a wardrobe opens the outfit screen — the appearance editor with its saved outfits, over the
    /// Character tab exactly as the tab's own button opens it (the menu owns the editor: closing the menu closes it, and its
    /// Back returns to the Character tab). Nothing on the server: wearing an outfit is the appearance send it always was.</summary>
    public sealed partial class GameMenu
    {
        /// <summary>Opens the menu on the Character tab with the appearance editor over it.</summary>
        public void OpenWardrobe()
        {
            OpenAt(Tab.Character);
            OpenAppearanceEditor();
        }
    }
}
