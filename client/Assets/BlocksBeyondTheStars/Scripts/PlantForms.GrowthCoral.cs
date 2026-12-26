// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    public static partial class PlantForms
    {
        /// <summary>The most forked fingers of a finger coral. Together with thirteen fingers the dearest one stays below the
        /// triangle count of the richest plants (948).</summary>
        private const int MostForks = 5;

        /// <summary>A finger coral: nine to thirteen thick round fingers fanning out of one foot — the tallest upright in the
        /// middle, the outer ones shorter, leaning out and bending up again — some with a short side finger, all light at the
        /// tip and deep at the foot.</summary>
        private static void BuildFingerCoral(Shape s, System.Random species, System.Random own, float height)
        {
            int fingers = 9 + species.Next(3) + own.Next(3), forks = 0;
            float thick = Mathf.Clamp(height * Range(species, 0.062f, 0.074f), 0.042f, 0.066f);
            float spread = Range(species, 0.5f, 0.75f), rise = Range(species, 0f, 1f);
            float turn = Range(own, 0f, 6.2832f);
            for (int i = 0; i < fingers; i++)
            {
                float rank = i / (fingers - 1f), r = thick * Mathf.Lerp(1.12f, 0.78f, rank) * Range(own, 0.92f, 1.06f);
                float phi = turn + (i * 2.39996f) + Range(own, -0.25f, 0.25f);
                var dir = new Vector3(Mathf.Cos(phi), 0f, Mathf.Sin(phi));
                float top = i == 0 ? height - r : height * Mathf.Lerp(0.86f, 0.3f, Mathf.Pow(rank, 0.8f)) * Range(own, 0.88f, 1.08f);
                float away = i == 0 ? 0.02f : Mathf.Min(GrowthReach - r - 0.01f, (0.15f + (spread * rank * 0.52f)) * Range(own, 0.88f, 1.1f));
                var end = (dir * away) + new Vector3(0f, top, 0f);
                var via = (dir * (away * Mathf.Lerp(0.55f, 0.85f, rise))) + new Vector3(0f, top * 0.42f, 0f);
                var line = Bow(dir * (0.05f + (0.05f * rank)), via, end);
                float phase = Range(own, 0f, 1f), tone = Range(own, 0.94f, 1.04f);
                AddFinger(s, line, r, tone, phase, 0f);
                if (forks < MostForks && i > 0 && i % 2 == 1)
                {
                    forks++;
                    AddFork(s, own, line, dir, r * 0.78f, tone, phase);
                }
            }
        }

        /// <summary>A short side finger out of the upper half of another.</summary>
        private static void AddFork(Shape s, System.Random own, Vector3[] line, Vector3 dir, float r, float tone, float phase)
        {
            float turn = own.Next(2) == 0 ? 1.1f : -1.1f, at = Range(own, 0.42f, 0.58f);
            var side = new Vector3((dir.x * Mathf.Cos(turn)) - (dir.z * Mathf.Sin(turn)), 0f, (dir.x * Mathf.Sin(turn)) + (dir.z * Mathf.Cos(turn)));
            var from = PointOn(line, at);
            float length = (line[3] - from).magnitude * Range(own, 0.6f, 0.82f);
            var to = from + (side * (length * 0.55f)) + new Vector3(0f, length * 0.84f, 0f);
            var flat = new Vector3(to.x, 0f, to.z);
            to -= flat * Mathf.Max(0f, 1f - ((GrowthReach - r - 0.01f) / Mathf.Max(flat.magnitude, 0.01f)));
            var elbow = from + (side * (length * 0.42f)) + new Vector3(0f, length * 0.25f, 0f);
            AddFinger(s, new[] { from, Vector3.Lerp(elbow, to, 0.3f), to }, r, tone, phase, at * 0.6f);
        }

        /// <summary>One finger: a tube a little thinner toward its end and closed by a round tip. <paramref name="light"/> = how
        /// light it starts (0 = the deep foot of the plant): the tones run by the way along the finger.</summary>
        private static void AddFinger(Shape s, Vector3[] line, float radius, float tone, float phase, float light)
        {
            const int Sides = 6;
            int first = s.Count, last = line.Length - 1;
            var end = (line[last] - line[last - 1]).normalized;
            for (int ring = 0; ring <= last + 1; ring++)
            {
                bool cap = ring > last; // the shoulder of the round tip
                var at = cap ? line[last] + (end * (radius * 0.56f)) : line[ring];
                var tangent = cap ? end : (line[Mathf.Min(ring + 1, last)] - line[Mathf.Max(ring - 1, 0)]).normalized;
                var f = Frame.Along(at, tangent);
                float t = Mathf.Lerp(light, 1f, Mathf.Min(ring, last) / (float)last);
                float r = radius * (cap ? 0.76f : Mathf.Lerp(1.08f, 0.94f, t));
                for (int k = 0; k < Sides; k++)
                {
                    var outward = f.Out((k + (ring % 2 * 0.5f)) * 6.2832f / Sides);
                    s.Add(at + (outward * r), cap ? (outward + tangent).normalized : outward, tone * Mathf.Lerp(0.3f, 0.96f, t),
                        CoralTip(t, cap), 0f, phase, 0.2f * (1f - t), 0.3f, 0f, line[0]);
                }
            }

            int tip = s.Count;
            s.Add(line[last] + (end * (radius * 0.94f)), end, tone, 1f, 0f, phase, 0f, 0.3f, 0f, line[0]);
            for (int ring = 0; ring <= last; ring++)
            {
                int lower = first + (ring * Sides), upper = lower + Sides;
                for (int k = 0; k < Sides; k++)
                {
                    // Every other ring is turned half a side: with six sides the finger stays round where it would show edges.
                    int next = (k + 1) % Sides;
                    bool odd = ring % 2 == 1;
                    s.Tri(lower + k, lower + next, odd ? upper + next : upper + k);
                    s.Tri(odd ? upper + next : lower + next, odd ? upper + k : upper + next, odd ? lower + k : upper + k);
                }
            }

            int rim = first + ((last + 1) * Sides);
            for (int k = 0; k < Sides; k++)
            {
                s.Tri(rim + k, rim + ((k + 1) % Sides), tip);
            }
        }

        // The light tips: the last third of a finger, not a ramp over all of it.
        private static float CoralTip(float t, bool cap) => cap ? 1f : Mathf.Clamp01((t - 0.5f) * 1.9f);
    }
}
