// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>
    /// The numbers on the cockpit's displays, in the steps they are shown in: two readouts that are equal draw the same
    /// picture, so the view rebuilds the displays only when something on them changes.
    /// </summary>
    public readonly struct CockpitReadout : IEquatable<CockpitReadout>
    {
        /// <summary>What a display shows for a thing the ship does not have (no shield, no boost).</summary>
        public const int None = -1;

        /// <summary>Below this the hull display turns red.</summary>
        public const float HullWarnShare = 0.25f;

        private CockpitReadout(int speed, int throttle, int hull, bool hullLow, int shield, int boost, bool boosting, int pitch)
        {
            Speed = speed;
            Throttle = throttle;
            Hull = hull;
            HullLow = hullLow;
            Shield = shield;
            Boost = boost;
            Boosting = boosting;
            Pitch = pitch;
        }

        /// <summary>Speed as the flight instruments show it, whole numbers up to 999.</summary>
        public int Speed { get; }

        /// <summary>The helm's thrust in tenths, 0…10.</summary>
        public int Throttle { get; }

        /// <summary>Hull, shield and boost charge in percent; <see cref="None"/> when the ship has none.</summary>
        public int Hull { get; }

        public int Shield { get; }

        public int Boost { get; }

        public bool HullLow { get; }

        public bool Boosting { get; }

        /// <summary>The nose over (positive) or under the flight plane, degrees in steps of two.</summary>
        public int Pitch { get; }

        public static CockpitReadout Of(float speed, float throttle, float hull, float hullMax, float shield, float shieldMax,
            float boost, float boostMax, bool boosting, float noseUpDegrees)
            => new CockpitReadout(
                (int)Math.Round(Limit(speed, 0f, 999f)),
                (int)Math.Round(Limit(Math.Abs(throttle), 0f, 1f) * 10f),
                Percent(hull, hullMax),
                hullMax > 0f && hull < hullMax * HullWarnShare,
                Percent(shield, shieldMax),
                Percent(boost, boostMax),
                boosting,
                (int)Math.Round(Limit(noseUpDegrees, -90f, 90f) / 2f) * 2);

        /// <summary>Whole percent of a full bar; a last sliver still reads 1, never 0.</summary>
        internal static int Percent(float value, float max)
        {
            if (!(max > 0f))
            {
                return None;
            }

            float share = Limit(value / max, 0f, 1f);
            return share <= 0f ? 0 : Math.Max(1, (int)Math.Floor((share * 100f) + 0.001f));
        }

        private static float Limit(float value, float min, float max)
            => float.IsNaN(value) ? min : value < min ? min : value > max ? max : value;

        public bool Equals(CockpitReadout other)
            => Speed == other.Speed && Throttle == other.Throttle && Hull == other.Hull && HullLow == other.HullLow
               && Shield == other.Shield && Boost == other.Boost && Boosting == other.Boosting && Pitch == other.Pitch;

        public override bool Equals(object? obj) => obj is CockpitReadout other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Speed, Throttle, Hull, HullLow, Shield, Boost, Boosting, Pitch);

        public static bool operator ==(CockpitReadout a, CockpitReadout b) => a.Equals(b);

        public static bool operator !=(CockpitReadout a, CockpitReadout b) => !a.Equals(b);
    }
}
