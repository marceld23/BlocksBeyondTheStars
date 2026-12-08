// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client;

/// <summary>What the one-shot "What's new?" check does once it runs (<see cref="WhatsNewAutoOpen.Decide"/>).</summary>
public enum WhatsNewAutoStep
{
    /// <summary>The player already saw this version: nothing to do.</summary>
    None,

    /// <summary>Remember this version without showing anything (a fresh install, or no release notes to show).</summary>
    StampOnly,

    /// <summary>Remember this version and open the release notes.</summary>
    StampAndOpen,
}

/// <summary>
/// The one-shot "What's new?" after an update (#543). It runs once per launch, in the main menu, after the release notes
/// are loaded and the startup update notice is settled (none found, or dismissed — the notice has priority). A changed
/// version is remembered; the dialog opens only for a player who saw an older version before — a fresh install has no
/// "new" to catch up on — and only when there are release notes to show.
/// </summary>
public static class WhatsNewAutoOpen
{
    /// <summary>True when the check may run this frame: in the main menu, not run yet this launch, the release notes
    /// loaded, no update notice on screen, and the update notice either not found or dismissed.</summary>
    public static bool Ready(bool inMainMenu, bool alreadyDone, bool notesLoaded, bool updateNoticeShowing,
        bool updateFound, bool updateDismissed)
    {
        return inMainMenu && !alreadyDone && notesLoaded && !updateNoticeShowing && (!updateFound || updateDismissed);
    }

    /// <summary>The step for the last version the player saw (<paramref name="lastSeen"/>, empty on a fresh install), the
    /// running <paramref name="version"/> and the number of loaded release-note entries.</summary>
    public static WhatsNewAutoStep Decide(string lastSeen, string version, int noteCount)
    {
        if (lastSeen == version)
        {
            return WhatsNewAutoStep.None;
        }

        return lastSeen.Length > 0 && noteCount > 0 ? WhatsNewAutoStep.StampAndOpen : WhatsNewAutoStep.StampOnly;
    }
}
