// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The city services (#4194–#4198): what the HUD needs to name the machine under the crosshair.</summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>#4197: the game the arcade machine under the crosshair holds (its catalogue key), "" when none is aimed at —
        /// published by the player rig every on-foot frame, read by the HUD's prompt ("Press E: Play Blockfall").</summary>
        public string AimedArcadeGame { get; set; } = string.Empty;
    }
}
