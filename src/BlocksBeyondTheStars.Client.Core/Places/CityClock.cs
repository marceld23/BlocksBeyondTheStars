// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One of the four dials of a clock tower: the outward normal of its wall (+X, −X, +Z or −Z) and the direction
    /// that is "right" for somebody standing outside in front of it, looking at it — so a hand turns clockwise on every face,
    /// the faces opposite each other mirrored.</summary>
    public readonly struct ClockFace
    {
        public ClockFace(int normalX, int normalZ)
        {
            NormalX = normalX;
            NormalZ = normalZ;
        }

        /// <summary>The outward normal of the wall, X part (−1, 0 or 1).</summary>
        public int NormalX { get; }

        /// <summary>The outward normal of the wall, Z part (−1, 0 or 1).</summary>
        public int NormalZ { get; }

        /// <summary>The viewer's right, X part: the viewer looks along −normal with +Y up, and Unity's right is
        /// up × forward — (−normalZ, 0, normalX).</summary>
        public int RightX => -NormalZ;

        /// <summary>The viewer's right, Z part (see <see cref="RightX"/>).</summary>
        public int RightZ => NormalX;
    }

    /// <summary>
    /// The running clock of a city's clock tower (#4211), Unity-free so the headless tests pin every number; the Unity view
    /// (<c>PlaceClockView</c>) only draws. The server sends a place point of kind <see cref="PlacePointKinds.Clock"/> at the cell
    /// in the exact centre of the tower's head — a closed 5×5×5 cube — and the client hangs a dial on each of the four flat
    /// faces around it, <see cref="FaceDistance"/> blocks from the centre of that cell.
    /// <list type="bullet">
    /// <item><b>Time.</b> The hands follow the HUD's clock (<c>GameBootstrap.LocalTimeOfDay</c>): the server's day fraction
    /// shifted by the player's longitude (<see cref="LocalTimeOfDay"/>), so tower and HUD always read the same — a tower is never
    /// more than a street away. 0 is midnight, 0.5 noon; a planet day has 24 hours.</item>
    /// <item><b>Hands.</b> A twelve-hour dial: the hour hand turns twice per planet day, midnight and noon straight up; the
    /// minute hand once per planet hour. Angles are degrees clockwise from twelve, as seen from outside.</item>
    /// <item><b>Season ring.</b> A thin ring round the face in the season's colour — the HUD's own season colours (spring
    /// green, summer yellow, autumn orange, winter pale blue; the tropics' wet and dry season too), a neutral grey on a world
    /// without seasons — with a small marker for how far the season is, where that is known.</item>
    /// </list>
    /// </summary>
    public static class CityClock
    {
        /// <summary>Blocks from the centre of the marker cell to each dial plane (the head is 5 blocks wide).</summary>
        public const float FaceDistance = 2.5f;

        /// <summary>How far in front of the wall a dial sits (a hair, so it never flickers into the wall).</summary>
        public const float DialLift = 0.06f;

        /// <summary>The dial's diameter in blocks — it fits the plain 3×3 dial plate of each face.</summary>
        public const float DialDiameter = 2.9f;

        /// <summary>Hours per planet day.</summary>
        public const int HoursPerDay = 24;

        /// <summary>The four faces, in a fixed order: +X, −X, +Z, −Z.</summary>
        public static readonly ClockFace[] Faces =
        {
            new ClockFace(1, 0),
            new ClockFace(-1, 0),
            new ClockFace(0, 1),
            new ClockFace(0, -1),
        };

        /// <summary>The time of day (0..1) at a place on world X <paramref name="worldX"/> of a world of
        /// <paramref name="circumference"/>: the server's global day fraction <paramref name="globalTimeOfDay"/> shifted by the
        /// longitude — the HUD clock's rule. Scene and canonical X give the same answer (they differ by whole circumferences).
        /// A circumference of 0 or less means no longitude shift.</summary>
        public static float LocalTimeOfDay(float globalTimeOfDay, double worldX, int circumference)
        {
            double t = globalTimeOfDay + (circumference > 0 ? worldX / circumference : 0d);
            return (float)Repeat01(t);
        }

        /// <summary>The hour hand's angle (degrees clockwise from twelve, 0..360) at <paramref name="timeOfDay"/> (0..1): two
        /// turns per day, straight up at midnight and at noon.</summary>
        public static float HourAngle(float timeOfDay) => (float)(Repeat01(timeOfDay * 2d) * 360d);

        /// <summary>The minute hand's angle (degrees clockwise from twelve, 0..360): one turn per planet hour.</summary>
        public static float MinuteAngle(float timeOfDay) => (float)(Repeat01(timeOfDay * HoursPerDay) * 360d);

        /// <summary>A hand at <paramref name="angleDegrees"/> (clockwise from twelve) as a direction in the dial's plane, seen
        /// from outside: X to the viewer's right, Y up. Twelve is (0, 1), three is (1, 0).</summary>
        public static (float X, float Y) HandDirection(float angleDegrees)
        {
            double a = angleDegrees * Math.PI / 180d;
            return ((float)Math.Sin(a), (float)Math.Cos(a));
        }

        /// <summary>The same direction in the world for the dial on <paramref name="face"/>: the viewer's right times X plus
        /// up times Y.</summary>
        public static (float X, float Y, float Z) HandWorldDirection(ClockFace face, float angleDegrees)
        {
            var (x, y) = HandDirection(angleDegrees);
            return (face.RightX * x, y, face.RightZ * x);
        }

        /// <summary>The centre of the dial plane of <paramref name="face"/> for the marker cell (<paramref name="cellX"/>,
        /// <paramref name="cellY"/>, <paramref name="cellZ"/>): the cell's centre plus the outward normal times
        /// <see cref="FaceDistance"/> — the wall's outer surface; the dial itself sits <see cref="DialLift"/> further out.</summary>
        public static (double X, double Y, double Z) FaceCentre(int cellX, int cellY, int cellZ, ClockFace face)
            => (cellX + 0.5 + (face.NormalX * FaceDistance), cellY + 0.5, cellZ + 0.5 + (face.NormalZ * FaceDistance));

        /// <summary>The season the ring shows for the player's season reading — the HUD's (<see cref="SeasonLook.DisplaySeason"/>):
        /// empty on a world without seasons.</summary>
        public static string RingSeason(WorldEnvironment? env) => env == null ? string.Empty : SeasonLook.DisplaySeason(env);

        /// <summary>The ring's colour (sRGB 0..1) for <paramref name="season"/> — the HUD season label's colours; a neutral grey
        /// for none.</summary>
        public static (float R, float G, float B) RingColour(string? season) => season switch
        {
            PlanetSeasons.Spring => Hex(0x9b, 0xe5, 0x8a),
            PlanetSeasons.Summer => Hex(0xff, 0xd2, 0x4a),
            PlanetSeasons.Autumn => Hex(0xff, 0x9a, 0x3c),
            PlanetSeasons.Winter => Hex(0xbf, 0xe6, 0xff),
            PlanetSeasons.Wet => Hex(0x6f, 0xd3, 0xc8),
            PlanetSeasons.Dry => Hex(0xe0, 0xc0, 0x70),
            _ => Hex(0x9a, 0x9a, 0x9a),
        };

        /// <summary>Whether the ring's marker shows how far the season is: the shown season is the server's own (not the
        /// tropics' wet or dry season, which follows another curve) on a planet whose year turns (not a one-season world).</summary>
        public static bool ShowsProgress(WorldEnvironment? env)
        {
            if (env == null || string.IsNullOrEmpty(env.Season) || env.SeasonCycle == SeasonProfiles.OneCycle)
            {
                return false;
            }

            return SeasonLook.DisplaySeason(env) == env.Season;
        }

        /// <summary>The marker's angle on the ring (degrees clockwise from twelve) for the season's progress (0..1).</summary>
        public static float ProgressAngle(float progress) => Math.Max(0f, Math.Min(1f, progress)) * 360f;

        /// <summary>The key of a clock — its marker cell — for the view's dictionary (canonical cells, 20 bits of X and Z,
        /// 12 of Y).</summary>
        public static long KeyOf(int x, int y, int z)
            => ((long)(x & 0xFFFFF) << 32) | ((long)(z & 0xFFFFF) << 12) | (long)(y & 0xFFF);

        private static (float R, float G, float B) Hex(int r, int g, int b) => (r / 255f, g / 255f, b / 255f);

        private static double Repeat01(double t)
        {
            double r = t - Math.Floor(t);
            return r >= 1d ? 0d : r;
        }
    }
}
