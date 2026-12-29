// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.FlightCockpit;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// First person in space (#4676): the pilot looks out through the cockpit window of the ship
    /// (<see cref="FlightCockpitModel"/>), and in a Guardian ship through the eyes of its AI (<see cref="GuardianSightView"/>).
    /// Hangs on the space view, which only creates it (<see cref="Attach"/>); it reads the view's state and has its own.
    /// <para>
    /// It shows in free flight at the helm only: not on a spacewalk, not in third person, not while a landing, a take-off, a
    /// docking or a cutscene flies the camera, and not under a menu. The 3D cockpit is part of the ship and stays when the
    /// player switches the HUD off (F10), with its displays dark; the Guardian display goes with the HUD. The setting "Cockpit in
    /// first person" brings the bare view back for both.
    /// </para>
    /// <para>
    /// The first-person camera sits close to or inside the bow of most hulls. While either view shows, the own hull is not
    /// drawn (<see cref="Renderer.forceRenderingOff"/>, so whoever switches the ship on and off keeps its say) — only this
    /// player's picture; other pilots see the ship as ever.
    /// </para>
    /// <para>
    /// A ship with an open cockpit (#4786) needs no model: the camera sits in the pilot's seat (<see cref="OpenCockpitPilot"/>)
    /// and the ship's own nose, windscreen and wings are the frame of the view. Its hull stays drawn and the pilot's figure goes,
    /// because the player looks out of its eyes.
    /// </para>
    /// <para>
    /// Over a planet (#4794) the same cockpit hangs on the same camera and reads the helm of <see cref="AtmosphereFlight"/>, which
    /// hides its own hull and shows its own pilot.
    /// </para>
    /// </summary>
    internal sealed class FlightCockpitView : MonoBehaviour
    {
        /// <summary>How often the hull is looked through for new pieces (a door, a rebuilt wall) while it is hidden.</summary>
        private const float HullRescanSeconds = 0.5f;

        private readonly List<MeshRenderer> _found = new List<MeshRenderer>();
        private readonly List<MeshRenderer> _hidden = new List<MeshRenderer>();
        private SpaceView _view;
        private AtmosphereFlight _air; // the flight over a planet while its pilot looks out of the cockpit, else null
        private FlightCockpitModel _cockpit;
        private GuardianSightView _sight;
        private GameObject _hiddenShip;
        private float _nextHullScan;

        /// <summary>The 3D cockpit is on screen, or the own ship round an open seat. The motion blur steps aside for it: the frame
        /// round the view rides with the camera, and the blur would smear it across the window (SpaceView.ShipFx.cs).</summary>
        internal static bool CockpitShown { get; private set; }

        private static FlightCockpitModel _onScreen;
        private static FlightCockpitView _openSeat; // its player looks out of an open cockpit right now

        /// <summary>How much of the star's lens flare is left at this point of the screen: the flare lies on the HUD, over the
        /// cockpit, and may not shine through its struts and its dashboard, nor through the nose of an open ship. All of it
        /// without a cockpit.</summary>
        internal static float GlareAt(Vector2 screen)
            => _onScreen != null ? _onScreen.WindowAt(screen) : _openSeat != null ? _openSeat.GlareFromTheSeat(screen) : 1f;

        /// <summary>The open seat the first-person camera sits in, or null: a ship with a closed cockpit, or the setting "Cockpit in
        /// first person" is off and the player wants the bare view.</summary>
        internal static OpenCockpitPilot SeatOf(SpaceView view)
        {
            var settings = view.Game != null ? view.Game.Settings : null;
            return settings == null || settings.FlightCockpit ? OpenCockpitPilot.On(view._ship) : null;
        }

        /// <summary>Puts the first-person views on a flight view; a second call finds them there.</summary>
        internal static void Attach(SpaceView view)
        {
            if (!view.TryGetComponent<FlightCockpitView>(out _))
            {
                view.gameObject.AddComponent<FlightCockpitView>()._view = view;
            }
        }

        private void LateUpdate()
        {
            var game = _view != null ? _view.Game : null;
            _air = game != null && game.Views.AirFlight is { FirstPerson: true } air ? air : null;
            bool inside = game != null && FirstPersonFlight() && (game.Settings == null || game.Settings.FlightCockpit);
            var seat = !inside ? null : _air != null ? _air.Seat : SeatOf(_view);
            ShowPilot();
            HideHull(inside && seat == null);
            bool scene = inside && seat == null && !game.ScreenMenuOpen && !game.VegaPrologueActive && !game.CinematicCameraActive && !GameBootstrap.CutsceneActive;
            bool guardian = scene && GuardianSight.IsGuardianShip(game.Content, ActiveShipType(game));

            CockpitShown = scene && !guardian;
            if (CockpitShown)
            {
                _cockpit ??= new FlightCockpitModel();
                _cockpit.Show(_air != null ? (IHelmSource)_air : _view);
            }
            else
            {
                _cockpit?.Hide();
            }

            _onScreen = CockpitShown ? _cockpit : null;
            _openSeat = seat != null ? this : null;
            CockpitShown |= seat != null;
            if (guardian && !GameBootstrap.HudHidden && !_view._confirmLand)
            {
                _sight ??= new GuardianSightView();
                _sight.Show(_view);
            }
            else
            {
                _sight?.Hide();
            }
        }

        /// <summary>The own pilot in the seat of an open cockpit (#4785), as the others see it.</summary>
        private void ShowPilot()
        {
            var pilot = OpenCockpitPilot.On(_view != null ? _view._ship : null);
            if (pilot != null)
            {
                pilot.Show(OpenPilotRules.OwnShown(_view._eva, _view._shipDestroyed, FirstPersonFlight()));
            }
        }

        private float GlareFromTheSeat(Vector2 screen)
        {
            var pilot = _air != null ? _air.Seat : OpenCockpitPilot.On(_view._ship);
            return pilot == null || pilot.SeesPast(_view.Camera, screen) ? 1f : 0f;
        }

        /// <summary>At the helm in first person, with the camera where <c>SpaceView.PlaceCameraBase</c> puts it for that — the
        /// other phases fly cinematic cameras of their own. Or in the cockpit over a planet.</summary>
        private bool FirstPersonFlight()
            => _air != null || (_view._active && _view._viewMode == 1 && !_view._eva && !_view._shipDestroyed && _view.Camera != null && _view._ship != null
               && (_view._phase == SpaceView.Phase.Cruise || _view._phase == SpaceView.Phase.Transit));

        private static string ActiveShipType(GameBootstrap game)
        {
            var owned = game.OwnedShips;
            if (owned != null)
            {
                foreach (var ship in owned)
                {
                    if (ship.Active)
                    {
                        return ship.Type;
                    }
                }
            }

            return null;
        }

        private void HideHull(bool hide)
        {
            var ship = hide ? _view._ship : null;
            if (ship == _hiddenShip && (ship == null || Time.unscaledTime < _nextHullScan))
            {
                return;
            }

            if (ship != _hiddenShip)
            {
                ShowHull();
                _hiddenShip = ship;
                if (ship == null)
                {
                    return;
                }
            }

            _nextHullScan = Time.unscaledTime + HullRescanSeconds;
            ship.GetComponentsInChildren(true, _found);
            foreach (var part in _found)
            {
                // The lamps and the flames run their own switch, and the shield bubble is meant to be seen from inside.
                if (!part.forceRenderingOff && !ShipNavLights.IsGlowCard(part) && !part.TryGetComponent<FxShield>(out _))
                {
                    part.forceRenderingOff = true;
                    _hidden.Add(part);
                }
            }

            _found.Clear();
        }

        private void ShowHull()
        {
            foreach (var part in _hidden)
            {
                if (part != null)
                {
                    part.forceRenderingOff = false;
                }
            }

            _hidden.Clear();
        }

        private void OnDisable()
        {
            CockpitShown = false;
            _onScreen = null;
            _openSeat = null;
            ShowHull();
            _hiddenShip = null;
            _cockpit?.Hide();
            _sight?.Hide();
        }

        private void OnDestroy()
        {
            _cockpit?.Destroy();
            _sight?.Destroy();
        }
    }
}
