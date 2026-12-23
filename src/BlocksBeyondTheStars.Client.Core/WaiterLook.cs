// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>One extra box of the waiter's clothes on the body root (metres) and its colour (0xRRGGBB).</summary>
    public readonly struct WaiterPart
    {
        public WaiterPart(string name, AvatarBox box, int rgb)
        {
            Name = name;
            Box = box;
            Rgb = rgb;
        }

        public string Name { get; }

        public AvatarBox Box { get; }

        public int Rgb { get; }
    }

    /// <summary>
    /// The look of a restaurant's waiter (#4593): an NPC whose <c>NetNpc.Look</c> is <see cref="LookKey"/>. An ordinary
    /// person — skin, hair, beard, size and face as the server and the face seed say — in a white shirt (the sleeves), a
    /// dark waistcoat (the body) and dark trousers, with a handful of plain boxes on the chest: the shirt front in the
    /// waistcoat's opening, a bow tie, three buttons and a white pocket cloth. The box list is plain data the Unity side
    /// puts on the avatar once: nothing per frame, no texture, no light, the same on every graphics tier. Nothing of it
    /// rides on the wire beyond the look id; an older client shows the plain person in the server's colours.
    /// </summary>
    public static class WaiterLook
    {
        /// <summary>The look id the server sends (<c>CityPosts.WaiterLook</c>).</summary>
        public const string LookKey = "waiter";

        /// <summary>The white of the shirt: the sleeves, the shirt front and the pocket cloth.</summary>
        public const int Shirt = 0xF4F4F0;

        /// <summary>The dark waistcoat.</summary>
        public const int Waistcoat = 0x2B2F3D;

        /// <summary>The trousers, a shade darker than the waistcoat.</summary>
        public const int Trousers = 0x1D2029;

        /// <summary>The bow tie.</summary>
        public const int BowTie = 0x121318;

        /// <summary>The waistcoat's buttons.</summary>
        public const int Button = 0xD9B45A;

        private static readonly WaiterPart[] AllParts = BuildParts();

        /// <summary>True for a waiter's look.</summary>
        public static bool Is(string? look) => look == LookKey;

        /// <summary>The extra boxes of the waiter (the same for every waiter).</summary>
        public static IReadOnlyList<WaiterPart> Parts => AllParts;

        private static WaiterPart[] BuildParts()
        {
            // The chest's front lies at z = 0.17, the belly's at 0.15; the head's lower edge (y = 1.63) hangs over the
            // collar, so the bow tie sits just below it. No two faces share a plane where they overlap (they would flicker).
            return new[]
            {
                new WaiterPart("ShirtTop", new AvatarBox(0f, 1.575f, 0.16f, 0.22f, 0.14f, 0.032f), Shirt),
                new WaiterPart("ShirtFront", new AvatarBox(0f, 1.45f, 0.16f, 0.12f, 0.11f, 0.032f), Shirt),
                new WaiterPart("BowKnot", new AvatarBox(0f, 1.585f, 0.185f, 0.036f, 0.04f, 0.04f), BowTie),
                new WaiterPart("BowLeft", new AvatarBox(-0.053f, 1.585f, 0.18f, 0.07f, 0.066f, 0.036f), BowTie),
                new WaiterPart("BowRight", new AvatarBox(0.053f, 1.585f, 0.18f, 0.07f, 0.066f, 0.036f), BowTie),
                new WaiterPart("ButtonTop", new AvatarBox(0f, 1.36f, 0.17f, 0.03f, 0.03f, 0.02f), Button),
                new WaiterPart("ButtonMiddle", new AvatarBox(0f, 1.285f, 0.17f, 0.03f, 0.03f, 0.02f), Button),
                new WaiterPart("ButtonBottom", new AvatarBox(0f, 1.2f, 0.15f, 0.03f, 0.03f, 0.02f), Button),
                new WaiterPart("PocketCloth", new AvatarBox(-0.18f, 1.49f, 0.165f, 0.08f, 0.035f, 0.024f), Shirt),
            };
        }
    }
}
