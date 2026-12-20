// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The sleeper's look (#3897): an NPC whose <c>NetNpc.Look</c> is <see cref="LookKey"/> is a guard of the escort wing —
    /// a human figure in the suit, wearing the full Guardian armour set exactly as a player wears it (the set a player
    /// forges from guardian plates IS the wing's old field armour, canon C20), but with its lights BLUE, as they were
    /// before the night the Guardian core took the network. The Guardian sword hangs in his hand at his side while he
    /// stands. Nothing of this rides on the wire beyond the look id: no gear mask, no presence field.
    /// #4480: the police officer of a city's police station (<see cref="PoliceLookKey"/>) — a settler who wears the same old
    /// armour — is drawn the same way (<see cref="Wears"/>) and carries the Guardian weapon the server names for him, its
    /// lights turned blue too (<see cref="WeaponItemFor"/>). The two look keys stay apart, so whatever finds the sleeper by
    /// his look never finds an officer.
    /// </summary>
    public static class EscortGuardLook
    {
        /// <summary>The look id the server sends (<c>GameServer.SleeperLook</c>).</summary>
        public const string LookKey = "sps_guard";

        /// <summary>The item whose held model he carries.</summary>
        public const string SwordItemKey = "guardian_sword";

        /// <summary>The blue of his armour's lights — the blue lamp's light colour (<c>light_blue</c>, 0x3D8CFF).</summary>
        public const int LightRgb = 0x3D8CFF;

        /// <summary>What the NPC view holds for him when the server names no tool: the sword (a client-side id, never on
        /// the wire).</summary>
        public const string SwordHeldId = "escort_sword";

        /// <summary>The police officer's look (#4480, <c>CityPosts.PoliceOfficerLook</c>).</summary>
        public const string PoliceLookKey = CityPosts.PoliceOfficerLook;

        /// <summary>True for the sleeper's look.</summary>
        public static bool Is(string? look) => look == LookKey;

        /// <summary>True for every figure in the escort wing's armour with blue lights: the sleeper and the police officer.</summary>
        public static bool Wears(string? look) => look == LookKey || look == PoliceLookKey;

        /// <summary>The item whose held model a figure of <paramref name="look"/> holding <paramref name="held"/> carries with
        /// its lights turned blue: the sword for the sleeper's <see cref="SwordHeldId"/>, the named Guardian weapon
        /// (<c>CityPosts.PoliceWeapons</c>) for a figure in the armour; null for everything else (drawn as it is).</summary>
        public static string? WeaponItemFor(string? look, string? held)
        {
            if (held == SwordHeldId)
            {
                return SwordItemKey;
            }

            if (held == null || !Wears(look))
            {
                return null;
            }

            foreach (string weapon in CityPosts.PoliceWeapons)
            {
                if (weapon == held)
                {
                    return weapon;
                }
            }

            return null;
        }

        /// <summary>What the figure of <paramref name="look"/> holds: the server's <paramref name="held"/> for everybody,
        /// and for the guard standing (<paramref name="pose"/> 0) with nothing named, his sword
        /// (<see cref="SwordHeldId"/>). Sitting or asleep he has put it away.</summary>
        public static string HeldFor(string? look, int pose, string? held)
        {
            string h = held ?? string.Empty;
            return Is(look) && pose == 0 && h.Length == 0 ? SwordHeldId : h;
        }

        /// <summary>The Guardian sword's own held model with its lights turned blue (<see cref="BlueParts(ItemDefinition)"/>).</summary>
        public static List<HeldModelPart> SwordParts(ItemDefinition? sword) => BlueParts(sword);

        /// <summary>A Guardian weapon's own held model with its lights blue: a glowing (<c>energy</c>) part that is still
        /// red-dominant has its red and blue change places (#ff2a2a → #2a2aff); a part that is already blue (the player's
        /// Guardian gear is blue in the data since #4502) and the dark metal (and the spear's gold) stay as they are.
        /// Empty when the item has no model (the caller then draws the item as it is).</summary>
        public static List<HeldModelPart> BlueParts(ItemDefinition? weapon) => BlueParts(weapon?.HeldModel);

        /// <summary><see cref="BlueParts(ItemDefinition)"/> on a held model itself.</summary>
        public static List<HeldModelPart> BlueParts(IReadOnlyList<HeldModelPart>? model)
            => Recolour(model, hex => RedDominant(hex) ? SwapRedBlue(hex) : hex ?? string.Empty);

        /// <summary>#4502: a Guardian weapon's own held model as the core's machines carry it — every glowing (<c>energy</c>)
        /// part that is blue-dominant turns red (<see cref="ToRed"/>: #3d8cff → #ff3d3d, the white core #e0ecff → #ffe0e0);
        /// the dark metal and the spear's gold stay. The enemy robots and the legionary hold the very models the player holds,
        /// whose lights are blue in the data, and stay red. Empty when there is no model (the caller then draws the item as it
        /// is).</summary>
        public static List<HeldModelPart> RedParts(IReadOnlyList<HeldModelPart>? model)
            => Recolour(model, hex => BlueDominant(hex) ? ToRed(hex) : hex ?? string.Empty);

        /// <summary>A copy of <paramref name="model"/> whose <c>energy</c> parts' colour runs through <paramref name="colour"/>.</summary>
        private static List<HeldModelPart> Recolour(IReadOnlyList<HeldModelPart>? model, Func<string?, string> colour)
        {
            var parts = new List<HeldModelPart>();
            if (model == null)
            {
                return parts;
            }

            foreach (var part in model)
            {
                parts.Add(new HeldModelPart { P = part.P, S = part.S, G = part.G, M = part.M, F = part.F, C = part.M == "energy" ? colour(part.C) : part.C });
            }

            return parts;
        }

        /// <summary>True for a <c>#rrggbb</c> colour whose red channel is above its blue one.</summary>
        public static bool RedDominant(string? hex) => TryChannels(hex, out int r, out _, out int b) && r > b;

        /// <summary>True for a <c>#rrggbb</c> colour whose blue channel is above its red one.</summary>
        public static bool BlueDominant(string? hex) => TryChannels(hex, out int r, out _, out int b) && b > r;

        /// <summary>The red twin of a colour: its brightest channel becomes the red, its darkest the green and the blue
        /// (#3d8cff → #ff3d3d, #e0ecff → #ffe0e0) — so a glow keeps its brightness and a white core stays a white core.
        /// Anything that is not <c>#rrggbb</c> is returned as it is.</summary>
        public static string ToRed(string? hex)
        {
            if (!TryChannels(hex, out int r, out int g, out int b))
            {
                return hex ?? string.Empty;
            }

            int max = Math.Max(r, Math.Max(g, b));
            int min = Math.Min(r, Math.Min(g, b));
            return "#" + max.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)
                + min.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)
                + min.ToString("x2", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static bool TryChannels(string? hex, out int r, out int g, out int b)
        {
            r = g = b = 0;
            if (hex == null || hex.Length != 7 || hex[0] != '#')
            {
                return false;
            }

            var hexStyle = System.Globalization.NumberStyles.HexNumber;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return int.TryParse(hex.AsSpan(1, 2), hexStyle, inv, out r)
                && int.TryParse(hex.AsSpan(3, 2), hexStyle, inv, out g)
                && int.TryParse(hex.AsSpan(5, 2), hexStyle, inv, out b);
        }

        /// <summary><c>#rrggbb</c> → <c>#bbggrr</c>; anything else is returned as it is.</summary>
        public static string SwapRedBlue(string? hex)
        {
            if (hex == null || hex.Length != 7 || hex[0] != '#')
            {
                return hex ?? string.Empty;
            }

            return "#" + hex.Substring(5, 2) + hex.Substring(3, 2) + hex.Substring(1, 2);
        }

        /// <summary>The gear mask of the full Guardian set — helmet, chest, legs and boots — built by the rule every
        /// player's mask is built by, so he wears exactly the pieces a player would.</summary>
        public static int GearMask
            => GearLook.Mask(key => key is "guardian_helmet" or "guardian_chest" or "guardian_legs" or "guardian_boots");
    }
}
