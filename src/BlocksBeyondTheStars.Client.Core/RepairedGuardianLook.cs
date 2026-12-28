// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The repaired Guardian of a police station (#4741): an NPC whose <c>NetNpc.Look</c> is <see cref="Key"/>. A bare-headed
    /// android in white with navy legs, a chequered police band round the chest, a badge, a light bar on the head and blue
    /// eyes. No enemy has a white body, a pattern of squares or anything on its head, so it is told apart by its shapes and by
    /// light and dark, not by the colour of its lights alone.
    /// <para>The box list is plain data the Unity side puts on the avatar once: nothing per frame, no texture, no light
    /// source; the lights are bright boxes that stay lit in the dark and never flash. The same on every graphics tier and in
    /// the browser.</para>
    /// </summary>
    public static class RepairedGuardianLook
    {
        /// <summary>The look id the server sends (<c>RepairedGuardian.Look</c>).</summary>
        public const string Key = "police_guardian";

        public const int BandDark = 0x1B2A55;
        public const int BandLight = 0xF4F6F8;
        public const int Badge = 0xF5C542;
        public const int BarBase = 0x2B2F3D;

        /// <summary>The lights and the eyes: the light blue of the friendly machines (the hunter robot's).</summary>
        public const int Light = 0x7FE8FF;

        /// <summary>The chequers in one row of the band.</summary>
        private const int Squares = 6;

        /// <summary>The extra boxes, each in the frame of its pivot.</summary>
        public static readonly IReadOnlyList<TownLifePart> Parts = Build();

        /// <summary>Whether a wire look is the repaired Guardian's.</summary>
        public static bool Is(string? look) => look == Key;

        /// <summary>Whether a box glows by itself.</summary>
        public static bool Glows(TownLifePart part) => part.Rgb == Light;

        private static TownLifePart[] Build()
        {
            var parts = new List<TownLifePart>
            {
                Body("Band", 0f, 1.36f, 0f, 0.606f, 0.14f, 0.366f, BandDark),
                Body("BadgeWide", -0.16f, 1.54f, 0.176f, 0.11f, 0.05f, 0.02f, Badge),
                Body("BadgeTall", -0.16f, 1.54f, 0.178f, 0.05f, 0.11f, 0.024f, Badge),
                Head("LightBar", 0f, 0.535f, 0f, 0.86f, 0.1f, 0.3f, BarBase),
                Head("LightL", -0.27f, 0.62f, 0f, 0.26f, 0.14f, 0.24f, Light),
                Head("LightR", 0.27f, 0.62f, 0f, 0.26f, 0.14f, 0.24f, Light),
            };

            // Two rows of squares, set off against each other, in front and behind.
            const float width = 0.6f / Squares;
            for (int row = 0; row < 2; row++)
            {
                for (int i = row; i < Squares; i += 2)
                {
                    float x = -0.3f + ((i + 0.5f) * width);
                    parts.Add(Body("SquareFront" + row + i, x, 1.325f + (row * 0.07f), 0.186f, width - 0.004f, 0.062f, 0.01f, BandLight));
                    parts.Add(Body("SquareBack" + row + i, x, 1.325f + (row * 0.07f), -0.186f, width - 0.004f, 0.062f, 0.01f, BandLight));
                }
            }

            return parts.ToArray();
        }

        private static TownLifePart Body(string name, float x, float y, float z, float w, float h, float d, int rgb)
            => new TownLifePart(name, TownLifeAnchor.Body, new AvatarBox(x, y, z, w, h, d), rgb);

        private static TownLifePart Head(string name, float x, float y, float z, float w, float h, float d, int rgb)
            => new TownLifePart(name, TownLifeAnchor.Head, new AvatarBox(x, y, z, w, h, d), rgb);
    }
}
