// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How far the player sees from the air (#4792).</summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The approach, the dive, the climb or the flight itself: the land must reach far.</summary>
        public bool FarLandAsked => Views.FarLand is { AskedFor: true };

        /// <summary>The far view in effect: the setting (<see cref="FarViewBlocks"/>), but never less than
        /// <see cref="AirSight.LeastFarView"/> while <see cref="FarLandAsked"/>.</summary>
        public int FarViewBlocksNow => AirSight.FarView(FarViewBlocks, FarLandAsked);

        /// <summary>How far the finished land reaches (blocks). On foot it is the far view's whole range.</summary>
        public int FarSightNow => Views.FarSight is { } s ? s.Range : FarView != null ? FarView.ActiveRange : 0;

        /// <summary>Where the last land ends that is drawn (blocks): the finished land, or the planet's map under it.</summary>
        public int FarLandEndNow => Views.FarSight is { } s ? s.LandEnd : FarView != null ? FarView.ActiveRange : 0;

        /// <summary>How far the haze lets the player see (blocks), 0 without far land. On foot it is the far view's whole range.</summary>
        public int HazeSightNow => Views.FarSight is { } s ? s.HazeSight : FarView != null ? FarView.ActiveRange : 0;
    }
}
