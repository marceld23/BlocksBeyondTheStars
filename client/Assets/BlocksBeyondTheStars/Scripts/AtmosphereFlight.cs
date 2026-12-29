// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.State;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The own ship over a planet (#4794): it owns the player's frame while he flies, reads the pilot, moves the ship and the camera
    /// and tells the server the pose. The body sits in the ship at its pose, without gravity and without colliders, so everything
    /// that asks where the player is (land, map, sky, sound) goes with the ship.
    /// <para>
    /// Whether the player flies is the server's word alone (<see cref="AirborneClientState"/>). Behind the map, a menu or the chat
    /// the ship only gets no input: it brakes and hovers, and the server goes on hearing of it. In a pause it stands still. After the
    /// last word of a flight the picture is held until the next place is there (<see cref="FlightReleaseRule"/>).
    /// </para>
    /// <para>
    /// Three things can move the ship: a lift-off (<see cref="DriveLiftOff"/>), a landing (<see cref="DriveLanding"/>) and the flight
    /// model. The first two fly a path of their own, as near to the ground as they like; the model takes over where they stop.
    /// </para>
    /// </summary>
    public sealed partial class AtmosphereFlight : MonoBehaviour, IHelmSource
    {
        public GameBootstrap Game;
        public PlayerController Player;
        public Camera Camera;

        private const float LookSpeed = 2.2f; // as at the helm in space

        /// <summary>Slower than this the ship counts as standing for the server's ear (blocks per second).</summary>
        private const float StillSpeed = 1f;

        private static readonly int SunDirId = Shader.PropertyToID("_Sc_SunDir");

        private bool _active;
        private float _held; // how long the frame is held after the last word of the flight
        private int _poseSerial;
        private AtmosphereFlightModel _model;
        private FlightHeights _heights;
        private (int Epoch, int Circumference) _heightsOf;
        private AirGround _ground;
        private float _sinceLook;
        private AirPose _pose;
        private AirInput _input;
        private float _nextPose;
        private FlyingShipHull _hull;
        private FlyingShipSound _sound;
        private bool _lingers; // the ship of a flight that is over is still in the picture

        /// <summary>The ship in the scene, null while nobody flies: with the last word of the flight already, though the hull may be seen
        /// a moment longer.</summary>
        public Transform ShipTransform => _active && Game.Airborne ? _hull?.Transform : null;

        /// <summary>Where the ship is now, on whatever lap round the world the scene is.</summary>
        public AirPose Pose => _pose;

        /// <summary>Blocks between the ground and the underside of the hull.</summary>
        public float HeightOverGround => _active ? _pose.Y - _ground.Here : 0f;

        /// <summary>Blocks per second.</summary>
        public float Speed => _active ? _pose.Speed : 0f;

        /// <summary>The height of the hull in blocks.</summary>
        public float HullHeight => _hull?.Height ?? 0f;

        /// <summary>From the middle of the hull to its farthest corner (blocks).</summary>
        public float HullRadius => new Vector3(HalfWidth, HullHeight * 0.5f, HalfLength).magnitude;

        /// <summary>The pilot looks out of the cockpit.</summary>
        public bool FirstPerson => _active && _firstPerson;

        /// <summary>A lift-off or a landing moves the ship on a path of its own; the wind does not shake it there (#4804).</summary>
        public bool OnOwnPath { get; private set; }

        /// <summary>Swings the drawn hull about its place, <see cref="FlyingShipHull.Sway"/>: pose, camera and everything the server
        /// hears stay exact. <c>Sway(Vector3.zero, Quaternion.identity)</c> ends it.</summary>
        public void Sway(Vector3 lift, Quaternion turn) => _hull?.Sway(lift, turn);

        /// <summary>The own seat in an open cockpit, while the player looks out of it; null in every other ship and with the setting
        /// "Cockpit in first person" off.</summary>
        internal OpenCockpitPilot Seat => FirstPerson && (Game.Settings == null || Game.Settings.FlightCockpit) ? _hull?.Pilot : null;

        GameBootstrap IHelmSource.Game => Game;

        Camera IHelmSource.Camera => Camera;

        float IHelmSource.HelmYaw => _pose.Yaw;

        float IHelmSource.HelmPitch => _model?.ViewPitch ?? 0f;

        float IHelmSource.HelmThrottle => _input.Throttle;

        float IHelmSource.ShownSpeed => Speed;

        bool IHelmSource.BoostActive => Boosting;

        /// <summary>Over a planet the boost never runs out.</summary>
        float IHelmSource.BoostCharge => 1f;

        float IHelmSource.BoostSeconds => 1f;

        Vector3 IHelmSource.SunDirection
        {
            get
            {
                Vector3 sun = Shader.GetGlobalVector(SunDirId);
                return sun.y > 0f ? sun : Vector3.zero; // at night the cockpit has only its own lamps
            }
        }

        private bool Boosting => _input.Boost && _input.Throttle > 0f;

        private AtmosphereEntry Entry => Game.Views.Entry;

        /// <summary>One frame of the flight; true when it owned the frame, so nothing else moves the player.</summary>
        internal bool RunFrame()
        {
            if (Game == null || Player == null)
            {
                return false;
            }

            if (Game.Air.TakeStateText() is { Length: > 0 } text)
            {
                Game.ShowMessage(Game.ServerTokenText(text));
            }

            if (!Game.Airborne)
            {
                return HoldAfterTheFlight(Game.WorldDeltaTime);
            }

            if (!_active)
            {
                Enter();
            }
            else if (_poseSerial != Game.Air.PoseSerial)
            {
                TakeServerPose();
            }

            _held = 0f;
            Fly(Game.WorldDeltaTime);
            return true;
        }

        // ---------------------------------------------------------------- begin and end

        private void Enter()
        {
            _active = true;
            _lingers = false;
            ForgetLanding();
            ResetPads();
            var space = Entry != null ? Entry.Space : null;
            bool dived = Game.Air.Source != AirborneSources.LiftOff;
            LookFrom(dived && space != null && space._viewMode == 1); // a dive keeps its view, a lift-off is seen from behind
            if (space != null)
            {
                FlightCockpitView.Attach(space); // a player who was never in space has none yet
            }

            Player.BoardShip();
            _model = new AtmosphereFlightModel(Limits(), Game.Air.ShipFactor, Handling());
            _hull ??= new FlyingShipHull("OwnFlyingShip", Game.transform);
            _hull.Sway(Vector3.zero, Quaternion.identity);
            _sound ??= new FlyingShipSound(gameObject);
            _sound.Start();
            TakeServerPose();
        }

        /// <summary>The server put the ship somewhere: the start of a flight or a correction. It counts at once.</summary>
        private void TakeServerPose()
        {
            var air = Game.Air;
            _poseSerial = air.PoseSerial;
            var at = Game.ScenePos(air.X, air.Y, air.Z);
            _pose = new AirPose(at.x, at.y, at.z, air.Yaw, 0f, 0f, air.Speed);
            _model.Reset(_pose);
            _sinceLook = float.MaxValue;
            _nextPose = 0f;
            _cameraKnown = false;
            ApproachFromHere();
        }

        /// <summary>The server's last word on the flight and what comes next may arrive in different frames. Until then ship and
        /// camera stand still; nobody falls out of the sky.</summary>
        /// <param name="dt">The time that counts as held: the frame's, and 0 for a second look in the same frame.</param>
        private bool HoldAfterTheFlight(float dt)
        {
            if (!_active)
            {
                return false;
            }

            _input = default;
            var next = FlightReleaseRule.Decide(Game.SpaceViewActive, Player.AwaitsGround, Game.InSpace, _held);
            if (next == FlightRelease.Keep)
            {
                _held += Game.AwaitingRespawnConfirm ? 0f : dt; // the choice of a respawn takes as long as it takes
                PlacePlayer();
                Show(0f);
                return true;
            }

            if (next == FlightRelease.ToGround && AwaitsParkedShip())
            {
                // The body is at its place already and lets the ground come; the picture stays up here until the film can take it.
                Player.RideShip();
                Game.PlayerPosition = Player.transform.position;
                _held += dt;
                Show(0f);
                return true;
            }

            Leave(next == FlightRelease.ToSpace);
            return false;
        }

        /// <summary>Looks once more, later in the same frame, whether the picture can be given away now.</summary>
        internal void LetGoIfReady() => HoldAfterTheFlight(0f);

        /// <summary>A landing whose film cannot begin yet, because the parked ship is not in the scene: a slow machine may need a few
        /// frames for it.</summary>
        private bool AwaitsParkedShip()
            => Entry is { Route: AirRoute.AirToGround } && _held < FlightReleaseRule.LongestHold
                && Game.Views.Transitions is { AirTouchdownReady: false };

        private void Leave(bool toSpace)
        {
            _active = false;
            _held = 0f;
            ForgetLanding();
            _sound?.Stop();
            Player.LeaveShip(toSpace);
            if (toSpace)
            {
                // The camera is no longer ours, and the space view draws its own ship.
                if (Entry != null && Entry.Space != null)
                {
                    Entry.Space.GiveCameraBackAt(Player.RestingEye, Player.BaseFov);
                }

                DropShip();
                return;
            }

            FxSpaceDust.Hide();
            if (Entry != null && Entry.Route == AirRoute.AirToGround)
            {
                // The landing film flies the parked hull from here. This one stays in its place until the film shows that.
                _hull?.SetDrawn(true);
                _lingers = true;
            }
            else
            {
                DropShip();
            }
        }

        private void DropShip()
        {
            _lingers = false;
            _hull?.Destroy();
            _hull = null;
        }

        private void LateUpdate()
        {
            if (!_lingers)
            {
                return;
            }

            bool filmRuns = Game.Views.Transitions is { Busy: true };
            if (filmRuns || Entry == null || Entry.Route != AirRoute.AirToGround) // it always ends by itself
            {
                DropShip();
            }
        }

        private void OnDestroy()
        {
            DropShip();
            _sound?.Stop();
        }

        // ---------------------------------------------------------------- one frame

        private void Fly(float dt)
        {
            FollowWorldAndSettings();
            bool frozen = Player.ControlFrozenByUi || Game.AwaitingRespawnConfirm;
            frozen |= TickPads();
            bool held = Entry != null && Entry.HoldsPilot;
            if (!frozen && InputMap.Down(InputAction.ToggleThirdPerson) && !VoiceChat.TalkKeyClaims(InputAction.ToggleThirdPerson))
            {
                LookFrom(!_firstPerson);
            }

            _input = frozen || held ? default : ReadPilot();
            MoveShip(dt, held);
            GoRoundTheWorld();
            PlacePlayer();
            Show(dt);
            SendPose();
            if (!frozen && !held)
            {
                TickLanding(_input, dt);
                TickClimb(_input, dt);
            }
        }

        private static AirInput ReadPilot()
            => new AirInput(InputMap.MoveYRaw(), InputMap.MoveXRaw(), InputMap.AirRise(),
                InputMap.LookX() * LookSpeed, -InputMap.LookY() * LookSpeed, InputMap.AirBoost());

        /// <summary>Another world has other heights, and a changed graphics level flies at other ones.</summary>
        private void FollowWorldAndSettings()
        {
            var of = (Game.WorldEpoch, Game.Circumference);
            if (_heights == null || of != _heightsOf)
            {
                _heightsOf = of;
                _heights = new FlightHeights(new AirGroundSource(Game), Game.Circumference);
                _sinceLook = float.MaxValue;
            }

            _model.Limits = Limits();
            _model.Calm = !FxKit.CameraMotion;
        }

        private void MoveShip(float dt, bool held)
        {
            OnOwnPath = DriveLiftOff(_input, dt, out var pose) || DriveLanding(_input, _ground, dt, out pose);
            if (OnOwnPath)
            {
                // A path of its own. The model follows, so the pilot can take over at any moment without a jerk.
                _pose = pose;
                _model.Reset(pose);
                _model.ViewPitch += dt > 0f ? _input.PitchDelta : 0f;
                if (!Landing)
                {
                    LookAtTheGround(dt); // a landing looks for itself
                }

                return;
            }

            if (held && Entry.Route is AirRoute.SpaceToAir or AirRoute.AirToSpace)
            {
                _input = new AirInput(GlideThrottle()); // behind the clouds of a dive and of a climb it goes straight on by itself
            }

            _pose = _model.Step(_input, _heights, HalfWidth, HalfLength, Game.Air.Ceiling,
                Game.FarSightNow, dt, LookSeconds);
            _ground = _model.Ground;
            _sinceLook = 0f;
        }

        /// <summary>The throttle that flies <see cref="AtmosphereFlightRules.EntrySpeed"/> here.</summary>
        private float GlideThrottle()
        {
            float cruise = AtmosphereFlightRules.MaxSpeed(_model.Limits, _model.HeightOverGround, Game.Air.ShipFactor) * AtmosphereFlightModel.CruiseShare;
            return Mathf.Clamp01(AtmosphereFlightRules.EntrySpeed / Mathf.Max(1f, cruise));
        }

        /// <summary>On a path that is not the model's nobody else measures the ground.</summary>
        private void LookAtTheGround(float dt)
        {
            _sinceLook += dt;
            if (_sinceLook >= LookSeconds)
            {
                _sinceLook = 0f;
                float yaw = _pose.Yaw * Mathf.Deg2Rad;
                _ground = _heights.Sample(_pose.X, _pose.Z, Mathf.Sin(yaw), Mathf.Cos(yaw), _pose.Speed, HalfWidth, HalfLength);
            }
        }

        /// <summary>After a long way in one direction the scene goes back by whole laps, all of it in this one frame.</summary>
        private void GoRoundTheWorld()
        {
            if (!LapShift.Wanted(_pose.X, _pose.Z, Game.Circumference, out float dx, out float dz) && !_approach.WantsHome(out dx, out dz))
            {
                return;
            }

            var delta = new Vector3(dx, 0f, dz);
            _pose = new AirPose(_pose.X + dx, _pose.Y, _pose.Z + dz, _pose.Yaw, _pose.Pitch, _pose.Bank, _pose.Speed);
            _model.ShiftBy(dx, dz);
            _approach.ShiftBy(dx, dz);
            _hull?.ShiftBy(delta);
            _cameraAt += delta;
            PlacePlayer(); // the chunks go to the copy that is nearest to the player
            Game.RepositionChunks();
            Game.Views.FarLand?.ShiftScene(delta);
            Game.Views.FlyingShips?.ShiftBy(delta);
            Game.Views.LandingRing?.ShiftBy(delta);
            FxKit.ClearWorldParticles();
        }

        /// <summary>The body sits in the ship, and everybody who asks for the player finds him there.</summary>
        private void PlacePlayer()
        {
            Player.RideShip();
            var at = new Vector3(_pose.X, _pose.Y, _pose.Z);
            Player.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, _pose.Yaw, 0f));
            Game.PlayerPosition = at;
            Game.PlayerYaw = _pose.Yaw;
            Game.PlayerVerticalVelocity = 0f;
        }

        /// <summary>Ten times a second, twice while hovering, behind every menu too: a silent ship would vanish for the others. In a
        /// pause the server hears nothing.</summary>
        private void SendPose()
        {
            if (Game.WorldPaused || Game.Network == null || Time.unscaledTime < _nextPose)
            {
                return;
            }

            bool still = _pose.Speed < StillSpeed && _input.Rise == 0f && Mathf.Abs(_input.YawDelta) < 0.01f && !OnItsOwnPath;
            _nextPose = Time.unscaledTime + (float)(1.0 / (still ? AtmosphereFlightRules.HoverPoseHz : AtmosphereFlightRules.PoseHz));
            Game.Network.SendFlightPose(_pose);
        }

        /// <summary>A landing or a lift-off sinks or climbs with hardly any speed over ground.</summary>
        private bool OnItsOwnPath => Landing || (Entry != null && Entry.Route == AirRoute.PadToAir);

        private AirFlightLimits Limits() => AtmosphereFlightRules.LimitsFor(Game.FlightTier, Game.Air.SmallBody);

        private static float LookSeconds => HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium ? 0.1f : 0.2f;

        private float HalfWidth => _hull?.HalfWidth ?? 4f;

        private float HalfLength => _hull?.HalfLength ?? 6f;

        /// <summary>How well the active ship turns, as in space.</summary>
        private float Handling()
        {
            foreach (var ship in Game.OwnedShips ?? Array.Empty<NetOwnedShip>())
            {
                if (ship.Active)
                {
                    return ship.Handling > 0f ? ship.Handling : Game.Content?.GetShip(ship.Type)?.Handling ?? 1f;
                }
            }

            return 1f;
        }
    }
}
