// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Draws the ships of the other players that fly over this planet (#4794), for whoever is there: on foot or in the air. The own
    /// ship belongs to <see cref="AtmosphereFlight"/>; both look the ships up in <see cref="Designs"/>. Far ships sink behind the
    /// horizon with the land under them. Over every ship stands the name of its pilot.
    /// </summary>
    public sealed class FlyingShipView : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>No ship is drawn further away than this (blocks).</summary>
        private const float FarthestShip = 1200f;

        /// <summary>… and up to here even where no land is drawn: it stands out against the sky.</summary>
        private const float AlwaysShown = 256f;

        /// <summary>So many hulls on a weak device; the others are only their names.</summary>
        private const int FewHulls = 8;

        /// <summary>The names fade out between these distances (blocks).</summary>
        private const float NameFades = 300f, NameGone = 600f;

        /// <summary>A ship is compared with its design this often.</summary>
        private const float FitSeconds = 1f;

        private readonly Dictionary<string, Ship> _ships = new Dictionary<string, Ship>(StringComparer.Ordinal);
        private readonly List<Ship> _near = new List<Ship>();
        private readonly List<string> _gone = new List<string>();
        private FlyingShipDesigns _designs;

        /// <summary>What the ships look like.</summary>
        internal FlyingShipDesigns Designs => _designs ??= new FlyingShipDesigns(Game);

        private sealed class Ship
        {
            public string Id;
            public string Name; // empty = no sign
            public FlyingShipHull Hull;
            public AirPose Pose;
            public Vector3 At;
            public float Distance;
            public float NextFit;
        }

        /// <summary>The scene moved by whole laps round the world.</summary>
        public void ShiftBy(Vector3 delta)
        {
            foreach (var ship in _ships.Values)
            {
                ship.At += delta;
                ship.Hull?.ShiftBy(delta);
            }
        }

        /// <summary>Swings another player's ship about its place, <see cref="FlyingShipHull.Sway"/>.</summary>
        public void Sway(string playerId, Vector3 lift, Quaternion turn)
        {
            if (playerId != null && _ships.TryGetValue(playerId, out var ship))
            {
                ship.Hull?.Sway(lift, turn);
            }
        }

        private void Update()
        {
            if (Game != null)
            {
                _ = Designs; // from the first frame on: a parked hull has to be known before it lifts off
            }
        }

        private void LateUpdate()
        {
            if (Game == null)
            {
                return;
            }

            double now = Time.timeAsDouble;
            Game.Air.Ships.Drop(now);
            var eye = Camera.main;
            if (Game.SpaceViewActive || eye == null)
            {
                DropAll();
                return;
            }

            Follow(now, eye.transform.position);
            DrawHulls();
            foreach (var ship in _ships.Values)
            {
                if (!string.IsNullOrEmpty(ship.Name))
                {
                    float top = ship.Hull is { Built: true } hull ? hull.Height + 2f : 3f;
                    ScreenLabelLayer.Instance.World(eye, ship.At + (Vector3.up * top), ship.Name, UiKit.TextCol, false, NameFades, NameGone);
                }
            }
        }

        /// <summary>Where every ship is in this frame, and which are gone.</summary>
        private void Follow(double now, Vector3 eye)
        {
            var tracks = Game.Air.Ships;
            _gone.Clear();
            foreach (string id in _ships.Keys)
            {
                if (!tracks.All.ContainsKey(id))
                {
                    _gone.Add(id);
                }
            }

            foreach (string id in _gone)
            {
                _ships[id].Hull?.Destroy();
                _ships.Remove(id);
            }

            _near.Clear();
            foreach (string id in tracks.All.Keys)
            {
                if (id == Game.LocalPlayerId)
                {
                    continue; // the server names the own ship too
                }

                if (!_ships.TryGetValue(id, out var ship))
                {
                    _ships[id] = ship = new Ship { Id = id };
                }

                string near = NameOf(id); // a pilot far away is not among the players around us
                ship.Name = string.IsNullOrEmpty(near) ? tracks.All[id].Name : near;
                tracks.Sample(id, now, Game.Circumference, out ship.Pose);
                ship.At = FarSightView.Bent(Game.ScenePos(ship.Pose.X, ship.Pose.Y, ship.Pose.Z));
                ship.Distance = Vector3.Distance(eye, ship.At);
                _near.Add(ship);
            }

            _near.Sort(NearestFirst);
        }

        private void DrawHulls()
        {
            float reach = Mathf.Min(FarthestShip, Mathf.Max(AlwaysShown, Game.FarSightNow));
            bool few = !HighDetails.DesktopClass || FxKit.Preset == QualityPreset.Potato;
            float topSpeed = TopSpeed(Game);
            bool mayBuild = true;
            for (int i = 0; i < _near.Count; i++)
            {
                var ship = _near[i];
                float hold = ship.Hull != null ? 1.1f : 1f; // no coming and going at the edge
                if (ship.Distance > reach * hold || (few && i >= FewHulls))
                {
                    ship.Hull?.Destroy();
                    ship.Hull = null;
                    continue;
                }

                if (mayBuild && Time.unscaledTime >= ship.NextFit)
                {
                    mayBuild = !Fit(ship); // one ship a frame: a big hull takes its time
                }

                if (ship.Hull == null)
                {
                    continue;
                }

                ship.Hull.Place(ship.At, ship.Pose);
                ship.Hull.Burn(FlyingShipHull.PowerAt(ship.Pose.Speed / topSpeed, false));
                ship.Hull.Dust(Game);
                if (ship.Hull.Pilot is { } pilot)
                {
                    pilot.OtherOnTheGround(ship.Id).Show(true);
                }
            }
        }

        /// <summary>True when a hull was built.</summary>
        private bool Fit(Ship ship)
        {
            ship.NextFit = Time.unscaledTime + FitSeconds;
            var design = Designs.Of(ship.Id, out int hullRgb);
            if (!ShipMeshBuilder.HasDesign(design))
            {
                return false;
            }

            ship.Hull ??= new FlyingShipHull("FlyingShip " + ship.Id, transform);
            return ship.Hull.Fit(Game, design, hullRgb);
        }

        /// <summary>The speed at which the engines of a ship burn fully here.</summary>
        internal static float TopSpeed(GameBootstrap game)
            => AtmosphereFlightRules.LimitsFor(game.FlightTier, AtmosphereFlightRules.IsSmallBody(game.Circumference)).Fast;

        private static readonly Comparison<Ship> NearestFirst = (a, b) => a.Distance.CompareTo(b.Distance);

        private static string NameOf(string playerId)
            => RemotePlayers.Current != null ? RemotePlayers.Current.NameOf(playerId) : null;

        private void DropAll()
        {
            foreach (var ship in _ships.Values)
            {
                ship.Hull?.Destroy();
            }

            _ships.Clear();
        }

        private void OnDestroy()
        {
            DropAll();
            _designs?.Release();
        }
    }
}
