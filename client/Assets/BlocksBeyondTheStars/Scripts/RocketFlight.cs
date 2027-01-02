// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The player's side of the rocket hang glider (#4919): feeds <see cref="RocketGlide"/> with what the world says (the worn
    /// gear, the air, the wind, the free air under the feet, what a wall left of the speed) and shows the first-person wing.
    /// Owned by <see cref="PlayerGlide"/>; the movement step asks it through <c>PlayerController.RocketFlight.cs</c>.
    /// </summary>
    internal sealed class RocketFlight
    {
        private readonly PlayerController _player;
        private readonly RocketGlide _rule = new RocketGlide();
        private readonly Func<float> _clearBelow; // made once: the rule asks it in flight
        private FirstPersonWing _view;
        private int _flownFrame = -1;

        public RocketFlight(PlayerController player)
        {
            _player = player;
            _clearBelow = ClearBelow;
        }

        /// <summary>A rocket and a wing are worn, on one back.</summary>
        public bool Worn => _player.Game != null && _player.Game.WearsThrust() && _player.Game.WearsWing();

        /// <summary>The rule moved the body in this frame.</summary>
        public bool FlownNow => _flownFrame == Time.frameCount;

        /// <summary>The rocket burns, the wing is open, or the fall is braked (now or a frame ago — whoever asks first).</summary>
        public bool InAir => _flownFrame >= Time.frameCount - 1 && _rule.Now != RocketGlide.Flight.None;

        /// <summary>The flight is the rocket's and the wing's own in this frame (<see cref="RocketGlide.Carries"/>).</summary>
        public bool Carries => FlownNow && _rule.Carries;

        /// <summary>The level speed it gave the body in this frame, zero when it did not fly.</summary>
        public Vector3 Level => FlownNow ? new Vector3(_rule.Velocity.X, 0f, _rule.Velocity.Y) : Vector3.zero;

        /// <summary>The body has a hold: the next fall starts anew.</summary>
        public void Held(bool jumpHeld) => _rule.Held(jumpHeld);

        /// <summary>The server sees no wing on this back.</summary>
        public void Refuse() => _rule.Refuse();

        /// <summary>One frame in the air. The caller gives the controls and its own speeds, and takes the speeds back from
        /// <paramref name="verticalSpeed"/> and <paramref name="move"/>. <paramref name="tied"/>: the body belongs to a train —
        /// only the rocket works there.</summary>
        public RocketGlide.Flight Fly(RocketGlide.Frame frame, bool tied, ref float verticalSpeed, ref Vector3 move)
        {
            if (_flownFrame < Time.frameCount - 1 && !_player.Gliding)
            {
                _rule.Pause(); // something else moved the body in between: nothing is left over (a held world keeps the wing open)
            }

            _flownFrame = Time.frameCount;
            var body = _player.transform;
            frame.Dt = Time.deltaTime;
            frame.Energy = _player.Game.SuitEnergy;
            frame.Air = !tied && _player.Glide.AirHere();
            frame.VerticalSpeed = verticalSpeed;
            frame.FeetY = body.position.y;
            frame.TakeoffY = _player.Glide.TakeoffY;
            frame.Facing = Flat(body.forward);
            frame.Walk = new System.Numerics.Vector2(move.x, move.z);

            frame.Actual = GlideMomentum.Unslowed(new System.Numerics.Vector2(_player.Body.velocity.x, _player.Body.velocity.z), _player.StandIn.Share);
            frame.Wind = Wind();
            var flight = _rule.Step(frame, _clearBelow);
            verticalSpeed = _rule.VerticalSpeed;
            move.x = _rule.Velocity.X;
            move.z = _rule.Velocity.Y;
            if (_rule.MissesAir && !tied)
            {
                _player.Glide.NoAirHint();
            }

            if (flight == RocketGlide.Flight.Wing && _view == null)
            {
                _view = FirstPersonWing.For(_player);
            }

            return flight;
        }

        private static System.Numerics.Vector2 Flat(Vector3 v)
        {
            v.y = 0f;
            v = v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
            return new System.Numerics.Vector2(v.x, v.z);
        }

        private System.Numerics.Vector2 Wind()
        {
            var game = _player.Game;
            if (game.WindSpeed <= 0.05f || !game.ExposedToSky)
            {
                return System.Numerics.Vector2.Zero;
            }

            return new System.Numerics.Vector2(game.WindVector.x, game.WindVector.z);
        }

        /// <summary>The free air under the feet in blocks: as much as one short ray sees, endless where it meets nothing (water
        /// and ground that is not here yet count as free; both are soft).</summary>
        private float ClearBelow()
        {
            const float above = 0.5f;
            var from = _player.transform.position + (Vector3.up * above);
            return Physics.Raycast(from, Vector3.down, out var hit, above + RocketGlide.ClearBelow + 1f, PlayerController.WorldRayMask, QueryTriggerInteraction.Ignore)
                && hit.collider != _player.Body ? hit.distance - above : float.MaxValue;
        }
    }
}
