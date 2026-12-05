// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The prompt lines of the city buildings (#4209, #4215): the mayor says what E does there — "Tell the mayor what you
    /// think (E)" — because E opens the feedback form instead of a dialogue; the tuning console's line is in
    /// <see cref="InteractPrompt"/> ("Press E: Have a module fitted").</summary>
    public sealed partial class HudUi
    {
        /// <summary>#4209: whether E at <paramref name="npc"/> opens the feedback form — a mayor, while the form can open (the
        /// player rig asks the same rule, <see cref="MayorTalk"/>).</summary>
        private bool MayorOpensFeedback(NetNpc npc)
        {
            var feedback = Game.Views.Feedback;
            return npc != null && MayorTalk.OpensFeedback(npc.NameKey, feedback != null && feedback.CanLaunchInWorld);
        }

        /// <summary>#4209: "Tell the mayor what you think (E)" — the talk prompt's form, with the device's glyph.</summary>
        private string MayorPrompt(Localizer loc)
        {
            string glyph = PromptGlyph(loc, InputAction.Interact);
            return LineText.CollapseGlyphParentheses(string.Format(loc.Get("ui.mayor.interact"), glyph), glyph);
        }
    }
}
