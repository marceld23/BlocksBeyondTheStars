// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    // ---------------------------------------------------------------- the tile card
    //
    // One texel per atlas slot tells the block shader what the slot shows, besides who drew it (BlockTextureAtlas.CalmTiles.cs):
    // green = the material whose fine relief its faces wear close to the player, or that it is a picture and no bare plate
    // (NearSurfaceRules), blue = how much lighter or
    // darker a ground variant is than its block's own tile, so that the step can be taken back on a wide plain, alpha = how far its
    // own light and dark may step back for the material's form. The material
    // follows the slot, not the mesh: no vertex has to carry it and nothing is meshed again. A tile a player painted has none of
    // it, its picture stays as painted.
    public sealed partial class BlockTextureAtlas
    {
        /// <summary>The tile card's texels, slot by slot (see above).</summary>
        private Color32[] TileCards()
        {
            var cards = new Color32[Cols * Rows];
            for (int i = 0; i < cards.Length; i++)
            {
                byte drawn = _playerSlot[i] ? (byte)0 : _calmSlot[i] ? (byte)1 : (byte)255;
                cards[i] = new Color32(drawn, 0, NearSurfaceRules.SameTone, 255);
            }

            foreach (var kv in _faceTiles)
            {
                var own = _content.GetBlock(kv.Key);
                SetSurface(cards, kv.Value, own != null ? NearSurfaceRules.Of(own) : NearSurfaceRules.OfFace(kv.Key), kv.Key);
            }

            foreach (var def in _content.Blocks.Values)
            {
                SetBlockSurface(cards, def);
            }

            return cards;
        }

        /// <summary>The material of a block's own slot, its variants and its cap.</summary>
        private void SetBlockSurface(Color32[] cards, BlocksBeyondTheStars.Shared.Definitions.BlockDefinition def)
        {
            ushort id = def.NumericId.Value;
            if (id == 0 || id >= AtlasBands.BlockEnd)
            {
                return;
            }

            NearSurface surface = NearSurfaceRules.Of(def);
            SetSurface(cards, id, surface, def.Key);
            if (_variants.TryGetValue(id, out var slots))
            {
                for (int v = 0; v < slots.Length; v++)
                {
                    SetSurface(cards, slots[v], surface, def.Key);
                    if (_calmSlot[slots[v]] && !_playerSlot[slots[v]])
                    {
                        cards[slots[v]].b = NearSurfaceRules.ToneCode(v == 0 ? 1f - CalmVariantTone : 1f + CalmVariantTone);
                    }
                }
            }

            // A trunk's cut end shows its rings; the top of a layered ground block is of the same rock (BlockTextureAtlas.GroundTops.cs).
            if (_capTiles.TryGetValue(id, out ushort cap))
            {
                SetSurface(cards, cap, surface == NearSurface.LayeredRock ? surface : NearSurface.None, def.Key);
            }
        }

        private void SetSurface(Color32[] cards, int slot, NearSurface surface, string key)
        {
            if (slot > 0 && slot < cards.Length && !_playerSlot[slot])
            {
                cards[slot].g = (byte)surface;
                cards[slot].a = NearSurfaceRules.StepBackCode(key);
            }
        }
    }
}
