// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Inventory tab's frame in <see cref="CraftingTechShipUI"/> (#3671): its pages (Backpack, Suit, Cargo hold, Samples
    /// and the Sandbox catalogue) as a segmented bar in the sub-tab row instead of a tall, mostly empty sidebar column — the
    /// list takes that width — and the detail column while no item is picked: the player's own figure in the worn gear beside
    /// the status rows (#4285: how full the backpack and the hold are, what the suit gives, what the sample case holds and the
    /// wallet — no longer a second copy of the page bar), built in <c>CraftingTechShipUI.InventoryFigure.cs</c>.
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        /// <summary>The Inventory's pages as the sub-tab bar.</summary>
        private void AddInventoryPages(Transform p)
        {
            var pages = Categories(); // personal, suit, cargo, samples (+ catalog in Sandbox), with their labels and icons
            var labels = new string[pages.Count];
            var icons = new string[pages.Count];
            int selected = -1;
            for (int i = 0; i < pages.Count; i++)
            {
                labels[i] = pages[i].label;
                icons[i] = pages[i].icon;
                if (pages[i].key == _category)
                {
                    selected = i;
                }
            }

            const float segW = 240f;
            float w = Mathf.Min(1160f, pages.Count * segW + (pages.Count - 1) * TabGap);
            var bar = UiKit.AddSegmented(p, 40f, SubTabY, w, SubTabH, labels, selected, i => SelectInventoryPage(pages[i].key), icons, TabGap);
            if (_selectSubTabOnBuild && selected >= 0)
            {
                _selectSubTabOnBuild = false;
                SelectOnBuild(bar.Buttons[selected]);
            }
        }

        /// <summary>Opens an Inventory page (from its sub-tab or an overview row). Each page brings its own strip: the sample
        /// filter (#2300), search + category filter (#3110).</summary>
        private void SelectInventoryPage(string key)
        {
            bool strip = key != _category;
            _category = key;
            _selected = string.Empty;
            if (strip)
            {
                _selectSubTabOnBuild = true; // the pad stays on the page bar
                BuildHeader();
            }

            RebuildList();
            RebuildDetail();
        }

        /// <summary>The detail column while nothing is picked (#4285): the figure in the worn gear beside the status rows, and how
        /// to see an item's details. Returns the content height.</summary>
        private float BuildInventoryOverview()
        {
            float y = AddInventoryFigure(0f);
            var hint = UiKit.AddText(_detail, 8, y + 12f, 612, 60, L("ui.inventory.overview_pick"), 18, UiKit.CyanDim, TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            return y + 12f + Mathf.Max(60f, hint.preferredHeight);
        }

        /// <summary>The status column beside the figure (#4285): the kicker, one row per page with what it holds and the
        /// wallet (#4236). The rows only tell — the page bar above opens the pages. Returns the y below it.</summary>
        private float AddInventoryStatus(float x, float y, float w)
        {
            UiKit.AddKicker(_detail, x + 4f, y + 2f, w - 8f, L("ui.inventory.overview"));
            y += 34f;
            y = AddStatusRow(x, y, w, "cat_inventory", L("ui.inventory.backpack"), SlotsLine(StacksIn(Game.Personal), PersonalSlotTotal));
            y = AddStatusRow(x, y, w, "cat_cargo", L("ui.cargo.title"), AboardShipNow() && Game.CargoSlots > 0
                ? SlotsLine(StacksIn(Game.Cargo), Game.CargoSlots)
                : L("ui.cargo.not_aboard"));
            y = AddStatusRow(x, y, w, "cat_suit", L("ui.inventory.suit"),
                L("ui.inventory.overview_worn").Replace("{n}", Game.WornKeys().Count().ToString()) + "\n"
                + SuitStatusLine().Replace("   ·   ", " · ")); // the narrow column takes the tight separator
            int samples = SampleCaseView.Entries(Game.Bio).Sum(e => e.Count);
            y = AddStatusRow(x, y, w, "cat_medicine", L("ui.inventory.samples"),
                L("ui.inventory.overview_samples").Replace("{n}", samples.ToString()));
            return AddOverviewCredits(x, y, w); // #4236: the wallet beside the slot counts (CraftingTechShipUI.Credits.cs)
        }

        /// <summary>One status row: the page's icon and name, under them what it holds (up to three lines). Not a button.
        /// Returns the y below it.</summary>
        private float AddStatusRow(float x, float y, float w, string icon, string title, string status)
        {
            const float rowH = 90f;
            UiKit.AddPanel(_detail, x, y, w, rowH, UiKit.SlotIdle);
            UiKit.AddIcon(_detail, x + 10f, y + 6f, 32f, icon);
            var name = UiKit.AddText(_detail, x + 50f, y + 4f, w - 58f, 34f, title, 20, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(name, 12, 20);
            var line = UiKit.AddText(_detail, x + 12f, y + 40f, w - 22f, rowH - 44f, status, 15, UiKit.CyanDim, TextAnchor.UpperLeft);
            UiKit.FitLabel(line, 10, 15);
            return y + rowH + 6f;
        }

        private string SlotsLine(int used, int total)
            => L("ui.inventory.overview_slots").Replace("{used}", used.ToString()).Replace("{total}", total.ToString());

        /// <summary>How many slots hold something (the snapshots carry only occupied slots).</summary>
        private static int StacksIn(NetItemStack[] stacks)
            => stacks == null ? 0 : stacks.Count(s => s != null && s.Count > 0 && !string.IsNullOrEmpty(s.Item));

        /// <summary>Moves a page laid out for the list's standard width (<paramref name="columnW"/>) to the middle of the
        /// wide inventory list — the suit figure would otherwise hug the left edge of a pane half again as wide.</summary>
        private void CenterListColumn(float columnW)
        {
            float dx = Mathf.Floor((ListViewW - columnW) / 2f);
            if (dx < 1f)
            {
                return;
            }

            foreach (Transform child in _listContent)
            {
                if (child is RectTransform rt)
                {
                    rt.anchoredPosition += new Vector2(dx, 0f);
                }
            }
        }
    }
}
