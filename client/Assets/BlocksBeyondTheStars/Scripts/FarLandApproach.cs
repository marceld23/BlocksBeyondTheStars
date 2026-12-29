// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Builds the land of the body a ship flies at before the ship is there (#4792), and tells the server which one that is. The land
    /// of the world the player came from is moved to the place ahead; the land of any other body grows in a second view, which takes
    /// over when the player arrives.
    /// </summary>
    public sealed class FarLandApproach : MonoBehaviour
    {
        private const float LookSeconds = 0.25f;
        private const float PlaceSeconds = 0.5f;
        private const float ReportSeconds = 5f;
        private const float AheadUnits = 400f;       // so far before the nose a body counts …
        private const float AheadDegrees = 40f;      // … within this angle
        private const float HoldOn = 0.8f;           // another body must be clearly nearer than the one already chosen …
        private const float HoldWider = 1.2f;        // … and that one is lost only well past both limits
        private const float ReplaceBlocks = 256f;    // a wandering aim does not start the land anew all the time
        private const float KeepSeconds = 60f;       // land the ship turned away from
        private const float GroundSeconds = 3f;      // on foot this long: the change of world is over
        private const float AfterTouchdown = 10f;

        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>The flight view, read in <see cref="Start"/>: the rig adds it after this component.</summary>
        public SpaceView Space;

        private FarTerrainView _standby;
        private FarUnderlayView _underlay;
        private NetBody _body;
        private Vector3 _wanted, _placed;
        private float _lookIn, _placeIn, _reportIn, _onGround;
        private float _turnedAwayAt = -1f, _touchdownAt = float.NegativeInfinity;
        private string _told = string.Empty;    // the body the server knows of
        private FarTerrainWorldInfo _serverLand; // what the server said last about a body ahead
        private bool _noPlants, _flew;
        private NetworkClient _heard;
        private BlockTextureAtlas _painted;

        /// <summary>The body whose land is being built, empty without one.</summary>
        public string BodyId { get; private set; } = string.Empty;

        /// <summary>The land must reach far now.</summary>
        public bool AskedFor => BodyId.Length > 0 || _flew || (Game != null && Game.Air.Airborne) || Time.unscaledTime - _touchdownAt < AfterTouchdown;

        /// <summary>A dive or its change of world is running: it says itself where it goes.</summary>
        private bool Entering => Game.Views.Entry is { Active: true } || Game.Air.EntryPhase is EntryPhases.Loading or EntryPhases.Switching;

        /// <summary>The view that builds <see cref="BodyId"/>.</summary>
        private FarTerrainView Builder => BodyId == Game.LocationId ? Game.FarView : _standby;

        /// <summary>The ship would arrive at this column of this body.</summary>
        public void Aim(NetBody body, float x, float z)
        {
            if (body == null || string.IsNullOrEmpty(body.Id) || Game == null || Game.FarView == null || Game.Air.Airborne)
            {
                return;
            }

            _turnedAwayAt = -1f;
            _wanted = new Vector3(x, 0f, z);
            if (body.Id == BodyId)
            {
                return; // Place() moves the land there
            }

            Release();
            _body = body;
            BodyId = body.Id;
            StartLand();
        }

        /// <summary>The ship has turned away.</summary>
        public void Drop()
        {
            if (BodyId.Length > 0 && _turnedAwayAt < 0f)
            {
                _turnedAwayAt = Time.unscaledTime;
            }
        }

        /// <summary>How much of the wanted land around a column is finished, 0 to 1.</summary>
        public float ReadyShare(string locationId, float x, float z)
        {
            var view = Game == null ? null
                : Game.FarView != null && Game.FarView.Describes(locationId) ? Game.FarView
                : _standby != null && _standby.Holds(locationId) ? _standby : null;
            return view == null || view.ActiveRange == 0 ? 0f : Mathf.Clamp01(view.ReadyRadius(new Vector3(x, 0f, z)) / view.ActiveRange);
        }

        /// <summary>The setting of the far view changed.</summary>
        public void SetRange(int blocks)
        {
            if (_standby != null)
            {
                _standby.SetRange(blocks);
            }
        }

        /// <summary>The scene moved by whole laps round the world.</summary>
        public void ShiftScene(Vector3 delta)
        {
            if (Game.FarView != null)
            {
                Game.FarView.ShiftScene(delta);
            }

            if (_underlay != null)
            {
                _underlay.ShiftScene(delta);
            }
        }

        /// <summary>The player is in another world: its land is the one built ahead, or it starts anew.</summary>
        internal void OnWorldReset(string locationId)
        {
            var seen = Game.FarView;
            if (seen != null && _standby != null && _standby.Holds(locationId))
            {
                _standby.Promote(seen);
                Game.FarView = _standby;
                _standby = seen;
                seen.Demote();
            }
            else if (seen != null && seen.Holds(locationId))
            {
                seen.AwaitWorldInfo();
            }
            else
            {
                Game.FarView?.ResetWorld(); // #1820: the new world's info + tiles arrive after this reset
            }
        }

        private void Start()
        {
            Space = GetComponent<SpaceView>();
            _underlay = gameObject.AddComponent<FarUnderlayView>();
            _underlay.Game = Game;
        }

        private void Update()
        {
            if (Game == null || Game.FarView == null || Game.Network == null)
            {
                return;
            }

            Listen();
            FollowFlight();
            Look();
            Place();
            LetGo();
            Report();
        }

        private void Listen()
        {
            if (_painted == null && Game.Atlas != null)
            {
                _painted = Game.Atlas;
                _painted.Changed += OnRepainted;
            }

            if (ReferenceEquals(_heard, Game.Network))
            {
                return;
            }

            StopListening();
            _heard = Game.Network;
            _told = string.Empty; // another server knows nothing yet
            _serverLand = null;
            _heard.BodyLandInfoReceived += OnBodyLand;
        }

        private void StopListening()
        {
            if (_heard != null)
            {
                _heard.BodyLandInfoReceived -= OnBodyLand;
                _heard = null;
            }
        }

        /// <summary>The game tells only the view the player sees that blocks have other colours now.</summary>
        private void OnRepainted()
        {
            if (_standby != null)
            {
                _standby.InvalidateBlockColors();
            }
        }

        /// <summary>The server knows more of the body ahead than the star map says: its levelled ground.</summary>
        private void OnBodyLand(BodyLandInfo m)
        {
            if (m.Land is not { Void: false } land || string.IsNullOrEmpty(land.LocationId))
            {
                return;
            }

            land.WorldId = FarLandMatch.NoWorld; // it has no meaning here, and the world's own description must differ from it
            _serverLand = land;
            if (BodyId == land.LocationId && Builder is { Ahead: true } view && view.Describes(BodyId))
            {
                Build(view);
            }
        }

        private void FollowFlight()
        {
            bool airborne = Game.Air.Airborne;
            if (airborne == _flew)
            {
                return;
            }

            _flew = airborne;
            if (airborne)
            {
                Release(); // the land follows the ship from here on
                _told = string.Empty; // in the air nothing is reported, and the server forgets the approach itself
            }
            else
            {
                _touchdownAt = Time.unscaledTime;
            }
        }

        /// <summary>Which body the ship flies at, and where it would come down.</summary>
        private void Look()
        {
            _lookIn -= Time.deltaTime;
            if (_lookIn > 0f || !Game.CanFlyOverPlanets || !Game.InSpace || !Game.SpaceViewActive || Entering || Game.Air.Airborne
                || Space == null || Space._ship == null || Space._root == null || Space._eva)
            {
                return;
            }

            _lookIn = LookSeconds;
            var ship = Space._ship.transform.localPosition;
            var nose = Quaternion.Euler(Space._pitch, Space._yaw, 0f) * Vector3.forward;
            NetBody body = null;
            (string Id, string Name, Vector3 Pos, float Radius) target = default;
            float nearest = float.MaxValue;
            foreach (var l in Space.Landables)
            {
                string id = string.IsNullOrEmpty(l.Id) ? Game.StarMap?.ActiveLocationId : l.Id; // the body the ship started from has none
                var to = l.Pos - ship;
                float gap = to.magnitude - l.Radius;
                bool inReach = gap <= SystemBodyLayout.KeepOutMargin + SystemBodyLayout.LandBand;
                float wider = id == BodyId ? HoldWider : 1f;
                if (!inReach && (gap >= AheadUnits * wider || Vector3.Angle(nose, to) > AheadDegrees * wider))
                {
                    continue;
                }

                gap = Mathf.Max(0f, gap) * (id == BodyId ? HoldOn : 1f);
                if (gap < nearest && Divable(id) is { } found)
                {
                    (nearest, target, body) = (gap, l, found);
                }
            }

            if (body == null)
            {
                Drop();
                return;
            }

            var (x, z) = Below(target, body, ship, nose);
            Aim(body, x, z);
        }

        private NetBody Divable(string id)
        {
            var body = string.IsNullOrEmpty(id) ? null : Game.FindMapBody(id);
            return body != null && AtmosphereFlightRules.CanDiveInto(id, body.Kind, Game.Content?.GetPlanet(body.PlanetType ?? string.Empty)) ? body : null;
        }

        /// <summary>The column where the nose meets the body, or the one under the ship when it points past.</summary>
        private (float X, float Z) Below((string Id, string Name, Vector3 Pos, float Radius) target, NetBody body, Vector3 ship, Vector3 nose)
        {
            var to = target.Pos - ship;
            float along = Vector3.Dot(to, nose), missSq = to.sqrMagnitude - (along * along), radiusSq = target.Radius * target.Radius;
            var point = along > 0f && missSq < radiusSq ? (nose * (along - Mathf.Sqrt(radiusSq - missSq))) - to : -to;
            var scene = Space._root.transform;
            var globe = scene.Find(string.IsNullOrEmpty(target.Id) ? "HomePlanet" : "SystemBody_" + target.Id);
            if (globe == null)
            {
                return (_wanted.x, _wanted.z);
            }

            PlanetWeatherVisuals.MapPoint(globe, scene.TransformDirection(point), out float u, out float v);
            return DivePoint.FromGlobe(u, v, BodySize.CircumferenceOf(body));
        }

        /// <summary>Moves the land after the aim: at most twice a second, in space only when it went far, for a dive exactly.</summary>
        private void Place()
        {
            _placeIn -= Time.deltaTime;
            if (_placeIn > 0f || BodyId.Length == 0 || Game.Air.Airborne)
            {
                return;
            }

            int around = BodySize.CircumferenceOf(_body);
            double dx = WorldConstants.WrapDeltaX((double)(_wanted.x - _placed.x), around), dz = WorldConstants.WrapDeltaZ((double)(_wanted.z - _placed.z), around);
            double far = Entering ? 1.0 : ReplaceBlocks;
            if ((dx * dx) + (dz * dz) < far * far)
            {
                return;
            }

            _placeIn = PlaceSeconds;
            _placed = _wanted;
            if (Builder is { } view)
            {
                view.Aim(_placed);
            }
        }

        private void StartLand()
        {
            _placeIn = PlaceSeconds;
            _placed = _wanted;
            var view = BodyId == Game.LocationId ? Game.FarView : Standby();
            if (view == Game.FarView && view.Describes(BodyId))
            {
                view.Aim(_placed); // the server has described it: the land only moves
            }
            else
            {
                Build(view);
            }
        }

        private void Build(FarTerrainView view)
        {
            var planet = Game.Content?.GetPlanet(_body.PlanetType ?? string.Empty);
            if (planet == null)
            {
                return;
            }

            if (Game.FarView.KnowsSave)
            {
                _noPlants = Game.FarView.NoPlants;
            }

            var land = _serverLand != null && _serverLand.LocationId == BodyId ? _serverLand
                : FarLandMatch.FromBody(_body, _body.Kind == "Moon" && planet.IsAirless, Game.Terrain, _noPlants);
            view.Prebuild(land, _placed, PlanetOrbitLook.LocationKeyFor(SystemNameOf(BodyId), _body.Name),
                WorldHarmony.For(Game.WorldSeed, BodyId, planet, land.TerrainGeneration));
        }

        private string SystemNameOf(string bodyId)
        {
            foreach (var system in Game.StarMap?.Systems ?? System.Array.Empty<NetStarSystem>())
            {
                foreach (var body in system.Bodies ?? System.Array.Empty<NetBody>())
                {
                    if (body.Id == bodyId)
                    {
                        return system.Name;
                    }
                }
            }

            return null;
        }

        private FarTerrainView Standby()
        {
            if (_standby == null)
            {
                var go = new GameObject("FarLandAhead");
                go.transform.SetParent(transform, false);
                _standby = go.AddComponent<FarTerrainView>();
                _standby.MakeStandby();
                _standby.Game = Game;
                _standby.Camera = Camera;
            }

            _standby.RangeSetting = Game.FarViewBlocks;
            return _standby;
        }

        /// <summary>Forgets a body the ship turned away from a while ago, and everything once the player stands somewhere.</summary>
        private void LetGo()
        {
            _onGround = Game.SpaceViewActive || Game.InSpace || Game.Air.Airborne || Entering ? 0f : _onGround + Time.deltaTime;
            bool left = _turnedAwayAt >= 0f && Time.unscaledTime - _turnedAwayAt > KeepSeconds;
            if (BodyId.Length > 0 && (left || _onGround > GroundSeconds))
            {
                Release();
            }
        }

        private void Release()
        {
            BodyId = string.Empty;
            _body = null;
            _turnedAwayAt = -1f;
            Game.FarView.ForgetAim();
            if (_standby != null)
            {
                _standby.ResetWorld();
            }
        }

        /// <summary>Tells the server the body ahead, so it can get its world ready: on a change, then every few seconds.</summary>
        private void Report()
        {
            _reportIn -= Time.deltaTime;
            if (!Game.CanFlyOverPlanets || Game.WorldPaused || Game.Air.Airborne || Entering)
            {
                return;
            }

            string ahead = _turnedAwayAt < 0f ? BodyId : string.Empty;
            if (ahead == _told && (ahead.Length == 0 || _reportIn > 0f))
            {
                return;
            }

            _told = ahead;
            _reportIn = ReportSeconds;
            Game.Network.SendAtmosphereApproach(ahead, Mathf.FloorToInt(_wanted.x), Mathf.FloorToInt(_wanted.z));
        }

        private void OnDestroy()
        {
            StopListening();
            if (_painted != null)
            {
                _painted.Changed -= OnRepainted;
            }
        }
    }
}
