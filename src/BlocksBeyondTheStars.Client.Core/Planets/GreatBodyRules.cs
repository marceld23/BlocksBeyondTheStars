// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The one great body in the sky of a planet or moon: which of the system's real bodies it is, how wide it looks and how it
    /// crosses the sky. By its true distance almost every body is a dot, and a sky of dots has nothing in it to look at. So the
    /// most prominent one is drawn 16 to 28 degrees wide on a low path, where a player sees it without looking up, and one moon
    /// beside it gets a disc of its own. Everything follows from the world and the body, so a world keeps its sky from visit to
    /// visit. Nothing is invented (a system without another body keeps an empty sky) and only the picture knows about it: the
    /// light, the tides, the star map and every distance stay as they are.
    /// </summary>
    public static class GreatBodyRules
    {
        /// <summary>The apparent width of the great body and of the moon beside it, in degrees. A rock never looks like a world.</summary>
        public const float LeastWidth = 16f, MostWidth = 28f, MostRockWidth = 8f, LeastMoonWidth = 4f, MostMoonWidth = 6f;

        /// <summary>The highest point of the great body's path over the horizon, in degrees.</summary>
        public const float LeastPeak = 20f, MostPeak = 38f;

        /// <summary>How far it turns along the horizon from its rise to its set. Less than the small bodies do: a disc this wide that
        /// runs once around the horizon is a thrown ball, not a world.</summary>
        public const float LeastSweep = 70f, MostSweep = 100f;

        /// <summary>Half the width of the drawn sun and the sky that always stays free between the two discs, in degrees.</summary>
        public const float SunHalfWidth = 3f, SunGap = 5f;

        /// <summary>The distance (blocks) the sizes of <c>SkyBodiesView</c> are given for.</summary>
        public const float SizeDistance = 460f;

        /// <summary>Below this many rounds in a local day it hangs in the sky for days.</summary>
        private const float StillRate = 0.25f;

        private const float Degrees = (float)(Math.PI / 180.0);

        /// <summary>One of the other bodies of the system, as the pick needs it.</summary>
        public readonly struct Candidate
        {
            public Candidate(string id, bool moon, bool rock, float prominence)
            {
                Id = id;
                Moon = moon;
                Rock = rock;
                Prominence = prominence;
            }

            public string Id { get; }

            public bool Moon { get; }

            public bool Rock { get; }

            public float Prominence { get; }
        }

        /// <summary>The places in <paramref name="bodies"/> of the great body and of its companion, -1 for none. A world goes before
        /// every rock, however near the rock is; the companion is the most prominent moon left, else another world, never a
        /// rock.</summary>
        public static (int Great, int Companion) Pick(IReadOnlyList<Candidate> bodies)
        {
            int great = Best(bodies, -1, b => !b.Rock);
            great = great >= 0 ? great : Best(bodies, -1, _ => true);
            int companion = Best(bodies, great, b => b.Moon && !b.Rock);
            return (great, companion >= 0 ? companion : Best(bodies, great, b => !b.Rock));
        }

        private static int Best(IReadOnlyList<Candidate> bodies, int not, Func<Candidate, bool> fits)
        {
            int best = -1;
            for (int i = 0; i < bodies.Count; i++)
            {
                if (i == not || !fits(bodies[i]))
                {
                    continue;
                }

                // Two equally prominent ones: the id decides, not the order the star map happens to come in.
                float ahead = best < 0 ? 1f : bodies[i].Prominence - bodies[best].Prominence;
                if (ahead > 0f || (ahead == 0f && string.CompareOrdinal(bodies[i].Id, bodies[best].Id) < 0))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <summary>The width of the great body in the sky of <paramref name="world"/> (degrees); one that looks wider by its true size
        /// and distance, a moon's own planet, keeps that.</summary>
        public static float GreatWidth(string world, string body, bool rock, float trueWidth)
        {
            float roll = Roll(world, body, "width");
            float width = rock ? MostRockWidth * (0.75f + (0.25f * roll)) : LeastWidth + ((MostWidth - LeastWidth) * roll);
            return Math.Max(trueWidth, width);
        }

        /// <summary>The width of the moon beside it (degrees).</summary>
        public static float CompanionWidth(string world, string body, float trueWidth)
            => Math.Max(trueWidth, LeastMoonWidth + ((MostMoonWidth - LeastMoonWidth) * Roll(world, body, "width")));

        /// <summary>The highest elevation of the great body's middle (degrees). A wide one climbs at least so far that it goes down
        /// completely as well: only while it is out of sight may its path change.</summary>
        public static float Peak(string world, string body, float width)
            => Math.Max(LeastPeak + ((MostPeak - LeastPeak) * Roll(world, body, "peak")), (width * 0.5f) + 5f);

        public static float Sweep(string world, string body) => LeastSweep + ((MostSweep - LeastSweep) * Roll(world, body, "sweep"));

        /// <summary>The apparent width (degrees) of a sphere of the diameter <paramref name="size"/> at <see cref="SizeDistance"/>.</summary>
        public static float WidthOf(float size) => 2f * (float)Math.Asin(Math.Min(0.99f, size / (2f * SizeDistance))) / Degrees;

        /// <summary>The place in the cycle, -0.25 … 0.75, for a clock that runs from 0 to 1: 0 = the middle rises, 0.25 = highest, 0.5 =
        /// it sets. The bearing jumps back once in every cycle, and here it does so at the lowest point. (The small bodies jump at
        /// the horizon, where a wide disc is half in sight.)</summary>
        public static float Cycle(float clock)
        {
            float c = clock - (float)Math.Floor(clock);
            return c > 0.75f ? c - 1f : c;
        }

        /// <summary>The direction of the body's middle at the place <paramref name="cycle"/> of its cycle: east = +X, north = +Z, as every
        /// bearing of the sky.</summary>
        public static Vector3 Direction(float cycle, float bearing, float sweep, float peak)
        {
            double up = peak * Math.Sin(cycle * Math.PI * 2.0) * Degrees;
            double turn = (bearing + ((cycle - 0.25f) * sweep)) * Degrees;
            return new Vector3((float)(Math.Cos(up) * Math.Sin(turn)), (float)Math.Sin(up), (float)(Math.Cos(up) * Math.Cos(turn)));
        }

        /// <summary>Whether any of the disc can be over the horizon.</summary>
        public static bool InSight(float elevationSine, float width) => elevationSine > -Math.Sin(((width * 0.5f) + 1f) * Degrees);

        /// <summary>The time of day at which the middle of the body rises in this passage. It stands still while both clocks only run, so it
        /// tells one passage from the next, for which a new <see cref="TurnFromSun"/> is due; it also moves when somebody sets the
        /// clock or walks far around the world. For a body that hangs in the sky for days one turn counts for every hour, and the
        /// answer is always 0.</summary>
        public static float RiseHour(float cycle, float timeOfDay, float cyclesPerDay)
        {
            float hour = Math.Abs(cyclesPerDay) < StillRate ? 0f : timeOfDay - (cycle / cyclesPerDay);
            return hour - (float)Math.Floor(hour);
        }

        /// <summary>Whether two <see cref="RiseHour"/>s belong to different passages: the sun has moved by more than a degree and a half
        /// between them.</summary>
        public static bool OtherPassage(float riseHour, float before)
        {
            float apart = Math.Abs(riseHour - before);
            return Math.Min(apart, 1f - apart) > 0.004f;
        }

        /// <summary>
        /// How far the bearing is turned (degrees) for one whole passage over the sky, so that the disc never meets the sun: the
        /// smallest turn to either side that keeps them <see cref="SunGap"/> apart from the first rim of the body to the last.
        /// The passage is known in advance, because both only follow the clock, and one turn holds for all of it; so the body
        /// never swerves, and the next turn is chosen while it is under the horizon. <paramref name="cyclesPerDay"/> = how often it
        /// goes round in one local day (negative = backwards), <paramref name="sun"/> = the direction to the sun at a time of
        /// day.
        /// </summary>
        public static float TurnFromSun(float cycle, float timeOfDay, float cyclesPerDay, float bearing, float sweep, float peak,
            float width, Func<float, Vector3> sun)
        {
            var suns = new List<Vector3>();
            var cycles = new List<float>();
            Meetings(cycle, timeOfDay, cyclesPerDay, peak, width, sun, suns, cycles);
            float near = (width * 0.5f) + SunHalfWidth + SunGap, best = 0f, bestGap = -1f;
            for (int k = 0; k <= 90; k++)
            {
                float turn = ((k + 1) / 2) * 4f * ((k & 1) == 0 ? -1f : 1f); // 0, 4, -4, 8, -8 … 180
                float gap = 360f;
                for (int i = 0; i < suns.Count && gap > bestGap; i++)
                {
                    float along = Vector3.Dot(suns[i], Direction(cycles[i], bearing + turn, sweep, peak));
                    gap = Math.Min(gap, (float)Math.Acos(Math.Max(-1f, Math.Min(1f, along))) / Degrees);
                }

                if (gap > bestGap)
                {
                    (best, bestGap) = (turn, gap);
                }

                if (bestGap >= near)
                {
                    break;
                }
            }

            return best;
        }

        /// <summary>Every moment of the passage at which both the body and the sun are up.</summary>
        private static void Meetings(float cycle, float timeOfDay, float cyclesPerDay, float peak, float width, Func<float, Vector3> sun,
            List<Vector3> suns, List<float> cycles)
        {
            const int Steps = 96;
            bool still = Math.Abs(cyclesPerDay) < StillRate; // then every hour of the day counts at every place
            for (int i = 0; i <= Steps; i++)
            {
                float at = -0.25f + (i / (float)Steps);
                if (!InSight((float)Math.Sin(peak * Math.Sin(at * Math.PI * 2.0) * Degrees), width))
                {
                    continue;
                }

                for (int h = 0; h < (still ? 48 : 1); h++)
                {
                    float hour = still ? h / 48f : timeOfDay + ((at - cycle) / cyclesPerDay);
                    Vector3 toSun = sun(hour - (float)Math.Floor(hour));
                    if (toSun.Y > -0.08f)
                    {
                        suns.Add(toSun);
                        cycles.Add(at);
                    }
                }
            }
        }

        private static float Roll(string world, string body, string what)
            => (StableHashing.Mixed(world + "|" + body + "|great-" + what) >> 40) / (float)(1 << 24);
    }
}
