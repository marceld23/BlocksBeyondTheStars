// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>What one Esc (or pad B while the pause menu is up) does in the world (<see cref="InGameCancel.Choose"/>).</summary>
public enum InGameCancelStep
{
    /// <summary>Someone else owns the press: the chat, an in-game menu or modal, the death prompt or a cutscene.</summary>
    Ignore,

    /// <summary>Close the "Call an admin" box; the pause menu stays (#3508).</summary>
    CloseCallAdmin,

    /// <summary>Close the open pause menu.</summary>
    ClosePauseMenu,

    /// <summary>Open the pause menu.</summary>
    OpenPauseMenu,
}

/// <summary>
/// The priority of an in-game Esc, first match wins: the chat's own Esc (it handled the press, or just closed), the
/// "Call an admin" box over the pause menu, the open pause menu itself, a menu, modal, death prompt or cutscene that owns
/// the press — and only then the pause menu opens. The caller reads whether the "Call an admin" box is open only while the
/// pause menu is up, and whether the pause menu is blocked only while it is not — exactly when the old chain asked.
/// </summary>
public static class InGameCancel
{
    /// <summary>The step for this press.</summary>
    public static InGameCancelStep Choose(bool chatActive, bool pauseMenuOpen, bool callAdminOpen, bool pauseBlocked)
    {
        if (chatActive)
        {
            return InGameCancelStep.Ignore;
        }

        if (pauseMenuOpen)
        {
            return callAdminOpen ? InGameCancelStep.CloseCallAdmin : InGameCancelStep.ClosePauseMenu;
        }

        return pauseBlocked ? InGameCancelStep.Ignore : InGameCancelStep.OpenPauseMenu;
    }
}
