// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What a closed suit puts over one part of the figure's body.</summary>
    public enum SuitCloth
    {
        /// <summary>Nothing: the part keeps the figure's own colour and painting.</summary>
        None,

        /// <summary>The suit's own cloth.</summary>
        Suit,

        /// <summary>The suit's gloves.</summary>
        Glove,
    }

    /// <summary>
    /// Which parts of the body two suits close over (#4747). Armour is drawn as plates with free joints; the DISTRU
    /// protective suit and the Ressaw diving suit are one closed piece, so what shows between their plates wears the suit's
    /// cloth: the chest piece closes shoulders, arms and hands, the leg piece hips, legs and knees. The feet stay the boots'
    /// business. Every other set keeps its free joints. Unity-free: PlayerAvatar.ClosedSuit.cs and SuitSleeve.cs dress the
    /// figure and the first-person hand by it.
    /// </summary>
    public static class ClosedSuit
    {
        /// <summary>The style (<see cref="GearLook"/>) of the closed chest piece in <paramref name="mask"/>, or 0.</summary>
        public static int ChestStyle(int mask)
            => Worn(mask, GearLook.Chest) ? Closed(GearLook.ChestStyle(mask)) : 0;

        /// <summary>The style of the closed leg piece in <paramref name="mask"/>, or 0.</summary>
        public static int LegsStyle(int mask)
            => Worn(mask, GearLook.Legs) ? Closed(GearLook.LegsStyle(mask)) : 0;

        /// <summary>The style of a closed suit that is worn with its hood, or 0. Nothing of the figure's own helmet and collar shows then
        /// but a strip between hood and jacket: it wears the suit's cloth too.</summary>
        public static int HoodedStyle(int mask)
        {
            int chest = ChestStyle(mask);
            return chest != 0 && Worn(mask, GearLook.Helmet) && GearLook.HeadStyle(mask) == chest ? chest : 0;
        }

        /// <summary>What covers the body part called <paramref name="part"/> (the names PlayerAvatar.Build gives its cubes)
        /// under the gear in <paramref name="mask"/>, and the style of the suit it belongs to.</summary>
        public static (SuitCloth Cloth, int Style) Over(int mask, string part)
        {
            int chest = ChestStyle(mask), legs = LegsStyle(mask);
            if (chest != 0 && part.StartsWith("Arm", StringComparison.Ordinal))
            {
                return (part.EndsWith("HandMesh", StringComparison.Ordinal) ? SuitCloth.Glove : SuitCloth.Suit, chest);
            }

            if (chest != 0 && part.StartsWith("Shoulder", StringComparison.Ordinal))
            {
                return (SuitCloth.Suit, chest);
            }

            bool leg = part == "Pelvis" || (part.StartsWith("Leg", StringComparison.Ordinal) && !part.EndsWith("Foot", StringComparison.Ordinal));
            return legs != 0 && leg ? (SuitCloth.Suit, legs) : (SuitCloth.None, 0);
        }

        // -1 is "no gear was ever set" and would read as every bit; a real mask may well be negative (GearLook.LyingInBed).
        private static bool Worn(int mask, int piece) => mask != -1 && GearLook.Has(mask, piece);

        private static int Closed(int style) => style == GearLook.StyleDistru || style == GearLook.StyleRessaw ? style : 0;
    }
}
