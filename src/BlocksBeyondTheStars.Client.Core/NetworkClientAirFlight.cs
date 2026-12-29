// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Flying over planets (#4790): the capability word, the server's answers and the pilot's wishes.</summary>
    public sealed partial class NetworkClient
    {
        // Grows for the whole connection: the poses travel unreliably, and the server drops one that a newer one overtook.
        private int _flightPoseSequence;

        /// <summary>Whether this client announces <c>atmosflight1</c>: set by the Unity client before the join. The server sends
        /// a client without the word nothing of the flight, and it sees starts and landings as ever.</summary>
        public bool FliesOverPlanets
        {
            get => HasFeature(ClientFeatures.AtmosphereFlight1);
            set => SetFeature(ClientFeatures.AtmosphereFlight1, value);
        }

        /// <summary>How the dive stands.</summary>
        public event Action<AtmosphereEntryState>? AtmosphereEntryStateReceived;

        /// <summary>The flight begins, is corrected or is over.</summary>
        public event Action<AirborneState>? AirborneStateReceived;

        /// <summary>The ships over this planet, the own one included.</summary>
        public event Action<FlyingShips>? FlyingShipsReceived;

        /// <summary>The place under the landing ring changed.</summary>
        public event Action<LandingSpotState>? LandingSpotStateReceived;

        /// <summary>Where the server leads a ship that wants to land.</summary>
        public event Action<LandingGuide>? LandingGuideReceived;

        /// <summary>A landing pad is reserved, refused or lost.</summary>
        public event Action<PadReservation>? PadReservationReceived;

        /// <summary>What the player has seen of a body from the air.</summary>
        public event Action<SeenFromAirData>? SeenFromAirDataReceived;

        /// <summary>The land of a body the player flies at, with its pads and places.</summary>
        public event Action<BodyLandInfo>? BodyLandInfoReceived;

        /// <summary>How far the server is with loading a world.</summary>
        public event Action<WorldLoadProgress>? WorldLoadProgressReceived;

        /// <summary>Dive into a body ("" = the home body of the flight) at a world column, heading in degrees with 0 = +Z.</summary>
        public void SendEnterAtmosphere(string bodyId, int x, int z, float heading)
            => Send(new EnterAtmosphereIntent { BodyId = bodyId ?? string.Empty, X = x, Z = z, Heading = heading });

        public void SendCancelEntry() => Send(new CancelEntryIntent());

        /// <summary>The own clouds are closed: the server may move the player into the world.</summary>
        public void SendEntryCoverClosed() => Send(new EntryCoverClosedIntent());

        public void SendLiftOff() => Send(new LiftOffIntent());

        /// <summary>The pose of the own ship; X and Z must be canonical.</summary>
        public void SendFlightPose(in AirPose pose)
            => Send(new FlightPoseIntent
            {
                X = pose.X,
                Y = pose.Y,
                Z = pose.Z,
                Yaw = pose.Yaw,
                Pitch = pose.Pitch,
                Roll = pose.Bank,
                Speed = pose.Speed,
                WorldId = CurrentWorldId,
                Sequence = ++_flightPoseSequence,
            }, DeliveryMode.Unreliable);

        /// <summary>Land on open ground near this column; <paramref name="touchDown"/> once the ship hangs over the place the
        /// server gave.</summary>
        public void SendLandHere(float x, float z, bool touchDown) => Send(new LandHereIntent { X = x, Z = z, TouchDown = touchDown });

        /// <summary>One step (<see cref="PadApproachKinds"/>) of landing on one of the world's own pads.</summary>
        public void SendPadApproach(byte kind, int padIndex) => Send(new PadApproachIntent { Kind = kind, PadIndex = padIndex });

        /// <summary>One step (<see cref="PadApproachKinds"/>) of landing on the pad of a base, named by its cell.</summary>
        public void SendBasePadApproach(byte kind, int cellX, int cellY, int cellZ)
            => Send(new PadApproachIntent { Kind = kind, HasPadCell = true, PadCellX = cellX, PadCellY = cellY, PadCellZ = cellZ });

        /// <summary>Gives up every landing: held spot, reservation and search.</summary>
        public void SendCancelLanding() => Send(new PadApproachIntent { Kind = PadApproachKinds.Cancel });

        /// <summary>Out into orbit at this place of the space scene; null leaves the place to the server.</summary>
        public void SendClimbToOrbit(OrbitPose? pose)
        {
            var orbit = pose.GetValueOrDefault();
            Send(new ClimbToOrbitIntent
            {
                HasOrbitPose = pose.HasValue,
                OrbitX = orbit.X,
                OrbitY = orbit.Y,
                OrbitZ = orbit.Z,
                OrbitYaw = orbit.Yaw,
            });
        }

        /// <summary>The ship flies at a body ("" = turned away) and would arrive at this column.</summary>
        public void SendAtmosphereApproach(string bodyId, int x, int z)
            => Send(new AtmosphereApproachIntent { BodyId = bodyId ?? string.Empty, X = x, Z = z });

        private static void AddAirFlightHandlers(Dictionary<Type, Action<NetworkClient, object>> map)
        {
            On<AtmosphereEntryState>(map, (c, m) => c.AtmosphereEntryStateReceived?.Invoke(m));
            On<AirborneState>(map, (c, m) => c.AirborneStateReceived?.Invoke(m));
            On<FlyingShips>(map, (c, m) => c.FlyingShipsReceived?.Invoke(m));
            On<LandingSpotState>(map, (c, m) => c.LandingSpotStateReceived?.Invoke(m));
            On<LandingGuide>(map, (c, m) => c.LandingGuideReceived?.Invoke(m));
            On<PadReservation>(map, (c, m) => c.PadReservationReceived?.Invoke(m));
            On<SeenFromAirData>(map, (c, m) => c.SeenFromAirDataReceived?.Invoke(m));
            On<BodyLandInfo>(map, (c, m) => c.BodyLandInfoReceived?.Invoke(m));
            On<WorldLoadProgress>(map, (c, m) => c.WorldLoadProgressReceived?.Invoke(m));
        }
    }
}
