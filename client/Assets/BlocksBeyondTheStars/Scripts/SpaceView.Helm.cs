// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The helm in space, as the cockpit reads it.</summary>
    public sealed partial class SpaceView : IHelmSource
    {
        GameBootstrap IHelmSource.Game => Game;

        Camera IHelmSource.Camera => Camera;

        float IHelmSource.HelmYaw => _yaw;

        float IHelmSource.HelmPitch => _pitch;

        float IHelmSource.HelmThrottle => EngineFx.HelmThrottle;

        float IHelmSource.ShownSpeed => ShownSpeed;

        bool IHelmSource.BoostActive => _boost.Active;

        float IHelmSource.BoostCharge => _boost.Charge;

        float IHelmSource.BoostSeconds => BoostSeconds;

        Vector3 IHelmSource.SunDirection => Sky.SpaceSunDir;

        /// <summary>The view opened out of a flight over a planet (#4794) and stored the camera behind the flying ship. At its end the
        /// camera goes back into the player's head all the same.</summary>
        internal void GiveCameraBackAt(Vector3 eye, float fieldOfView)
        {
            _camPrevLocalPos = eye;
            _camPrevLocalRot = Quaternion.identity;
            _flightFov = fieldOfView;
        }
    }
}
