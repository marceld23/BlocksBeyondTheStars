// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BlocksBeyondTheStars.Client.Portal;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Achievements tab of <see cref="CraftingTechShipUI"/>: every achievement grouped by category with its
    /// progress, plus the journey counters. #4114: the left bar filters it (All / Open / Done / each category with its
    /// tally, <see cref="AchievementFilters"/>) and a picked achievement shows its details and its reward on the right.
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        // --- Achievements tab ---

        /// <summary>
        /// The achievements page: every achievement grouped by category, with a progress bar and an "x/y" count
        /// so it doubles as a "what can I do next?" list — a player asked for achievements with rewards, and the
        /// progress is what makes an unearned one useful rather than just a locked box.
        /// <para>
        /// Rows are laid out at ABSOLUTE offsets (no LayoutGroup): a VerticalLayoutGroup with wrapped text
        /// overflows its rows here, which is a trap this codebase has hit before.
        /// </para>
        /// </summary>
        private float BuildAchievementList()
        {
            float y = 8f;
            var all = Game?.Achievements;
            bool everything = _category == AchievementFilters.All;

            // "All" opens with a Progress block (#1103): the whole-game "how far am I" that used to exist
            // nowhere — research, discoveries, story and the raw journey counters — before the goal list.
            if (everything)
            {
                y = BuildProgressBlock(y);
            }

            if (all == null || all.Length == 0)
            {
                UiKit.AddText(_listContent, 8, y, 760, 34, L("ui.achv.none"), 20, UiKit.CyanDim, TextAnchor.MiddleLeft);
                return y + 44f;
            }

            if (everything)
            {
                int done = all.Count(a => a.Earned);
                UiKit.AddText(_listContent, 8, y, 760, 36,
                    L("ui.achv.summary").Replace("{done}", done.ToString()).Replace("{total}", all.Length.ToString()),
                    24, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
                y += 46f;
            }

            // Group by category, keeping the authored order inside each group; #4114: only what the left bar's filter shows.
            bool any = false;
            foreach (var tally in AchievementFilters.Tally(all.Select(a => (a.Category, a.Earned))))
            {
                var rows = all.Where(a => (a.Category ?? string.Empty) == tally.Category
                    && AchievementFilters.Matches(_category, a.Category, a.Earned)).ToList();
                if (rows.Count == 0)
                {
                    continue;
                }

                any = true;
                y = AllianceSection(AchievementCategoryName(tally.Category), y);
                foreach (var a in rows)
                {
                    y = AchievementRow(y, a);
                }

                y += 8f;
            }

            if (!any)
            {
                UiKit.AddText(_listContent, 8, y, 760, 34, L("ui.achv.none_here"), 20, UiKit.CyanDim, TextAnchor.MiddleLeft);
                y += 44f;
            }

            return y + 12f;
        }

        /// <summary>#4114: the Achievements tab's left bar — All, Open, Done, then the categories in the data's order, each
        /// with its tally ("Mining 1/8"). Replaces the generic list <see cref="Categories"/> starts with; a selection left
        /// over from another tab falls back to All.</summary>
        private void AddAchievementCategories(List<(string key, string label, string icon)> list)
        {
            list.Clear();
            var all = Game?.Achievements ?? System.Array.Empty<NetAchievement>();
            var tallies = AchievementFilters.Tally(all.Select(a => (a.Category, a.Earned)));
            if (!AchievementFilters.IsOffered(_category, tallies))
            {
                _category = AchievementFilters.All;
            }

            int done = all.Count(a => a.Earned);
            list.Add((AchievementFilters.All, L("ui.craft.cat_all"), "cat_all"));
            list.Add((AchievementFilters.Open, L("ui.achv.filter_open") + "  " + (all.Length - done), "cat_target"));
            list.Add((AchievementFilters.Done, L("ui.achv.done") + "  " + done, "cat_mission"));
            if (tallies.Count == 0)
            {
                return;
            }

            list.Add((AchievementFilters.CategoriesHeading, L("ui.achv.categories"), string.Empty));
            foreach (var t in tallies)
            {
                string count = L("ui.achv.progress").Replace("{done}", t.Done.ToString()).Replace("{total}", t.Total.ToString());
                list.Add((AchievementFilters.ForCategory(t.Category), AchievementCategoryName(t.Category) + "  " + count,
                    AchievementCategoryIcon(t.Category)));
            }
        }

        /// <summary>A category's heading and sidebar name; an achievement without one goes under the tab's title.</summary>
        private string AchievementCategoryName(string category)
            => string.IsNullOrEmpty(category) ? L("ui.achv.title") : L("achv.category." + category);

        /// <summary>#4114: the sidebar picture of an achievement category — a real item where one fits (the item icon is
        /// laid over the UI icon, <see cref="ApplySidebarItemIcon"/>); a new category gets the plain one.</summary>
        private static string AchievementCategoryIcon(string category) => category switch
        {
            "mining" => ItemIconPrefix + "basic_drill|cat_tools",
            "building" => ItemIconPrefix + "steel_wall|cat_blocks",
            "crafting" => ItemIconPrefix + "workbench|cat_machines",
            "explore" => ItemIconPrefix + "hand_scanner|cat_planet",
            "survival" => ItemIconPrefix + "medpack|cat_medicine",
            "research" => "cat_tech",
            "story" => "cat_mission",
            "festival" => ItemIconPrefix + "lantern|cat_all",
            _ => "cat_all",
        };

        /// <summary>The hint in the detail pane while nothing is picked: the achievements are picked in the list, not on
        /// the left (#4114 — the generic "pick an entry on the left" pointed at the filters).</summary>
        private string PickHintKey() => _mode == Mode.Achievements ? "ui.achv.pick" : "ui.craft.pick";

        /// <summary>#4114: the detail pane of the picked achievement — its name, category, description, progress and reward.
        /// </summary>
        private float DetailAchievement()
        {
            const float W = 600f;
            var a = (Game?.Achievements ?? System.Array.Empty<NetAchievement>()).FirstOrDefault(x => x.Key == _selected);
            if (a == null)
            {
                UiKit.AddText(_detail, 8, 20, 620, 30, L("ui.achv.pick"), 22, UiKit.CyanDim, TextAnchor.UpperLeft);
                return 60f;
            }

            float y = 16f;
            var title = UiKit.AddText(_detail, 8, y, W, 36, (a.Earned ? "✓ " : string.Empty) + L($"achv.{a.Key}.name"), 26,
                a.Earned ? UiKit.Ok : UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(title, 16, 26);
            y += 40f;
            UiKit.AddText(_detail, 8, y, W, 26, AchievementCategoryName(a.Category), 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            y += 36f;
            y = AddDetailDescription(L($"achv.{a.Key}.desc"), y);

            string tally = a.Earned
                ? L("ui.achv.done")
                : L("ui.achv.progress").Replace("{done}", a.Progress.ToString()).Replace("{total}", a.Target.ToString());
            UiKit.AddText(_detail, 8, y, W, 28, tally, 20, a.Earned ? UiKit.Ok : UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 34f;
            float frac = a.Earned ? 1f : a.Target > 0 ? Mathf.Clamp01((float)a.Progress / a.Target) : 0f;
            UiKit.AddImage(_detail, 8, y, W, 10f, null, new Color(1f, 1f, 1f, 0.10f));
            if (frac > 0f)
            {
                UiKit.AddImage(_detail, 8, y, W * frac, 10f, null, a.Earned ? UiKit.Ok : UiKit.Cyan);
            }

            return AchievementRewards(y + 30f, a.Key) + 10f;
        }

        /// <summary>#4114: the achievement's reward under its details — each item with its picture, name and count, from the
        /// client's own content (<see cref="AchievementRewardText.RewardsOf"/>). Returns the next y.</summary>
        private float AchievementRewards(float y, string key)
        {
            var rewards = AchievementRewardText.RewardsOf(Game?.Content, key);
            if (rewards.Count == 0)
            {
                return y;
            }

            UiKit.AddText(_detail, 8, y, 600, 30, L("ui.achv.reward"), 20, UiKit.Cyan, TextAnchor.LowerLeft, FontStyle.Bold);
            y += 40f;
            foreach (var r in rewards)
            {
                if (r == null || r.Count <= 0 || string.IsNullOrEmpty(r.Item))
                {
                    continue;
                }

                var sprite = IconResolver.Resolve(r.Item, Game);
                if (sprite != null)
                {
                    UiKit.AddIconSprite(_detail, 8, y, 44, sprite, IconResolver.Tint(r.Item, Game));
                }
                else
                {
                    UiKit.AddIcon(_detail, 8, y, 44, IconFor(r.Item));
                }

                UiKit.AddText(_detail, 64, y, 544, 44, ItemName(r.Item) + " ×" + r.Count, 20, UiKit.TextCol, TextAnchor.MiddleLeft);
                y += 50f;
            }

            return y;
        }

        /// <summary>The Progress block (#1103): research N of M, discoveries, story %, achievements done — one line
        /// each — then the raw lifetime counters as a two-column "Journey" grid. Everything here is data the
        /// server already sends; the block just puts it in one place. Absolute rows, no LayoutGroup.</summary>
        private float BuildProgressBlock(float y)
        {
            const float RowW = 760f;
            UiKit.AddText(_listContent, 8, y, RowW, 36, L("ui.progress.title"), 24, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 42f;

            // #4863: the hidden blueprints do not count until they show, as in the Blueprints tab.
            int bpTotal = Game?.Content?.Blueprints?.Values.Count(BlueprintShown) ?? 0;
            int bpDone = Game?.UnlockedBlueprints?.Count ?? 0;
            var lines = new List<string>
            {
                L("ui.progress.research").Replace("{done}", Mathf.Min(bpDone, bpTotal).ToString()).Replace("{total}", bpTotal.ToString()),
                L("ui.progress.discoveries").Replace("{count}", (Game?.Discoveries?.Count ?? 0).ToString()),
            };

            var story = Game?.Story;
            if (story != null && story.Active)
            {
                int pct = story.ProgressTarget > 0 ? Mathf.Clamp(Mathf.RoundToInt(100f * story.Progress / story.ProgressTarget), 0, 100) : 0;
                lines.Add(L("ui.progress.story").Replace("{pct}", pct.ToString()));
            }

            var all = Game?.Achievements;
            if (all != null && all.Length > 0)
            {
                int done = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].Earned) done++;
                }

                lines.Add(L("ui.progress.achievements").Replace("{done}", done.ToString()).Replace("{total}", all.Length.ToString()));
            }

            // The SPS relay network (#1125): only once the first relay is done — a fresh save stays short.
            var relayNet = Game?.RelayNetwork;
            if (relayNet != null && relayNet.Enabled && relayNet.Relays != null)
            {
                int relaysDone = 0;
                for (int i = 0; i < relayNet.Relays.Length; i++)
                {
                    if (relayNet.Relays[i] != null && relayNet.Relays[i].Completed) relaysDone++;
                }

                if (relaysDone > 0)
                {
                    lines.Add(L("ui.progress.relays")
                        .Replace("{relays}", relaysDone.ToString())
                        .Replace("{lanes}", (relayNet.LaneSystemA?.Length ?? 0).ToString()));
                }
            }

            foreach (var line in lines)
            {
                UiKit.AddText(_listContent, 20, y, RowW - 28f, 26, line, 18, UiKit.TextCol, TextAnchor.MiddleLeft);
                y += 28f;
            }

            // The discoveries count is only a number here — the list itself, with WHERE each was found (#1843),
            // is the Codex "Discoveries" chapter. One button deep-links straight into it.
            UiKit.AddButton(_listContent, 20, y + 4f, 400, 40, L("ui.wiki.discoveries.open"), () => Menu?.OpenWiki("discoveries"));
            y += 50f;

            // Journey: the raw counters, two per row. Only counters the server has actually reported show up,
            // so a fresh save reads short rather than as a wall of zeros.
            var counters = Game?.AchievementCounters;
            if (counters != null && counters.Count > 0)
            {
                y += 6f;
                UiKit.AddText(_listContent, 8, y, RowW, 30, L("ui.progress.journey"), 20, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
                y += 34f;

                var cells = new List<string>();
                foreach (var counter in JourneyCounters)
                {
                    if (counters.TryGetValue(counter, out int n) && n > 0)
                    {
                        cells.Add(L("ui.progress.stat." + counter.Replace(':', '_')) + ": " + n.ToString("N0"));
                    }
                }

                for (int i = 0; i < cells.Count; i += 2)
                {
                    UiKit.AddText(_listContent, 20, y, 360, 26, cells[i], 17, UiKit.TextCol, TextAnchor.MiddleLeft);
                    if (i + 1 < cells.Count)
                    {
                        UiKit.AddText(_listContent, 400, y, 360, 26, cells[i + 1], 17, UiKit.TextCol, TextAnchor.MiddleLeft);
                    }

                    y += 26f;
                }
            }

            return y + 14f;
        }

        /// <summary>The counters the Journey grid shows, in display order (keys as the server names them).</summary>
        private static readonly string[] JourneyCounters =
        {
            "visit:body", "visit:system", "hyperjump:any", "mine:any", "build:any", "craft:any",
            "scan:any", "research:any", "defeat:any", "tame:any", "mission:completed", "loot:any",
            "relay:commissioned",
        };

        /// <summary>One achievement row: name, description, a filled bar and the tally (or "Done").</summary>
        private float AchievementRow(float y, BlocksBeyondTheStars.Networking.Messages.NetAchievement a)
        {
            const float RowW = 760f;
            var nameCol = a.Earned ? UiKit.Ok : UiKit.TextCol;

            // #4114: the whole row picks the achievement for the detail pane — a faint hit area under the texts (they take
            // no clicks), lit when picked.
            string key = a.Key;
            var hit = UiKit.AddButton(_listContent, 0, y - 2f, RowW + 8f, 74f, string.Empty, () =>
            {
                _selected = key;
                RebuildList();
                RebuildDetail();
            });
            hit.GetComponent<Image>().color = _selected == key
                ? new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, 0.22f)
                : new Color(1f, 1f, 1f, 0.03f);

            UiKit.AddText(_listContent, 8, y, RowW - 150f, 28, (a.Earned ? "✓ " : "") + L($"achv.{a.Key}.name"),
                20, nameCol, TextAnchor.MiddleLeft, FontStyle.Bold);

            string tally = a.Earned
                ? L("ui.achv.done")
                : L("ui.achv.progress")
                    .Replace("{done}", a.Progress.ToString())
                    .Replace("{total}", a.Target.ToString());
            UiKit.AddText(_listContent, RowW - 140f, y, 140f, 28, tally, 18,
                a.Earned ? UiKit.Ok : UiKit.CyanDim, TextAnchor.MiddleRight);
            y += 28f;

            UiKit.AddText(_listContent, 20, y, RowW - 28f, 24, L($"achv.{a.Key}.desc"), 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            y += 26f;

            // Progress bar: a dim track with a filled portion on top. Earned rows read as full and green.
            float frac = a.Target > 0 ? Mathf.Clamp01((float)a.Progress / a.Target) : 0f;
            if (a.Earned)
            {
                frac = 1f;
            }

            UiKit.AddImage(_listContent, 20, y, RowW - 28f, 8f, null, new Color(1f, 1f, 1f, 0.10f));
            if (frac > 0f)
            {
                UiKit.AddImage(_listContent, 20, y, (RowW - 28f) * frac, 8f, null,
                    a.Earned ? UiKit.Ok : UiKit.Cyan);
            }

            return y + 20f;
        }
    }
}
