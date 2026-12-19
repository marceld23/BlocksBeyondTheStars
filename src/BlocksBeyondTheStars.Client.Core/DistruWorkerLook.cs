// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>Where an extra box of a DISTRU worker hangs on the avatar.</summary>
    public enum DistruWorkerAnchor
    {
        /// <summary>The body root (metres, the avatar's own frame: the chest's front at z = 0.17, its top at y = 1.65).</summary>
        Body,

        /// <summary>The head: its own units (the head is 1 wide, its front at z = 0.5, its top at y = 0.5).</summary>
        Head,

        /// <summary>The left ankle (metres, the knee's frame: the foot box sits at y = −0.44, its front at z = 0.22).</summary>
        FootLeft,

        /// <summary>The right ankle.</summary>
        FootRight,
    }

    /// <summary>One extra box of a DISTRU worker: where it hangs, its centre, its size and its colour (0xRRGGBB).</summary>
    public readonly struct DistruWorkerPart
    {
        public DistruWorkerPart(string name, DistruWorkerAnchor anchor, float x, float y, float z, float sizeX, float sizeY, float sizeZ, int rgb)
        {
            Name = name;
            Anchor = anchor;
            X = x;
            Y = y;
            Z = z;
            SizeX = sizeX;
            SizeY = sizeY;
            SizeZ = sizeZ;
            Rgb = rgb;
        }

        public string Name { get; }

        public DistruWorkerAnchor Anchor { get; }

        public float X { get; }

        public float Y { get; }

        public float Z { get; }

        public float SizeX { get; }

        public float SizeY { get; }

        public float SizeZ { get; }

        public int Rgb { get; }
    }

    /// <summary>
    /// The look of the DISTRU-Corporation's crews on Toxica-Maxima (#4446): an NPC whose <c>NetNpc.Look</c> is
    /// <see cref="LookKey"/> (the plants' <c>look=distru_worker</c> marker setting). A closed suit in DISTRU yellow with a
    /// hood over the head, a black mask with a filter snout and a tube to each cheek, a glass eye strip in a black frame,
    /// black boots, a black backpack with a filter can, and a hose from the mask over the shoulder into the pack. The
    /// figure is built without a suit, hair or beard (<see cref="Suit"/> everywhere) and the stock face is hidden under the
    /// mask; everything else is the box list here — plain data the Unity side only puts on the avatar once, so it costs
    /// nothing per frame, needs no light and no render texture, and looks the same on every graphics tier. Nothing of it
    /// rides on the wire beyond the look id; an older client shows a plain villager in the server's colours.
    /// </summary>
    public static class DistruWorkerLook
    {
        /// <summary>The look id the server sends (the landmark marker's <c>look=</c> setting).</summary>
        public const string LookKey = "distru_worker";

        /// <summary>The suit's yellow — DISTRU yellow, the plants' trim colour.</summary>
        public const int Suit = 0xF2C81E;

        /// <summary>The darker yellow of the suit's folds: the belt and the collar.</summary>
        public const int Fold = 0xC79C12;

        /// <summary>Boots, mask, backpack and the eye strip's frame.</summary>
        public const int Black = 0x1C1C1F;

        /// <summary>The hose, the cheek tubes, the filter snout and the filter can.</summary>
        public const int Hose = 0x3A3A40;

        /// <summary>The glass of the eye strip.</summary>
        public const int Glass = 0x9FE8FF;

        private static readonly DistruWorkerPart[] AllParts = BuildParts();

        /// <summary>True for a DISTRU worker's look.</summary>
        public static bool Is(string? look) => look == LookKey;

        /// <summary>The extra boxes of the worker (the same for every worker).</summary>
        public static IReadOnlyList<DistruWorkerPart> Parts => AllParts;

        private static DistruWorkerPart[] BuildParts()
        {
            var parts = new List<DistruWorkerPart>
            {
                // The hood: a little larger than the head on the sides, the top and the back; its front sits just behind
                // the face, so it shows as a rim round the mask and the eye strip.
                new("Hood", DistruWorkerAnchor.Head, 0f, 0.05f, -0.04f, 1.1f, 1.1f, 1.0f, Suit),
                new("EyeFrame", DistruWorkerAnchor.Head, 0f, 0.12f, 0.51f, 1.0f, 0.32f, 0.04f, Black),
                new("EyeGlass", DistruWorkerAnchor.Head, 0f, 0.12f, 0.535f, 0.88f, 0.2f, 0.03f, Glass),
                new("Mask", DistruWorkerAnchor.Head, 0f, -0.24f, 0.53f, 0.66f, 0.4f, 0.08f, Black),
                new("Snout", DistruWorkerAnchor.Head, 0f, -0.28f, 0.6f, 0.26f, 0.22f, 0.1f, Hose),
                new("MaskHose", DistruWorkerAnchor.Head, 0.28f, -0.44f, 0.48f, 0.12f, 0.26f, 0.12f, Hose),
                new("Collar", DistruWorkerAnchor.Body, 0f, 1.66f, 0f, 0.3f, 0.08f, 0.3f, Fold),
                new("Belt", DistruWorkerAnchor.Body, 0f, 1.10f, 0f, 0.49f, 0.07f, 0.32f, Fold),
                new("Pack", DistruWorkerAnchor.Body, 0f, 1.40f, -0.26f, 0.4f, 0.5f, 0.16f, Black),
                new("PackFilter", DistruWorkerAnchor.Body, 0f, 1.71f, -0.29f, 0.18f, 0.12f, 0.12f, Hose),
                new("HoseOver", DistruWorkerAnchor.Body, 0.13f, 1.68f, -0.02f, 0.06f, 0.06f, 0.38f, Hose),
                new("HoseFront", DistruWorkerAnchor.Body, 0.13f, 1.64f, 0.19f, 0.06f, 0.12f, 0.06f, Hose),
                new("HoseBack", DistruWorkerAnchor.Body, 0.13f, 1.62f, -0.21f, 0.06f, 0.12f, 0.06f, Hose),
            };
            foreach (float side in new[] { -1f, 1f })
            {
                string s = side < 0f ? "L" : "R";
                parts.Add(new("Cheek" + s, DistruWorkerAnchor.Head, 0.42f * side, -0.3f, 0.54f, 0.14f, 0.14f, 0.12f, Hose));
                parts.Add(new("CheekTube" + s, DistruWorkerAnchor.Head, 0.56f * side, -0.3f, 0.26f, 0.1f, 0.1f, 0.5f, Hose));
                var foot = side < 0f ? DistruWorkerAnchor.FootLeft : DistruWorkerAnchor.FootRight;
                parts.Add(new("Boot" + s, foot, 0f, -0.39f, 0.06f, 0.27f, 0.22f, 0.35f, Black));
                parts.Add(new("BootShaft" + s, foot, 0f, -0.25f, 0f, 0.23f, 0.12f, 0.23f, Black));
            }

            return parts.ToArray();
        }
    }
}
