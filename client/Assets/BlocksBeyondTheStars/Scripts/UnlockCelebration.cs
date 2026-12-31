// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The small celebration of the in-game menu: something was crafted or a blueprint was unlocked — its card pulses for a
    /// moment and a label floats up. Fed by the server's craft result and by the set of known blueprints, which it compares
    /// with the last one it saw while the menu is open. <see cref="CraftingTechShipUI"/> draws it.
    /// </summary>
    internal sealed class UnlockCelebration
    {
        private readonly CraftingTechShipUI _menu;
        private HashSet<string> _known;
        private string _key;
        private float _until;

        public UnlockCelebration(CraftingTechShipUI menu)
        {
            _menu = menu;
        }

        /// <summary>When the pulse of the running celebration ends.</summary>
        public float Until => _until;

        /// <summary>Whether the card of this content key pulses now.</summary>
        public bool Celebrates(string contentKey)
            => !string.IsNullOrEmpty(contentKey) && contentKey == _key && Time.unscaledTime < _until;

        /// <summary>Craft success → the crafted item's card pulses + a "+ item" label floats up (the
        /// failure path already reads via the feedback line + error tone).</summary>
        public void OnCraftResult(CraftResult m)
        {
            if (!m.Success || _menu.Game?.Content == null
                || !_menu.Game.Content.Recipes.TryGetValue(m.RecipeKey ?? string.Empty, out var recipe))
            {
                return;
            }

            var output = recipe.Outputs.FirstOrDefault();
            if (output == null)
            {
                return;
            }

            // The transmuter gets its own matter-synthesis sting over the generic craft feedback.
            if (recipe.Station == CraftingStation.Transmuter)
            {
                ClientAudio.Instance?.Cue("matter_synth", 0.8f);
            }

            // A factory craft is a heavy machine stamping out the goods — play the press clunk.
            if (recipe.Station == CraftingStation.Factory)
            {
                ClientAudio.Instance?.Cue("factory_craft", 0.9f);
            }

            _key = output.Item;
            _until = Time.unscaledTime + 2.5f;
            _menu.CelebrateCraft(output.Item);
        }

        /// <summary>The menu opens for a guided player: what is known now is nothing new. VEGA said it when she handed a
        /// blueprint over; a second fanfare for it at the next look into the menu would call it "unlocked".</summary>
        public void Rebaseline() => _known = null;

        /// <summary>Client-side blueprint-unlock detection: the server confirms an unlock only via the
        /// inventory snapshot (no dedicated message), so diff the unlocked set. The first observation
        /// just baselines, and a multi-key jump is a join/admin snapshot — neither fires the fanfare.</summary>
        public void DetectBlueprintUnlocks()
        {
            var cur = _menu.Game.UnlockedBlueprints;
            if (cur == null)
            {
                return;
            }

            if (_known == null)
            {
                _known = new HashSet<string>(cur);
                return;
            }

            string fresh = null;
            int freshCount = 0;
            foreach (var key in cur)
            {
                if (!_known.Contains(key))
                {
                    fresh = key;
                    freshCount++;
                }
            }

            if (freshCount == 0)
            {
                return;
            }

            _known = new HashSet<string>(cur);
            if (freshCount > 1)
            {
                return;
            }

            _key = fresh;
            _until = Time.unscaledTime + 3f;
            ClientAudio.Instance?.Sting("sting_blueprint", "tech_unlock", 0.8f); // the accent, else the plain unlock chime
            _menu.CelebrateBlueprint(fresh);
        }
    }
}
