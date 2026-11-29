// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The left bar of the Logbook's Achievements tab (#4114 — Marcel, 2026-11-29: "under Achievements the bar shows only
    /// 'All', the other categories and filters are missing"). The tab never had a case of its own in the menu's sidebar, so
    /// only the generic "All" showed and the list always held all 76 achievements. Now: All (the Progress block and every
    /// achievement), Open, Done, and the categories in the order the data names them, each with its tally. Unity-free so
    /// the filter and the tallies are covered by plain .NET tests.
    /// </summary>
    public static class AchievementFilters
    {
        /// <summary>Every achievement, with the Progress block above them (the tab's first page).</summary>
        public const string All = "all";

        /// <summary>The achievements not earned yet.</summary>
        public const string Open = "open";

        /// <summary>The achievements earned.</summary>
        public const string Done = "done";

        /// <summary>The prefix of a category's filter key ("cat:mining").</summary>
        public const string CategoryPrefix = "cat:";

        /// <summary>The sidebar key of the heading above the categories (not selectable).</summary>
        public const string CategoriesHeading = "head:achv_categories";

        /// <summary>The filter key of <paramref name="category"/>.</summary>
        public static string ForCategory(string? category) => CategoryPrefix + (category ?? string.Empty);

        /// <summary>Whether an achievement of <paramref name="category"/>, earned or not, shows under
        /// <paramref name="filter"/>. An unknown filter shows everything, like <see cref="All"/>.</summary>
        public static bool Matches(string? filter, string? category, bool earned)
        {
            if (filter == Open)
            {
                return !earned;
            }

            if (filter == Done)
            {
                return earned;
            }

            if (filter != null && filter.StartsWith(CategoryPrefix, StringComparison.Ordinal))
            {
                return string.Equals(filter.Substring(CategoryPrefix.Length), category ?? string.Empty, StringComparison.Ordinal);
            }

            return true;
        }

        /// <summary>One category of the bar: its key, how many of its achievements are earned, and how many it has.</summary>
        public readonly struct CategoryTally
        {
            public CategoryTally(string category, int done, int total)
            {
                Category = category;
                Done = done;
                Total = total;
            }

            public string Category { get; }

            public int Done { get; }

            public int Total { get; }
        }

        /// <summary>The categories of <paramref name="achievements"/> in the order they first appear (the authored order of
        /// <c>data/achievements.json</c>), each with its tally. An achievement without a category counts under "".</summary>
        public static List<CategoryTally> Tally(IEnumerable<(string? Category, bool Earned)> achievements)
        {
            var order = new List<string>();
            var done = new Dictionary<string, int>(StringComparer.Ordinal);
            var total = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var (category, earned) in achievements)
            {
                string c = category ?? string.Empty;
                if (!total.ContainsKey(c))
                {
                    order.Add(c);
                    total[c] = 0;
                    done[c] = 0;
                }

                total[c]++;
                if (earned)
                {
                    done[c]++;
                }
            }

            var list = new List<CategoryTally>(order.Count);
            foreach (var c in order)
            {
                list.Add(new CategoryTally(c, done[c], total[c]));
            }

            return list;
        }

        /// <summary>Whether <paramref name="filter"/> is one the bar offers for these categories — else the tab falls back to
        /// <see cref="All"/> (the menu keeps the last tab's selection when it switches tabs).</summary>
        public static bool IsOffered(string? filter, IEnumerable<CategoryTally> categories)
        {
            if (filter is All or Open or Done)
            {
                return true;
            }

            foreach (var c in categories)
            {
                if (filter == ForCategory(c.Category))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
