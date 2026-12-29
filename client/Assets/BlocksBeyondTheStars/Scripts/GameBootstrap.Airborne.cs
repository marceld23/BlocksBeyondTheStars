// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Flying over a planet (#4794): the questions everybody asks about it. The state is <see cref="AirborneClientState"/>;
    /// nothing is kept here.</summary>
    public sealed partial class GameBootstrap
    {
        /// <summary>The flight over a planet as the server sent it.</summary>
        public AirborneClientState Air => _space.Air;

        /// <summary>The player flies over a planet and sees it; false while the ship is still drawn in space.</summary>
        public bool Airborne => Air.Airborne && !SpaceViewActive;

        /// <summary>Flying over a planet or driving a speeder: nobody walks, holds anything or uses a hand. A new question of this
        /// kind asks here; <see cref="InSpeeder"/> is only for what the speeder itself does.</summary>
        public bool InVehicle => Airborne || !string.IsNullOrEmpty(InSpeeder);

        /// <summary>Diving in, the own lift-off and flying over planets are possible on this server.</summary>
        public bool CanFlyOverPlanets => Air.CanFlyOver;

        /// <summary>Which heights and speeds this machine flies with.</summary>
        public FlightTier FlightTier => ClientSettings.FarViewLightDevice ? FlightTier.Browser
            : FxKit.Preset <= QualityPreset.Low ? FlightTier.DesktopLow
            : FlightTier.Desktop;

        /// <summary>The flight's subscriptions; called from <see cref="WireKnowledge"/>.</summary>
        private void WireAirFlight()
        {
            Network.JoinAccepted += m => Air.OnJoin(m);
            Network.Disconnected += () => Air.Reset();
            PageCloseGuard.Watch(this);
            Network.AtmosphereEntryStateReceived += m => Air.OnEntry(m);
            Network.WorldLoadProgressReceived += m => Air.OnProgress(m);
            Network.AirborneStateReceived += m =>
            {
                Air.OnState(m);
                World.Measure.SetFlying(m.Active, Time.timeAsDouble);
            };
            Network.FlyingShipsReceived += m => Air.OnShips(m, Time.timeAsDouble);
            Network.LandingSpotStateReceived += m => Air.OnSpot(m);
            Network.LandingGuideReceived += m => Air.OnGuide(m);
            Network.PadReservationReceived += m => Air.OnReservation(m);
        }
    }
}
