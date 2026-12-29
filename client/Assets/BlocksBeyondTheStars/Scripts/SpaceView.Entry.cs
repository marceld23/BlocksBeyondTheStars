// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The dive as long as it plays in the space scene (#4793): the ship flies on into the glow and the clouds, and the
    /// pilot looks about. <see cref="AtmosphereEntry"/> says when; the looks are those of the landing descent.</summary>
    public sealed partial class SpaceView
    {
        private const float EntryThrust = 0.25f;
        private const float EntryNoseAngle = 20f;    // the nose stays this near to the way down …
        private const float EntryNoseReturn = 60f;   // … and comes back at this rate (degrees per second)

        /// <summary>The glow round the hull, 0 to 1.</summary>
        internal void EntryGlow(float heat)
        {
            if (_phase == Phase.Landing)
            {
                return; // the landing descent has a glow of its own
            }

            if (!(heat > 0f)) // also right after the view closed: the next dive begins with nothing
            {
                _descentHeat = 0f;
                _descentRoar = false;
                if (_shock != null)
                {
                    _shock.enabled = false;
                }

                return;
            }

            if (_ship == null || _phase != Phase.Cruise)
            {
                return;
            }

            _descentHeat = heat;
            _descentVel = Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;
            if (!_descentRoar)
            {
                _descentRoar = true;
                ReadDescentAtmosphere(EntryBody(out var body) ? body : _ship.transform.localPosition);
                ClientAudio.Instance?.Cue(_descentAirless ? "engine_thrust" : "reentry_roar", 0.95f);
            }

            var bounds = ShipLocalBounds();
            var centre = _ship.transform.TransformPoint(bounds.center);
            float size = bounds.extents.magnitude * _ship.transform.lossyScale.x;
            var lead = _root.transform.TransformDirection(_descentVel);
            if (_descentAirless)
            {
                RetroBurn(centre, lead, size, 0.35f + (0.4f * heat));
                return;
            }

            UpdateShock(centre, lead, size);
            if (_engineLight != 0 && FxKit.Rich)
            {
                FxLights.Set(_engineLight, _descentPlasma, 3f * heat);
            }
        }

        /// <summary>What the ship dives into and its colour (sRGB): the clouds of the body as they are lit now, or the dust of its
        /// ground where there is no air.</summary>
        internal Color EntryVeil(out EntryVeilStyle style)
        {
            foreach (var body in _orbitBodies)
            {
                if (body.BodyId == Game.Air.EntryBodyId)
                {
                    bool air = body.Atmosphere.HasAir;
                    style = !air ? EntryVeilStyle.Dust : body.Atmosphere.CloudDensity < 0.1f ? EntryVeilStyle.Haze : EntryVeilStyle.Clouds;
                    return air ? _descentCloud : PlanetWeatherVisuals.Rgb(body.Map != null ? body.Map.GroundRgb : 0x9E9180) * 0.6f;
                }
            }

            style = EntryVeilStyle.Clouds;
            return _descentCloud;
        }

        /// <summary>The middle of the ship and how far its farthest corner is from there (world units). False without a ship.</summary>
        internal bool EntryShip(out Vector3 middle, out float hull)
        {
            middle = Vector3.zero;
            hull = 0f;
            if (_ship == null)
            {
                return false;
            }

            var bounds = ShipLocalBounds();
            middle = _ship.transform.TransformPoint(bounds.center);
            hull = bounds.extents.magnitude * _ship.transform.lossyScale.x;
            return true;
        }

        /// <summary>Where the nose points, in the world.</summary>
        internal Vector3 EntryNose() => _root == null ? Vector3.down
            : _root.transform.TransformDirection(Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward);

        /// <summary>Takes a body out of the picture while closed clouds stand before it, and puts it back.</summary>
        internal void EntryHideBody(string bodyId, bool hidden)
        {
            var globe = BodyGlobe(bodyId); // its clouds, its air and its rings hang on it
            if (globe != null && globe.gameObject.activeSelf == hidden)
            {
                globe.gameObject.SetActive(!hidden);
            }
        }

        /// <summary>The place on a body that the nose points at, for the dive and for the land built ahead of it.
        /// <paramref name="offset"/> is the ship seen from the body's middle, <paramref name="point"/> the way from there to the place
        /// (world directions). False when the scene has no globe of the body.</summary>
        internal bool PlaceUnderNose(NetBody body, Vector3 offset, Vector3 nose, float radius, out Vector3 point, out float x, out float z)
        {
            point = Vector3.up;
            x = z = 0f;
            var globe = BodyGlobe(body.Id);
            if (globe == null)
            {
                return false;
            }

            var at = DivePoint.UnderNose(new System.Numerics.Vector3(offset.x, offset.y, offset.z), new System.Numerics.Vector3(nose.x, nose.y, nose.z), radius);
            point = _root.transform.TransformDirection(new Vector3(at.X, at.Y, at.Z));
            PlanetWeatherVisuals.MapPoint(globe, point, out float u, out float v);
            (x, z) = DivePoint.FromGlobe(u, v, BodySize.CircumferenceOf(body));
            return true;
        }

        /// <summary>One frame of the ship on its way down (<see cref="AtmosphereEntry.OwnsFlight"/>): a little thrust toward the body,
        /// whose keep-out shell holds the ship before it. A menu takes the pilot's hands off, the ship flies on.</summary>
        private void EntryFly()
        {
            if (Game.WorldPaused)
            {
                return;
            }

            if (FlightInputAllowed)
            {
                TurnByHand();
            }

            var from = _ship.transform.localPosition;
            if (EntryBody(out var body))
            {
                TurnEntryNose((body - from).normalized);
            }

            _fireTargetId = null;
            EngineFx.ApplyHelmThrottle(EntryThrust);
            var rot = Quaternion.Euler(_pitch, _yaw, 0f);
            var to = from + FlightStep(rot, EntryThrust, 0f);
            foreach (var solid in _keepOut)
            {
                to = KeepOutOfSphere(to, solid.Pos, solid.Radius);
            }

            to = ResolveRockMove(from, ResolveStationHullMove(from, to));
            SettleFlightVelocity(from, to);
            _ship.transform.localPosition = to;
            _ship.transform.localRotation = BankedRotation(rot);
        }

        private void TurnEntryNose(Vector3 down)
        {
            var nose = Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;
            if (Vector3.Angle(nose, down) <= EntryNoseAngle)
            {
                return;
            }

            float step = EntryNoseReturn * Time.deltaTime;
            _pitch = Mathf.MoveTowards(_pitch, Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(down.y, -1f, 1f)) * Mathf.Rad2Deg, -80f, 80f), step);
            if (Mathf.Abs(down.y) < 0.98f) // straight up or down every heading is as good
            {
                _yaw = Mathf.MoveTowardsAngle(_yaw, Mathf.Atan2(down.x, down.z) * Mathf.Rad2Deg, step);
            }
        }

        private bool EntryBody(out Vector3 position)
        {
            foreach (var body in _landables)
            {
                if (StarMapIdOf(body.Id) == Game.Air.EntryBodyId)
                {
                    position = body.Pos;
                    return true;
                }
            }

            position = Vector3.zero;
            return false;
        }
    }
}
