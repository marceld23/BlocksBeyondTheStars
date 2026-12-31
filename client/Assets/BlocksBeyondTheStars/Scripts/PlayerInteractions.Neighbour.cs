// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.Core;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4897: the docking key inside the own floating ship. No other player stands there and no flight view runs, so
    /// the key did nothing; the server names the ship beside ours, and the key docks with it or takes us over.</summary>
    public sealed partial class PlayerInteractions
    {
        /// <summary>A visit on its way: the veil is up until the server answers.</summary>
        private sealed class VisitWait
        {
            public bool Open;
            public float Seconds;
            public int RefusalsSeen;
        }

        private readonly VisitWait _visitWait = new VisitWait();

        private ShipNeighbourPrompt NeighbourPrompt
            => Game == null || Game.Visiting || Game.SpaceViewActive || Game.LoadingPlanetType != "ship_interior"
                ? ShipNeighbourPrompt.None
                : ShipNeighbourRules.Prompt(Game.ShipNeighbour, Game.Docked, Game.Dock?.Partner, Game.VisitsSupported);

        /// <summary>The docking key would take us over to the docked friend's ship, or ask for it — for the Actions list.</summary>
        public bool CanGoOverOnFoot => NeighbourPrompt is ShipNeighbourPrompt.GoOver or ShipNeighbourPrompt.Ask;

        private void UseNeighbourKey()
        {
            if (!InputMap.Down(InputAction.RequestDock))
            {
                return;
            }

            switch (NeighbourPrompt)
            {
                case ShipNeighbourPrompt.Dock:
                    Game.Network.SendDockRequest(Game.ShipNeighbour.PlayerId);
                    break;
                case ShipNeighbourPrompt.Ask: // refused for now: the server tells the friend at the helm
                    Game.Network.SendVisitShip(Game.ShipNeighbour.PlayerId);
                    break;
                case ShipNeighbourPrompt.GoOver:
                    _visitWait.Open = true;
                    _visitWait.Seconds = 0f;
                    _visitWait.RefusalsSeen = Game.VisitRefusals;
                    Game.BeginWorldTransition();
                    Game.Network.SendVisitShip(Game.ShipNeighbour.PlayerId);
                    ClientAudio.Instance?.Cue("scan_ping");
                    break;
            }
        }

        /// <summary>A refused visit lifts the veil at once, so the reason on the toast can be read.</summary>
        private void WatchVisit()
        {
            if (!_visitWait.Open)
            {
                return;
            }

            _visitWait.Seconds += Time.deltaTime;
            if (Game.VisitRefusals != _visitWait.RefusalsSeen)
            {
                _visitWait.Open = false;
                Game.CancelWorldTransition();
            }
            else if (Game.Visiting || _visitWait.Seconds > 2.5f)
            {
                _visitWait.Open = false;
            }
        }

        /// <summary>"Press K to go over to Lena's ship · U: undock" — the key as this device calls it.</summary>
        private static string GoOverHint(BlocksBeyondTheStars.Shared.Localization.Localizer loc, bool ask, bool keys, string name)
        {
            string text = loc.Get(ask ? "ui.visit.flying_ask" : "ui.visit.go_over_fmt").Replace("{key}", "{key:RequestDock}");
            return HudUi.ExpandKeyTokens(loc, text).Replace("{name}", name)
                + " · " + HudUi.ExpandKeyTokens(loc, loc.Get(keys ? "ui.dock.undock_hint" : "ui.dock.undock_hint_actions"));
        }
    }
}
