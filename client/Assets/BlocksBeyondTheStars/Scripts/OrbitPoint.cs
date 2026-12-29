// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Flight;
using BlocksBeyondTheStars.Shared.World;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where a climb comes out in space (#4798): over the land the ship just left, on the globe as it is turned at this hour,
    /// with the nose away from it.</summary>
    public static class OrbitPoint
    {
        private const float Height = 30f;           // over the ground of the globe; a long ship and the camera behind it need more
        private const float SteepestPitch = 45f;    // looking straight up nobody finds his way

        private static Vector3 Home => new Vector3(SystemBodyLayout.HomeX, SystemBodyLayout.HomeY, SystemBodyLayout.HomeZ);

        /// <summary>The place in orbit over the world column (<paramref name="x"/>, <paramref name="z"/>), on any lap round the world.
        /// Null without a star map: then the server takes the place straight over the planet.</summary>
        /// <param name="yaw">The heading of the ship, kept where "away from the planet" is straight up.</param>
        public static OrbitPose? Above(GameBootstrap game, float x, float z, float yaw)
        {
            if (LandingPadChooser.FindStarMapBody(game, game.StarMap?.ActiveLocationId, out _) is not { } home)
            {
                return null;
            }

            var (u, v) = DivePoint.ToGlobe(x, z, game.Circumference);
            var way = PlanetWeatherVisuals.LocalPoint(u, v).normalized;
            if (PlanetWeatherVisuals.TryBodyWeather(game, home.Id, out var weather)) // without one the scene does not turn the globe either
            {
                var planet = game.Content?.GetPlanet(home.PlanetType ?? string.Empty);
                way = PlanetWeatherVisuals.Turn(PlanetWeatherVisuals.TimeOfDay(game, weather, planet), SpaceView.HomeToStar(home)) * way;
            }

            int around = BodySize.CircumferenceOf(home, home.Id, home.Kind, home.PlanetType, game.Circumference);
            float radius = SystemBodyLayout.HomeDiameter(BodySize.VisibleDiameterOf(home, around)) * 0.5f;
            float ship = game.Views.AirFlight != null ? game.Views.AirFlight.HullRadius : 0f;
            var at = Home + (way * (radius + Mathf.Clamp(ship * 2.5f, Height, AtmosphereFlightRules.OrbitShellMax)));
            bool upright = new Vector2(way.x, way.z).sqrMagnitude < 1e-4f;
            return new OrbitPose(at.x, at.y, at.z, upright ? yaw : Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
        }

        /// <summary>How far the nose of a ship at this place of the scene points up (negative) or down, away from the planet it climbed
        /// from; the yaw comes with the place.</summary>
        internal static float PitchAway(Vector3 at)
        {
            var way = (at - Home).normalized;
            return Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) * Mathf.Rad2Deg, -SteepestPitch, SteepestPitch);
        }
    }
}
