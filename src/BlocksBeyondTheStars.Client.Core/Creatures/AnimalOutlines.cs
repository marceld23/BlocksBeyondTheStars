// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Which outlines one species' flat parts are cut to (<see cref="PartOutline"/>): its fins, its crest, its bare wings. A
    /// rolled species draws one of a few shapes per part from its own number, so two species with the same parts differ in
    /// outline, and a species looks the same on every client. A real animal of the earth gets the shape it has in nature, and
    /// a creature that somebody drew by hand keeps the drawing (<see cref="For"/> gives null, and the part stays a plank).
    /// <para>Every shape lies inside the box of the plank it replaces: a fin or a wing keeps its place and its reach.</para>
    /// </summary>
    public sealed class AnimalOutlines
    {
        // Different parts of one species must not all pick the same number (CoatMix's own salts end at 25).
        private const uint SaltBackFin = 41, SaltSideFin = 42, SaltTailFin = 43, SaltCrest = 44, SaltWing = 45;

        /// <summary>The authored animals nobody designed: they are what they are on earth.</summary>
        private static readonly HashSet<string> Natural = new(StringComparer.Ordinal)
        {
            "au_dog", "au_cat", "au_monkey", "au_elephant", "au_dolphin", "au_whale", "au_eagle", "au_parrot", "au_chicken",
            "au_cow", "au_sheep", "au_rabbit",
        };

        // ---- thin along X: forward, up

        /// <summary>A high, narrow back fin whose tip hangs over (an orca's).</summary>
        private static readonly PartOutline TallFin = new(0.5f, -0.5f, 0.12f, 0.1f, -0.1f, 0.5f, -0.34f, 0.5f, -0.3f, 0.1f, -0.44f, -0.5f);

        /// <summary>A back fin with rays: three points, falling to the back (a perch's).</summary>
        private static readonly PartOutline RayFin = new(0.5f, -0.5f, 0.3f, 0.5f, 0.06f, 0.1f, -0.06f, 0.36f, -0.28f, -0.06f, -0.4f, 0.1f, -0.5f, -0.5f);

        /// <summary>A tail fin with one long upper lobe (a shark's; the part's front is the root).</summary>
        private static readonly PartOutline SharkTail = new(0.5f, 0.12f, -0.3f, 0.5f, -0.5f, 0.48f, -0.14f, 0.02f, -0.36f, -0.3f, -0.24f, -0.36f, 0.5f, -0.14f);

        /// <summary>A round tail fin (a goldfish without the notch).</summary>
        private static readonly PartOutline PaddleTail = new(0.5f, 0.12f, -0.02f, 0.44f, -0.3f, 0.5f, -0.5f, 0.24f, -0.5f, -0.24f, -0.3f, -0.5f, -0.02f, -0.44f, 0.5f, -0.12f);

        // A crest plate stands with its lower half in the back: only what is above the middle is seen, so the shape starts there.

        /// <summary>A broad crest plate with a cut point (a stegosaur's).</summary>
        private static readonly PartOutline CrestPoint = new(0.5f, -0.5f, 0.5f, -0.04f, 0.18f, 0.5f, -0.12f, 0.5f, -0.5f, -0.04f, -0.5f, -0.5f);

        /// <summary>A crest plate of three teeth, the middle one the tallest.</summary>
        private static readonly PartOutline CrestComb = new(0.5f, -0.5f, 0.42f, 0.26f, 0.14f, 0f, 0f, 0.5f, -0.18f, 0f, -0.42f, 0.2f, -0.5f, -0.5f);

        /// <summary>A crest tooth that leans back.</summary>
        private static readonly PartOutline CrestTooth = new(0.5f, -0.5f, 0.46f, -0.08f, -0.24f, 0.5f, -0.46f, 0.5f, -0.5f, -0.5f);

        /// <summary>An ear like a fan, seen from the side: it hangs from the upper front corner and spreads backwards (an
        /// elephant's). Forward, up.</summary>
        public static readonly PartOutline FanEar = new(0.5f, 0.3f, 0.2f, 0.5f, -0.28f, 0.44f, -0.5f, 0.12f, -0.38f, -0.3f, -0.08f, -0.5f, 0.18f, -0.34f, 0.46f, -0.02f);

        /// <summary>A long ear that hangs or stands from a narrow root at the bottom. Forward, up.</summary>
        public static readonly PartOutline LeafEar = new(-0.24f, -0.5f, 0.24f, -0.5f, 0.48f, 0f, 0.36f, 0.38f, 0.1f, 0.5f, -0.16f, 0.5f, -0.42f, 0.34f, -0.5f, 0f);

        // ---- thin along Y: forward, out to the right

        /// <summary>A round side fin like a leaf.</summary>
        private static readonly PartOutline LeafFin = new(0.3f, -0.5f, 0.5f, -0.06f, 0.3f, 0.36f, -0.02f, 0.5f, -0.36f, 0.34f, -0.5f, -0.06f, -0.24f, -0.5f);

        /// <summary>A side fin with rays: the trailing edge has two notches.</summary>
        private static readonly PartOutline RayedFin = new(0.44f, -0.5f, 0.32f, 0.2f, 0.06f, 0.5f, -0.2f, 0.26f, -0.32f, 0.34f, -0.36f, 0f, -0.5f, 0.04f, -0.26f, -0.5f);

        /// <summary>A bat's inner panel: the skin hangs in a bow between the shoulder and the wrist.</summary>
        private static readonly PartOutline BatInner = new(0.5f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f, -0.26f, 0.16f, -0.28f, -0.14f, -0.5f, -0.5f);

        /// <summary>A bat's outer panel: two fingers and the bow between them.</summary>
        private static readonly PartOutline BatOuter = new(0.5f, -0.5f, 0.46f, 0.14f, 0.16f, 0.5f, 0.02f, 0.48f, -0.1f, 0.12f, -0.44f, 0.1f, -0.24f, -0.18f, -0.5f, -0.5f);

        /// <summary>A gliding skin's inner panel: narrower at the shoulder, one clean trailing edge.</summary>
        private static readonly PartOutline SailInner = new(0.42f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f, -0.3f, -0.5f);

        /// <summary>A gliding skin's outer panel: a plain triangle with a cut tip.</summary>
        private static readonly PartOutline SailOuter = new(0.5f, -0.5f, 0.2f, 0.46f, 0f, 0.5f, -0.16f, 0.4f, -0.5f, -0.5f);

        /// <summary>An insect's wing: narrow at the joint, widest past the middle, a round end.</summary>
        private static readonly PartOutline InsectInner = new(0.36f, -0.5f, 0.5f, 0.5f, -0.5f, 0.5f, -0.18f, -0.5f);

        private static readonly PartOutline InsectOuter = new(0.5f, -0.5f, 0.42f, 0.24f, 0.12f, 0.5f, -0.22f, 0.5f, -0.46f, 0.2f, -0.5f, -0.5f);

        /// <summary>A ray's disc: a broad snout, straight sides where the wings begin, a narrow back.</summary>
        public static readonly PartOutline RayDisc = new(0.5f, -0.2f, 0.5f, 0.2f, 0.4f, 0.5f, -0.38f, 0.5f, -0.5f, 0.16f, -0.5f, -0.16f, -0.38f, -0.5f, 0.4f, -0.5f);

        /// <summary>A ray's measures in its unit: half its disc's width (times how broad the species is) and its thickness, one
        /// wing panel's width (times the same) and its thickness at the disc.</summary>
        public const float RayDiscHalf = 0.8f, RayDiscThick = 0.32f, RayPanelWidth = 0.7f, RayPanelThick = 0.16f;

        /// <summary>The disc's sides lean in towards its back (thin along Y).</summary>
        public static readonly PartTaper RayDiscTaper = PartTaper.Top(0.86f, 0.9f);

        /// <summary>A big plate on a giant's back: as <see cref="CrestPlate"/>, one shape for all.</summary>
        public static PartOutline GiantPlate => CrestPoint;

        private readonly int _wing;

        private AnimalOutlines(uint backFin, uint sideFin, uint tailFin, uint crest, uint wing)
        {
            BackFin = backFin switch { 1 => TallFin, 2 => RayFin, 3 => PartOutline.Sail, _ => PartOutline.Fin };
            SideFin = sideFin switch { 1 => LeafFin, 2 => RayedFin, _ => PartOutline.Flipper };
            TailFin = tailFin switch { 1 => SharkTail, 2 => PaddleTail, _ => PartOutline.TailFin };
            CrestPlate = crest switch { 1 => CrestPoint, 2 => CrestComb, _ => CrestTooth };
            _wing = (int)wing;
        }

        /// <summary>A back fin (thin along X).</summary>
        public PartOutline BackFin { get; }

        /// <summary>A side fin of the right side (thin along Y).</summary>
        public PartOutline SideFin { get; }

        /// <summary>A fish's upright tail fin (thin along X).</summary>
        public PartOutline TailFin { get; }

        /// <summary>One plate of the crest along the back (thin along X).</summary>
        public PartOutline CrestPlate { get; }

        /// <summary>True for an animal of the earth that has no drawing to keep.</summary>
        public static bool IsNatural(string? speciesId) => speciesId != null && Natural.Contains(speciesId);

        /// <summary>True for a creature somebody drew: its shape is not the client's to change.</summary>
        public static bool KeepsItsDrawing(string? speciesId) => CreatureCoat.IsAuthored(speciesId) && !IsNatural(speciesId);

        /// <summary>The outlines of a species, or null when it keeps the shape it was drawn with.</summary>
        public static AnimalOutlines? For(string? speciesId, int voiceSeed)
        {
            if (KeepsItsDrawing(speciesId))
            {
                return null;
            }

            if (IsNatural(speciesId))
            {
                return new AnimalOutlines(0, 0, 0, 0, 0);
            }

            uint seed = CreatureCoat.SpeciesSeed(speciesId, voiceSeed);
            return new AnimalOutlines(CoatMix.Mix(seed, SaltBackFin) % 4, CoatMix.Mix(seed, SaltSideFin) % 3, CoatMix.Mix(seed, SaltTailFin) % 3,
                CoatMix.Mix(seed, SaltCrest) % 3, CoatMix.Mix(seed, SaltWing) % 3);
        }

        /// <summary>The inner or the outer panel of a right wing without feathers (thin along Y). Two pairs and more are an
        /// insect's.</summary>
        public PartOutline WingPanel(bool outer, int pairs)
        {
            if (pairs > 1)
            {
                return outer ? InsectOuter : InsectInner;
            }

            return _wing switch
            {
                1 => outer ? BatOuter : BatInner,
                2 => outer ? SailOuter : SailInner,
                _ => outer ? PartOutline.WingOuter : PartOutline.WingInner,
            };
        }

        /// <summary>How deep a ray's wing is at the four seams of its three panels, as shares of the disc's length: each
        /// panel ends as deep as the next begins, so the edge runs on in one line to the tip.</summary>
        public static float RaySeam(int seam) => seam switch
        {
            0 => 0.78f,
            1 => 0.6f,
            2 => 0.34f,
            _ => 0.08f,
        };

        /// <summary>How far a panel reaches in under what it hangs on, as a share of its width: the outer ones a little under the
        /// panel before, so the wave opens no gap; the first one under the disc's leaning side (<see cref="RayDiscTaper"/>).</summary>
        public static float RayLap(int panel) => panel == 0 ? 0.14f : 0.06f;

        /// <summary>The taper that brings a ray's right panel <paramref name="panel"/> from its own seam to the next.</summary>
        public static PartTaper RayTaper(int panel) => PartTaper.Right(1f, RaySeam(panel + 1) / RaySeam(panel), 0f, -0.5f);

        /// <summary>How far behind the middle of the disc a panel's own middle lies (a share of the disc's length): the
        /// wing sweeps back, and every panel starts where the one before it ended.</summary>
        public static float RaySweep(int panel)
        {
            float back = -0.01f;
            for (int i = 0; i < panel; i++)
            {
                back += 0.25f * (RaySeam(i) - RaySeam(i + 1)); // half of RayTaper's shift
            }

            return back;
        }
    }
}
