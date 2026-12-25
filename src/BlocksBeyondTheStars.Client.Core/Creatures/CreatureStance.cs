// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>How a rolled standard animal is built: the outline it is recognised by from thirty metres away.</summary>
    public enum CreatureBuild
    {
        /// <summary>Long thin legs, a deep chest and a tucked-up belly, the head carried high (a gazelle, a stork).</summary>
        Runner,

        /// <summary>A barrel on four posts, the head a little below the back (a cow, a tapir).</summary>
        Grazer,

        /// <summary>A high round rump, a small chest, big thighs, long feet (a hare, a jerboa).</summary>
        Hopper,

        /// <summary>Mighty shoulders, a back that falls off behind, a low head, thick legs (a bear, a bison).</summary>
        Lumberer,

        /// <summary>As wide as it is tall, on short legs, with hardly a neck (a guinea pig, a duck).</summary>
        Waddler,

        /// <summary>Flat and wide, close to the ground, a thick tail (a lizard, a newt).</summary>
        Crawler,

        /// <summary>A short body, higher behind than in front, a big head, a long tail that curls up (a lemur, a cave
        /// beetle).</summary>
        Climber,

        /// <summary>No legs at all: thickest behind the head, slim at the tail.</summary>
        Swimmer,
    }

    /// <summary>What a rolled animal stands on.</summary>
    public enum CreatureFootKind
    {
        /// <summary>A soft foot with three toes.</summary>
        Paw,

        /// <summary>One hoof.</summary>
        Hoof,

        /// <summary>Two hooves side by side (a deer, a cow).</summary>
        SplitHoof,

        /// <summary>Three long toes to the front and one to the back.</summary>
        Bird,

        /// <summary>A flat web that spreads to the front.</summary>
        Web,
    }

    /// <summary>What the standard body is drawn from: the traits a species rolled long before there were builds, and its
    /// seed. Two clients that read the same <see cref="NetCreature"/> get the same values, so they draw the same animal.</summary>
    public readonly struct BodyTraits
    {
        public readonly uint Seed;
        public readonly int Legs, Segments, Heads, Eyes, Horns, WingPairs;
        public readonly float Size;
        public readonly bool Wings, Feathered, Tail, Fins, Stalks;
        public readonly string Habitat, Temper;

        public BodyTraits(uint seed, int legs, int segments, float size, string habitat, string temper, int heads = 1, int eyes = 2, int horns = 0,
            bool wings = false, bool feathered = false, int wingPairs = 1, bool tail = false, bool fins = false, bool stalks = false)
        {
            Seed = seed;
            Legs = Clamp(legs, 0, 8);
            Segments = Clamp(segments, 1, 4);
            Heads = Clamp(heads, 1, 3);
            Eyes = Clamp(eyes, 0, 8);
            Horns = Clamp(horns, 0, 4);
            WingPairs = Clamp(wingPairs, 1, 3);
            Size = size;
            Wings = wings;
            Feathered = feathered;
            Tail = tail;
            Fins = fins;
            Stalks = stalks;
            Habitat = habitat ?? string.Empty;
            Temper = temper ?? string.Empty;
        }

        /// <summary>The traits of an animal on the wire. The size is the SPECIES' size — the individual's would give the calf
        /// another build than the cow — and <paramref name="feathered"/> is whether its hide is a plumage.</summary>
        public static BodyTraits Of(NetCreature c, bool feathered)
            => new BodyTraits(CreatureCoat.SpeciesSeed(c.SpeciesId, c.VoiceSeed), c.Legs, c.BodySegments, c.SpeciesSize > 0f ? c.SpeciesSize : c.Size,
                c.Habitat, c.Temperament, c.Heads, c.Eyes, c.Horns, c.HasWings, feathered, c.WingPairs, c.HasTail, c.HasFins, c.EyeStalks);

        /// <summary>An animal in plumage with one pair of wings on two legs: it gets a beak and bird's feet.</summary>
        public bool IsBird => Wings && Feathered && WingPairs == 1 && (Legs == 2 || Legs == 3);

        /// <summary>An animal that never starts a fight.</summary>
        public bool IsPeaceful => Temper != "Aggressive" && Temper != "PackHunter";

        /// <summary>The reach the server gives the head of a standard body, in units: nothing drawn may stand further out
        /// (<c>CreatureFootprint.Radius</c> for the segment bodies).</summary>
        public float Reach => (0.55f * Segments) + 0.5f;

        /// <summary>A number of 0..1 of this species' own for one decision.</summary>
        public float Roll(uint salt) => (CoatMix.Mix(Seed, salt) & 0xFFFFu) / 65535f;

        /// <summary>A factor between <paramref name="low"/> and <paramref name="high"/> of this species' own.</summary>
        public float Vary(uint salt, float low, float high) => low + ((high - low) * Roll(salt));

        private static int Clamp(int v, int low, int high) => v < low ? low : v > high ? high : v;
    }

    /// <summary>One cross-section of a torso, in units: how high it starts above the belly's lowest point, how tall and how
    /// wide it is there.</summary>
    public readonly struct BodySection
    {
        public readonly float Lift, Height, Width;

        public BodySection(float lift, float height, float width)
        {
            Lift = lift;
            Height = height;
            Width = width;
        }

        public float Top => Lift + Height;

        public static BodySection Mix(BodySection a, BodySection b, float t)
            => new BodySection(a.Lift + ((b.Lift - a.Lift) * t), a.Height + ((b.Height - a.Height) * t), a.Width + ((b.Width - a.Width) * t));

        public BodySection Scaled(float height, float width) => new BodySection(Lift * height, Height * height, Width * width);
    }

    /// <summary>The proportions of one species, in units (u = half its size): what <see cref="CreatureStance.ShapeFor"/>
    /// makes of a build, and <see cref="CreatureBodyLayout"/> lays out.</summary>
    public struct BuildShape
    {
        /// <summary>Air between the ground and the belly.</summary>
        public float Clearance;

        public BodySection Rump, Waist, Chest;

        /// <summary>Length of the torso as a share of 1.1 units per segment.</summary>
        public float Length;

        /// <summary>The neck: links (0 = the head sits on the chest), their length together, how steep they rise (degrees),
        /// and how thick they are at the shoulders.</summary>
        public int NeckLinks;
        public float NeckLength, NeckDeg, NeckWidth;

        /// <summary>The skull: width, height (with the jaw), depth.</summary>
        public float HeadW, HeadH, HeadD;

        /// <summary>The shin's thickness, and the thigh over it (width) at the front and at the back.</summary>
        public float LegThick, ThighFront, ThighBack;

        /// <summary>The tail: links, length, thickness at the root, how steep it rises (degrees, below 0 it hangs) and how much
        /// steeper from link to link.</summary>
        public int TailLinks;
        public float TailLength, TailThick, TailDeg, TailCurl;

        /// <summary>The animal wears feathers: a fan of them grows on from the end of its tail.</summary>
        public bool Plumed;

        /// <summary>Length of the foot as a share of the leg's thickness.</summary>
        public float FootLength;

        /// <summary>How steep a tail link rises (degrees). The last link of a plumed tail bends back towards level, because its
        /// fan goes the same way: hanging straight down it would sweep the ground.</summary>
        public readonly float TailSlope(int link)
            => (TailDeg + (link * TailCurl)) * (Plumed && link == TailLinks - 1 ? 0.4f : 1f);
    }

    /// <summary>
    /// Which build a rolled animal has and what that means in numbers. The rolls of the generator only ever changed colours
    /// and counts on one and the same body — a row of slabs — so every species looked like the last one with other extras.
    /// A build is read off what is already there (legs, segments, size, temper, habitat) with the species' seed deciding
    /// between the ones that fit, so nothing new travels on the wire and no world rolls anything else.
    /// <para>Pure and Unity-free: the client's <c>CreatureBuilder.Stance.cs</c> draws it.</para>
    /// </summary>
    public static class CreatureStance
    {
        // The salts of the body's own decisions; the coat's end at 25 (CoatMix), the outlines' at 45 (AnimalOutlines), the
        // face has 71 to 76 (CreatureFaceKit).
        internal const uint SaltBuild = 61, SaltHeight = 62, SaltWidth = 63, SaltHead = 64, SaltNeck = 65, SaltLeg = 66, SaltTail = 67, SaltLength = 68, SaltFoot = 69;

        // Every number in units: a wolf-sized animal (size 1) has u = half a block.
        private static readonly Dictionary<CreatureBuild, BuildShape> Shapes = new Dictionary<CreatureBuild, BuildShape>
        {
            [CreatureBuild.Runner] = new BuildShape
            {
                Clearance = 0.92f,
                Length = 0.94f,
                Rump = new BodySection(0.06f, 0.80f, 0.76f),
                Waist = new BodySection(0.19f, 0.62f, 0.62f),
                Chest = new BodySection(0f, 0.92f, 0.80f),
                NeckLinks = 2,
                NeckLength = 0.60f,
                NeckDeg = 56f,
                NeckWidth = 0.52f,
                HeadW = 0.62f,
                HeadH = 0.58f,
                HeadD = 0.56f,
                LegThick = 0.20f,
                ThighFront = 1.4f,
                ThighBack = 1.65f,
                FootLength = 1.75f,
                TailLinks = 3,
                TailLength = 0.70f,
                TailThick = 0.17f,
                TailDeg = -20f,
                TailCurl = -18f,
            },
            [CreatureBuild.Hopper] = new BuildShape
            {
                Clearance = 0.46f,
                Length = 0.88f,
                Rump = new BodySection(0f, 1.16f, 1.06f),
                Waist = new BodySection(0.02f, 0.98f, 0.96f),
                Chest = new BodySection(0.05f, 0.72f, 0.76f),
                NeckLinks = 1,
                NeckLength = 0.26f,
                NeckDeg = 62f,
                NeckWidth = 0.46f,
                HeadW = 0.82f,
                HeadH = 0.76f,
                HeadD = 0.64f,
                LegThick = 0.20f,
                ThighFront = 1.25f,
                ThighBack = 2.1f,
                FootLength = 2.5f,
                TailLinks = 1,
                TailLength = 0.30f,
                TailThick = 0.32f,
                TailDeg = 30f,
            },
            [CreatureBuild.Lumberer] = new BuildShape
            {
                Clearance = 0.58f,
                Length = 1f,
                Rump = new BodySection(0.05f, 0.94f, 0.98f),
                Waist = new BodySection(0.02f, 1.14f, 1.12f),
                Chest = new BodySection(0f, 1.36f, 1.22f),
                NeckLinks = 1,
                NeckLength = 0.34f,
                NeckDeg = 4f,
                NeckWidth = 0.80f,
                HeadW = 0.80f,
                HeadH = 0.72f,
                HeadD = 0.62f,
                LegThick = 0.36f,
                ThighFront = 1.35f,
                ThighBack = 1.4f,
                FootLength = 1.6f,
                TailLinks = 2,
                TailLength = 0.34f,
                TailThick = 0.24f,
                TailDeg = -25f,
                TailCurl = -25f,
            },
            [CreatureBuild.Waddler] = new BuildShape
            {
                Clearance = 0.36f,
                Length = 0.92f,
                Rump = new BodySection(0.06f, 1.02f, 1.02f),
                Waist = new BodySection(0f, 1.24f, 1.26f),
                Chest = new BodySection(0.03f, 1.08f, 1.08f),
                NeckLinks = 0,
                NeckLength = 0f,
                NeckDeg = 0f,
                NeckWidth = 0.7f,
                HeadW = 0.92f,
                HeadH = 0.80f,
                HeadD = 0.62f,
                LegThick = 0.28f,
                ThighFront = 1.3f,
                ThighBack = 1.45f,
                FootLength = 1.7f,
                TailLinks = 2,
                TailLength = 0.36f,
                TailThick = 0.30f,
                TailDeg = 14f,
            },
            [CreatureBuild.Crawler] = new BuildShape
            {
                Clearance = 0.28f,
                Length = 1.04f,
                Rump = new BodySection(0.02f, 0.52f, 0.92f),
                Waist = new BodySection(0f, 0.62f, 1.18f),
                Chest = new BodySection(0.01f, 0.60f, 1.06f),
                NeckLinks = 1,
                NeckLength = 0.24f,
                NeckDeg = 12f,
                NeckWidth = 0.50f,
                HeadW = 0.86f,
                HeadH = 0.52f,
                HeadD = 0.62f,
                LegThick = 0.24f,
                ThighFront = 1.35f,
                ThighBack = 1.5f,
                FootLength = 1.9f,
                TailLinks = 4,
                TailLength = 1.45f,
                TailThick = 0.46f,
                TailDeg = -5f,
            },
            [CreatureBuild.Climber] = new BuildShape
            {
                Clearance = 0.62f,
                Length = 0.78f,
                Rump = new BodySection(0.08f, 0.88f, 0.86f),
                Waist = new BodySection(0.07f, 0.76f, 0.80f),
                Chest = new BodySection(0f, 0.80f, 0.88f),
                NeckLinks = 1,
                NeckLength = 0.30f,
                NeckDeg = 46f,
                NeckWidth = 0.52f,
                HeadW = 0.90f,
                HeadH = 0.82f,
                HeadD = 0.64f,
                LegThick = 0.21f,
                ThighFront = 1.35f,
                ThighBack = 1.7f,
                FootLength = 2.0f,
                TailLinks = 4,
                TailLength = 1.35f,
                TailThick = 0.17f,
                TailDeg = 24f,
                TailCurl = 18f,
            },
            [CreatureBuild.Swimmer] = new BuildShape
            {
                Clearance = 0.20f,
                Length = 1f,
                Rump = new BodySection(0.24f, 0.54f, 0.48f),
                Waist = new BodySection(0.03f, 0.98f, 0.94f),
                Chest = new BodySection(0f, 1.02f, 1.00f),
                NeckLinks = 0,
                NeckLength = 0f,
                NeckDeg = 0f,
                NeckWidth = 0.8f,
                HeadW = 0.92f,
                HeadH = 0.86f,
                HeadD = 0.64f,
                LegThick = 0.2f,
                ThighFront = 1.3f,
                ThighBack = 1.3f,
                FootLength = 1.8f,
                TailLinks = 3,
                TailLength = 1.05f,
                TailThick = 0.40f,
                TailDeg = 0f,
            },
            [CreatureBuild.Grazer] = new BuildShape
            {
                Clearance = 0.74f,
                Length = 1f,
                Rump = new BodySection(0.03f, 0.98f, 0.96f),
                Waist = new BodySection(0f, 1.06f, 1.14f),
                Chest = new BodySection(0f, 1.04f, 0.98f),
                NeckLinks = 1,
                NeckLength = 0.40f,
                NeckDeg = 20f,
                NeckWidth = 0.58f,
                HeadW = 0.74f,
                HeadH = 0.68f,
                HeadD = 0.60f,
                LegThick = 0.28f,
                ThighFront = 1.35f,
                ThighBack = 1.55f,
                FootLength = 1.55f,
                TailLinks = 3,
                TailLength = 0.80f,
                TailThick = 0.14f,
                TailDeg = -35f,
                TailCurl = -25f,
            },
        };

        private static readonly int BuildCount = Enum.GetValues(typeof(CreatureBuild)).Length;

        /// <summary>The build of a species.</summary>
        public static CreatureBuild BuildFor(in BodyTraits t)
        {
            var weights = new int[BuildCount];
            Weigh(t, weights);
            int sum = 0;
            foreach (int w in weights)
            {
                sum += w;
            }

            int pick = (int)(CoatMix.Mix(t.Seed, SaltBuild) % (uint)Math.Max(1, sum));
            for (int i = 0; i < weights.Length; i++)
            {
                pick -= weights[i];
                if (pick < 0)
                {
                    return (CreatureBuild)i;
                }
            }

            return CreatureBuild.Grazer;
        }

        /// <summary>How likely every build is for these traits (0 = it does not fit).</summary>
        public static void Weigh(in BodyTraits t, int[] weights)
        {
            Array.Clear(weights, 0, weights.Length);
            if (t.Legs <= 1)
            {
                weights[(int)CreatureBuild.Swimmer] = 1;
                return;
            }

            if (t.Legs <= 3)
            {
                Set(weights, runner: 40, waddler: 35, hopper: 25);
            }
            else if (t.Habitat == "Cave" || t.Legs >= 6)
            {
                Set(weights, crawler: 45, climber: 40, lumberer: 15);
            }
            else if (t.Habitat == "Amphibian")
            {
                Set(weights, crawler: 50, waddler: 30, hopper: 20);
            }
            else
            {
                ByTemper(t.Temper, weights);
            }

            FitSize(t, weights);
        }

        private static void ByTemper(string temper, int[] weights)
        {
            switch (temper)
            {
                case "Skittish": Set(weights, runner: 40, hopper: 30, grazer: 20, climber: 10); break;
                case "Territorial": Set(weights, lumberer: 45, grazer: 25, waddler: 15, crawler: 15); break;
                case "Aggressive":
                case "PackHunter": Set(weights, runner: 45, crawler: 30, lumberer: 25); break;
                default: Set(weights, grazer: 40, lumberer: 15, waddler: 15, runner: 15, climber: 15); break;
            }
        }

        private static void Set(int[] w, int runner = 0, int grazer = 0, int hopper = 0, int lumberer = 0, int waddler = 0, int crawler = 0, int climber = 0)
        {
            w[(int)CreatureBuild.Runner] = runner;
            w[(int)CreatureBuild.Grazer] = grazer;
            w[(int)CreatureBuild.Hopper] = hopper;
            w[(int)CreatureBuild.Lumberer] = lumberer;
            w[(int)CreatureBuild.Waddler] = waddler;
            w[(int)CreatureBuild.Crawler] = crawler;
            w[(int)CreatureBuild.Climber] = climber;
        }

        /// <summary>A big animal is heavy, a small one round or nimble, a long one low; a one-piece body cannot crawl.</summary>
        private static void FitSize(in BodyTraits t, int[] w)
        {
            bool two = t.Legs <= 3; // a two-legger keeps the choice it has
            if (t.Size >= 1.7f && !two)
            {
                w[(int)CreatureBuild.Lumberer] *= 2;
                w[(int)CreatureBuild.Grazer] *= 2;
                w[(int)CreatureBuild.Hopper] = 0;
            }
            else if (t.Size < 0.9f)
            {
                w[(int)CreatureBuild.Hopper] *= 2;
                w[(int)CreatureBuild.Climber] *= 2;
                w[(int)CreatureBuild.Waddler] *= 2;
                w[(int)CreatureBuild.Lumberer] = 0;
            }

            if (t.Segments >= 4 && !two)
            {
                w[(int)CreatureBuild.Hopper] = 0;
                w[(int)CreatureBuild.Waddler] = 0;
                w[(int)CreatureBuild.Crawler] *= 2;
                w[(int)CreatureBuild.Runner] = Math.Max(1, w[(int)CreatureBuild.Runner]);
            }
            else if (t.Segments == 1 && w[(int)CreatureBuild.Crawler] > 0)
            {
                w[(int)CreatureBuild.Climber] += w[(int)CreatureBuild.Crawler] / 2;
                w[(int)CreatureBuild.Waddler] += w[(int)CreatureBuild.Crawler] / 2;
                w[(int)CreatureBuild.Crawler] = 0;
            }
        }

        /// <summary>The proportions of a species: its build's, varied by the seed — a tenth in height, an eighth in width, the
        /// head for itself — so two grazers side by side are still two species.</summary>
        public static BuildShape ShapeFor(in BodyTraits t, CreatureBuild build)
        {
            var s = Shapes[build];
            if (t.Legs == 2 || t.Legs == 3)
            {
                Upright(ref s, build, t.Segments);
            }

            float high = t.Vary(SaltHeight, 0.92f, 1.08f), wide = t.Vary(SaltWidth, 0.88f, 1.14f);
            s.Rump = s.Rump.Scaled(high, wide);
            s.Waist = s.Waist.Scaled(high, wide);
            s.Chest = s.Chest.Scaled(high, wide);
            s.Length *= t.Vary(SaltLength, 0.94f, 1.06f);

            float leg = t.Vary(SaltLeg, 0.9f, 1.1f);
            s.Clearance *= build == CreatureBuild.Swimmer ? 1f : leg;
            s.LegThick *= t.Vary(SaltLeg + 100u, 0.92f, 1.12f) * Clamp((float)Math.Pow(Math.Max(0.4f, t.Size), 0.3), 0.8f, 1.3f);
            if (t.Legs >= 6)
            {
                s.LegThick *= 0.85f;
                s.ThighFront = s.ThighBack = 1.15f;
            }

            float head = t.Vary(SaltHead, 0.92f, 1.14f) * (t.Heads > 1 ? 0.8f : 1f);
            s.HeadW *= head;
            s.HeadH *= head;
            s.HeadD *= head;

            s.NeckDeg += t.Vary(SaltNeck, -8f, 8f);
            s.NeckLength *= t.Vary(SaltNeck + 100u, 0.85f, 1.12f);
            if (t.Heads > 1)
            {
                s.NeckLinks = build == CreatureBuild.Swimmer ? 0 : 1; // each head has a neck of its own
                s.NeckLength = Math.Max(0.3f, Math.Min(0.45f, s.NeckLength));
                s.NeckWidth = Math.Min(s.NeckWidth, 0.4f);
            }

            s.TailLength *= t.Vary(SaltTail, 0.8f, 1.25f);
            s.Plumed = t.Feathered;
            if (s.Plumed && s.TailDeg < 0f)
            {
                // Feathers carry a tail that would hang: its fan is longer than most legs, and hanging it swept the ground.
                (s.TailDeg, s.TailCurl) = (Math.Max(s.TailDeg, -14f), Math.Max(s.TailCurl, -6f));
            }

            if (t.IsBird)
            {
                // A short stump: the fan of tail feathers grows from its end and is the tail one sees.
                (s.TailLinks, s.TailLength, s.TailThick, s.TailDeg, s.TailCurl) = (1, 0.34f, 0.30f, 4f, 0f);
            }

            return s;
        }

        /// <summary>The feet that go with a build: a bird's toes or a duck's webs, hooves on many of the grass eaters, paws on
        /// everything else.</summary>
        public static CreatureFootKind FootFor(in BodyTraits t, CreatureBuild build)
        {
            if (t.IsBird)
            {
                return build == CreatureBuild.Waddler ? CreatureFootKind.Web : CreatureFootKind.Bird;
            }

            bool hooved = t.Legs == 4 && t.IsPeaceful && t.Habitat != "Amphibian" && t.Habitat != "Cave" && build is CreatureBuild.Grazer or CreatureBuild.Runner;
            float roll = t.Roll(SaltFoot);
            return !hooved || roll > 0.75f ? CreatureFootKind.Paw : roll < 0.48f ? CreatureFootKind.SplitHoof : CreatureFootKind.Hoof;
        }

        /// <summary>True for an animal the builds are for: a standard body that was rolled. Authored animals, and any body with
        /// a part designed for one of them (a comb, a fluke, claws, a pig's snout …), keep the shape they were drawn with.</summary>
        public static bool Fits(NetCreature c)
            => (string.IsNullOrEmpty(c.BodyPlan) || c.BodyPlan == "Standard") && !CreatureCoat.IsAuthored(c.SpeciesId)
                && IsNone(c.BeakStyle) && IsNone(c.SnoutStyle) && IsNone(c.EarStyle) && c.SnoutLength <= 0f
                && !c.HasComb && !c.HasClaws && !c.HasTeeth && !c.TailFluke && c.DorsalFins == 0 && c.Antennae == 0;

        private static bool IsNone(string? style) => string.IsNullOrEmpty(style) || style == "None";

        private static float Clamp(float v, float low, float high) => v < low ? low : v > high ? high : v;

        /// <summary>
        /// Two legs under the middle of the weight: the runner becomes an ostrich, the waddler a duck, the hopper a sparrow. The
        /// trunk is an egg — deepest over the legs, the chest carried a little higher, the rump drawn up behind — with a steeper
        /// neck and a smaller head than on four legs, and a runner's tail stands out level behind as a counterweight.
        /// <para>More segments make such an animal stouter and only a little longer: at the full length of a four-legger it was a
        /// plank on two sticks, with its chest hanging in the air far in front of its feet.</para>
        /// </summary>
        private static void Upright(ref BuildShape s, CreatureBuild build, int segments)
        {
            float stout = 1f + (0.05f * (segments - 1));
            s.Length *= 0.96f * (float)Math.Pow(segments, -0.62);
            s.ThighFront = s.ThighBack = 1.6f;
            s.FootLength = 2.1f;
            switch (build)
            {
                case CreatureBuild.Runner:
                    s.Clearance = 0.98f;
                    s.Rump = new BodySection(0.16f, 0.72f, 0.58f);
                    s.Waist = new BodySection(0f, 0.92f, 0.82f);
                    s.Chest = new BodySection(0.13f, 0.81f, 0.72f);
                    s.NeckDeg = 74f;
                    s.NeckLength = 0.58f;
                    s.NeckWidth = 0.42f;
                    s.LegThick = 0.18f;
                    (s.TailLinks, s.TailLength, s.TailThick, s.TailDeg, s.TailCurl) = (3, 0.95f, 0.32f, 2f, 3f);
                    break;
                case CreatureBuild.Hopper:
                    s.Clearance = 0.50f;
                    s.Rump = new BodySection(0.16f, 0.70f, 0.70f);
                    s.Waist = new BodySection(0f, 0.94f, 0.96f);
                    s.Chest = new BodySection(0.08f, 0.87f, 0.88f);
                    s.NeckLinks = 0;
                    s.LegThick = 0.16f;
                    break;
                default:
                    s.Clearance = 0.40f;
                    s.Rump = new BodySection(0.17f, 0.78f, 0.76f);
                    s.Waist = new BodySection(0f, 1.14f, 1.20f);
                    s.Chest = new BodySection(0.10f, 1.04f, 1.02f);
                    s.NeckLinks = 1;
                    s.NeckLength = 0.36f;
                    s.NeckDeg = 66f;
                    s.NeckWidth = 0.56f;
                    s.HeadW *= 0.88f;
                    s.HeadH *= 0.88f;
                    s.LegThick = 0.22f;
                    break;
            }

            s.Rump = s.Rump.Scaled(stout, stout);
            s.Waist = s.Waist.Scaled(stout, stout);
            s.Chest = s.Chest.Scaled(stout, stout);
            s.LegThick *= stout;
        }
    }
}
