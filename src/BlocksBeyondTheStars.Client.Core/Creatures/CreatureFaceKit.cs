// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The snout of a rolled animal.</summary>
    public enum CreatureMuzzle
    {
        /// <summary>None: the plain front of the head with a mouth line (a fish).</summary>
        None,

        /// <summary>A cat's or a cub's.</summary>
        Short,

        /// <summary>A deer's or a horse's.</summary>
        Long,

        /// <summary>Nearly as wide as the head, with two nostrils (a cow, a hippo).</summary>
        Broad,

        /// <summary>Deep and hardly standing out (a guinea pig, a wombat).</summary>
        Blunt,

        /// <summary>Runs to a small nose (a fox, a shrew).</summary>
        Pointed,

        /// <summary>A short cone of horn.</summary>
        Beak,

        /// <summary>A deep beak with a hooked tip.</summary>
        HookedBeak,

        /// <summary>A duck's: wide and flat.</summary>
        Bill,
    }

    /// <summary>The ears of a rolled animal.</summary>
    public enum CreatureEars
    {
        None,

        /// <summary>Upright and pointed.</summary>
        Upright,

        /// <summary>Round, on the corners of the head.</summary>
        Round,

        /// <summary>A hare's.</summary>
        Long,

        /// <summary>Hanging beside the head.</summary>
        Drooping,

        /// <summary>Held out to the sides like leaves (a cow, a deer).</summary>
        Sideways,

        /// <summary>Upright with a tuft on the tip (a lynx, a squirrel).</summary>
        Tufted,
    }

    /// <summary>
    /// The face of a rolled standard animal: which snout and which ears it has, how big they are, whether the snout is pale
    /// and whether it has cheeks. Read off the build, the temper and the habitat, decided by the species' seed. All sizes in
    /// units (u = half the animal's size). Before this every rolled animal wore the same bare cube with two eyes.
    /// <para>Pure and Unity-free; <c>CreatureBuilder.Face.cs</c> draws it.</para>
    /// </summary>
    public readonly struct CreatureFaceKit
    {
        /// <summary>The height of the mouth above the bottom of the head, as a share of the head: the jaw is what is below
        /// (<c>CreatureBuilder.AddHeadBox</c> cuts every head there).</summary>
        public const float JawShare = 0.3f;

        private const uint SaltMuzzle = 71, SaltEars = 72, SaltPale = 73, SaltCheeks = 74, SaltDepth = 75, SaltEarSize = 76;

        public readonly CreatureMuzzle Muzzle;
        public readonly CreatureEars Ears;

        /// <summary>How far the snout stands out of the skull, how wide it is, how high its upper half and its lower half
        /// (on the jaw) are.</summary>
        public readonly float Depth, Width, Upper, Lower;

        /// <summary>What the tip keeps of the root's width and height.</summary>
        public readonly float TipWidth, TipHeight;

        /// <summary>The snout wears the pale colour of the belly.</summary>
        public readonly bool Pale;

        /// <summary>Two full cheeks beside the mouth.</summary>
        public readonly bool Cheeks;

        /// <summary>Length and width of an ear.</summary>
        public readonly float EarLength, EarWidth;

        private CreatureFaceKit(in BodyTraits t, CreatureBuild build, in BuildShape s)
        {
            Muzzle = MuzzleFor(t, build);
            Ears = EarsFor(t, build, Muzzle);
            var m = Measures(Muzzle);
            float vary = t.Vary(SaltDepth, 0.88f, 1.12f);
            Depth = m.Depth * vary * s.HeadD;
            Width = m.Width * s.HeadW;
            Upper = m.Upper * s.HeadH;
            Lower = m.Lower * s.HeadH;
            TipWidth = m.TipWidth;
            TipHeight = m.TipHeight;
            bool snout = Muzzle is CreatureMuzzle.Short or CreatureMuzzle.Long or CreatureMuzzle.Broad or CreatureMuzzle.Blunt or CreatureMuzzle.Pointed;
            Pale = snout && t.Roll(SaltPale) < 0.45f;
            Cheeks = Muzzle is CreatureMuzzle.Short or CreatureMuzzle.Blunt
                && build is CreatureBuild.Hopper or CreatureBuild.Climber or CreatureBuild.Waddler && t.Roll(SaltCheeks) < 0.6f;
            float size = t.Vary(SaltEarSize, 0.85f, 1.2f) * s.HeadW;
            EarLength = EarMeasure(Ears).Length * size;
            EarWidth = EarMeasure(Ears).Width * size;
        }

        /// <summary>The face of a species.</summary>
        public static CreatureFaceKit For(in BodyTraits t, CreatureBuild build, in BuildShape shape) => new CreatureFaceKit(t, build, shape);

        /// <summary>True for a face of horn (no muzzle, no ears, no nose).</summary>
        public bool HasBeak => Muzzle is CreatureMuzzle.Beak or CreatureMuzzle.HookedBeak or CreatureMuzzle.Bill;

        /// <summary>How big an eye wants to be on a head this wide (units): big eyes are the friendliest part of a face.</summary>
        public static float EyeSize(float headWidth) => Math.Max(0.27f, Math.Min(0.40f, headWidth * 0.42f));

        /// <summary>The eyes of this face in units, from the middle of the whole head with its jaw. They begin on top of the snout
        /// and may look a little over the crown: kept below it, a flat head and every head with three eyes or more had dots for
        /// eyes, whatever size they were meant to have.</summary>
        public CreatureHeadSpots.Eye[] EyesOn(int count, in BuildShape s)
        {
            bool fish = Muzzle == CreatureMuzzle.None;
            float floor = fish ? -s.HeadH : (s.HeadH * (JawShare - 0.53f)) + Upper;
            return CreatureHeadSpots.EyesFor(count, s.HeadW * (fish ? 0.72f : 0.94f), s.HeadH * (fish ? 0.72f : 1.2f), EyeSize(s.HeadW), floor);
        }

        /// <summary>How the skull narrows: upwards on a land animal, to the front on a fish. Its lower edge is the mouth and stays
        /// level, or one would look through between it and the jaw.</summary>
        public static PartTaper SkullFor(CreatureBuild build)
            => build == CreatureBuild.Swimmer ? PartTaper.Front(0.72f, 0.80f, -1f) : PartTaper.Top(0.88f, 0.90f, -0.25f);

        /// <summary>The snout that goes with a build and a temper.</summary>
        private static CreatureMuzzle MuzzleFor(in BodyTraits t, CreatureBuild build)
        {
            if (build == CreatureBuild.Swimmer)
            {
                return CreatureMuzzle.None;
            }

            float roll = t.Roll(SaltMuzzle);
            if (t.IsBird)
            {
                bool hunter = !t.IsPeaceful || t.Temper == "Territorial";
                return build == CreatureBuild.Waddler && roll < 0.7f ? CreatureMuzzle.Bill
                    : roll < (hunter ? 0.75f : 0.25f) ? CreatureMuzzle.HookedBeak
                    : CreatureMuzzle.Beak;
            }

            return build switch
            {
                CreatureBuild.Runner => t.IsPeaceful
                    ? Pick(roll, 0.55f, CreatureMuzzle.Long, 0.75f, CreatureMuzzle.Short, CreatureMuzzle.Pointed)
                    : Pick(roll, 0.55f, CreatureMuzzle.Pointed, 0.85f, CreatureMuzzle.Long, CreatureMuzzle.Short),
                CreatureBuild.Grazer => Pick(roll, 0.45f, CreatureMuzzle.Broad, 0.8f, CreatureMuzzle.Long, CreatureMuzzle.Blunt),
                CreatureBuild.Hopper => Pick(roll, 0.5f, CreatureMuzzle.Short, 0.8f, CreatureMuzzle.Blunt, CreatureMuzzle.Pointed),
                CreatureBuild.Lumberer => Pick(roll, 0.45f, CreatureMuzzle.Broad, 0.75f, CreatureMuzzle.Short, CreatureMuzzle.Blunt),
                CreatureBuild.Waddler => Pick(roll, 0.5f, CreatureMuzzle.Blunt, 0.75f, CreatureMuzzle.Broad, CreatureMuzzle.Pointed),
                CreatureBuild.Crawler => Pick(roll, 0.45f, CreatureMuzzle.Broad, 0.75f, CreatureMuzzle.Long, CreatureMuzzle.Pointed),
                _ => Pick(roll, 0.45f, CreatureMuzzle.Short, 0.7f, CreatureMuzzle.Pointed, CreatureMuzzle.Blunt),
            };
        }

        /// <summary>The ears that go with a build. Birds and swimmers have none, crawlers and many-leggers often none; with
        /// horns or stalked eyes on the crown the ears go to the sides. A pair of horns stands where ears on the crown would, so
        /// such a head never has those.</summary>
        private static CreatureEars EarsFor(in BodyTraits t, CreatureBuild build, CreatureMuzzle muzzle)
        {
            if (build == CreatureBuild.Swimmer || muzzle is CreatureMuzzle.Beak or CreatureMuzzle.HookedBeak or CreatureMuzzle.Bill)
            {
                return CreatureEars.None;
            }

            float roll = t.Roll(SaltEars);
            bool horned = t.Horns >= 2;
            if (t.Heads > 1)
            {
                // Nothing sideways into the next head.
                return horned ? CreatureEars.None : Pick(roll, 0.4f, CreatureEars.Upright, 0.8f, CreatureEars.Round, CreatureEars.None);
            }

            if (build == CreatureBuild.Crawler || t.Legs >= 6)
            {
                return Pick(roll, 0.55f, CreatureEars.None, 0.8f, horned ? CreatureEars.Sideways : CreatureEars.Round, CreatureEars.Sideways);
            }

            if (horned || t.Stalks)
            {
                return Pick(roll, 0.55f, CreatureEars.Sideways, 0.85f, CreatureEars.Drooping, horned ? CreatureEars.Drooping : CreatureEars.Round);
            }

            return build switch
            {
                CreatureBuild.Runner => t.IsPeaceful
                    ? Pick(roll, 0.45f, CreatureEars.Sideways, 0.75f, CreatureEars.Long, CreatureEars.Upright)
                    : Pick(roll, 0.65f, CreatureEars.Upright, 0.85f, CreatureEars.Tufted, CreatureEars.Drooping),
                CreatureBuild.Grazer => Pick(roll, 0.45f, CreatureEars.Sideways, 0.8f, CreatureEars.Drooping, CreatureEars.Round),
                CreatureBuild.Hopper => Pick(roll, 0.6f, CreatureEars.Long, 0.8f, CreatureEars.Round, CreatureEars.Drooping),
                CreatureBuild.Lumberer => Pick(roll, 0.65f, CreatureEars.Round, 0.85f, CreatureEars.Upright, CreatureEars.Drooping),
                CreatureBuild.Waddler => Pick(roll, 0.5f, CreatureEars.Round, 0.75f, CreatureEars.Drooping, CreatureEars.Upright),
                _ => Pick(roll, 0.4f, CreatureEars.Tufted, 0.75f, CreatureEars.Round, CreatureEars.Upright),
            };
        }

        private static T Pick<T>(float roll, float first, T a, float second, T b, T c) => roll < first ? a : roll < second ? b : c;

        // Shares of the head: depth of its depth, width of its width, the two heights of its height.
        private static (float Depth, float Width, float Upper, float Lower, float TipWidth, float TipHeight) Measures(CreatureMuzzle muzzle) => muzzle switch
        {
            CreatureMuzzle.Short => (0.30f, 0.60f, 0.28f, 0.20f, 0.90f, 0.84f),
            CreatureMuzzle.Long => (0.72f, 0.50f, 0.31f, 0.22f, 0.80f, 0.72f),
            CreatureMuzzle.Broad => (0.44f, 0.88f, 0.34f, 0.26f, 0.94f, 0.88f),
            CreatureMuzzle.Blunt => (0.22f, 0.74f, 0.35f, 0.26f, 0.92f, 0.90f),
            CreatureMuzzle.Pointed => (0.62f, 0.52f, 0.29f, 0.20f, 0.42f, 0.44f),
            CreatureMuzzle.Beak => (0.55f, 0.34f, 0.26f, 0.13f, 0.30f, 0.30f),
            CreatureMuzzle.HookedBeak => (0.50f, 0.40f, 0.32f, 0.15f, 0.55f, 0.60f),
            CreatureMuzzle.Bill => (0.66f, 0.66f, 0.15f, 0.10f, 1f, 0.55f),
            _ => (0f, 0f, 0f, 0f, 1f, 1f),
        };

        // Shares of the head's width.
        private static (float Length, float Width) EarMeasure(CreatureEars ears) => ears switch
        {
            CreatureEars.Upright => (0.52f, 0.34f),
            CreatureEars.Round => (0.40f, 0.42f),
            CreatureEars.Long => (0.80f, 0.27f),
            CreatureEars.Drooping => (0.62f, 0.32f),
            CreatureEars.Sideways => (0.56f, 0.30f),
            CreatureEars.Tufted => (0.56f, 0.32f),
            _ => (0f, 0f),
        };
    }
}
