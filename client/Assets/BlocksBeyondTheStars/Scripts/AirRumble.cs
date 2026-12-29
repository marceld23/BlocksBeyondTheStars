// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Client.Feel;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A ship shaken by the air (#4804): the dive into an atmosphere, the landing film in space and a flight through bad weather.
    /// <see cref="AirFeel"/> and <see cref="AirShake"/> say how strong; this view hands it to the camera, the hull, the gamepad and
    /// the ears. It never touches the ship's pose, speed or course. While the world stands still nothing shakes, buzzes or roars.
    /// </summary>
    [DefaultExecutionOrder(60)] // after the dive and the flight have moved on
    public sealed class AirRumble : MonoBehaviour
    {
        public GameBootstrap Game;

        /// <summary>The shares of the camera's widest shake at full strength: a dive is short, a storm can last.</summary>
        private const float DiveShake = 0.3f;
        private const float WeatherShake = 0.2f;

        /// <summary>Seconds in which everything falls silent when the world stops.</summary>
        private const float HushSeconds = 0.2f;

        private readonly AirShake _shake = new AirShake();
        private readonly HeldLevel _film = new HeldLevel();
        private AirRumbleSound _sound;
        private bool _filmInAir;
        private string _diveBody = string.Empty;
        private float _diveThickness;
        private float _diveStrength;
        private float _open = 1f;
        private int _bumps;

        /// <summary>Where the own hull hangs beside its true place (blocks); zero while nothing shakes or the camera movement is
        /// switched off.</summary>
        public Vector3 HullLift { get; private set; }

        /// <summary>The turn of the own hull beside its true one.</summary>
        public Quaternion HullTurn { get; private set; } = Quaternion.identity;

        /// <summary>The storm over a body as the star map's weather knows it, 0..1; 0 without word of it.</summary>
        public static float StormOver(GameBootstrap game, string bodyId)
            => PlanetWeatherVisuals.TryBodyWeather(game, bodyId, out var weather) && weather != null ? AirFeel.Storm(weather.State, weather.Intensity) : 0f;

        /// <summary>The landing film in space shakes this strongly in this frame; <paramref name="inAir"/>: air roars around the hull.</summary>
        public void Film(float strength, bool inAir)
        {
            _film.Hold(strength, Time.frameCount);
            _filmInAir = inAir;
        }

        private void Awake() => _sound = new AirRumbleSound(transform);

        private void OnDisable()
        {
            _shake.Clear();
            _sound?.Stop();
            HullLift = Vector3.zero;
            HullTurn = Quaternion.identity;
        }

        private void Update()
        {
            if (Game == null)
            {
                return;
            }

            _open = Mathf.MoveTowards(_open, Game.WorldPaused ? 0f : 1f, Time.unscaledDeltaTime / HushSeconds);
            var now = Read();
            _shake.Step(Game.WorldDeltaTime, in now, Game.WorldSeed);
            float film = _film.At(Time.frameCount);
            float dive = Mathf.Max(_shake.Dive, film) * _open;
            float weather = _shake.Weather * _open;

            FxCamera.Hold(AirFeel.CameraLevel(dive, DiveShake));
            FxCamera.Hold(AirFeel.CameraLevel(weather, WeatherShake));
            PadRumble.Hold(Mathf.Max(0.35f * dive, 0.28f * weather), Mathf.Max(0.12f * dive, 0.1f * weather));
            SwayHull();
            Bump();

            bool air = film > _shake.Dive ? _filmInAir : _diveThickness > 0f;
            _sound.Set(air ? dive : 0f, weather);
        }

        /// <summary>What shakes the ship now.</summary>
        private AirShakeInput Read()
        {
            var entry = Game.Views.Entry;
            var route = entry != null ? entry.Route : AirRoute.None;
            ReadDive(route);
            bool still = !Game.Airborne || route is AirRoute.AirToGround or AirRoute.AirToSpace || Game.Views.AirFlight is { OnOwnPath: true };
            return new AirShakeInput(route, entry != null ? entry.Stage : AirStage.None, _diveStrength, AirFeel.GlowSeconds(_diveThickness),
                still ? 0f : WeatherAround(), still);
        }

        /// <summary>The air and the storm of the place dived at, read once when the dive begins: the weather may change while the
        /// clouds are closed, the dive does not.</summary>
        private void ReadDive(AirRoute route)
        {
            if (route != AirRoute.SpaceToAir)
            {
                _diveBody = string.Empty;
                return;
            }

            string id = Game.Air.EntryBodyId;
            if (_diveBody.Length > 0 || string.IsNullOrEmpty(id))
            {
                return;
            }

            _diveBody = id;
            _diveThickness = ThicknessOf(Game, id);
            _diveStrength = AirFeel.DiveStrength(_diveThickness, StormOver(Game, id));
        }

        /// <summary>How thick the air of a body of the star map is (<see cref="AirFeel.Thickness(Shared.Definitions.PlanetType, string, long)"/>).</summary>
        public static float ThicknessOf(GameBootstrap game, string bodyId)
        {
            string type = LandingPadChooser.FindStarMapBody(game, bodyId, out _)?.PlanetType;
            return AirFeel.Thickness(string.IsNullOrEmpty(type) ? null : game.Content?.GetPlanet(type), bodyId, game.WorldSeed);
        }

        private float WeatherAround()
        {
            var env = Game.Environment;
            var flight = Game.Views.AirFlight;
            if (env == null || env.SpaceSky || flight == null || flight.ShipTransform == null)
            {
                return 0f;
            }

            var planet = Game.Content?.GetPlanet(env.Biome ?? string.Empty);
            var around = new AirWeather
            {
                State = env.Weather,
                Intensity = Game.WeatherIntensity,
                Wind = Game.WindSpeed,
                Thickness = AirFeel.Thickness(env.AtmosphereDensity, planet),
                Speed = flight.Speed,
                Height = flight.HeightOverGround,
                Y = flight.Pose.Y,
                CloudBase = env.CloudBaseY,
                CloudTop = env.CloudTopY,
            };
            return AirFeel.WeatherStrength(in around);
        }

        /// <summary>The place and turn of the hull: a function of the shaking's clock alone, so in a pause it stands where it was.</summary>
        private void SwayHull()
        {
            float strength = FxKit.CameraMotion ? _shake.Strength * Mathf.Clamp01(FxKit.ScreenShake) : 0f;
            var sway = AirFeel.Sway(_shake.Time, Game.WorldSeed, strength);
            HullLift = new Vector3(0f, sway.Lift, 0f);
            HullTurn = Quaternion.Euler(sway.Pitch, sway.Yaw, sway.Roll);
            var flight = Game.Views.AirFlight;
            if (flight != null)
            {
                bool seen = !flight.FirstPerson; // from the cockpit the picture shakes, not the walls around the pilot
                flight.Sway(seen ? HullLift : Vector3.zero, seen ? HullTurn : Quaternion.identity);
            }
        }

        /// <summary>The thump of a bump, in the ears and in the hands; every third one makes the hull creak.</summary>
        private void Bump()
        {
            if (_shake.NewBump <= 0f)
            {
                return;
            }

            float force = _shake.NewBump * (0.4f + (0.6f * _shake.Strength));
            PadRumble.AirBump(force);
            ClientAudio.Instance?.Cue("air_bump", 0.7f * force);
            if (++_bumps % 3 == 0)
            {
                ClientAudio.Instance?.Cue("hull_creak", 0.5f * force);
            }
        }
    }
}
