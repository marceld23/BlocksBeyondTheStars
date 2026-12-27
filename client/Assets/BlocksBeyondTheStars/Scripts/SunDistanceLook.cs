// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The day level of a world by its distance from the star (#4720) on the light and on the sky. One share for both, taken from
    /// the light once a frame (<see cref="DistanceLight"/>): ground, water, plants, the far land and the haze it fades into stay
    /// in step, on every preset and in the browser. Only on the ground of a body — a station, a ship's cabin out in space and the
    /// flight view keep their own light.
    /// </summary>
    internal static class SunDistanceLook
    {
        /// <summary>Measurement switch (<see cref="LookProbe"/>): every world as bright as without a distance, <c>sundistance=off</c>.</summary>
        public static bool Off;

        /// <summary>The share in force, a factor on linear colours; 1 where distance changes nothing.</summary>
        internal static float Share { get; private set; } = 1f;

        /// <summary>The world light (composed in sRGB) under this world's day level. Sets <see cref="Share"/> for the sky.</summary>
        internal static Color OnLight(Color light, GameBootstrap game)
        {
            Color linear = light.linear;
            float level = !Off && AirLook.OnGround(game) ? game.Environment.DayLevel : 1f;
            Share = DistanceLight.Share(level, (0.2126f * linear.r) + (0.7152f * linear.g) + (0.0722f * linear.b));
            return Scaled(light);
        }

        /// <summary>A mist colour of the world's own (composed in sRGB) under the share in force.</summary>
        internal static Color OnMist(Color mist) => Scaled(mist);

        /// <summary>The colour times the share in LINEAR light; the same factor on the sRGB value would dim about twice as much.</summary>
        private static Color Scaled(Color srgb)
        {
            if (Mathf.Approximately(Share, 1f))
            {
                return srgb;
            }

            Color scaled = (srgb.linear * Share).gamma;
            scaled.a = srgb.a;
            return scaled;
        }
    }
}
