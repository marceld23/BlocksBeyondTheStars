// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4758/#4759: what a person carries at work looks as good as what a player holds. The server's hint
    /// (<c>NetNpc.Held</c>) picks a model from <see cref="PeopleTools"/>: a player's item (machete, medkit, pickaxe, camera) or
    /// one of the tools only people have (<c>data/people_tools.json</c>).
    /// </summary>
    public sealed partial class NpcView
    {
        /// <summary>Puts the hint's tool into the hand: its model, or on Potato (<see cref="GameLook.PlainFigures"/>) and
        /// without a model the simple shape. The far stage and the merged meshes are <see cref="HeldItem"/>'s, like for a
        /// player's tool.</summary>
        private void HoldPeopleTool(Npc n, string held)
        {
            var (kind, tint) = HeldItem.ForNpc(held);
            var content = Game != null ? Game.Content : null;
            var model = GameLook.PlainFigures ? null : PeopleTools.ModelFor(content, held);
            string item = model != null ? PeopleTools.For(held).Item : null;
            if (item != null)
            {
                // Held the way a player holds the item: its stance, its colour.
                var own = HeldItem.For(content, item);
                (kind, tint) = own.kind != HeldItem.Kind.None ? (own.kind, own.tint) : (kind, tint);
            }

            n.Avatar.SetHeldItem(kind, tint, null, item, model);
        }
    }
}
