// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Pushing on against a planet fills a ring, and the ship dives in (#4793). The ring is there as soon as the ship pushes, so nobody
    /// has to know about it; the push that brought the ship here fills it a second later than a new one. This class decides when a dive is offered, where it arrives,
    /// asks the server for it, shows the server's "no" and turns back when the pilot pulls. The dive itself — glow, clouds, the
    /// wait for the ground — is <see cref="AtmosphereEntry"/>'s.
    /// </summary>
    public sealed class DiveRing : MonoBehaviour
    {
        public GameBootstrap Game;

        private const float MaxNoseAngle = 40f;   // degrees between the nose and the planet's middle
        private const float ShellSlack = 0.5f;    // the push-out leaves the ship on the shell itself
        private const float BackSeconds = 0.3f;   // how long the pilot pulls to turn back
        private const float SilenceSeconds = 5f;  // the dive is over here and the server said nothing about it

        private readonly PressRing _ring = new PressRing();
        private RingWidget _widget;
        private SpaceView _view;
        private int _notedFrame = -1;
        private bool _pushes;       // against the body, the right way
        private string _knownId;    // the body the last "can it be dived into" was asked for
        private bool _knownDivable;
        private bool _asked;        // a dive was sent and its end is not known yet
        private bool _turningBack;
        private float _back;
        private float _silence;

        /// <summary>One flight step in space: where the ship wanted to be before a body pushed it back out, and the thrust ahead.
        /// Not called while something else holds the ship, and then the ring is gone.</summary>
        public void Note(SpaceView view, Vector3 wanted, float forward)
        {
            _view = view;
            _notedFrame = Time.frameCount;
            Vector3 ship = view._ship.transform.localPosition;
            bool offered = Offered(view, ship, out var body) && !view.OnAutopilot;
            Vector3 nose = Nose(view);
            bool counts = offered && forward > 0.5f
                          && (wanted - body.Pos).magnitude <= body.Radius + SystemBodyLayout.KeepOutMargin + ShellSlack
                          && DivePoint.NoseAngle(Numeric(ship - body.Pos), Numeric(nose)) <= MaxNoseAngle;
            _pushes = counts;
            if (_ring.Step(offered, forward > 0.25f, Time.deltaTime, counts))
            {
                Dive(view, body, ship - body.Pos, nose);
            }
        }

        /// <summary>The way down without the push, for the pad list of a body (#4797): null where the ring would not offer it either —
        /// the ship is too far away, the server is older, or the tutorial teaches landing on a pad.</summary>
        public Action WayDown(SpaceView view, string bodyId)
        {
            return OffersBody(view, bodyId, out _) ? () => FlyDown(view, bodyId) : null;
        }

        private void FlyDown(SpaceView view, string bodyId)
        {
            view.SetAutopilot(false);
            _view = view;
            if (!OffersBody(view, bodyId, out var body) || !Dive(view, body, view._ship.transform.localPosition - body.Pos, Nose(view)))
            {
                Game.ShowMessage(view.Loc("ui.air.no_answer", "That did not work. Just try again."));
            }
        }

        private bool OffersBody(SpaceView view, string bodyId, out (string Id, string Name, Vector3 Pos, float Radius) body)
        {
            body = default;
            return view._ship != null && Offered(view, view._ship.transform.localPosition, out body) && view.StarMapIdOf(body.Id) == bodyId;
        }

        private bool Offered(SpaceView view, Vector3 ship, out (string Id, string Name, Vector3 Pos, float Radius) body)
            => NearestInReach(view, ship, out body) && !_asked && Divable(view.StarMapIdOf(body.Id)) && !LessonIsLanding();

        private static Vector3 Nose(SpaceView view) => Quaternion.Euler(view._pitch, view._yaw, 0f) * Vector3.forward;

        /// <summary>One dives into air; down to a body without any the ship just flies.</summary>
        private string RingText()
            => AirRumble.ThicknessOf(Game, _knownId) > 0f
                ? _view.Loc("ui.air.dive_ring", "Keep going: dive in")
                : _view.Loc("ui.air.down_ring", "Keep going: fly down to the surface");

        private void Update()
        {
            if (Game == null || !_asked)
            {
                return;
            }

            WatchAnswer();
            WatchPull();
        }

        private void LateUpdate()
        {
            if (_notedFrame != Time.frameCount)
            {
                _ring.Reset(); // a menu, the pad list, a chat line: the push starts over
                _pushes = false;
            }

            if ((_pushes || _ring.Fill > 0f) && !_asked && _view != null && _view._ui != null)
            {
                if (_widget == null)
                {
                    _widget = RingWidget.Create(_view._ui.transform);
                }

                _widget.Show(_ring.Fill, RingText());
            }
            else if (_widget != null)
            {
                _widget.Hide();
            }
        }

        /// <summary>The body the "land here" prompt names too: the nearest one in reach.</summary>
        private static bool NearestInReach(SpaceView view, Vector3 ship, out (string Id, string Name, Vector3 Pos, float Radius) nearest)
        {
            nearest = default;
            float bestSq = float.MaxValue;
            foreach (var body in view.Landables)
            {
                float reach = body.Radius + SystemBodyLayout.KeepOutMargin + SystemBodyLayout.LandBand;
                float sq = (body.Pos - ship).sqrMagnitude;
                if (sq <= reach * reach && sq < bestSq)
                {
                    nearest = body;
                    bestSq = sq;
                }
            }

            return bestSq < float.MaxValue;
        }

        private bool Divable(string bodyId)
        {
            if (!Game.CanFlyOverPlanets || !(Game.Views.Entry is { Active: false }))
            {
                return false;
            }

            if (_knownId != bodyId && LandingPadChooser.FindStarMapBody(Game, bodyId, out _) is { } body)
            {
                _knownId = bodyId;
                _knownDivable = AtmosphereFlightRules.CanDiveInto(bodyId, body.Kind, Game.Content?.GetPlanet(body.PlanetType ?? string.Empty));
            }

            return _knownDivable && _knownId == bodyId;
        }

        /// <summary>The tutorial teaches landing on a pad right now: E alone leads down then, so nobody misses the lesson.</summary>
        private bool LessonIsLanding()
        {
            if (Game.Objectives is not { } objectives)
            {
                return false;
            }

            foreach (var step in objectives.Items)
            {
                if (step.StepId is "b6.7" or "b6.7a")
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>False when the body's globe is not there yet: then nothing was asked.</summary>
        private bool Dive(SpaceView view, (string Id, string Name, Vector3 Pos, float Radius) target, Vector3 offset, Vector3 nose)
        {
            string id = view.StarMapIdOf(target.Id);
            if (LandingPadChooser.FindStarMapBody(Game, id, out _) is not { } body
                || !view.PlaceUnderNose(body, offset, nose, target.Radius, out Vector3 point, out float mapX, out float mapZ))
            {
                return false;
            }

            var scene = view._root.transform;
            var globe = view.BodyGlobe(id);
            if (!PlanetWeatherVisuals.TryMapHeading(globe, point, scene.TransformDirection(nose), out float heading))
            {
                // Straight down: the way the top of the picture points.
                Vector3 up = Quaternion.Euler(view._pitch, view._yaw, 0f) * Vector3.up;
                PlanetWeatherVisuals.TryMapHeading(globe, point, scene.TransformDirection(up), out heading);
            }

            int x = Mathf.FloorToInt(mapX), z = Mathf.FloorToInt(mapZ);
            _asked = true;
            _turningBack = false;
            _back = _silence = 0f;
            Game.World.Measure.SetFlying(true, Time.timeAsDouble);
            Game.Air.BeginEntry(id);
            Game.Network?.SendEnterAtmosphere(id, x, z, heading);
            Game.Views.Entry.BeginDive(new DiveStart(id, target.Name, x, z, heading, view._viewMode == 1));
            return true;
        }

        /// <summary>In the air, refused, called off — or nobody answers any more after the dive ended on this side.</summary>
        private void WatchAnswer()
        {
            if (Game.Air.Airborne)
            {
                _asked = false;
                return;
            }

            _silence = Game.Views.Entry is { Active: true } ? 0f : _silence + Time.deltaTime;
            bool no = Game.Air.EntryPhase is EntryPhases.Cancelled or EntryPhases.Refused;
            if (!no && _silence < SilenceSeconds)
            {
                return;
            }

            _asked = false;
            Game.Views.Entry?.TurnBack();
            Game.World.Measure.SetFlying(false, Time.timeAsDouble);
            if (no && !string.IsNullOrEmpty(Game.Air.EntryReason))
            {
                Game.ShowMessage(Game.ServerTokenText(Game.Air.EntryReason));
            }
        }

        /// <summary>Pulling back for a moment calls the dive off. The server has the last word: when it has moved the player
        /// already, the flight goes on over the planet.</summary>
        private void WatchPull()
        {
            if (!_asked || _turningBack || !(Game.Views.Entry is { CanTurnBack: true }))
            {
                return;
            }

            bool pulls = _view != null && _view.FlightInputAllowed && InputMap.MoveYRaw() < -0.5f;
            _back = pulls ? _back + Time.deltaTime : 0f;
            if (_back >= BackSeconds)
            {
                _turningBack = true;
                Game.Network?.SendCancelEntry();
                Game.Views.Entry.TurnBack();
            }
        }

        private static System.Numerics.Vector3 Numeric(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, v.z);
    }
}
