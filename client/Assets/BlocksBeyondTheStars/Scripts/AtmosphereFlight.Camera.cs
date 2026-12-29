// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.Feel;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the pilot sees (#4794): the own ship with its engines, and the camera behind it or in its cockpit.</summary>
    public sealed partial class AtmosphereFlight
    {
        /// <summary>The camera never stands further from the middle of the ship than this (blocks): the first picture of the landing
        /// film begins there.</summary>
        private const float FarthestCamera = 36f;

        /// <summary>How far the camera may trail behind its place (blocks).</summary>
        private const float CameraLag = 3f;

        /// <summary>The camera keeps this far above the ground under the ship.</summary>
        private const float CameraOverGround = 1.5f;

        /// <summary>The field of view grows by this at full speed (degrees), and this fast (degrees per second).</summary>
        private const float SpeedFov = 6f, FovPerSecond = 20f;

        /// <summary>From this speed on lines of wind pass the ship (blocks per second).</summary>
        private const float WindFrom = 25f;

        /// <summary>The place of the eyes in a closed cockpit, from the middle of the ship: as in space.</summary>
        private static readonly Vector3 CockpitEye = new Vector3(0f, 0.7f, 1.9f);

        private bool _firstPerson;
        private bool _cameraKnown; // false: the next picture is a cut, not a glide
        private Vector3 _cameraAt;
        private float _fov;

        /// <summary>From the cockpit or from behind. The space view keeps the choice: a climb into orbit goes on with it.</summary>
        private void LookFrom(bool cockpit)
        {
            _firstPerson = cockpit;
            _cameraKnown = false;
            if (Entry != null && Entry.Space != null)
            {
                Entry.Space._viewMode = cockpit ? 1 : 0;
            }
        }

        private void Show(float dt)
        {
            ShowShip();
            float share = Mathf.Clamp01(_pose.Speed / FlyingShipView.TopSpeed(Game));
            _hull.Burn(FlyingShipHull.PowerAt(Mathf.Max(share, Mathf.Abs(_input.Rise) * (OnOwnPath ? 1f : 0.4f)), Boosting));
            _hull.Dust(Game);
            _sound?.Tick(Mathf.Abs(_input.Throttle), share, Boosting, _firstPerson);
            Wind();
            if (Camera != null && !Game.CinematicCameraActive && !GameBootstrap.CutsceneActive) // a scene owns the camera
            {
                PlaceCamera(dt, share);
            }
        }

        private void ShowShip()
        {
            _hull ??= new FlyingShipHull("OwnFlyingShip", Game.transform);
            if (Game.Views.FlyingShips is { } ships)
            {
                _hull.Fit(Game, ships.Designs.Of(Game.LocalPlayerId, out int hullRgb), hullRgb);
            }

            var seat = Seat;
            _hull.Place(new Vector3(_pose.X, _pose.Y, _pose.Z), _pose, seat != null ? FlightFeel.CockpitBankShare : 1f);
            _hull.SetDrawn(!_firstPerson || seat != null); // the camera would sit inside the bow of most ships
            _hull.Pilot?.Own(Game).Show(!_firstPerson);
        }

        /// <summary>Lines of wind past a fast ship, on the desktop from the medium level on.</summary>
        private void Wind()
        {
            if (_pose.Speed < WindFrom || Game.WorldPaused || !HighDetails.DesktopClass || FxKit.Preset < QualityPreset.Medium || Camera == null)
            {
                FxSpaceDust.Hide();
                return;
            }

            FxSpaceDust.Show(Camera.transform);
            FxSpaceDust.Velocity = _hull.Transform.forward * _pose.Speed;
            FxSpaceDust.FlightBoost = Boosting ? BoostLook.DustShare : 0f;
        }

        private void PlaceCamera(float dt, float speedShare)
        {
            var middle = new Vector3(_pose.X, _pose.Y + (_hull.Height * 0.5f), _pose.Z);
            var view = Quaternion.Euler(_model.ViewPitch, _pose.Yaw, 0f);
            Quaternion look;
            if (_firstPerson)
            {
                look = view * Quaternion.Euler(0f, 0f, -_pose.Bank * FlightFeel.CockpitBankShare);
                _cameraAt = Seat is { } seat ? _hull.Eye(seat) : middle + (look * CockpitEye);
            }
            else
            {
                _cameraAt = Behind(middle, view, dt);
                look = Quaternion.LookRotation(middle + (Vector3.up * 0.5f) - _cameraAt, Vector3.up);
            }

            FxCamera.Sample(Time.deltaTime, out var shake, out float punch);
            Camera.transform.SetPositionAndRotation(_cameraAt, look * Quaternion.Euler(shake));
            _fov = FieldOfView(dt, speedShare);
            Camera.fieldOfView = _fov + punch;
            _cameraKnown = true;
        }

        /// <summary>A little wider the faster the ship is; the one of the settings with camera movement off, and on the way into orbit,
        /// where the space view takes the camera over as it finds it.</summary>
        private float FieldOfView(float dt, float speedShare)
        {
            if (!FxKit.CameraMotion || !Game.Air.Airborne || (Entry != null && Entry.Route == AirRoute.AirToSpace))
            {
                return Player.BaseFov;
            }

            float wanted = Player.BaseFov + (SpeedFov * speedShare);
            return _cameraKnown ? Mathf.MoveTowards(_fov, wanted, FovPerSecond * dt) : wanted;
        }

        /// <summary>Behind and above the ship, wherever the pilot looks; softly after it, and never in the ground or in a wall.</summary>
        private Vector3 Behind(Vector3 middle, Quaternion view, float dt)
        {
            float back = Mathf.Max(13f, _hull.Extent * 1.15f), up = Mathf.Max(4.5f, _hull.Extent * 0.35f);
            var place = middle + Vector3.ClampMagnitude(view * new Vector3(0f, up, -back), FarthestCamera - CameraLag);
            if (_cameraKnown && FxKit.CameraMotion)
            {
                var trail = Vector3.Lerp(_cameraAt, place, FlightFeel.Follow(FlightFeel.CameraFollowRate, dt)) - place;
                place += Vector3.ClampMagnitude(trail, CameraLag);
            }

            place.y = Mathf.Max(place.y, _ground.Here + CameraOverGround);
            return Player.ResolveCameraBoom(middle, place, dt);
        }
    }
}
