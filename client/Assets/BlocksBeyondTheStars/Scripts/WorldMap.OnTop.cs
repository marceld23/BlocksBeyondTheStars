// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the planet map draws last, over the landing pads (#4667). A parked ship stands on its pad and a trader's pilot
    /// beside his, so the pad's ring used to cover the rocket the legend promises. The order from below: the landed trader,
    /// the ship's station dots, your own ship, you.
    /// </summary>
    public sealed partial class WorldMap
    {
        /// <summary>Your own ship's colour — the map, the legend, the HUD compass and the flight radar share it.</summary>
        public static readonly Color OwnShipCol = new Color(
            ((MapSymbols.OwnShipRgb >> 16) & 0xFF) / 255f,
            ((MapSymbols.OwnShipRgb >> 8) & 0xFF) / 255f,
            (MapSymbols.OwnShipRgb & 0xFF) / 255f);

        /// <summary>The markers over the pads. Call it last: nothing may be drawn after it.</summary>
        private void DrawOnTop()
        {
            // A landed trader ship (#1904): live while it is parked here, at its pilot, and named like a beacon.
            if (Game.PlanetPois != null)
            {
                foreach (var p in Game.PlanetPois)
                {
                    if (p.Type == TraderShipPoi)
                    {
                        var (tglyph, tcol, ticon) = PoiLook(p.Type);
                        Marker(p.X, p.Z, 36f, tcol, tglyph, ticon);
                        MarkerLabel(p.X, p.Z, p.Name, tcol);
                    }
                }
            }

            // Ship station tiles (workshop / lab / medbay / …) as small dots.
            if (Game.Stations != null)
            {
                foreach (var s in Game.Stations)
                {
                    Marker(s.X, s.Z, 14f, new Color(0.55f, 0.8f, 1f, 0.85f), "•");
                }
            }

            DrawOwnShip();

            // Player arrow (rotated to heading; the arrowhead icon points north / +Z). WatchOpenMap keeps it up to date.
            _you = Marker(Game.PlayerPosition.x, Game.PlayerPosition.z, 44f, UiKit.Cyan, "▲", MapSymbols.PlayerIcon, pinned: 34f);
            _you.Graphic.transform.localRotation = Quaternion.Euler(0, 0, -Game.PlayerYaw);
        }

        /// <summary>The own ship stands somewhere on this world and nobody is flying it.</summary>
        private bool ShipStandsHere => Game.ShipPosition.HasValue && !Game.Airborne;

        /// <summary>Your own ship: the rocket where it stands, or a smaller one on the border of the map when it stands farther
        /// off. Its pad is pinned there too (<see cref="PadMarker"/>), and the ring alone would be the riddle of #4667 again.
        /// The pinned rocket keeps its full colour: it is still bigger than that ring and covers it. In the air the ship is where
        /// you are (#4799): the arrow stands for both.</summary>
        private void DrawOwnShip()
        {
            if (!ShipStandsHere)
            {
                return;
            }

            Marker(Game.ShipPosition.Value.x, Game.ShipPosition.Value.z, 36f, OwnShipCol, "▣", MapSymbols.OwnShipIcon, pinned: 28f);
        }
    }
}
