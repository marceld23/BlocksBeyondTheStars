// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where a dive goes and how the ship flies into it.</summary>
    public readonly struct DiveStart
    {
        public DiveStart(string bodyId, string bodyName, float x, float z, float yaw, bool firstPerson)
        {
            BodyId = bodyId;
            BodyName = bodyName;
            X = x;
            Z = z;
            Yaw = yaw;
            FirstPerson = firstPerson;
        }

        public string BodyId { get; }
        public string BodyName { get; }

        /// <summary>The world column the ship dives at.</summary>
        public float X { get; }

        public float Z { get; }

        /// <summary>Degrees, 0 = +Z.</summary>
        public float Yaw { get; }

        public bool FirstPerson { get; }
    }

    /// <summary>
    /// The ways between space, air and ground without a black screen (#4793): the glow and the clouds of a dive, the clouds of a
    /// climb, the pilot's own lift-off, and the handover to the landing film. <see cref="AirRouteRun"/> and
    /// <see cref="EntryReadiness"/> decide; this component tells them what happens, asks the server and shows it.
    /// </summary>
    [DefaultExecutionOrder(50)] // after the player and the flight view have taken the server's word, before the loading screen asks
    public sealed class AtmosphereEntry : MonoBehaviour
    {
        public GameBootstrap Game;
        public Camera Camera;

        /// <summary>The flight view, read in <see cref="Start"/>: the rig adds it after this component.</summary>
        public SpaceView Space;

        private const float LongestStep = 0.25f;     // a browser that stood still for a second has not waited for a second
        private const float Heat = 0.55f, CalmHeat = 0.35f;
        private const float HeatDown = 0.46f;        // per second: out before the clouds are closed
        private const float BodyGone = 0.98f;        // the clouds are as good as closed
        private const float SpaceMotion = 60f;       // the clouds pass a ship that hardly moves in space
        private const float ThinAir = 0.1f;          // hardly a cloud over this world
        private const float ReachPerSecond = 20f;    // the bow of a long ship comes out of the clouds, once the body is hidden

        private readonly AirRouteRun _run = new AirRouteRun();
        private readonly EntryReadiness _ready = new EntryReadiness();
        private EntryCloudBank _bank;
        private RingWidget _ring;
        private NetworkClient _heard;
        private OrbitPose? _orbit;
        private float _drop;
        private float _heat;
        private bool _glows;
        private string _hiddenBody;
        private float _reach;     // how far beyond the ship the clouds close
        private Vector3 _motion;
        private EntryVeilStyle _style;
        private bool _flew;       // the server's word of the last frame
        private bool _switching;
        private bool _over;       // the last frame was one over a planet already
        private bool _banked;     // the clouds of a dive are closed, or open over its world
        private bool _refused;    // no climb, no lift-off
        private bool _setDown;    // the server has put the player somewhere since the way began

        public AirRoute Route => _run.Route;

        public AirStage Stage => _run.Stage;

        /// <summary>Seconds in this stage; it stands still in a paused world.</summary>
        public float StageTime => _run.StageTime;

        /// <summary>One of the ways is running.</summary>
        public bool Active => Route != AirRoute.None;

        /// <summary>A dive that still plays in the space scene: it flies the ship there.</summary>
        public bool OwnsFlight => Route == AirRoute.SpaceToAir && Stage != AirStage.Returning && Game.SpaceViewActive;

        /// <summary>The ship glides straight on without the pilot.</summary>
        public bool HoldsPilot => !_run.PilotSteers;

        /// <summary>A dive that can still be broken off.</summary>
        public bool CanTurnBack => _run.Diving && !OwnsWorldChange;

        /// <summary>This change of world needs no loading screen and no landing film. Only the server's word counts: it may move the
        /// player before the clouds are closed, or while the client is turning back.</summary>
        public bool OwnsWorldChange => Game.Air.EntryPhase == EntryPhases.Switching || Game.Air.Airborne;

        /// <summary>The space view ends without a descent.</summary>
        public bool OwnsSpaceExit => OwnsWorldChange;

        /// <summary>The flight in space is closed, but nobody flies over the planet yet: the space view stays behind the closed clouds, so
        /// there is no frame in which the player stands in the new world. When the server falls silent, the end of the wait ends this too.</summary>
        public bool HoldsSpaceExit => Game.Air.AwaitsFlight;

        /// <summary>A climb whose clouds are not closed yet: the space view waits.</summary>
        public bool HoldsSpaceView => Route == AirRoute.AirToSpace && Stage == AirStage.Closing;

        /// <summary>How far the finished land reaches (blocks).</summary>
        public float FinishedRadius => Game.FarSightNow;

        /// <summary>The fastest a ship may fly without overtaking the finished land.</summary>
        public float SpeedCap(float top) => EntryReadiness.SpeedCap(FinishedRadius, top);

        /// <summary>The dive was asked for: glow, then clouds.</summary>
        public void BeginDive(DiveStart start)
        {
            if (Begin(AirRoute.SpaceToAir, GlowSecondsFor(start.BodyId)) && LandingPadChooser.FindStarMapBody(Game, start.BodyId, out _) is { } body)
            {
                Game.Views.FarLand?.Aim(body, start.X, start.Z);
            }
        }

        /// <summary>Up into orbit: closes the clouds, then asks the server. Null leaves the place in orbit to the server.</summary>
        public void BeginClimb(OrbitPose? pose)
        {
            if (Begin(AirRoute.AirToSpace))
            {
                _orbit = pose;
            }
        }

        /// <summary>The pilot's own lift-off was asked for.</summary>
        public void BeginLiftOff() => Begin(AirRoute.PadToAir);

        /// <summary>The ship hangs <paramref name="drop"/> blocks over its place: the landing film takes over from there.</summary>
        public void BeginGround(float drop)
        {
            if (Begin(AirRoute.AirToGround))
            {
                _drop = drop;
            }
        }

        /// <summary>Broken off or refused. Without a running way it does nothing, and a dive that has arrived goes on: its clouds only
        /// open.</summary>
        public void TurnBack()
        {
            if (Route != AirRoute.SpaceToAir || !Game.Air.Airborne)
            {
                _run.Abort();
            }
        }

        /// <summary>How long a dive into this body glows: the thicker its air, the longer (#4804).</summary>
        private float GlowSecondsFor(string bodyId) => AirFeel.GlowSeconds(AirRumble.ThicknessOf(Game, bodyId));

        private bool Begin(AirRoute route, float glowSeconds = AirRouteRun.UsualGlowSeconds)
        {
            if (!_run.Begin(route, glowSeconds))
            {
                return false;
            }

            _refused = _setDown = false;
            return true;
        }

        private void Start()
        {
            Space = GetComponent<SpaceView>();
            _bank = gameObject.AddComponent<EntryCloudBank>();
            _bank.Game = Game;
        }

        private void OnDestroy() => StopListening();

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            Listen();
            float dt = Mathf.Min(Game.CanFlyOverPlanets ? Game.WorldDeltaTime : Time.deltaTime, LongestStep);
            FollowServer();
            TakeOverFlight();
            StepReadiness(dt);
            StepRoute(dt);
            if (Game.Airborne && !Game.WorldReady && (Route != AirRoute.SpaceToAir || _ready.WorldReady))
            {
                Game.NotifyWorldReady();
            }

            _over = Game.Airborne;
            ShowGlow(dt);
            HideBody();
            ShowBank(dt);
            ShowWait();
        }

        private void Listen()
        {
            if (ReferenceEquals(_heard, Game.Network))
            {
                return;
            }

            StopListening();
            _heard = Game.Network;
            if (_heard != null)
            {
                _heard.AirborneStateReceived += OnAirborne;
                _heard.RespawnNoticeReceived += OnSetDown;
            }
        }

        private void StopListening()
        {
            if (_heard != null)
            {
                _heard.AirborneStateReceived -= OnAirborne;
                _heard.RespawnNoticeReceived -= OnSetDown;
                _heard = null;
            }
        }

        /// <summary>"No" is the state the player is in already, with a reason.</summary>
        private void OnAirborne(AirborneState m)
            => _refused |= Route == AirRoute.PadToAir ? !m.Active : Route == AirRoute.AirToSpace && m.Active && !string.IsNullOrEmpty(m.Reason);

        private void OnSetDown(RespawnNotice m) => _setDown = true;

        private void FollowServer()
        {
            var air = Game.Air;
            if (!Game.CanFlyOverPlanets)
            {
                _run.Abort(); // disconnected
            }

            bool switching = air.EntryPhase == EntryPhases.Switching;
            if (switching && !_switching)
            {
                _run.WorldChanges();
            }

            _switching = switching;
            if (air.Airborne && !_flew && air.Source != AirborneSources.LiftOff && Route != AirRoute.PadToAir)
            {
                _run.Arrive();
            }

            _flew = air.Airborne;
        }

        /// <summary>The player's frame may have come before the space view closed: the ship over the planet is there in this frame all
        /// the same, so there is no picture without one.</summary>
        private void TakeOverFlight()
        {
            if (Game.Airborne && Game.Views.AirFlight is { ShipTransform: null } flight)
            {
                flight.RunFrame();
            }
        }

        private void StepReadiness(float dt)
        {
            bool banked = Route == AirRoute.SpaceToAir && Stage is AirStage.Waiting or AirStage.Thinning;
            if (banked && !_banked)
            {
                _ready.Reset(Game.Air.EntryWords);
            }

            _banked = banked;
            if (!banked)
            {
                return;
            }

            var far = Game.FarView;
            _ready.Tick(dt, new EntryProgress
            {
                WorldOpen = Game.Airborne && _over, // the sight is measured before this: in the first frame it is still the one from space
                Words = Game.Air.EntryWords,
                ReadyRadius = FinishedRadius,
                WantedRadius = far == null ? 0f : far.ActiveRange > 0 ? far.ActiveRange : Game.FarViewBlocksNow,
            });
            if (_ready.SayWait)
            {
                Game.Views.Vega?.SayLocal("vega.hint.air_wait", keepInLog: false);
            }

            if (_ready.GiveUp && !Game.Air.Airborne)
            {
                Game.Network?.SendCancelEntry();
                Game.Views.Vega?.SayLocal("vega.hint.air_back", keepInLog: false);
                Game.Air.GiveUpEntry(); // no world changes any more: what comes next has its usual loading screen
                _run.Abort();
            }
        }

        private void StepRoute(float dt)
        {
            var director = Game.Views.Transitions;
            LetGoOfFlight();
            _run.Tick(dt, new AirRouteInput
            {
                Airborne = Game.Air.Airborne,
                InSpaceView = Game.SpaceViewActive,
                WorldChanges = OwnsWorldChange,
                BankDensity = _ready.Density,
                Refused = _refused,
                SetDown = _setDown && !Game.RespawnTarget.HasValue && Game.Views.AirFlight is not { HoldsCamera: true }, // the body stands there
                FilmRuns = director != null && director.Busy,
            });
            _refused = false;
            if (_run.TakeAsk())
            {
                if (Route == AirRoute.SpaceToAir)
                {
                    Game.Network?.SendEntryCoverClosed();
                }
                else
                {
                    Game.Network?.SendClimbToOrbit(_orbit);
                }
            }

            if (_run.NoAnswer)
            {
                Game.ShowMessage(Loc("ui.air.no_answer", "That did not work. Just try again."));
            }

            if (_run.WantsFilm && director != null && director.BeginAirTouchdown(_drop))
            {
                _run.FilmBegan();
            }
        }

        /// <summary>The flight holds its picture until the parked ship stands in the scene, and that may have happened after the player's
        /// frame: it lets go in this one, so nobody sees two ships.</summary>
        private void LetGoOfFlight()
        {
            if (Route == AirRoute.AirToGround && !Game.Airborne && Game.Views.AirFlight is { HoldsCamera: true } flight)
            {
                flight.LetGoIfReady();
            }
        }

        /// <summary>The glow is full half-way through its time, and goes out behind the closing clouds.</summary>
        private void ShowGlow(float dt)
        {
            bool glow = OwnsFlight && Stage == AirStage.Glow;
            _heat = !Game.SpaceViewActive ? 0f
                : !glow ? Mathf.MoveTowards(_heat, 0f, HeatDown * dt)
                : FxKit.ReduceFlashes ? CalmHeat : Mathf.MoveTowards(_heat, Heat, Heat / (0.5f * _run.GlowSeconds) * dt);
            if (Space != null && (_heat > 0f || _glows))
            {
                _glows = _heat > 0f;
                Space.EntryGlow(_heat);
            }
        }

        private void ShowBank(float dt)
        {
            if (_run.Density > 0f)
            {
                ReadVeil();
                CloseRoundShip(dt);
            }

            _bank.Show(_run.Density, _style, _motion);
        }

        /// <summary>The body the ship dives into is before the clouds' far end when the ship is long, so it goes once they are closed, and
        /// is back before they open.</summary>
        private void HideBody()
        {
            string hide = OwnsFlight && _run.Density >= BodyGone ? Game.Air.EntryBodyId : null;
            if (hide != _hiddenBody && Space != null)
            {
                if (_hiddenBody != null)
                {
                    Space.EntryHideBody(_hiddenBody, false);
                }

                if (hide != null)
                {
                    Space.EntryHideBody(hide, true);
                }

                _hiddenBody = hide;
            }
        }

        /// <summary>What the clouds are made of here and how the ship moves through them. Between two worlds, and in space after a
        /// climb, they stay as they were.</summary>
        private void ReadVeil()
        {
            if (Game.SpaceViewActive)
            {
                if (Space == null)
                {
                    return;
                }

                _motion = Space.EntryNose() * SpaceMotion;
                if (Route == AirRoute.SpaceToAir)
                {
                    Colour(Space.EntryVeil(out _style));
                }
            }
            else if (Game.Airborne)
            {
                var flight = Game.Views.AirFlight;
                _motion = flight != null && flight.ShipTransform != null ? flight.ShipTransform.forward * flight.Speed
                    : Quaternion.Euler(0f, Game.Air.Yaw, 0f) * Vector3.forward * Game.Air.Speed;
                ReadWorldVeil(flight);
            }
        }

        private void ReadWorldVeil(AtmosphereFlight flight)
        {
            var env = Game.Environment;
            if (env == null)
            {
                return;
            }

            if (TransitionDirector.IsAirless(env))
            {
                if (Route != AirRoute.SpaceToAir) // a dive brings the dust of its ground along
                {
                    _style = EntryVeilStyle.Dust;
                    var under = Game.PlayerPosition + (Vector3.down * (flight != null ? flight.HeightOverGround : 0f));
                    Colour(ShipCinematicFx.GroundColor(Game, new Vector3i(Mathf.FloorToInt(under.x), Mathf.FloorToInt(under.y), Mathf.FloorToInt(under.z))) * 0.6f);
                }

                return;
            }

            _style = env.CloudDensity < ThinAir ? EntryVeilStyle.Haze : EntryVeilStyle.Clouds;
            var lit = CoverLook.DeckColour(env.CloudColor, -1, 0f, env.SunColor, CoverLook.DayOf(Game.LocalTimeOfDay),
                CloudDeck.Target(env.Weather, env.CloudDensity).Darken);
            Colour(new Color(lit.R, lit.G, lit.B));
        }

        private void Colour(Color bright) => _bank.Colours(bright, bright * 0.62f);

        /// <summary>The clouds close behind the ship, wherever the camera stands, and before the ground. While there is no ship to ask —
        /// between two worlds, and after the last word of a flight — they stay as they are.</summary>
        private void CloseRoundShip(float dt)
        {
            if (Camera == null)
            {
                return;
            }

            var eye = Camera.transform.position;
            if (Game.SpaceViewActive)
            {
                if (Space != null && Space.EntryShip(out var middle, out float size))
                {
                    var to = middle - eye;
                    float reach = EntryBankShape.Reach(to.magnitude, size);
                    _reach = Route == AirRoute.SpaceToAir && _hiddenBody == null ? Mathf.Min(reach, SystemBodyLayout.KeepOutMargin) // there it begins
                        : Mathf.MoveTowards(_reach, reach, ReachPerSecond * dt);
                    _bank.Close(to, size, Mathf.Max(EntryBankShape.LeastInSpace, to.magnitude + _reach), EntryBankShape.NoGround);
                }

                return;
            }

            var flight = Game.Views.AirFlight;
            var ship = flight != null ? flight.ShipTransform : null;
            if (ship != null)
            {
                var to = ship.position + (Vector3.up * (flight.HullHeight * 0.5f)) - eye;
                _reach = EntryBankShape.Reach(to.magnitude, flight.HullRadius);
                _bank.Close(to, flight.HullRadius, Mathf.Max(EntryBankShape.LeastInAir, to.magnitude + _reach),
                    EntryBankShape.Depth(eye.y - ship.position.y, flight.HeightOverGround));
            }
        }

        /// <summary>The ring behind the clouds: how much of the world is there, or that another one comes first.</summary>
        private void ShowWait()
        {
            bool waits = OwnsFlight && Stage == AirStage.Waiting && Space != null && Space._ui != null;
            if (!waits)
            {
                if (_ring != null)
                {
                    _ring.Hide();
                }

                return;
            }

            if (_ring == null)
            {
                _ring = RingWidget.Create(Space._ui.transform);
            }

            var air = Game.Air;
            _ring.Show(air.LoadShare, air.EntryPhase == EntryPhases.Loading && air.EntryReason.Length > 0
                ? Game.ServerTokenText(air.EntryReason) : Loc("ui.air.dive_wait", "VEGA is looking for a way down …"));
        }

        private string Loc(string key, string fallback) => Game.Localizer != null ? Game.Localizer.Get(key) : fallback;
    }
}
