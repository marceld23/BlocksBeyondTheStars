// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The light under a ship that flies low over a planet in the dark or in fog (#4793). It is the suit lamp's own light, moved to
    /// the ship: every shader that knows the lamp shows it, so it works on every graphics level and in the browser.</summary>
    [DefaultExecutionOrder(200)] // after the suit lamps, whose place it takes
    public sealed class LandingLight : MonoBehaviour
    {
        private const float UnderHull = 0.3f; // its place over the underside: at the touchdown it must not lie under the ground

        private static readonly int SunDirId = Shader.PropertyToID("_Sc_SunDir");
        private static readonly int FogId = Shader.PropertyToID("_Sc_Fog");

        public GameBootstrap Game;

        private bool _on;
        private float _shown; // 0..1, eased
        private bool _lit;    // the shaders have it

        private void LateUpdate()
        {
            var flight = Game != null && Game.Airborne ? Game.Views.AirFlight : null;
            var ship = flight != null ? flight.ShipTransform : null;
            if (ship == null)
            {
                Dark();
                return;
            }

            float height = flight.HeightOverGround;
            Vector4 fog = Shader.GetGlobalVector(FogId);
            float haze = LandingLightRules.WeatherHaze(fog.w > 0.5f, fog.y, Game.HazeSightNow);
            _on = LandingLightRules.Wanted(_on, height, Shader.GetGlobalVector(SunDirId).y, haze);
            _shown = Mathf.MoveTowards(_shown, _on ? 1f : 0f, Time.deltaTime / LandingLightRules.EaseSeconds);
            if (_shown <= 0f)
            {
                Dark();
                return;
            }

            // By the heading alone: a ship that leans into a turn does not swing its light across the land.
            var ahead = Quaternion.Euler(LandingLightRules.DownDegrees, ship.eulerAngles.y, 0f) * Vector3.forward;
            Headlamp.PublishLanding(ship.position + (Vector3.up * UnderHull), ahead, LandingLightRules.Range, LandingLightRules.Power(height) * _shown);
            _lit = true;
        }

        private void OnDisable() => Dark();

        private void Dark()
        {
            _on = false;
            _shown = 0f;
            if (_lit)
            {
                _lit = false;
                Headlamp.ClearLanding();
            }
        }
    }
}
