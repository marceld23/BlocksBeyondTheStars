// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The symbols of the ships on the planet map, in its legend, on the HUD compass and on the flight radar (#4667). A new
    /// player saw a rocket in the legend and a ring on the map, and on the compass the rocket was somebody else's. The rule
    /// now: <b>the rocket is your own ship, everywhere, and nothing else is a rocket</b>. The names are white-ink icons of
    /// <c>Resources/icons</c>, tinted by whoever draws them.
    /// </summary>
    public static class MapSymbols
    {
        /// <summary>Your own ship: the rocket.</summary>
        public const string OwnShipIcon = "map_ship";

        /// <summary>Your own ship's light cyan (0xRRGGBB) — the same on the map, in the legend, on the compass and the radar.</summary>
        public const int OwnShipRgb = 0x80E6FF;

        /// <summary>A trader's ship that landed here: a pair of scales, in trade gold.</summary>
        public const string TraderShipIcon = "map_trader";

        /// <summary>The robot camp of a hunter shuttle (#3097): a robot's head, in Guardian red. A symbol of its own: the danger
        /// sign in nearly the same red is a guardian giant, on the map and in the legend.</summary>
        public const string HunterCampIcon = "map_robot_camp";

        /// <summary>#4894: a settlement's mission board: a board on two posts with a note on it.</summary>
        public const string MissionBoardIcon = "map_board";

        /// <summary>You yourself: the arrowhead of the planet map.</summary>
        public const string PlayerIcon = "map_player";

        /// <summary>What the flight radar shows in its middle. The middle is the pilot: at the helm that is the ship, on a
        /// spacewalk it is you, and the ship is somewhere else (the compass leads back to it).</summary>
        public static string RadarCentreIcon(bool onSpacewalk) => onSpacewalk ? PlayerIcon : OwnShipIcon;
    }
}
