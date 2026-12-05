// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The wallet on the HUD (#4236). Old settings files have no such field, so JsonUtility keeps the default below: off —
    /// the HUD does not get fuller by default; the balance stands in the Tab menu's title row anyway.
    /// </summary>
    public sealed partial class ClientSettings
    {
        /// <summary>Show a small tile with the credits balance under the vitals (default off).</summary>
        public bool ShowCreditsTile = false;
    }
}
