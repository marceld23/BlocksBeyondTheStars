// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where a dive goes and how the ship flies into it.</summary>
    public readonly struct DiveStart
    {
        public DiveStart(string bodyId, string bodyName, float x, float z, float yaw, bool firstPerson)
        {
            BodyId = bodyId;
            BodyName = bodyName;
            X = x;
            Z = z;
            Yaw = yaw;
            FirstPerson = firstPerson;
        }

        public string BodyId { get; }
        public string BodyName { get; }

        /// <summary>The world column the ship dives at.</summary>
        public float X { get; }

        public float Z { get; }

        /// <summary>Degrees, 0 = +Z.</summary>
        public float Yaw { get; }

        public bool FirstPerson { get; }
    }

    /// <summary>
    /// The ways between space, air and ground without a black screen (#4793): the glow and the clouds of a dive, the clouds of a
    /// climb, the pilot's own lift-off, and the handover to the landing film.
    /// </summary>
    public sealed class AtmosphereEntry : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>The flight view, read in <see cref="Start"/>: the rig adds it after this component.</summary>
        public SpaceView Space;

        public AirRoute Route => AirRoute.None;

        public AirStage Stage => AirStage.None;

        /// <summary>One of the ways is running.</summary>
        public bool Active => Route != AirRoute.None;

        /// <summary>A dive that still plays in the space scene: it flies the ship there.</summary>
        public bool OwnsFlight => false;

        /// <summary>The ship glides straight on without the pilot.</summary>
        public bool HoldsPilot => false;

        /// <summary>A dive that can still be broken off.</summary>
        public bool CanTurnBack => false;

        /// <summary>This change of world needs no loading screen and no landing film. Only the server's word counts: it may move the
        /// player before the clouds are closed, or while the client is turning back.</summary>
        public bool OwnsWorldChange => Game.Air.EntryPhase == EntryPhases.Switching || Game.Air.Airborne;

        /// <summary>The space view ends without a descent.</summary>
        public bool OwnsSpaceExit => OwnsWorldChange;

        /// <summary>A climb whose clouds are not closed yet: the space view waits.</summary>
        public bool HoldsSpaceView => false;

        /// <summary>How far the finished land reaches (blocks).</summary>
        public float FinishedRadius => Game.FarSightNow;

        /// <summary>The fastest a ship may fly without overtaking the finished land.</summary>
        public float SpeedCap(float top) => top;

        /// <summary>The dive was asked for: glow, then clouds.</summary>
        public void BeginDive(DiveStart start)
        {
        }

        /// <summary>Up into orbit: closes the clouds, then asks the server. Null leaves the place in orbit to the server.</summary>
        public void BeginClimb(OrbitPose? pose)
        {
        }

        /// <summary>The pilot's own lift-off was asked for.</summary>
        public void BeginLiftOff()
        {
        }

        /// <summary>The ship hangs <paramref name="drop"/> blocks over its place: the landing film takes over from there.</summary>
        public void BeginGround(float drop)
        {
        }

        /// <summary>Broken off or refused. Without a running way it does nothing.</summary>
        public void TurnBack()
        {
        }

        private void Start() => Space = GetComponent<SpaceView>();
    }
}
