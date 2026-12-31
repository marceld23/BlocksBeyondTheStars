// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Story;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The buttons of the guided path in the Journal (#4868), on the page of VEGA's story and on the training's. One switch that
    /// names how it stands and turns it over: "My path: guided" / "My path: free". On the path a second one for the parts of
    /// the current target on the HUD (#4870) — the player's way to take that card off and to get it back.
    /// </summary>
    public static class JournalPathSwitch
    {
        /// <summary>The second button's word. It changes a setting of this client and is never sent.</summary>
        public const string PartsAction = "client:pathParts";

        /// <summary>The buttons; empty where the world has no path to offer, and from a server that knows none.</summary>
        /// <param name="partsOn">The player lets the path use the pinned card.</param>
        /// <param name="hintsOn">VEGA's hints are on. Muted, the card stays away whatever its button says, so there is none.</param>
        public static List<JournalAction> Actions(GuidedPathState? path, bool partsOn, bool hintsOn)
        {
            var actions = new List<JournalAction>();
            if (path is not { Available: true })
            {
                return actions;
            }

            actions.Add(path.Guided
                ? new JournalAction("ui.journal.path_guided", StoryPackActions.PathFree)
                : new JournalAction("ui.journal.path_free", StoryPackActions.PathGuided));
            if (path.Guided && hintsOn)
            {
                actions.Add(new JournalAction(partsOn ? "ui.journal.path_parts_on" : "ui.journal.path_parts_off", PartsAction));
            }

            return actions;
        }
    }
}
