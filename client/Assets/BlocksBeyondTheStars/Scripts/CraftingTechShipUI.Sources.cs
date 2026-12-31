// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// "Where do I find this?" in <see cref="CraftingTechShipUI"/> (#4845): the line under a missing raw ingredient and an
    /// item's "Where to find it" section. The words are <see cref="ItemSourceText"/>'s.
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        /// <summary>Whether an ingredient reads "craftable": something makes it and nature does not hold it. Iron ore has a late
        /// converter recipe, but nobody should craft it to begin with.</summary>
        private bool ReadsCraftable(string item) => Game.Content.CraftDepth(item) > 0 && !Game.Content.Sources.IsRaw(item);

        /// <summary>Whether an ingredient the player is short of says where to find it: all that is raw, and water and salt, which
        /// read "craftable" but lie about in nature too.</summary>
        private bool SaysWhereToFind(string item) => !ReadsCraftable(item) || Game.Content.Sources.IsAlsoMade(item);

        /// <summary>The planet type under the player's feet; null in space and aboard a station.</summary>
        private PlanetType PlanetHere()
            => Game.Environment == null || Game.InSpace || Game.SpaceViewActive || Game.InEva || Game.OnFootInSpace
               || !string.IsNullOrEmpty(Game.StationName)
                ? null
                : Game.Content.GetPlanet(Game.Environment.Biome ?? string.Empty);

        /// <summary>One small wrapped line below an ingredient. Returns the next y; an item without a source adds nothing.</summary>
        private float SourceLine(string item, float x, float y, int size)
        {
            string line = ItemSourceText.Line(Game.Content, item, PlanetHere(), Game.TerrainGeneration, L);
            return line.Length == 0 ? y : AddWrappedDetailLine(line, y, size + 6f, size, UiKit.CyanDim, x, 616f - x) + 4f;
        }

        /// <summary>An item's "Where to find it", with a button to the Codex when worlds hold it. Nothing for an item that is
        /// only made.</summary>
        private float WhereToFindSection(string item, float y)
        {
            var lines = ItemSourceText.Page(Game.Content, item, PlanetHere(), Game.TerrainGeneration, L);
            if (lines.Count == 0)
            {
                return y;
            }

            y += 6f;
            UiKit.AddText(_detail, 8, y, 620, 26, L("ui.where.title"), 20, UiKit.Cyan, TextAnchor.UpperLeft, FontStyle.Bold);
            y += 30f;
            foreach (string line in lines)
            {
                y = AddWrappedDetailLine(line, y, 24f, 17, UiKit.TextCol, 20f, 596f) + 4f;
            }

            if (Game.Content.Sources.Of(item).Worlds.Count > 0)
            {
                UiKit.AddButton(_detail, 20, y + 2f, 280, 38, L("ui.journal.more"), () => Menu?.OpenWiki("planets"));
                y += 46f;
            }

            return y;
        }
    }
}
