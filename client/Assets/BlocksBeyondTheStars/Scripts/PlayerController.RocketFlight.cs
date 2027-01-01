// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The movement step's side of the rocket hang glider (#4919): one call in the air (<see cref="FlyRocketGlider"/>), one for a
    /// body that falls behind a panel (<see cref="FallBehindPanel"/>), and the switch between rocket and wing
    /// (<see cref="SwitchFlight"/>). The rule is <see cref="RocketGlide"/>, its eyes are <see cref="RocketFlight"/>.
    /// </summary>
    public sealed partial class PlayerController
    {
        internal PlayerGlide Glide => _glide;

        /// <summary>The worn back piece has a rocket and a wing.</summary>
        internal bool FliesRocketGlider => _glide.Rocket.Worn;

        /// <summary>It carries or brakes the body right now: the controls line names its keys.</summary>
        internal bool RocketGliderInAir => _glide.Rocket.InAir;

        /// <summary>It carried the body in this fall: the grav boots do not bounce at the end of it (#4918).</summary>
        private bool RocketGliderCarries => _glide.Rocket.Carries;

        /// <summary>
        /// The airborne step, after this frame's gravity. False when no rocket hang glider is worn (the jetpack and the glider
        /// have their own steps) or the body flies freely; else <paramref name="jetpacking"/> and <paramref name="gliding"/> say
        /// what burns or carries, and the speeds are set. The grav boots' jump comes first: the rocket waits until the rise is down
        /// to its own (#4918).
        /// </summary>
        private bool FlyRocketGlider(float h, float v, bool panel, ref Vector3 move, ref bool jetpacking, ref bool gliding)
        {
            if (_flying || !FliesRocketGlider)
            {
                return false;
            }

            var frame = new RocketGlide.Frame
            {
                Jump = !panel && InputMap.JumpHeld(),
                Crouch = !panel && InputMap.DescendHeld(),
                Side = h,
                Forward = v,
                Thrown = !_grav.JetpackMayFire(_verticalVelocity, JetpackMaxRise),
                Gravity = _effGravity,
                RocketAccel = _effJetpackAccel,
                MaxRise = JetpackMaxRise,
                SafeFallSpeed = _effSafeFallSpeed,
            };
            var flight = _glide.Rocket.Fly(frame, tied: _train.Frame != null, ref _verticalVelocity, ref move);
            jetpacking = flight == RocketGlide.Flight.Rocket;
            gliding = flight == RocketGlide.Flight.Wing;
            if (jetpacking && Game.WindSpeed > 0.05f && Game.ExposedToSky)
            {
                var gust = Game.WindVector * (WindDriftPerSecond * Time.deltaTime); // #900: the jetpack's own drift
                move.x += gust.x;
                move.z += gust.z;
            }

            return true;
        }

        /// <summary>A falling body behind a panel, after this frame's gravity: the rocket hang glider flies on with nothing held
        /// — the wing opens by itself and the body sinks straight down. A glider that was open stays open (#2296).</summary>
        private void FallBehindPanel()
        {
            bool jetpacking = false, gliding = false;
            var move = Vector3.zero;
            if (FlyRocketGlider(0f, 0f, panel: true, ref move, ref jetpacking, ref gliding))
            {
                SwitchFlight(jetpacking, gliding);
                return;
            }

            bool carried = Gliding && Game != null && Game.WearsWing();
            if (carried)
            {
                _verticalVelocity = PlayerGlide.Sink(_verticalVelocity, _effGravity, Time.deltaTime);
            }

            UpdateGlide(carried); // the glider was taken off in the Suit tab mid-glide: the wing is gone
        }

        /// <summary>#4919: what a panel's frame moves the body by: the fall, and the rest of a glide's speed running out.</summary>
        private Vector3 MoveBehindPanel()
        {
            if (FliesRocketGlider && !_climbPose)
            {
                UpdateClimbPose(onLadder: false); // the figure stands up again as the glide runs out, also behind the panel
            }

            return _glide.Rocket.Level + new Vector3(0f, _verticalVelocity, 0f);
        }

        /// <summary>Rocket and wing for this frame. What ends goes off before what starts goes on, so the server and the other
        /// players never see both at once.</summary>
        private void SwitchFlight(bool jetpacking, bool gliding)
        {
            if (jetpacking)
            {
                UpdateGlide(gliding);
                UpdateJetpack(true);
                return;
            }

            UpdateJetpack(false);
            UpdateGlide(gliding);
        }

        /// <summary>Where the two thrust flames burn: at the rocket pods while the own figure is seen, else at the feet.</summary>
        private void PlaceJetFlames()
        {
            bool pods = ThirdPerson && Avatar != null && FliesRocketGlider;
            PlaceJetFlame(_jetFlameL, -1f, pods);
            PlaceJetFlame(_jetFlameR, 1f, pods);
        }

        private void PlaceJetFlame(ParticleSystem flame, float side, bool pods)
        {
            if (flame == null)
            {
                return;
            }

            if (pods)
            {
                flame.transform.position = Avatar.transform.TransformPoint(PlayerAvatar.PodNozzle(side));
            }
            else
            {
                flame.transform.localPosition = new Vector3(side * 0.2f, -0.1f, 0f);
            }
        }
    }
}
