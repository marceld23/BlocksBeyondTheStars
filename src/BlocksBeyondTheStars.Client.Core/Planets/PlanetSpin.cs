// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How far to turn a planet sphere about its axis so its lit side is its real day side (#2177). The local time at
    /// map longitude u is <c>timeOfDay + u</c> (the surface sky and the landing-pad map's day/night band use the same
    /// rule), so local noon sits at <c>u = 0.5 − timeOfDay</c>; that meridian must face the star.
    /// <para>Angles are azimuths in the sphere's parent XZ plane, <c>atan2(z, x)</c> in degrees. A Unity rotation of
    /// ψ degrees about +Y moves a direction's azimuth from φ to φ − ψ. <paramref name="seamDeg"/> and
    /// <paramref name="direction"/> describe the mesh: longitude u points at azimuth <c>seam + direction·u·360</c>
    /// (measured from the sphere mesh once by the caller).</para>
    /// </summary>
    public static class PlanetSpin
    {
        /// <summary>The map longitude (0..1) at local noon.</summary>
        public static double NoonLongitude(double timeOfDay)
        {
            double u = 0.5 - timeOfDay;
            return u - Math.Floor(u);
        }

        /// <summary>The yaw (degrees about +Y, 0..360) that turns the noon meridian toward the star at azimuth
        /// <paramref name="sunAzimuthDeg"/>.</summary>
        public static double YawDegrees(double timeOfDay, double sunAzimuthDeg, double seamDeg, double direction)
        {
            double noonAzimuth = seamDeg + Math.Sign(direction == 0 ? 1 : direction) * NoonLongitude(timeOfDay) * 360.0;
            double yaw = noonAzimuth - sunAzimuthDeg;
            yaw %= 360.0;
            return yaw < 0 ? yaw + 360.0 : yaw;
        }

        /// <summary>The azimuth a mesh longitude points at after a yaw — the inverse used by the tests and the
        /// pad-on-sphere placement.</summary>
        public static double AzimuthOf(double u, double yawDeg, double seamDeg, double direction)
        {
            double a = seamDeg + Math.Sign(direction == 0 ? 1 : direction) * u * 360.0 - yawDeg;
            a %= 360.0;
            return a < 0 ? a + 360.0 : a;
        }

        /// <summary>The map longitude (0..1) at an azimuth after a yaw: the inverse of <see cref="AzimuthOf"/>.</summary>
        public static double LongitudeAt(double azimuthDeg, double yawDeg, double seamDeg, double direction)
        {
            double u = Math.Sign(direction == 0 ? 1 : direction) * (azimuthDeg + yawDeg - seamDeg) / 360.0;
            u -= Math.Floor(u);
            return u < 1.0 ? u : 0.0;
        }

        /// <summary>The map coordinates (v = 0 the south pole) of the point of the unturned globe that lies in the direction
        /// (x, y, z) from its middle; a pole and no direction at all give longitude 0.</summary>
        public static void MapPointOf(double x, double y, double z, double seamDeg, double direction, out double u, out double v)
        {
            double flat = Math.Sqrt((x * x) + (z * z));
            v = 0.5 + (Math.Atan2(y, flat) / Math.PI);
            u = flat > 1e-9 ? LongitudeAt(Math.Atan2(z, x) * 180.0 / Math.PI, 0.0, seamDeg, direction) : 0.0;
        }

        /// <summary>Which way on the map (degrees, 0 = north = +Z, 90 = east = +X) the direction (dx, dy, dz) runs over the
        /// unturned globe's point (x, y, z). False when it points straight at the ground or away from it, or over a pole.</summary>
        public static bool TryMapHeading(double x, double y, double z, double dx, double dy, double dz, double direction, out double headingDeg)
        {
            headingDeg = 0.0;
            double length = Math.Sqrt((x * x) + (y * y) + (z * z));
            double flat = Math.Sqrt((x * x) + (z * z));
            if (length < 1e-9 || flat < length * 1e-6)
            {
                return false;
            }

            double cosAz = x / flat, sinAz = z / flat, sinEl = y / length, cosEl = flat / length;
            double north = (-sinEl * cosAz * dx) + (cosEl * dy) - (sinEl * sinAz * dz);
            double east = Math.Sign(direction == 0 ? 1 : direction) * ((-sinAz * dx) + (cosAz * dz));
            double along = Math.Sqrt((north * north) + (east * east));
            if (along < 0.05 * Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz)) || along < 1e-9)
            {
                return false;
            }

            headingDeg = Math.Atan2(east, north) * 180.0 / Math.PI;
            headingDeg = headingDeg < 0 ? headingDeg + 360.0 : headingDeg;
            return true;
        }
    }
}
