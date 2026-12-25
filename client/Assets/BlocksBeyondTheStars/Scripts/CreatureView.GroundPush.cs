// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The animals' part of the parting grass (<see cref="GroundPush"/>).</summary>
    public sealed partial class CreatureView
    {
        private static readonly float[] PushDistance = new float[GroundPush.Max];

        /// <summary>Writes where the nearest animals stand (scene position, w = how far around it the grass gives way) into
        /// <paramref name="into"/> from index <paramref name="from"/> on, nearest first, and returns how many entries are filled.
        /// An animal in the air touches no grass. A radius runs out toward the end of <paramref name="reach"/>, and in a herd
        /// toward the first animal that found no place, so a tuft never snaps back when one leaves the list.</summary>
        public static int NearestFeet(Vector3 around, float reach, Vector4[] into, int from)
        {
            int count = from;
            float leftOut = reach;
            if (_instance == null)
            {
                return count;
            }

            foreach (var entry in _instance._creatures.Values)
            {
                if (entry.Root == null || entry.Airborne)
                {
                    continue;
                }

                var feet = entry.Root.transform.position;
                float distance = (feet - around).magnitude;
                if (distance >= reach)
                {
                    continue;
                }

                int slot = count;
                while (slot > from && PushDistance[slot - 1] > distance)
                {
                    slot--;
                }

                if (count == into.Length)
                {
                    leftOut = Mathf.Min(leftOut, Mathf.Max(distance, PushDistance[count - 1])); // no place for the farthest one
                }

                if (slot >= into.Length)
                {
                    continue;
                }

                for (int i = Mathf.Min(count, into.Length - 1); i > slot; i--)
                {
                    into[i] = into[i - 1];
                    PushDistance[i] = PushDistance[i - 1];
                }

                into[slot] = new Vector4(feet.x, feet.y, feet.z, PushRadius(entry));
                PushDistance[slot] = distance;
                count = Mathf.Min(count + 1, into.Length);
            }

            RunOut(into, from, count, leftOut);
            return count;
        }

        /// <summary>Every radius shrinks to nothing over the last two metres before <paramref name="end"/>. All of them, not the last
        /// one alone: with the radius tied to the distance, two animals that change rank change nothing.</summary>
        private static void RunOut(Vector4[] walkers, int from, int count, float end)
        {
            for (int i = from; i < count; i++)
            {
                walkers[i].w *= Mathf.Clamp01((end - PushDistance[i]) * 0.5f);
            }
        }

        /// <summary>By its size: a rabbit parts a hand's width, a stag a metre, a giant what its foot covers.</summary>
        private static float PushRadius(Entry entry)
        {
            float giant = entry.LastNet != null ? entry.LastNet.GiantHeight : 0f;
            return giant > 0f ? Mathf.Clamp(giant * 0.12f, 1f, 3f) : Mathf.Clamp(0.3f + (0.38f * entry.Size), 0.35f, 1.5f);
        }
    }
}
