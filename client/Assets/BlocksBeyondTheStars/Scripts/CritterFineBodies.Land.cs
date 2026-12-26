// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using F = BlocksBeyondTheStars.Client.CritterFineForm;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The finer bodies of the ground's insects: beetles, ants, spiders, the scorpion, caterpillars and worms, the snail, the
    /// hoppers (<see cref="CritterFineBodies"/>). Their feet stand 0.14 under the middle.</summary>
    public static partial class CritterFineBodies
    {
        private const float Floor = -0.14f;

        private static void ShapeLand(F f, CritterKind kind, int design)
        {
            switch (kind.Build)
            {
                case CritterBuild.Beetle: Beetle(f, kind.Key); break;
                case CritterBuild.Ant: Ant(f); break;
                case CritterBuild.Spider: Spider(f, kind.Key == "strider"); break;
                case CritterBuild.Crawler: Crawler(f, kind.Key); break;
                case CritterBuild.Snail: Snail(f, kind.Glow); break;
                case CritterBuild.Hopper: Hopper(f, kind.Key); break;
                case CritterBuild.Scorpion: Scorpion(f); break;
                case CritterBuild.Lizard: Lizard(f); break;
                case CritterBuild.Frog: Frog(f); break;
                case CritterBuild.CapWalker: CapWalker(f); break;
                default: ShapeSea(f, kind, design); break;
            }
        }

        /// <summary>Beetle, ladybug, scarab, water beetle, crystal beetle, frost mite: two glossy wing cases over a dark belly, a neck
        /// shield, a head with feelers, and a horn, jaws, spikes or spots by kind.</summary>
        private static void Beetle(F f, string key)
        {
            bool lady = key == "ladybug", crystal = key == "crystalbeetle", frost = key == "frostmite", scarab = key == "scarab", water = key == "waterbeetle";
            float wide = lady ? .27f : scarab ? .25f : water ? .19f : frost ? .24f : .21f;
            float high = lady ? .27f : frost ? .25f : crystal ? .20f : .19f;
            Ink shell = Ink.M, under = Ink.D.By(0.8f);
            f.Skin(crystal || frost ? F.Facet : lady ? F.Dots : F.Shell, scarab ? 1f : crystal ? 0.9f : 0.75f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .00f, -.42f), 0f, 0f, shell, under),
                new F.Ring(P3(0f, .005f, -.39f), wide * .42f, high * .42f, shell, under),
                new F.Ring(P3(0f, .01f, -.29f), wide * .82f, high * .82f, shell, under),
                new F.Ring(P3(0f, .015f, -.13f), wide, high, Ink.Between(shell, Ink.L, 0.15f), under),
                new F.Ring(P3(0f, .01f, .02f), wide * .94f, high * .90f, shell, under),
                new F.Ring(P3(0f, .00f, .12f), wide * .70f, high * .62f, shell, under),
            }, crystal || frost ? 7 : 12, Vector3.up, 0.45f);

            // The neck shield in front of the wing cases.
            f.Skin(crystal || frost ? F.Facet : F.Plain, 0.7f);
            Ink shield = lady ? Ink.D : Ink.M.By(0.72f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .00f, .10f), wide * .74f, high * .66f, shield, under),
                new F.Ring(P3(0f, .00f, .18f), wide * .72f, high * .60f, shield, under),
                new F.Ring(P3(0f, -.005f, .25f), wide * .46f, high * .38f, shield, under),
            }, 9, Vector3.up, 0.5f);
            f.Skin(F.Plain, 0.5f);
            f.Ball(P3(0f, -.01f, .29f), P3(wide * .44f, .068f, .075f), Ink.D, Ink.D);
            f.Eyes(P3(wide * .36f, .012f, .315f), P3(.8f, .3f, .5f), .026f, Ink.D.By(0.5f));
            if (lady)
            {
                f.Ball(P3(wide * .50f, .05f, .185f), P3(.050f, .036f, .050f), Ink.P, Ink.P, 5, 3);
                f.Ball(P3(-wide * .50f, .05f, .185f), P3(.050f, .036f, .050f), Ink.P, Ink.P, 5, 3);
            }

            BeetleMarks(f, key, wide, high);
            f.Feelers(P3(.045f, .01f, .34f), P3(.10f, .06f, .43f), P3(.17f, .04f, .47f), .010f, Ink.D, .018f);
            float[] places = water ? new[] { -.02f, .13f } : new[] { -.20f, -.03f, .13f };
            f.Legs(places, P3(wide * .72f, -.03f, 0f), P3(wide * 1.28f, .045f, 0f), P3(wide * 1.55f, Floor, 0f), 0.75f, .021f, Ink.D, Ink.D);
            if (water)
            {
                Oars(f, wide);
            }
        }

        /// <summary>The water beetle's hind legs: fringed oars that row.</summary>
        private static void Oars(F f, float wide)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(F.Hang, new Vector4(side > 0 ? 0f : Mathf.PI, 6.5f, .05f, 0f));
                Vector3 hip = P3(side * wide * .72f, -.04f, -.14f), knee = P3(side * (wide + .07f), -.02f, -.20f), tip = P3(side * (wide + .13f), -.05f, -.38f);
                f.Skin(F.Plain, 0.4f);
                f.Strand(new[] { hip, knee, tip }, new[] { .024f, .020f, 0f }, Ink.D, Ink.D, 4);
                f.Skin(F.Rays);
                f.Sheet(new[] { knee, Vector3.Lerp(knee, tip, .5f), tip }, new[] { knee + P3(0f, 0f, -.03f), Vector3.Lerp(knee, tip, .5f) + P3(side * -.035f, 0f, -.075f), tip + P3(side * -.015f, 0f, -.030f) }, Ink.D, Ink.D.By(1.8f));
            }

            f.Still();
        }

        private static void BeetleMarks(F f, string key, float wide, float high)
        {
            switch (key)
            {
                case "beetle": // the stag's jaws
                    for (int side = -1; side <= 1; side += 2)
                    {
                        f.Strand(new[] { P3(side * .035f, -.01f, .35f), P3(side * .085f, .005f, .43f), P3(side * .055f, .015f, .52f), P3(side * .015f, .015f, .545f) },
                            new[] { .022f, .019f, .012f, 0f }, Ink.D, Ink.D.By(1.6f), 4);
                    }

                    break;
                case "scarab": // the horn, and a scoop to dig with
                    f.Strand(new[] { P3(0f, .03f, .33f), P3(0f, .12f, .43f), P3(0f, .22f, .44f), P3(0f, .27f, .39f) }, new[] { .032f, .024f, .015f, 0f }, Ink.D, Ink.M, 5);
                    f.Ball(P3(0f, -.03f, .37f), P3(.10f, .018f, .055f), Ink.D, Ink.D, 7, 3);
                    break;
                case "crystalbeetle": // stones grow out of its back
                    f.Skin(F.Facet, 0.9f);
                    Shard(f, P3(0f, high * .85f, -.10f), P3(.02f, high + .17f, -.16f), .055f);
                    Shard(f, P3(.10f, high * .75f, -.20f), P3(.17f, high + .07f, -.29f), .040f);
                    Shard(f, P3(-.10f, high * .75f, -.05f), P3(-.17f, high + .09f, -.05f), .044f);
                    f.Skin(F.Plain, 0.5f);
                    break;
                case "frostmite": // needles of ice
                    f.Skin(F.Facet, 0.8f);
                    for (int i = 0; i < 7; i++)
                    {
                        float angle = i * 2.4f, off = .05f + (.022f * i);
                        var root = P3(Mathf.Cos(angle) * off, high * (0.93f - (off * 1.2f)), -.13f + (Mathf.Sin(angle) * off * 1.4f));
                        Shard(f, root, root + ((root - P3(0f, -.05f, -.13f)).normalized * .13f), .020f);
                    }

                    f.Skin(F.Plain, 0.3f);
                    break;
                default:
                    break;
            }
        }

        /// <summary>A cut stone standing on the body.</summary>
        private static void Shard(F f, Vector3 root, Vector3 tip, float thick)
            => f.Loft(new[]
            {
                new F.Ring(root, thick * .8f, thick * .8f, Ink.M, Ink.M),
                new F.Ring(Vector3.Lerp(root, tip, 0.62f), thick, thick, Ink.L, Ink.L),
                new F.Ring(tip, 0f, 0f, Ink.P, Ink.P),
            }, 5, Vector3.forward);

        /// <summary>Ant: a big shiny gaster, a thin waist, a long breast, a broad head with bent feelers and jaws.</summary>
        private static void Ant(F f)
        {
            f.Skin(F.Plain, 0.75f);
            Ink body = Ink.D.By(1.35f), light = Ink.M.By(0.7f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .01f, -.47f), 0f, 0f, body, body),
                new F.Ring(P3(0f, .02f, -.42f), .070f, .068f, body, body),
                new F.Ring(P3(0f, .03f, -.32f), .118f, .112f, light, body),
                new F.Ring(P3(0f, .03f, -.24f), .098f, .092f, body, body),
                new F.Ring(P3(0f, .01f, -.165f), .030f, .030f, body, body),
                new F.Ring(P3(0f, .02f, -.125f), .034f, .048f, light, body),
                new F.Ring(P3(0f, .01f, -.085f), .026f, .026f, body, body),
                new F.Ring(P3(0f, .025f, .00f), .058f, .062f, light, body),
                new F.Ring(P3(0f, .03f, .09f), .062f, .066f, light, body),
                new F.Ring(P3(0f, .03f, .15f), .030f, .030f, body, body),
            }, 7, Vector3.up);
            f.Ball(P3(0f, .035f, .245f), P3(.098f, .078f, .095f), light, body, 7, 5);
            f.Eyes(P3(.078f, .055f, .265f), P3(.9f, .3f, .3f), .024f, Ink.D.By(0.5f));
            f.Skin(F.Plain, 0.3f);
            f.Feelers(P3(.04f, .075f, .32f), P3(.105f, .16f, .37f), P3(.13f, .06f, .53f), .011f, body);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Strand(new[] { P3(side * .045f, .005f, .32f), P3(side * .055f, -.005f, .375f), P3(side * .012f, -.005f, .41f) }, new[] { .016f, .013f, 0f }, body, light);
            }

            f.Legs(new[] { -.05f, .03f, .11f }, P3(.045f, .00f, 0f), P3(.17f, .085f, 0f), P3(.29f, Floor, 0f), 2.6f, .014f, body, body, 0.42f);
        }

        /// <summary>Spider and pond strider: a marked round abdomen, a flat breast with a cluster of eyes, eight legs with high knees.</summary>
        private static void Spider(F f, bool strider)
        {
            Ink body = Ink.D.By(1.4f), light = Ink.M;
            f.Skin(F.Fuzz, 0.15f);
            if (strider)
            {
                f.Loft(new[]
                {
                    new F.Ring(P3(0f, .02f, -.36f), 0f, 0f, body, body),
                    new F.Ring(P3(0f, .025f, -.22f), .040f, .036f, light.By(0.8f), body),
                    new F.Ring(P3(0f, .03f, .00f), .055f, .050f, light.By(0.8f), Ink.P),
                    new F.Ring(P3(0f, .03f, .18f), .046f, .044f, body, Ink.P),
                    new F.Ring(P3(0f, .03f, .28f), 0f, 0f, body, body),
                }, 6, Vector3.up);
                f.Eyes(P3(.030f, .045f, .235f), P3(.8f, .3f, .5f), .022f, Ink.D.By(0.5f));
                f.Feelers(P3(.012f, .04f, .26f), P3(.04f, .09f, .34f), P3(.07f, .06f, .42f), .008f, body);
                f.Skin(F.Plain);
                f.Legs(new[] { -.14f, .02f, .17f }, P3(.04f, .02f, 0f), P3(.27f, .10f, 0f), P3(.50f, Floor, 0f), 2.4f, .012f, body, body, 0.5f);
                return;
            }

            f.Loft(new[]
            {
                new F.Ring(P3(0f, .03f, -.41f), 0f, 0f, body, body),
                new F.Ring(P3(0f, .045f, -.37f), .080f, .070f, light, body),
                new F.Ring(P3(0f, .065f, -.27f), .160f, .150f, body, body),
                new F.Ring(P3(0f, .065f, -.17f), .165f, .155f, light, body),
                new F.Ring(P3(0f, .045f, -.08f), .110f, .100f, body, body),
                new F.Ring(P3(0f, .01f, -.02f), .035f, .035f, body, body),
            }, 9, Vector3.up);
            f.Ball(P3(0f, .015f, .09f), P3(.105f, .070f, .125f), light.By(0.7f), body, 8, 4);
            Ink bead = Ink.D.By(0.4f);
            f.Eyes(P3(.030f, .062f, .185f), P3(.25f, .35f, 1f), .028f, bead);
            f.Eyes(P3(.068f, .060f, .155f), P3(.8f, .5f, .5f), .019f, bead);
            f.Skin(F.Plain, 0.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Strand(new[] { P3(side * .032f, .00f, .20f), P3(side * .040f, -.05f, .235f), P3(side * .022f, -.09f, .215f) }, new[] { .026f, .020f, 0f }, body, light);
                f.Strand(new[] { P3(side * .06f, .01f, .18f), P3(side * .085f, .03f, .27f), P3(side * .055f, -.05f, .32f) }, new[] { .015f, .013f, 0f }, body, body);
            }

            f.Legs(new[] { .02f, .07f, .12f, .16f }, P3(.085f, .015f, 0f), P3(.27f, .175f, 0f), P3(.47f, Floor, 0f), 5.2f, .021f, light.By(0.62f), body, 0.28f);
        }

        /// <summary>Caterpillar, worm, glimmer worm: soft segments, and a hump that runs along them as far as it goes.</summary>
        private static void Crawler(F f, string key)
        {
            bool worm = key == "worm", glimmer = key == "glimmerworm";
            int segments = worm ? 11 : 8;
            float thick = worm ? .062f : .098f, step = .88f / segments, lift = worm ? -.075f : -.035f;
            f.Move(F.Creep, new Vector4(0f, worm ? .055f : .012f, worm ? .035f : .10f, worm ? -9f : -7f));
            f.Skin(glimmer ? F.Core : F.Plain, worm ? 0.55f : 0.3f);
            var rings = new F.Ring[(segments * 2) + 1];
            for (int i = 0; i < rings.Length; i++)
            {
                float t = i / (float)(rings.Length - 1), ends = worm ? 1.12f - (Mathf.Pow(Mathf.Abs((t * 2f) - 1f), 3f) * 1.05f) : Mathf.Sin(Mathf.PI * Mathf.Clamp01(.10f + (t * .82f)));
                bool fold = (i & 1) == 0;
                float r = thick * Mathf.Lerp(0.55f, 1f, ends) * (fold ? 0.80f : 1f);
                if (i == 0 || (worm && i == rings.Length - 1)) r = 0f;
                Ink ink = glimmer ? (fold ? Ink.D : Ink.M.Lit(0.75f)) : worm
                    ? (i > 14 && i < 19 ? Ink.L : fold ? Ink.M.By(0.8f) : Ink.M)
                    : fold ? Ink.D.By(1.6f) : ((i / 2) % 2) == 0 ? Ink.M : Ink.L;
                Ink under = glimmer ? ink : worm ? Ink.L.By(0.9f) : Ink.L.By(0.75f);
                rings[i] = new F.Ring(P3(0f, lift, -.46f + (t * segments * step)), r, r * .96f, ink, under);
            }

            f.Loft(rings, worm ? 7 : 9, Vector3.up);
            float front = -.46f + (segments * step);
            if (worm)
            {
                return;
            }

            Ink head = glimmer ? Ink.D.By(1.2f) : Ink.D.By(1.5f);
            f.Skin(F.Plain, 0.55f);
            f.Ball(P3(0f, lift + .02f, front + .03f), P3(.092f, .090f, .078f), head, head, 8, 5);
            f.Eyes(P3(.048f, lift + .045f, front + .085f), P3(.45f, .25f, 1f), .026f, Ink.D.By(0.4f));
            f.Feelers(P3(.03f, lift + .09f, front + .05f), P3(.055f, lift + .16f, front + .09f), P3(.085f, lift + .19f, front + .13f), .010f, head, .014f);
            f.Skin(F.Plain);
            for (int i = 0; i < 7; i++)
            {
                float z = -.40f + (i * step); // a pair of bristles on every ring
                for (int side = -1; side <= 1; side += 2)
                {
                    f.Strand(new[] { P3(side * .045f, lift + .070f, z), P3(side * .085f, lift + .155f, z - .035f) }, new[] { .009f, 0f }, glimmer ? Ink.L.Lit(0.8f) : head, glimmer ? Ink.L.Lit(0.8f) : Ink.L, 3, 1f);
                }
            }

            for (int i = 0; i < 5; i++)
            {
                float z = -.33f + (i * .165f);
                for (int side = -1; side <= 1; side += 2)
                {
                    f.Strand(new[] { P3(side * .055f, lift - .06f, z), P3(side * .075f, Floor, z) }, new[] { .024f, .012f }, head, head, 4, 1f);
                }
            }

            f.Still();
        }

        /// <summary>Snail: a house that winds in a true spiral, a soft foot with a rim, long eye stalks and short feelers. The ember
        /// snail's house is a crust with fire under it.</summary>
        private static void Snail(F f, bool ember)
        {
            Ink skin = ember ? Ink.D.By(1.7f) : Ink.L, sole = ember ? Ink.D : Ink.L.By(0.7f);
            f.Skin(F.Plain, 0.45f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.128f, -.47f), 0f, 0f, sole, sole),
                new F.Ring(P3(0f, -.115f, -.34f), .062f, .024f, skin, sole),
                new F.Ring(P3(0f, -.095f, -.12f), .098f, .045f, skin, sole),
                new F.Ring(P3(0f, -.085f, .10f), .100f, .056f, skin, sole),
                new F.Ring(P3(0f, -.055f, .27f), .078f, .072f, skin, sole),
                new F.Ring(P3(0f, -.020f, .38f), .062f, .064f, skin, sole),
                new F.Ring(P3(0f, -.015f, .445f), 0f, 0f, skin, sole),
            }, 9, Vector3.up, 0.6f);
            const int turns = 25;
            var house = new F.Ring[turns];
            for (int i = 0; i < turns; i++)
            {
                float t = i / (float)(turns - 1), angle = -1.5f + (t * 11.4f), far = .012f + (.170f * t * t * (1.25f - (.25f * t))), tube = .022f + (.098f * Mathf.Pow(t, 1.35f));
                Ink ink = ember ? Ink.M.Lit(1f) : (i & 1) == 0 ? Ink.L : Ink.M.By(0.42f);
                house[i] = new F.Ring(P3(.055f * (1f - t), .105f + (Mathf.Sin(angle) * far), -.10f - (Mathf.Cos(angle) * far)), tube * 1.12f, tube, ink, ink.By(0.8f));
            }

            f.Skin(ember ? F.Cracks : F.Plain, 0.65f);
            f.Loft(house, 8, Vector3.right);
            f.Skin(F.Plain, 0.4f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(F.Wag, new Vector4(side, 1.3f, .012f, 2f));
                f.Strand(new[] { P3(side * .028f, .02f, .38f), P3(side * .055f, .13f, .42f), P3(side * .075f, .21f, .45f) }, new[] { .017f, .012f, .010f }, skin, skin, 4);
                f.Strand(new[] { P3(side * .03f, -.03f, .42f), P3(side * .05f, -.045f, .49f) }, new[] { .012f, 0f }, skin, skin);
                f.Still();
                f.Eye(P3(side * .077f, .222f, .455f), P3(side * .5f, .3f, .8f), .023f, Ink.D.By(0.5f));
            }
        }

        /// <summary>Grasshopper, ash hopper, snow flea, shard hopper: folded wings along the back, a tall face, long feelers, and hind
        /// legs that stand folded and stretch in the leap.</summary>
        private static void Hopper(F f, string key)
        {
            bool flea = key == "snowflea", shard = key == "shardhopper";
            float fat = flea ? 1.35f : 1f;
            Ink coat = shard ? Ink.M.Lit(0.55f) : Ink.M, under = flea ? Ink.P : Ink.L.By(0.8f);
            f.Skin(shard ? F.Facet : flea ? F.Fuzz : F.Plain, shard ? 0.9f : 0.3f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .03f, -.42f), 0f, 0f, coat, under),
                new F.Ring(P3(0f, .02f, -.33f), .044f * fat, .044f * fat, coat, under),
                new F.Ring(P3(0f, .005f, -.18f), .072f * fat, .074f * fat, coat, under),
                new F.Ring(P3(0f, .005f, -.02f), .086f * fat, .092f * fat, coat, under),
                new F.Ring(P3(0f, .02f, .10f), .088f * fat, .105f * fat, coat, under),
                new F.Ring(P3(0f, .035f, .20f), .070f * fat, .092f * fat, coat, under),
            }, shard ? 6 : 8, Vector3.up);
            f.Ball(P3(0f, .035f, .27f), P3(.074f, .100f, .078f), coat, under, 7, 5);
            f.Eyes(P3(.062f, .072f, .295f), P3(.85f, .25f, .45f), .034f, Ink.D.By(0.5f));
            f.Skin(F.Plain, 0.3f);
            f.Feelers(P3(.022f, .12f, .31f), P3(.06f, .26f, .38f), P3(.11f, .33f, .24f), .009f, Ink.D);
            if (!flea)
            {
                HopperWings(f, shard);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                f.Strand(new[] { P3(side * .06f, -.03f, .16f), P3(side * .125f, -.02f, .20f), P3(side * .14f, Floor, .25f) }, new[] { .016f, .013f, 0f }, coat, Ink.D);
                f.Strand(new[] { P3(side * .06f, -.04f, .04f), P3(side * .13f, -.02f, .05f), P3(side * .16f, Floor, .03f) }, new[] { .016f, .013f, 0f }, coat, Ink.D);
                HopLeg(f, side, P3(side * .085f, .00f, -.06f), P3(side * .135f, .215f, -.27f), P3(side * .155f, Floor, -.14f), P3(side * .160f, Floor + .008f, -.05f), .036f, shard, coat);
            }
        }

        private static void HopperWings(F f, bool shard)
        {
            f.Skin(shard ? F.Facet : F.Rays, 0.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Sheet(
                    new[] { P3(side * .012f, .128f, .15f), P3(side * .012f, .112f, -.05f), P3(side * .012f, .10f, -.28f), P3(side * .012f, .095f, -.50f) },
                    new[] { P3(side * .096f, .060f, .13f), P3(side * .098f, .045f, -.06f), P3(side * .080f, .045f, -.28f), P3(side * .030f, .075f, -.49f) }, Ink.M.By(0.75f), Ink.M.By(0.55f));
            }

            f.Skin(F.Plain, 0.3f);
        }

        /// <summary>A jumping leg: thigh and shin, folded at rest. The thigh turns about the hip, the shin about the knee and with the
        /// thigh about the hip.</summary>
        private static void HopLeg(F f, int side, Vector3 hip, Vector3 knee, Vector3 foot, Vector3 toe, float thick, bool shard, Ink coat)
        {
            f.Skin(shard ? F.Facet : F.Plain, 0.35f);
            var hipBeat = new Vector4(hip.y, hip.z, 0f, -1.25f);
            f.Move(F.Kick, hip.y, hip.z, hipBeat);
            f.Loft(new[]
            {
                new F.Ring(hip, thick * .7f, thick * .8f, coat, coat.By(0.7f)),
                new F.Ring(Vector3.Lerp(hip, knee, 0.35f), thick, thick * 1.25f, coat, coat.By(0.7f)),
                new F.Ring(Vector3.Lerp(hip, knee, 0.75f), thick * .6f, thick * .7f, coat, coat.By(0.7f)),
                new F.Ring(knee, thick * .55f, thick * .55f, Ink.D, Ink.D),
            }, 6, Vector3.right);
            f.Move(F.Kick, knee.y, knee.z, new Vector4(hip.y, hip.z, 2.1f, -1.25f));
            f.Strand(new[] { knee, Vector3.Lerp(knee, foot, 0.5f), foot, toe }, new[] { thick * .45f, thick * .36f, thick * .30f, 0f }, Ink.D, Ink.D.By(1.4f), 4);
            f.Still();
        }
    }
}
