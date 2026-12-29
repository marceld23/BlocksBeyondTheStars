// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.Feel;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.Geometry;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The own lift-off and the climb into orbit (#4798).</summary>
    public sealed partial class AtmosphereFlight
    {
        /// <summary>Up to this height the engines of a lift-off shake the picture (blocks), as in the lift-off into orbit.</summary>
        private const float TrembleHeight = 60f;

        private SelfStart _start;
        private ClimbRing _climbRing;
        private LiftOffRun _liftOff;
        private int _liftOffSerial; // of the pose that began the lift-off, or did not
        private float _padHeight;

        /// <summary>"Fly yourself", in the cockpit of the parked ship: asks the server for the lift-off.</summary>
        public void AskLiftOff()
        {
            if (Game.Airborne)
            {
                return;
            }

            if (_start == null)
            {
                _start = gameObject.AddComponent<SelfStart>();
                _start.Game = Game;
            }

            _start.Ask();
        }

        /// <summary>One frame of a running lift-off; true when it moves the ship.</summary>
        private bool DriveLiftOff(in AirInput input, float dt, out AirPose pose)
        {
            pose = _pose;
            if (_liftOffSerial != Game.Air.PoseSerial)
            {
                // The server put the ship somewhere: on its pad with the engines cold, or anywhere else, and then no lift-off runs.
                _liftOffSerial = Game.Air.PoseSerial;
                _liftOff = Game.Air.Source == AirborneSources.LiftOff ? new LiftOffRun(_pose, Game.Air.Ceiling, !FxKit.CameraMotion) : null;
                _padHeight = _pose.Y;
            }

            if (_liftOff == null)
            {
                return false;
            }

            float before = _liftOff.Time, look = input.PitchDelta;
            pose = _liftOff.Step(_pose, input, dt);
            if (_liftOff.Over)
            {
                _model.Rising(_liftOff.Climb);
                _liftOff = null;
                return false;
            }

            if (dt > 0f)
            {
                LiftOffBeats(before, _liftOff.Time);
                FxCamera.Hold(EngineTremble.Level(_liftOff.Power, pose.Y - _padHeight, TrembleHeight));
            }

            _input = new AirInput(_liftOff.Power, 0f, _liftOff.Power, 0f, look); // what flames, sound and the server's ear go by
            return true;
        }

        /// <summary>The engines catch, the ship leaves the ground, the pilot gets it.</summary>
        private void LiftOffBeats(float from, float to)
        {
            bool Now(float at) => from < at && to >= at;
            if (Now(TransitionFlightPath.IgniteAt))
            {
                ClientAudio.Instance?.Cue("engine_ignite", 0.95f);
            }

            if (Now(TransitionFlightPath.LiftAt))
            {
                var under = new Vector3i(Mathf.FloorToInt(_pose.X), Mathf.FloorToInt(_padHeight) - 1, Mathf.FloorToInt(_pose.Z));
                ShipCinematicFx.DustBurst(new Vector3(_pose.X, _padHeight, _pose.Z), HullRadius + 1f, ShipCinematicFx.GroundColor(Game, under));
                FxCamera.AddTrauma(0.22f);
                PadRumble.Trauma(0.4f);
            }

            if (Now(LiftOffRun.TakeOverAt))
            {
                ClientAudio.Instance?.Cue("ship_launch", 0.9f);
                if (_start != null && _start.FromCockpit && !_firstPerson)
                {
                    _start.Blink(() => LookFrom(true));
                }
            }
        }

        /// <summary>The way into orbit at the top of the sky.</summary>
        private void TickClimb(in AirInput input, float dt)
        {
            if (_climbRing == null)
            {
                _climbRing = gameObject.AddComponent<ClimbRing>();
                _climbRing.Game = Game;
            }

            bool offered = !OnOwnPath && !Landing && Entry != null && Entry.Route != AirRoute.AirToSpace
                && Game.Air.Ceiling > 0f && _pose.Y >= Game.Air.Ceiling - AtmosphereFlightRules.ClimbBand;
            if (_climbRing.Step(offered, input, _model.ViewPitch, dt))
            {
                Entry.BeginClimb(OrbitPoint.Above(Game, _pose.X, _pose.Z, _pose.Yaw));
            }
        }
    }
}
