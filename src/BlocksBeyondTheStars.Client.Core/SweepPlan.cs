// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which parts of the picture PerfProbe's sweep (<c>-perfSweep [list]</c>) takes away, in what order, and what its samples
    /// say a part costs. A short list measured several times beats the full one measured once: the full sweep of a preset takes
    /// longer than a game day, and one sample of a part cannot tell a saving of 0.1 ms from the noise of the machine.
    /// </summary>
    public static class SweepPlan
    {
        public const string ListFlag = "-perfSweep";
        public const string RoundsFlag = "-perfSweepRounds";

        /// <summary>The name of <see cref="MediumList"/> on the command line. Test scripts put the switches into a folder's name, and
        /// the written-out list would reach the length where Windows ends a path.</summary>
        public const string Medium = "medium";

        /// <summary>Where Medium's time goes, each part alone: savings overlap, so they do not add up. <c>msaa</c> is a part only for a player
        /// without SMAA (<see cref="GraphicsTierRules.MsaaSamples"/>); otherwise the sweep skips it.</summary>
        public const string MediumList = "msaa,smaa,nearshadows,surfaceforms,crowns,crownmid,middleblocks,fineblocks,ssao,halfpixels";

        public const int MaxRounds = 5;

        /// <summary>A saving smaller than this is not told from nothing: parts that do nothing read up to 0.09 ms.</summary>
        public const float NoiseMs = 0.15f;

        /// <summary>One line of the plan: one part, or several that are switched together.</summary>
        public sealed class Entry
        {
            public Entry(string name, IReadOnlyList<string> parts)
            {
                Name = name;
                Parts = parts;
            }

            /// <summary>The parts joined by dots, as typed.</summary>
            public string Name { get; }

            public IReadOnlyList<string> Parts { get; }
        }

        /// <summary>One measurement of a part between two samples of the whole picture, medians in ms.</summary>
        public readonly struct Reading
        {
            public Reading(string part, (float Gpu, float Main) before, (float Gpu, float Main) without, (float Gpu, float Main) after)
            {
                Part = part;
                Before = before;
                Without = without;
                After = after;
            }

            public string Part { get; }

            public (float Gpu, float Main) Before { get; }

            public (float Gpu, float Main) Without { get; }

            public (float Gpu, float Main) After { get; }

            /// <summary>A GPU time of 0 means that nothing was drawn or nothing was timed, never that a part costs the whole frame.</summary>
            public bool HasGpuTime => Before.Gpu > 0f && Without.Gpu > 0f && After.Gpu > 0f;

            public float GpuSaving => ((Before.Gpu + After.Gpu) * 0.5f) - Without.Gpu;

            public float MainSaving => ((Before.Main + After.Main) * 0.5f) - Without.Main;
        }

        /// <summary>What a frame saves without a part; negative = the picture without it is dearer.</summary>
        public readonly struct Cost
        {
            public Cost(string part, int rounds, float gpuMs, float gpuMinMs, float gpuMaxMs, float mainMs)
            {
                Part = part;
                Rounds = rounds;
                GpuMs = gpuMs;
                GpuMinMs = gpuMinMs;
                GpuMaxMs = gpuMaxMs;
                MainMs = mainMs;
            }

            public string Part { get; }

            /// <summary>The rounds with a GPU time; 0 = the GPU numbers say nothing.</summary>
            public int Rounds { get; }

            public float GpuMs { get; }

            public float GpuMinMs { get; }

            public float GpuMaxMs { get; }

            public float MainMs { get; }

            /// <summary>Too small to tell from nothing, or the rounds do not even agree on the sign.</summary>
            public bool WithinNoise => Math.Abs(GpuMs) < NoiseMs || (GpuMinMs < 0f && GpuMaxMs > 0f);
        }

        /// <summary>The sweep's list on a command line: null without the flag, empty when no list follows it (every part).</summary>
        public static string? ListFrom(IReadOnlyList<string> args)
            => !HasFlag(args, ListFlag, out string? value) ? null
                : value == null || value.StartsWith("-", StringComparison.Ordinal) ? string.Empty : value.Trim();

        /// <summary>How often the list is measured, 1 to <see cref="MaxRounds"/>; 1 without a readable number.</summary>
        public static int RoundsFrom(IReadOnlyList<string> args)
            => HasFlag(args, RoundsFlag, out string? value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rounds)
                ? Math.Max(1, Math.Min(MaxRounds, rounds)) : 1;

        /// <summary>The plan of a list: entries between commas, a dot joins parts that are switched together, no list = every
        /// <paramref name="known"/> part on its own. An entry with a part nobody knows here goes to <paramref name="skipped"/> as a
        /// whole, because a group measured without one of its parts would be read as the group.</summary>
        public static List<Entry> Parse(string list, IReadOnlyCollection<string> known, ICollection<string> skipped)
        {
            var plan = new List<Entry>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var here = new HashSet<string>(known, StringComparer.Ordinal);
            foreach (string name in string.IsNullOrWhiteSpace(list) ? known : Tokens(list))
            {
                string[] parts = name.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0 || !seen.Add(name))
                {
                    continue;
                }

                if (Array.TrueForAll(parts, here.Contains))
                {
                    plan.Add(new Entry(name, parts));
                }
                else
                {
                    skipped.Add(name);
                }
            }

            return plan;
        }

        /// <summary>The order of a round (counted from 1). Even rounds run backwards, so a slow drift of the machine cancels out.</summary>
        public static IEnumerable<int> Order(int count, int round)
        {
            for (int i = 0; i < count; i++)
            {
                yield return round % 2 == 0 ? count - 1 - i : i;
            }
        }

        /// <summary>What each part costs over all its readings, in the order of their first one.</summary>
        public static List<Cost> Costs(IEnumerable<Reading> readings)
        {
            var order = new List<string>();
            var byPart = new Dictionary<string, List<Reading>>(StringComparer.Ordinal);
            foreach (var reading in readings)
            {
                if (!byPart.TryGetValue(reading.Part, out var list))
                {
                    byPart[reading.Part] = list = new List<Reading>();
                    order.Add(reading.Part);
                }

                list.Add(reading);
            }

            return order.ConvertAll(part => CostOf(part, byPart[part]));
        }

        private static Cost CostOf(string part, List<Reading> readings)
        {
            int timed = 0;
            float sum = 0f, least = 0f, most = 0f, main = 0f;
            foreach (var reading in readings)
            {
                main += reading.MainSaving;
                if (!reading.HasGpuTime)
                {
                    continue;
                }

                float saving = reading.GpuSaving;
                least = timed == 0 ? saving : Math.Min(least, saving);
                most = timed == 0 ? saving : Math.Max(most, saving);
                sum += saving;
                timed++;
            }

            return new Cost(part, timed, timed == 0 ? 0f : sum / timed, least, most, main / readings.Count);
        }

        private static IEnumerable<string> Tokens(string list)
        {
            foreach (string raw in list.Split(','))
            {
                string token = raw.Trim().ToLowerInvariant();
                if (token == Medium)
                {
                    foreach (string part in MediumList.Split(','))
                    {
                        yield return part;
                    }
                }
                else if (token.Length > 0)
                {
                    yield return token;
                }
            }
        }

        private static bool HasFlag(IReadOnlyList<string> args, string flag, out string? value)
        {
            for (int i = 0; i < args.Count; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    value = i + 1 < args.Count ? args[i + 1] : null;
                    return true;
                }
            }

            value = null;
            return false;
        }
    }
}
