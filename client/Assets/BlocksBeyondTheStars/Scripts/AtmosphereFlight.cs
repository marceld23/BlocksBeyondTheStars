// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The own ship over a planet (#4794): it owns the player's frame while he flies, reads the pilot, moves the ship and
    /// the camera and tells the server the pose.</summary>
    public sealed partial class AtmosphereFlight : MonoBehaviour
    {
        public GameBootstrap Game;
        public PlayerController Player;
        public Camera Camera;

        /// <summary>The ship in the scene, null while nobody flies.</summary>
        public Transform ShipTransform => null;

        public AirPose Pose => default;

        /// <summary>Blocks between the ground and the underside of the hull.</summary>
        public float HeightOverGround => 0f;

        /// <summary>Blocks per second.</summary>
        public float Speed => 0f;

        /// <summary>The height of the hull in blocks.</summary>
        public float HullHeight => 0f;

        /// <summary>The pilot looks out of the cockpit.</summary>
        public bool FirstPerson => false;

        /// <summary>One frame of the flight; true when it owned the frame, so nothing else moves the player.</summary>
        internal bool RunFrame() => false;
    }
}
