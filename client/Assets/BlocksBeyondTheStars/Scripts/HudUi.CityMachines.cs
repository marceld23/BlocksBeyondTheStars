// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The prompt line at a city machine (#4194–#4198): "Press E: Trade", "Press E: Play Blockfall", "Press E: Open
    /// your locker".</summary>
    public sealed partial class HudUi
    {
        /// <summary>What E does at the aimed city machine <paramref name="kind"/> — the part after "Press E:".</summary>
        private string CityMachineUse(Localizer loc, InteractKind kind)
        {
            switch (kind)
            {
                case InteractKind.TradeMachine:
                    return loc.Get("ui.station.market");
                case InteractKind.ArcadeMachine:
                    var entry = MinigameCatalog.Load()?.Find(Game.AimedArcadeGame);
                    string title = entry != null && !string.IsNullOrEmpty(entry.titleKey) ? loc.Get(entry.titleKey) : Game.AimedArcadeGame;
                    return string.Format(loc.Get("ui.arcade.machine_prompt"), title);
                case InteractKind.ParcelStation:
                    return loc.Get("ui.parcel.prompt");
                default:
                    return string.Empty;
            }
        }
    }
}
