// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One beehive near the player, as the hive insects see it (#4271).</summary>
    public readonly struct HiveSpot
    {
        public HiveSpot(Vector3i cell, float distanceSq, bool full)
        {
            Cell = cell;
            DistanceSq = distanceSq;
            Full = full;
        }

        /// <summary>The hive's cell (the caller's frame: canonical, or the player's — the rules only compare it).</summary>
        public Vector3i Cell { get; }

        /// <summary>The squared horizontal distance to the player, in blocks.</summary>
        public float DistanceSq { get; }

        /// <summary>A hive with honey in it (<c>beehive_full</c>): a little busier than an empty one.</summary>
        public bool Full { get; }
    }

    /// <summary>
    /// The micro-fauna's honey insects (#4271): which kind a world's honey insect is (Shared's <see cref="HoneyInsects"/>
    /// decides; the server asks the same function what a hive gives), and how many of them circle the beehives near the
    /// player. Pure rules — the client's <c>MicroFaunaView</c> draws them. The hive insects are part of the micro-fauna:
    /// they count against its cap, the reduced-effects setting thins them, and they never attack.
    /// </summary>
    public static class MicroFaunaHoney
    {
        /// <summary>A hive within this many blocks (horizontally) of the player gets its insects.</summary>
        public const float HiveRadius = 28f;

        /// <summary>Insects round a full hive.</summary>
        public const int PerFullHive = 3;

        /// <summary>Insects round an empty hive.</summary>
        public const int PerEmptyHive = 2;

        /// <summary>At most this many hive insects at once …</summary>
        public const int MaxInsects = 12;

        /// <summary>… and this many with reduced effects.</summary>
        public const int MaxInsectsReduced = 6;

        /// <summary>The bee's place in <see cref="MicroFaunaKinds.All"/>.</summary>
        public static readonly int BeeIndex = MicroFaunaKinds.Index("bee");

        private static readonly int OrbIndex = MicroFaunaKinds.Index("honeyorb");
        private static readonly int GiantBeeIndex = MicroFaunaKinds.Index("giantbee");

        /// <summary>The place in <see cref="MicroFaunaKinds.All"/> of the kind that draws <paramref name="insect"/>.</summary>
        public static int KindIndex(HoneyInsect insect) => MicroFaunaKinds.Index(insect.KindKey);

        /// <summary>True for the three honey insect kinds: the bee, the honey orb and the giant bee.</summary>
        public static bool IsHoneyKind(int index) => index >= 0 && (index == BeeIndex || index == OrbIndex || index == GiantBeeIndex);

        /// <summary>The kind whose per-world hosting roll a kind follows: a honey insect stands in the bee's place, so it
        /// is hosted exactly where the bee would have been — no new random number is drawn for it.</summary>
        public static int HostingKind(int index) => IsHoneyKind(index) ? BeeIndex : index;

        /// <summary>Whether the hive insects are out: like the bee, they stay in by night, in the rain and in frost.</summary>
        public static bool InsectsOut(bool night, bool wet, bool freezing) => !night && !wet && !freezing;

        /// <summary>The hive insects allowed at once.</summary>
        public static int Cap(bool reducedEffects) => reducedEffects ? MaxInsectsReduced : MaxInsects;

        /// <summary>How many insects one hive gets.</summary>
        public static int PerHive(bool full) => full ? PerFullHive : PerEmptyHive;

        /// <summary>
        /// How many insects circle each hive: the hives within <see cref="HiveRadius"/>, nearest first, get theirs until
        /// <see cref="Cap"/> is reached (the last one may get fewer). <paramref name="counts"/> gets one entry per hive, in
        /// the order of <paramref name="hives"/>; returns the total. Allocation-free.
        /// </summary>
        public static int Plan(IReadOnlyList<HiveSpot> hives, bool reducedEffects, List<int> counts)
        {
            counts.Clear();
            for (int i = 0; i < hives.Count; i++)
            {
                counts.Add(0);
            }

            const float reachSq = HiveRadius * HiveRadius;
            int budget = Cap(reducedEffects), total = 0;
            while (budget > 0)
            {
                int nearest = -1;
                for (int i = 0; i < hives.Count; i++)
                {
                    if (counts[i] == 0 && hives[i].DistanceSq <= reachSq
                        && (nearest < 0 || hives[i].DistanceSq < hives[nearest].DistanceSq))
                    {
                        nearest = i;
                    }
                }

                if (nearest < 0)
                {
                    break;
                }

                int n = System.Math.Min(PerHive(hives[nearest].Full), budget);
                counts[nearest] = n;
                budget -= n;
                total += n;
            }

            return total;
        }

        /// <summary>The target of the other micro-fauna once <paramref name="hiveInsects"/> hive insects are out: they come
        /// out of the same <paramref name="cap"/>, so the whole population never grows past it.</summary>
        public static int RegularTarget(int target, int cap, int hiveInsects)
            => System.Math.Max(0, System.Math.Min(target, cap - hiveInsects));
    }
}
