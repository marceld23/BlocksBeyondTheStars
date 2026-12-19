// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Which admin cue the screen shows (#4473).</summary>
    public enum AdminCueKind
    {
        /// <summary>Playing normally — no frame, no pill.</summary>
        None,

        /// <summary>The invisible admin mode (F8): amber frame, pill with the crossed-out eye.</summary>
        Invisible,

        /// <summary>The visible admin view of an official hosted world: a calmer cyan frame, pill without the eye.</summary>
        Visible,

        /// <summary>The fleet admin's <c>/spectate</c>: invisible too, so amber like <see cref="Invisible"/>.</summary>
        Spectator,
    }

    /// <summary>How much of the frame shows right now.</summary>
    public enum AdminFrameStyle
    {
        /// <summary>Something else owns the picture (a cutscene, the cinematic camera, VEGA's prologue).</summary>
        Hidden,

        /// <summary>The HUD is off (F10) or a menu covers the screen: a hairline that still says "you are invisible".</summary>
        Thin,

        /// <summary>Normal play.</summary>
        Full,
    }

    /// <summary>
    /// The rules behind the admin-mode cue (<c>AdminModeCue</c> in the client, #4473): which cue a state gets, how thick the
    /// frame is, and whether the pill and its counts line show. Unity-free so the EditMode-less test suite pins them.
    /// </summary>
    public static class AdminModeCueRules
    {
        /// <summary>Frame thickness in HUD reference units, normal play.</summary>
        public const float FullEdge = 5f;

        /// <summary>Frame thickness while the HUD is off or a menu covers the screen.</summary>
        public const float ThinEdge = 2f;

        /// <summary>The cue for the server's admin mode and the client's observer state. A fallen player who watches the
        /// world (<paramref name="watchingFallen"/>) spectates too, but is no observer and gets no cue (#3765).</summary>
        public static AdminCueKind Kind(byte adminMode, bool spectating, bool watchingFallen)
        {
            if (adminMode == AdminModes.Invisible)
            {
                return AdminCueKind.Invisible;
            }

            if (adminMode == AdminModes.Visible)
            {
                return AdminCueKind.Visible;
            }

            return spectating && !watchingFallen ? AdminCueKind.Spectator : AdminCueKind.None;
        }

        /// <summary>The frame for this frame of play. The player's own HUD-off key (F10) keeps a thin frame on purpose: that
        /// is exactly when an admin forgets being invisible.</summary>
        public static AdminFrameStyle Frame(AdminCueKind kind, bool sceneOwnsScreen, bool hudOff, bool menuCoversScreen)
        {
            if (kind == AdminCueKind.None || sceneOwnsScreen)
            {
                return AdminFrameStyle.Hidden;
            }

            return hudOff || menuCoversScreen ? AdminFrameStyle.Thin : AdminFrameStyle.Full;
        }

        /// <summary>The pill and its counts line follow the HUD: only with the full frame.</summary>
        public static bool ShowsPill(AdminFrameStyle frame) => frame == AdminFrameStyle.Full;

        /// <summary>Amber for every invisible state, cyan for the visible admin view.</summary>
        public static bool IsAmber(AdminCueKind kind) => kind == AdminCueKind.Invisible || kind == AdminCueKind.Spectator;

        /// <summary>The locale key of the pill's label.</summary>
        public static string LabelKey(AdminCueKind kind) => kind switch
        {
            AdminCueKind.Visible => "ui.hud.admin_visible",
            AdminCueKind.Spectator => "ui.hud.observer",
            _ => "ui.hud.admin",
        };

        /// <summary>The pill's label from a localized badge text: the old badge wrapped it in "◆ … ◆" (all fourteen
        /// languages keep that), which a pill with a plate and an icon does not need.</summary>
        public static string PillLabel(string? badgeText) => (badgeText ?? string.Empty).Trim('◆', ' ', '\u00A0');
    }
}
