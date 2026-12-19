// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The sleeper as an NPC (#3897). An NPC whose look is <see cref="EscortGuardLook.LookKey"/> (the server's
    /// <c>NetNpc.Look</c>) is built in the suit and dressed in the Guardian armour with blue lights
    /// (<see cref="PlayerAvatar.SetEscortGuardLook"/>), and carries the Guardian sword — its own held model with the
    /// lights turned blue — in his hand at his side while he stands and the server names no tool for him.
    /// #4480: a police officer (<see cref="EscortGuardLook.PoliceLookKey"/>) is dressed the same way and carries the
    /// Guardian weapon the server names (sword, spear or laser), its lights turned blue as well.
    /// </summary>
    public sealed partial class NpcView
    {
        /// <summary>The blue-lit held models, by item key (built once per item).</summary>
        private readonly Dictionary<string, List<HeldModelPart>> _escortWeapons = new Dictionary<string, List<HeldModelPart>>();

        /// <summary>Puts a Guardian weapon with blue lights into the hand when the figure of <paramref name="look"/> holds
        /// one (<see cref="EscortGuardLook.WeaponItemFor"/>: the sleeper's sword, an officer's weapon); false for every other
        /// held id (the caller draws that one).</summary>
        private bool HoldEscortWeapon(Npc n, string look, string held)
        {
            string item = EscortGuardLook.WeaponItemFor(look, held);
            if (item == null || n.Avatar == null)
            {
                return false;
            }

            if (!_escortWeapons.TryGetValue(item, out var parts))
            {
                parts = EscortGuardLook.BlueParts(Game?.Content?.GetItem(item));
                _escortWeapons[item] = parts;
            }

            // Held the way a player holds the item (a blade, a spear, a gun); without the item's model it is drawn as the
            // item itself (or the plain blade): never nothing.
            var kind = item == EscortGuardLook.SwordItemKey ? HeldItem.Kind.Blade : HeldItem.For(Game?.Content, item).kind;
            if (kind == HeldItem.Kind.None)
            {
                kind = HeldItem.Kind.Blade;
            }

            n.Avatar.SetHeldItem(kind, Color.white, null, item, parts.Count > 0 ? parts : null);
            return true;
        }
    }
}
