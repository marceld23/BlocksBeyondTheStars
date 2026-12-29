// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The pivot of the avatar a piece of work clothing hangs on.</summary>
    public enum TownLifeAnchor
    {
        /// <summary>The body root, in metres.</summary>
        Body,

        /// <summary>The head, in its own units (1 wide, its front at z = 0.5, its top at y = 0.5).</summary>
        Head,

        /// <summary>The elbows and the knees, in metres: the joint at the origin, the forearm or the shin below it.</summary>
        ElbowLeft,
        ElbowRight,
        KneeLeft,
        KneeRight,
    }

    /// <summary>One extra box of a keeper's clothes: where it hangs, the box in that pivot's frame and its colour (0xRRGGBB).</summary>
    public readonly struct TownLifePart
    {
        public TownLifePart(string name, TownLifeAnchor anchor, AvatarBox box, int rgb)
        {
            Name = name;
            Anchor = anchor;
            Box = box;
            Rgb = rgb;
        }

        public string Name { get; }

        public TownLifeAnchor Anchor { get; }

        public AvatarBox Box { get; }

        public int Rgb { get; }
    }

    /// <summary>
    /// The looks of the town life's keepers (#4682-#4684): an NPC whose <c>NetNpc.Look</c> is one of the three keys. An
    /// ordinary person — skin, hair, beard, size and face as the server and the face seed say — in the clothes of the work:
    /// <list type="bullet">
    /// <item><b>The teacher</b> keeps the person's own clothes and wears dark glasses and a warm scarf.</item>
    /// <item><b>The scrap dealer</b> wears blue-grey overalls with straps, brass buckles, a wrench in the pocket and knee
    /// patches over an orange shirt, and a cap with goggles.</item>
    /// <item><b>The firefighter</b> wears a dark blue jacket and trousers with bright yellow stripes and a red helmet with a
    /// yellow badge.</item>
    /// </list>
    /// The box lists are plain data the Unity side puts on the avatar once: nothing per frame, no texture, no light source (the
    /// stripes are bright, they do not glow), the same on every graphics tier. Nothing rides on the wire beyond the look id; an
    /// older client shows the plain person.
    /// </summary>
    public sealed class TownLifeLook
    {
        /// <summary>The look ids the server sends (<c>CityPosts.TeacherLook</c>, <c>ScrapDealerLook</c>, <c>FirefighterLook</c>).</summary>
        public const string TeacherKey = "teacher";
        public const string ScrapDealerKey = "scrap_dealer";
        public const string FirefighterKey = "firefighter";

        public const int Glasses = 0x2B2F3D;
        public const int Scarf = 0x2FA48E;
        public const int ScarfStripe = 0xF2E3C6;

        public const int Overalls = 0x55708C;
        public const int OverallsPocket = 0x455D76;
        public const int WorkShirt = 0xD9803A;
        public const int Brass = 0xD9B45A;
        public const int Steel = 0xC4CBD3;
        public const int Patch = 0x8A6A45;
        public const int Cap = 0x43576B;
        public const int GoggleFrame = 0x3A3F4A;
        public const int GoggleGlass = 0xFFC44D;

        public const int FireJacket = 0x34406A;
        public const int FireTrousers = 0x2C3658;
        public const int Stripe = 0xE2F048;
        public const int Helmet = 0xD42A2A;
        public const int HelmetCrest = 0xA81F22;
        public const int Badge = 0xF5C542;

        private static readonly Dictionary<string, TownLifeLook> All = new Dictionary<string, TownLifeLook>(StringComparer.Ordinal)
        {
            [TeacherKey] = new TownLifeLook(null, null, null, TeacherParts()),
            [ScrapDealerKey] = new TownLifeLook(WorkShirt, WorkShirt, Overalls, ScrapDealerParts()),
            [FirefighterKey] = new TownLifeLook(FireJacket, FireJacket, FireTrousers, FirefighterParts()),
        };

        private TownLifeLook(int? torso, int? arms, int? legs, TownLifePart[] parts)
        {
            Torso = torso;
            Arms = arms;
            Legs = legs;
            Parts = parts;
        }

        /// <summary>The colours the figure is built in, or null for the person's own.</summary>
        public int? Torso { get; }

        public int? Arms { get; }

        public int? Legs { get; }

        /// <summary>The extra boxes, each in the frame of its pivot.</summary>
        public IReadOnlyList<TownLifePart> Parts { get; }

        /// <summary>Whether a pair of glasses sits before the eyes.</summary>
        public bool HasGlasses => Parts.Any(p => p.Name.StartsWith("Glasses", StringComparison.Ordinal));

        /// <summary>The three look ids.</summary>
        public static IReadOnlyCollection<string> Keys => All.Keys;

        /// <summary>The look of <paramref name="look"/>, or null when it is none of the three.</summary>
        public static TownLifeLook? For(string? look) => look != null && All.TryGetValue(look, out var found) ? found : null;

        private static TownLifePart[] TeacherParts()
        {
            var parts = new List<TownLifePart>();
            foreach (int side in new[] { -1, 1 })
            {
                // A thin frame round each eye: open in the middle, so the person's own eyes stay as they are.
                string s = side < 0 ? "L" : "R";
                parts.Add(Head("GlassesTop" + s, side * 0.13f, 0.165f, 0.555f, 0.25f, 0.025f, 0.03f, Glasses));
                parts.Add(Head("GlassesLow" + s, side * 0.13f, -0.015f, 0.555f, 0.25f, 0.025f, 0.03f, Glasses));
                parts.Add(Head("GlassesIn" + s, side * 0.0175f, 0.075f, 0.555f, 0.025f, 0.17f, 0.03f, Glasses));
                parts.Add(Head("GlassesOut" + s, side * 0.2425f, 0.075f, 0.555f, 0.025f, 0.17f, 0.03f, Glasses));
                parts.Add(Head("GlassesHinge" + s, side * 0.385f, 0.165f, 0.55f, 0.28f, 0.025f, 0.03f, Glasses));
                parts.Add(Head("GlassesTemple" + s, side * 0.515f, 0.165f, 0.3f, 0.03f, 0.03f, 0.52f, Glasses));
            }

            // The scarf lies round the collar under the chin, one end hangs down in front.
            parts.Add(Body("Scarf", 0f, 1.615f, 0f, 0.36f, 0.1f, 0.39f, Scarf));
            parts.Add(Body("ScarfEnd", 0.09f, 1.47f, 0.175f, 0.09f, 0.24f, 0.03f, Scarf));
            parts.Add(Body("ScarfStripeTop", 0.09f, 1.44f, 0.181f, 0.102f, 0.025f, 0.03f, ScarfStripe));
            parts.Add(Body("ScarfStripeLow", 0.09f, 1.385f, 0.181f, 0.102f, 0.025f, 0.03f, ScarfStripe));
            return parts.ToArray();
        }

        private static TownLifePart[] ScrapDealerParts()
        {
            var parts = new List<TownLifePart>
            {
                // The overalls: round the belly, a bib in front and behind, two straps over the shoulders.
                Body("Belly", 0f, 1.18f, 0f, 0.476f, 0.272f, 0.316f, Overalls),
                Body("Bib", 0f, 1.4f, 0.165f, 0.4f, 0.26f, 0.03f, Overalls),
                Body("BibBack", 0f, 1.4f, -0.165f, 0.36f, 0.26f, 0.03f, Overalls),
                Body("StrapL", -0.15f, 1.585f, 0f, 0.06f, 0.15f, 0.36f, Overalls),
                Body("StrapR", 0.15f, 1.585f, 0f, 0.06f, 0.15f, 0.36f, Overalls),
                Body("BuckleL", -0.15f, 1.5f, 0.182f, 0.05f, 0.045f, 0.02f, Brass),
                Body("BuckleR", 0.15f, 1.5f, 0.182f, 0.05f, 0.045f, 0.02f, Brass),
                Body("Pocket", 0f, 1.375f, 0.184f, 0.18f, 0.1f, 0.02f, OverallsPocket),
                Body("Wrench", 0.045f, 1.44f, 0.184f, 0.026f, 0.11f, 0.011f, Steel),
                Body("WrenchHead", 0.045f, 1.5f, 0.184f, 0.055f, 0.03f, 0.011f, Steel),

                // The cap over the hair, goggles pushed up on it.
                Head("Cap", 0f, 0.58f, -0.02f, 1.14f, 0.2f, 1.16f, Cap),
                Head("CapPeak", 0f, 0.5f, 0.6f, 0.86f, 0.05f, 0.34f, Cap),
                Head("GoggleBridge", 0f, 0.6f, 0.545f, 0.12f, 0.04f, 0.05f, GoggleFrame),
            };
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                parts.Add(Head("Goggle" + s, side * 0.16f, 0.605f, 0.55f, 0.24f, 0.14f, 0.08f, GoggleFrame));
                parts.Add(Head("GoggleGlass" + s, side * 0.16f, 0.605f, 0.58f, 0.17f, 0.085f, 0.04f, GoggleGlass));
                parts.Add(new TownLifePart("KneePatch" + s, side < 0 ? TownLifeAnchor.KneeLeft : TownLifeAnchor.KneeRight,
                    new AvatarBox(0f, -0.01f, 0.1f, 0.15f, 0.16f, 0.04f), Patch));
            }

            return parts.ToArray();
        }

        private static TownLifePart[] FirefighterParts()
        {
            var parts = new List<TownLifePart>
            {
                // Bright stripes round the chest and the hem of the jacket, a zip down the front.
                Body("StripeChest", 0f, 1.42f, 0f, 0.6f, 0.05f, 0.36f, Stripe),
                Body("StripeHem", 0f, 1.12f, 0f, 0.48f, 0.05f, 0.32f, Stripe),
                Body("Zip", 0f, 1.45f, 0.177f, 0.035f, 0.35f, 0.03f, Steel),
                Body("Pocket", -0.17f, 1.52f, 0.17f, 0.11f, 0.08f, 0.024f, FireTrousers),

                // The helmet over the hair: shell, brim, crest, a neck guard and the badge above the brow.
                Head("HelmetShell", 0f, 0.5f, -0.02f, 1.16f, 0.44f, 1.16f, Helmet),
                Head("HelmetBrim", 0f, 0.27f, 0.04f, 1.34f, 0.06f, 1.4f, Helmet),
                Head("HelmetCrest", 0f, 0.76f, -0.03f, 0.2f, 0.16f, 1.02f, HelmetCrest),
                Head("HelmetBadge", 0f, 0.5f, 0.57f, 0.3f, 0.26f, 0.06f, Badge),
                Head("HelmetNeck", 0f, 0.03f, -0.57f, 0.98f, 0.46f, 0.16f, HelmetCrest),
            };
            foreach (int side in new[] { -1, 1 })
            {
                string s = side < 0 ? "L" : "R";
                parts.Add(new TownLifePart("StripeSleeve" + s, side < 0 ? TownLifeAnchor.ElbowLeft : TownLifeAnchor.ElbowRight,
                    new AvatarBox(0f, -0.28f, 0f, 0.172f, 0.05f, 0.172f), Stripe));
                parts.Add(new TownLifePart("StripeShin" + s, side < 0 ? TownLifeAnchor.KneeLeft : TownLifeAnchor.KneeRight,
                    new AvatarBox(0f, -0.24f, 0f, 0.222f, 0.05f, 0.222f), Stripe));
            }

            return parts.ToArray();
        }

        private static TownLifePart Body(string name, float x, float y, float z, float w, float h, float d, int rgb)
            => new TownLifePart(name, TownLifeAnchor.Body, new AvatarBox(x, y, z, w, h, d), rgb);

        private static TownLifePart Head(string name, float x, float y, float z, float w, float h, float d, int rgb)
            => new TownLifePart(name, TownLifeAnchor.Head, new AvatarBox(x, y, z, w, h, d), rgb);
    }
}
