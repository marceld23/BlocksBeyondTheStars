// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What the player picked in the production tabs — crafting, blueprints, ship (#4862): the page, the "Craftable now" filter
    /// and the folded groups. One per menu, so it lasts as long as the player is in the world. Only what the player picks is
    /// kept: a jump ("Go to blueprint") lands on another page, but the next opening shows the player's own one again.
    /// </summary>
    public sealed class MenuChoices
    {
        private readonly Dictionary<string, string> _pages = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> _filters = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _groups = new Dictionary<string, bool>(StringComparer.Ordinal);
        private string _step = string.Empty;

        /// <summary>The player picked a page of a tab.</summary>
        public void Pick(string tab, string page) => _pages[tab] = page;

        /// <summary>The page a tab opens on: the last one picked, else <paramref name="firstPage"/>.</summary>
        public string Start(string tab, string firstPage) => _pages.TryGetValue(tab, out string? page) ? page : firstPage;

        /// <summary>Whether the tab's "Craftable now" / "Researchable now" filter is on.</summary>
        public bool Filter(string tab) => _filters.Contains(tab);

        public void SetFilter(string tab, bool on)
        {
            if (on)
            {
                _filters.Add(tab);
            }
            else
            {
                _filters.Remove(tab);
            }
        }

        /// <summary>Whether a group of cards is unfolded: as the player left it, else <paramref name="byDefault"/>.</summary>
        public bool IsOpen(string group, bool byDefault) => _groups.TryGetValue(group, out bool open) ? open : byDefault;

        public void Toggle(string group, bool byDefault) => _groups[group] = !IsOpen(group, byDefault);

        /// <summary>#4869: the step the player works on (<see cref="GuidedMenu.StepKey"/>; empty for a free player). A new one
        /// brings the tabs back to their first page, "My path", with the groups as they come. The filter goes too: it could hide
        /// the very thing the new step asks for. For a free player the key never changes, so nothing is forgotten.</summary>
        public void OnStep(string step)
        {
            if (step == _step)
            {
                return;
            }

            _step = step;
            _pages.Clear();
            _filters.Clear();
            _groups.Clear();
        }
    }
}
