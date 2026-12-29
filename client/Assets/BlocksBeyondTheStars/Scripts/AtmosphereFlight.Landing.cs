// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Landing (#4795): the ship flies to a good spot or a pad by itself, until the pilot steers. <see cref="LandingRun"/> talks to the
    /// server and <see cref="LandingApproach"/> flies; this part brings the two together, tells the player what happens and hands the
    /// ship to the landing film. Whatever the server answers, and also if it does not answer at all, the pilot gets the ship back.
    /// </summary>
    public sealed partial class AtmosphereFlight
    {
        private readonly LandingApproach _approach = new LandingApproach();
        private LandingRun _landing;
        private NetworkClient _landingBy; // the connection the landing was asked for on
        private int _landingEpoch;

        /// <summary>A landing runs.</summary>
        public bool Landing => _landing is { Active: true };

        /// <summary>The camera is still the flight's, also for the moment after its last word.</summary>
        internal bool HoldsCamera => _active;

        /// <summary>Esc or B would break the landing off now.</summary>
        internal bool CanCancelLanding => _active && Game.Airborne && !Game.WorldPaused && _landing is { CanCancel: true };

        /// <summary>The place on open ground the ship flies to by itself, null without one: the middle of its underside at rest.</summary>
        internal Vector3? LandingPlace
            => _landing is { Pad: null, Phase: LandingPhase.Flying or LandingPhase.Asked } run
                ? new Vector3(run.Rest.X, run.Rest.Y, run.Rest.Z) : (Vector3?)null;

        /// <summary>Half the width and half the length of the ship (blocks).</summary>
        internal Vector2 HullHalf => new Vector2(HalfWidth, HalfLength);

        /// <summary>The pilot breaks the landing off and flies on.</summary>
        internal void CancelLanding()
        {
            _landing?.Cancel();
            FlyOn(LandingText("ui.air.landing_off"));
        }

        /// <summary>One frame of a running landing; true when it moves the ship. While a place is only looked for the pilot flies.</summary>
        private bool DriveLanding(in AirInput input, in AirGround ground, float dt, out AirPose pose)
        {
            pose = _pose;
            var guide = Game.Air.TakeGuide(); // taken in every frame: an old answer must not meet a new wish
            var reservation = Game.Air.TakeReservation();
            if (!Landing)
            {
                return false;
            }

            if (_landingEpoch != Game.WorldEpoch || !ReferenceEquals(_landingBy, Game.Network))
            {
                ForgetLanding();
                return false;
            }

            if (Entry != null && Entry.HoldsPilot)
            {
                CancelLanding(); // on the way into orbit
                return false;
            }

            if (guide != null)
            {
                Follow(_landing.OnGuide(guide));
            }

            if (reservation != null)
            {
                Follow(_landing.OnReservation(reservation));
            }

            _landing.HearPause(Game.WorldPaused);
            Follow(_landing.Tick(dt, _approach.Step == ApproachStep.Travel));
            if (_landing.Phase is LandingPhase.None or LandingPhase.Asking)
            {
                return false;
            }

            if (_landing.CanCancel && _approach.SteeredAway(input, dt))
            {
                CancelLanding();
                return false;
            }

            FlyThere(dt);
            pose = _approach.Pose;
            return true;
        }

        /// <summary>On to the place. Once the ship hangs over it the film is announced and the server asked, in this order: its answer
        /// may be here in the next frame.</summary>
        private void FlyThere(float dt)
        {
            _approach.Advance(_heights, Limits(), Game.Air.ShipFactor, !FxKit.CameraMotion, HalfWidth, HalfLength, Game.Air.Ceiling,
                Game.FarSightNow, dt, LookSeconds);
            if (_approach.Ground.Corridor != null)
            {
                _ground = _approach.Ground;
            }

            if (_approach.Step == ApproachStep.Hang && _landing.Phase == LandingPhase.Flying && !Game.WorldPaused)
            {
                Game.Network.SendFlightPose(_approach.Pose);
                Game.Views.Transitions?.ClaimAirTouchdown(_approach.Drop);
                _landing.AskTouchDown();
            }
        }

        /// <summary>What an answer means: a place to fly to, or that the pilot flies on.</summary>
        private void Follow(LandingNews news)
        {
            if (news.Kind == LandingNewsKind.None)
            {
                return;
            }

            string text = news.ServerText.Length > 0 ? Game.ServerTokenText(news.ServerText)
                : news.TextKey.Length > 0 ? LandingText(news.TextKey) : string.Empty;
            if (news.Kind == LandingNewsKind.Over)
            {
                FlyOn(text);
                return;
            }

            BeginApproach();
            Tell(text);
        }

        /// <summary>From where the ship is to the place it was given, also when it hung over another one already.</summary>
        private void BeginApproach()
        {
            EndFilmRoute();
            var rest = _landing.Rest;
            _approach.Begin(_pose, rest, HullHeight, Game.Circumference);
            Game.World?.Measure.SetTarget(rest.X, rest.Z, Time.timeAsDouble); // the chunks there stay from now on
        }

        /// <summary>The landing is over, the flight is not.</summary>
        private void FlyOn(string text)
        {
            EndFilmRoute();
            _approach.End();
            Game.World?.Measure.SetTarget(null, null, Time.timeAsDouble);
            Tell(text);
        }

        /// <summary>The film that was announced does not come: else the parked legs would wait for it.</summary>
        private void EndFilmRoute()
        {
            if (Entry is { Route: AirRoute.AirToGround } entry)
            {
                entry.TurnBack();
            }
        }

        /// <summary>The flight begins or ends, or the world is another one. A film that was announced goes on.</summary>
        private void ForgetLanding()
        {
            _landing?.Drop();
            _approach.End();
            _picked = null;
            Game.World?.Measure.SetTarget(null, null, Time.timeAsDouble);
        }

        /// <summary>The server set the ship somewhere else in the middle of a landing: the way goes on from there.</summary>
        private void ApproachFromHere()
        {
            if (_landing is { Phase: LandingPhase.Flying or LandingPhase.Asked })
            {
                _landing.FlyAgain();
                BeginApproach();
            }
        }

        /// <summary>Asks for a pad, or for open ground near a column of the canonical map. A running landing gives way.</summary>
        private void Ask(LandingPadRef? pad, float x, float z)
        {
            if (Game.Network == null)
            {
                return;
            }

            if (_landing == null || !ReferenceEquals(_landingBy, Game.Network))
            {
                _landingBy = Game.Network;
                _landing = new LandingRun(_landingBy);
            }

            if (pad is { } chosen ? _landing.AskPad(chosen) : _landing.AskSpot(x, z))
            {
                _landingEpoch = Game.WorldEpoch;
                _approach.End();
            }
        }

        private void Tell(string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                Game.ShowMessage(text);
            }
        }

        private string LandingText(string key) => Game.Localizer != null ? Game.Localizer.Get(key) : string.Empty;
    }
}
