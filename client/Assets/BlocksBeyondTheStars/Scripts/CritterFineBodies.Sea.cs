// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using F = BlocksBeyondTheStars.Client.CritterFineForm;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The finer bodies of the water: the fish, jellyfish, seahorse, shrimp, eel, puffer, ray, crab and starfish
    /// (<see cref="CritterFineBodies"/>).</summary>
    public static partial class CritterFineBodies
    {
        private static void ShapeSea(F f, CritterKind kind, int design)
        {
            switch (kind.Build)
            {
                case CritterBuild.Fish: FishOf(f, kind.Key); break;
                case CritterBuild.Jelly: Jelly(f, kind.Glow); break;
                case CritterBuild.Seahorse: Seahorse(f); break;
                case CritterBuild.Shrimp: Shrimp(f); break;
                case CritterBuild.Eel: Eel(f); break;
                case CritterBuild.Puffer: Puffer(f); break;
                case CritterBuild.Ray: RayFish(f); break;
                case CritterBuild.Crab: Crab(f); break;
                case CritterBuild.Star: Star(f); break;
                default: Orb(f); break;
            }
        }

        private static void FishOf(F f, string key)
        {
            switch (key)
            {
                case "tadpole": Tadpole(f); break;
                case "reeffish": ReefFish(f); break;
                case "lanternfish": LanternFish(f); break;
                default: Fish(f); break;
            }
        }

        /// <summary>A pair of fins at a fish's sides, paddling.</summary>
        private static void SideFins(F f, Vector3 root, float length, Ink ink, float speed = 5f)
        {
            f.Skin(F.Rays);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(side, side * root.x, root.y, new Vector4(0f, speed, 0.25f, -0.55f));
                f.Sheet(
                    new[] { P3(side * root.x, root.y, root.z), P3(side * root.x, root.y - (length * .12f), root.z - (length * .20f)), P3(side * root.x, root.y - (length * .20f), root.z - (length * .42f)) },
                    new[] { P3(side * (root.x + (length * .62f)), root.y - (length * .10f), root.z - (length * .35f)), P3(side * (root.x + (length * .70f)), root.y - (length * .28f), root.z - (length * .75f)), P3(side * (root.x + (length * .30f)), root.y - (length * .36f), root.z - (length * .85f)) },
                    ink, ink.By(1.15f), 0f, 1f);
            }

            f.Still();
        }

        /// <summary>A tail fin standing upright: forked by <paramref name="fork"/>.</summary>
        private static void TailFin(F f, float z, float length, float half, float fork, Ink from, Ink to)
        {
            f.Skin(F.Rays);
            var root = new Vector3[7];
            var tip = new Vector3[7];
            for (int i = 0; i < 7; i++)
            {
                float t = (i / 3f) - 1f, lobe = Mathf.Abs(t);
                root[i] = P3(0f, t * half * .20f, z);
                tip[i] = P3(0f, t * half, z - (length * (1f - (fork * (1f - lobe))) * (1f - (.12f * lobe * lobe))));
            }

            f.Sheet(root, tip, from, to);
        }

        /// <summary>The small fish: a spindle in scales with a dark back and a pale belly, fins with rays, a forked tail.</summary>
        private static void Fish(F f)
        {
            int first = f.Verts.Count;
            Ink back = Ink.M.By(0.72f), belly = Ink.P;
            f.Skin(F.Scales, 0.55f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .005f, -.31f), .014f, .040f, back, belly),
                new F.Ring(P3(0f, .005f, -.23f), .026f, .052f, back, belly),
                new F.Ring(P3(0f, .000f, -.11f), .056f, .098f, Ink.M, belly),
                new F.Ring(P3(0f, -.005f, .04f), .080f, .140f, Ink.M, belly),
                new F.Ring(P3(0f, -.005f, .18f), .084f, .142f, Ink.M, belly),
                new F.Ring(P3(0f, -.005f, .29f), .072f, .110f, back, belly),
            }, 10, Vector3.up);
            FishHead(f, .29f, .072f, .110f, .165f, back, belly);
            f.Skin(F.Rays);
            f.Sheet(
                new[] { P3(0f, .120f, .19f), P3(0f, .138f, .08f), P3(0f, .110f, -.06f), P3(0f, .070f, -.17f) },
                new[] { P3(0f, .185f, .12f), P3(0f, .245f, -.02f), P3(0f, .185f, -.15f), P3(0f, .110f, -.23f) }, Ink.L, Ink.L.By(1.1f));
            f.Sheet(
                new[] { P3(0f, -.110f, -.03f), P3(0f, -.080f, -.11f), P3(0f, -.050f, -.19f) },
                new[] { P3(0f, -.185f, -.11f), P3(0f, -.150f, -.19f), P3(0f, -.085f, -.24f) }, Ink.L, Ink.L.By(1.1f));
            TailFin(f, -.30f, .24f, .175f, .55f, Ink.M, Ink.L);
            f.Bend(first, .42f, -.54f, .10f, new Vector4(0f, 9f, .085f, -5f));
            SideFins(f, P3(.074f, -.045f, .20f), .17f, Ink.L);
        }

        /// <summary>The head: gill line, closed mouth, an eye with a pale ring.</summary>
        private static void FishHead(F f, float z, float wide, float high, float length, Ink back, Ink belly)
        {
            f.Skin(F.Plain, 0.55f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.005f, z - .012f), wide * 1.06f, high * 1.04f, back.By(0.8f), belly.By(0.8f)),
                new F.Ring(P3(0f, -.005f, z + .012f), wide * 1.02f, high * .98f, back, belly),
                new F.Ring(P3(0f, -.010f, z + (length * .42f)), wide * .84f, high * .74f, back, belly),
                new F.Ring(P3(0f, -.018f, z + (length * .80f)), wide * .48f, high * .38f, back, belly),
                new F.Ring(P3(0f, -.022f, z + length), wide * .30f, high * .20f, Ink.D, Ink.D),
                new F.Ring(P3(0f, -.022f, z + (length * .96f)), 0f, 0f, Ink.D, Ink.D),
            }, 10, Vector3.up);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Eye(P3(side * wide * .72f, high * .24f, z + (length * .34f)), P3(side, .1f, .25f), high * .33f, Ink.D.By(0.4f), Ink.P);
            }
        }

        /// <summary>Tadpole: a round head with two eyes and a long clear tail that never rests.</summary>
        private static void Tadpole(F f)
        {
            int first = f.Verts.Count;
            f.Skin(F.Plain, 0.65f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .00f, -.60f), 0f, 0f, Ink.M, Ink.M),
                new F.Ring(P3(0f, .00f, -.32f), .014f, .026f, Ink.M, Ink.M),
                new F.Ring(P3(0f, .00f, -.10f), .034f, .048f, Ink.M, Ink.L),
                new F.Ring(P3(0f, .00f, .02f), .090f, .088f, Ink.M, Ink.L),
                new F.Ring(P3(0f, .00f, .16f), .155f, .130f, Ink.M, Ink.L),
                new F.Ring(P3(0f, .00f, .30f), .145f, .120f, Ink.M, Ink.L),
                new F.Ring(P3(0f, -.01f, .40f), .080f, .062f, Ink.M, Ink.L),
                new F.Ring(P3(0f, -.01f, .43f), 0f, 0f, Ink.M, Ink.L),
            }, 9, Vector3.up);
            f.Skin(F.Rays);
            for (int half = -1; half <= 1; half += 2)
            {
                f.Sheet(
                    new[] { P3(0f, half * .055f, .00f), P3(0f, half * .036f, -.18f), P3(0f, half * .020f, -.38f), P3(0f, 0f, -.62f) },
                    new[] { P3(0f, half * .080f, -.04f), P3(0f, half * .125f, -.20f), P3(0f, half * .098f, -.40f), P3(0f, 0f, -.64f) }, Ink.M, Ink.L.By(1.2f));
            }

            f.Bend(first, .20f, -.62f, 0f, new Vector4(0f, 13f, .13f, -6f));
            for (int side = -1; side <= 1; side += 2)
            {
                f.Eye(P3(side * .105f, .078f, .285f), P3(side * .75f, .45f, .5f), .044f, Ink.D.By(0.4f), Ink.P);
            }
        }

        /// <summary>Reef fish: a tall thin disc in bold bands with a long trailing back fin and a snout.</summary>
        private static void ReefFish(F f)
        {
            int first = f.Verts.Count;
            Ink a = Ink.M, dark = Ink.D, pale = Ink.P;
            float[] z = { -.22f, -.16f, -.09f, -.085f, -.02f, -.015f, .05f, .12f, .125f, .20f, .205f, .27f, .34f, .42f, .43f };
            float[] high = { .050f, .085f, .165f, .170f, .215f, .218f, .235f, .225f, .224f, .180f, .176f, .115f, .062f, .030f, 0f };
            Ink[] inks = { a, a, a, pale, pale, dark, dark, dark, pale, pale, a, a, Ink.L, Ink.D, Ink.D };
            var rings = new F.Ring[z.Length];
            for (int i = 0; i < z.Length; i++)
            {
                rings[i] = new F.Ring(P3(0f, 0f, z[i]), high[i] * (z[i] > .25f ? .42f : .33f), high[i], inks[i], inks[i]);
            }

            f.Skin(F.Scales, 0.5f);
            f.Loft(rings, 10, Vector3.up);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Eye(P3(side * .040f, .038f, .255f), P3(side, .1f, .25f), .040f, Ink.D.By(0.4f), Ink.P);
            }

            f.Skin(F.Rays);
            for (int half = -1; half <= 1; half += 2)
            {
                float long0 = half > 0 ? 1f : .72f;
                f.Sheet(
                    new[] { P3(0f, half * .190f, .17f), P3(0f, half * .222f, .04f), P3(0f, half * .165f, -.09f), P3(0f, half * .070f, -.19f) },
                    new[] { P3(0f, half * (.19f + (.10f * long0)), .08f), P3(0f, half * (.22f + (.20f * long0)), -.13f), P3(0f, half * (.16f + (.20f * long0)), -.33f), P3(0f, half * .105f, -.27f) }, a, Ink.L);
            }

            TailFin(f, -.21f, .22f, .165f, .25f, dark, Ink.L);
            f.Bend(first, .40f, -.45f, .06f, new Vector4(0f, 7f, .075f, -4.5f));
            SideFins(f, P3(.070f, -.03f, .15f), .16f, Ink.L, 7f);
        }

        /// <summary>Lantern fish: a dark ball of a body with a great toothed jaw; its lure, its eyes and a row of dots along the side
        /// give light.</summary>
        private static void LanternFish(F f)
        {
            int first = f.Verts.Count;
            Ink skin = Ink.D.By(1.25f), belly = Ink.D.By(0.8f);
            f.Skin(F.Fuzz, 0.35f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .01f, -.30f), .020f, .050f, skin, belly),
                new F.Ring(P3(0f, .01f, -.20f), .045f, .078f, skin, belly),
                new F.Ring(P3(0f, .00f, -.06f), .115f, .155f, skin, belly),
                new F.Ring(P3(0f, .00f, .10f), .155f, .195f, skin, belly),
                new F.Ring(P3(0f, .02f, .24f), .145f, .165f, skin, belly),
                new F.Ring(P3(0f, .05f, .34f), .105f, .090f, skin, Ink.D.By(0.4f)),
                new F.Ring(P3(0f, .055f, .375f), 0f, 0f, skin, Ink.D.By(0.4f)),
            }, 10, Vector3.up);
            // The lower jaw stands out before the upper, with teeth up and down.
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.10f, .16f), .118f, .070f, belly, belly),
                new F.Ring(P3(0f, -.095f, .30f), .112f, .050f, Ink.D.By(0.4f), belly),
                new F.Ring(P3(0f, -.075f, .41f), .062f, .028f, belly, belly),
                new F.Ring(P3(0f, -.070f, .43f), 0f, 0f, belly, belly),
            }, 8, Vector3.up);
            f.Skin(F.Plain, 0.4f);
            for (int i = 0; i < 7; i++)
            {
                float angle = (i - 3) * .42f, x = Mathf.Sin(angle) * .092f, z = .285f + (Mathf.Cos(angle) * .115f), h = (i & 1) == 0 ? .070f : .048f;
                f.Plate(P3(x - .012f, -.065f, z), P3(x + .012f, -.065f, z), P3(x, -.065f + h, z + .008f), Ink.P, Ink.P);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                f.Skin(F.Core);
                f.Ball(P3(side * .112f, .095f, .255f), P3(.026f, .032f, .032f), Ink.M.Lit(0.55f), Ink.M.Lit(0.55f), 6, 4);
                for (int i = 0; i < 4; i++)
                {
                    float z = .12f - (i * .095f);
                    f.Ball(P3(side * (.150f - (i * .034f)), -.02f, z), P3(.012f, .015f, .015f), Ink.M.Lit(0.7f), Ink.M.Lit(0.7f), 5, 3);
                }
            }

            f.Skin(F.Rays);
            f.Sheet(new[] { P3(0f, .165f, -.02f), P3(0f, .110f, -.12f), P3(0f, .070f, -.21f) }, new[] { P3(0f, .270f, -.12f), P3(0f, .220f, -.22f), P3(0f, .125f, -.27f) }, skin, Ink.D.By(1.8f));
            TailFin(f, -.29f, .22f, .165f, .1f, skin, Ink.D.By(1.9f));
            f.Bend(first, .30f, -.50f, 0f, new Vector4(0f, 6f, .080f, -4f));
            SideFins(f, P3(.145f, -.05f, .05f), .17f, Ink.D.By(1.8f), 4f);

            f.Skin(F.Plain);
            f.Strand(new[] { P3(0f, .150f, .25f), P3(0f, .300f, .30f), P3(0f, .345f, .42f), P3(0f, .285f, .52f) }, new[] { .015f, .012f, .010f, .010f }, skin, Ink.M.Lit(0.4f), 4);
            f.Skin(F.Core);
            f.Ball(P3(0f, .250f, .535f), P3(.052f, .056f, .052f), Glow(Ink.M), Glow(Ink.L), 8, 6);
        }

        /// <summary>Jellyfish: a bell that draws together as it swims, light at its rim, four frilled arms and a fringe of threads.</summary>
        private static void Jelly(F f, bool glows)
        {
            Ink crown = Ink.L.Lit(0.9f), side = Ink.M.Lit(0.7f), rim = Ink.L.Lit(1f), thread = glows ? Ink.L.Lit(0.8f) : Ink.P;
            var draw = new Vector4(0f, 2.3f, .20f, -.05f);
            f.Move(F.Draw, draw);
            f.Skin(F.Bell);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .36f, 0f), 0f, 0f, crown, crown, 0f),
                new F.Ring(P3(0f, .345f, 0f), .10f, .10f, crown, crown, .1f),
                new F.Ring(P3(0f, .29f, 0f), .205f, .205f, side, side, .3f),
                new F.Ring(P3(0f, .20f, 0f), .275f, .275f, side, side, .55f),
                new F.Ring(P3(0f, .09f, 0f), .300f, .300f, side, side, .85f),
                new F.Ring(P3(0f, .03f, 0f), .290f, .290f, rim, rim, 1f),
                new F.Ring(P3(0f, .045f, 0f), .235f, .235f, side.By(0.5f), side.By(0.5f), 1f),
                new F.Ring(P3(0f, .15f, 0f), .12f, .12f, side.By(0.4f), side.By(0.4f), .6f),
            }, 16, Vector3.forward);
            f.Skin(F.Plain);
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f, r = .275f, length = .30f + (.09f * ((i * 5) % 3));
                var root = P3(Mathf.Cos(angle) * r, .035f, Mathf.Sin(angle) * r);
                f.Move(F.Hang, new Vector4(i * 0.55f, 2.3f, .075f, 5f));
                f.Strand(new[] { root, P3(root.x * .88f, .035f - (length * .5f), root.z * .88f), P3(root.x * .74f, .035f - length, root.z * .74f) }, new[] { .009f, .007f, 0f }, thread, thread);
            }

            JellyArms(f, thread);
            f.Still();
        }

        private static void JellyArms(F f, Ink ink)
        {
            f.Skin(F.Rays);
            for (int i = 0; i < 4; i++)
            {
                float angle = (i * Mathf.PI * .5f) + .4f;
                var dir = P3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var root = new Vector3[6];
                var tip = new Vector3[6];
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 5f, y = .14f - (t * .58f), curl = ((k & 1) == 0 ? 1f : -1f) * .035f * (1f - (t * .4f));
                    var across = P3(-dir.z, 0f, dir.x) * curl;
                    root[k] = (dir * .035f) + P3(0f, y, 0f);
                    tip[k] = (dir * (.035f + (.085f * (1f - (t * .75f))))) + across + P3(0f, y - .02f, 0f);
                }

                f.Move(F.Hang, new Vector4(i * 1.3f, 2.0f, .10f, 4f));
                f.Sheet(root, tip, ink, ink.By(0.85f));
            }
        }

        /// <summary>Seahorse: ringed and upright, a bent neck, a tube of a snout, a crown, a belly in ribs, a tail rolled up.</summary>
        private static void Seahorse(F f)
        {
            Vector3[] line =
            {
                P3(0f, -.300f, .030f), P3(0f, -.330f, .055f), P3(0f, -.362f, .050f), P3(0f, -.372f, .010f), P3(0f, -.345f, -.032f), P3(0f, -.280f, -.050f), P3(0f, -.200f, -.045f),
                P3(0f, -.120f, -.025f), P3(0f, -.040f, .005f), P3(0f, .045f, .020f), P3(0f, .130f, .005f), P3(0f, .205f, -.005f), P3(0f, .265f, .020f), P3(0f, .300f, .070f),
            };
            float[] thick = { .010f, .016f, .021f, .025f, .030f, .036f, .044f, .056f, .072f, .078f, .066f, .050f, .050f, .056f };
            var rings = new F.Ring[(line.Length * 2) - 1];
            for (int i = 0; i < rings.Length; i++)
            {
                bool knot = (i & 1) == 0;
                Vector3 at = knot ? line[i / 2] : (line[i / 2] + line[(i / 2) + 1]) * .5f;
                float r = knot ? thick[i / 2] : (thick[i / 2] + thick[(i / 2) + 1]) * .5f * .84f;
                Ink ink = knot ? Ink.M : Ink.M.By(0.62f);
                rings[i] = new F.Ring(at, r * .82f, r, knot ? Ink.L : Ink.L.By(0.7f), ink);
            }

            f.Skin(F.Plain, 0.4f);
            f.Loft(rings, 8, Vector3.forward);
            f.Ball(P3(0f, .312f, .090f), P3(.052f, .056f, .070f), Ink.M, Ink.L, 8, 5);
            f.Strand(new[] { P3(0f, .300f, .130f), P3(0f, .285f, .215f), P3(0f, .280f, .285f), P3(0f, .280f, .305f) }, new[] { .030f, .021f, .024f, .010f }, Ink.M, Ink.D, 6);
            f.Eyes(P3(.043f, .326f, .112f), P3(1f, .15f, .35f), .021f, Ink.D.By(0.4f));
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f; // the crown, then the spines down its back
                var root = Vector3.Lerp(P3(0f, .350f, .085f), P3(0f, .290f, .020f), t);
                f.Plate(root + P3(.014f, 0f, 0f), root - P3(.014f, 0f, 0f), root + (P3(0f, .62f - (t * .3f), -.25f - (t * .55f)) * .105f), Ink.M, Ink.D);
                var spine = Vector3.Lerp(P3(0f, .130f, -.055f), P3(0f, -.200f, -.080f), t);
                f.Plate(spine + P3(0f, .018f, .01f), spine - P3(0f, .018f, -.01f), spine + P3(0f, .004f, -.040f), Ink.M, Ink.D);
            }

            f.Skin(F.Rays);
            f.Move(F.Wag, new Vector4(0f, 19f, .022f, 14f));
            f.Sheet(new[] { P3(0f, .090f, -.050f), P3(0f, .040f, -.056f), P3(0f, -.020f, -.060f) }, new[] { P3(0f, .125f, -.150f), P3(0f, .045f, -.175f), P3(0f, -.040f, -.145f) }, Ink.L, Ink.P, 0f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Sheet(new[] { P3(side * .040f, .285f, .050f), P3(side * .042f, .255f, .040f) }, new[] { P3(side * .090f, .285f, .000f), P3(side * .085f, .235f, .000f) }, Ink.L, Ink.P, 0f, 1f);
            }

            f.Still();
        }

        /// <summary>Shrimp and krill: a pointed shield, rings that bend down to a fan, long feelers, legs that paddle in turn.</summary>
        private static void Shrimp(F f)
        {
            int first = f.Verts.Count;
            f.Skin(F.Plain, 0.55f);
            var rings = new F.Ring[15];
            for (int i = 0; i < rings.Length; i++)
            {
                float t = i / 14f, bend = Mathf.Max(0f, .55f - t);
                bool fold = i < 9 && (i & 1) == 0;
                float r = Mathf.Lerp(.030f, .078f, Mathf.Sin(Mathf.Min(t * 1.25f, 1f) * Mathf.PI * .5f)) * (fold ? .82f : 1f) * (t > .82f ? 1f - ((t - .82f) * 3.4f) : 1f);
                rings[i] = new F.Ring(P3(0f, .055f - (bend * bend * .85f), -.32f + (t * .66f)), r * .82f, r, fold ? Ink.M.By(0.6f) : Ink.M, Ink.L);
            }

            f.Loft(rings, 8, Vector3.up);
            f.Strand(new[] { P3(0f, .090f, .27f), P3(0f, .100f, .38f), P3(0f, .125f, .47f) }, new[] { .020f, .011f, 0f }, Ink.M, Ink.D);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Strand(new[] { P3(side * .036f, .075f, .30f), P3(side * .062f, .100f, .335f) }, new[] { .012f, .012f }, Ink.M, Ink.M);
                f.Eye(P3(side * .068f, .106f, .343f), P3(side, .3f, .4f), .024f, Ink.D.By(0.4f));
            }

            f.Skin(F.Rays);
            for (int k = -2; k <= 2; k++)
            {
                float a = k * .42f;
                var way = P3(Mathf.Sin(a), -.42f, -Mathf.Cos(a));
                var across = P3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .026f;
                Vector3 root = P3(0f, -.195f, -.32f);
                f.Sheet(new[] { root - (across * .3f), root + (across * .3f) }, new[] { root + (way * .175f) - across, root + (way * .175f) + across }, Ink.M, Ink.L);
            }

            f.Bend(first, .30f, -.50f, 0f, new Vector4(0f, 8f, .035f, -4f));
            f.Skin(F.Plain);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(F.Wag, new Vector4(side, 2.2f, .05f, 3f));
                f.Strand(new[] { P3(side * .020f, .070f, .33f), P3(side * .11f, .17f, .46f), P3(side * .20f, .15f, .36f), P3(side * .27f, .08f, .16f) }, new[] { .009f, .007f, .006f, 0f }, Ink.D, Ink.M);
                for (int i = 0; i < 5; i++)
                {
                    float z = .22f - (i * .085f), y = .00f - (Mathf.Max(0, i - 3) * .03f);
                    f.Move(F.Sidle, new Vector4(i * .18f, .035f, .01f, 0f));
                    f.Strand(new[] { P3(side * .035f, y, z), P3(side * .060f, y - .065f, z + .015f), P3(side * .050f, y - .125f, z - .025f) }, new[] { .012f, .009f, 0f }, Ink.D.By(1.6f), Ink.M);
                }
            }

            f.Still();
        }

        /// <summary>Eel: one long smooth body with a fin all along its back, a blunt head with a mouth, bands down the side.</summary>
        private static void Eel(F f)
        {
            int first = f.Verts.Count;
            f.Skin(F.Plain, 0.65f);
            var rings = new F.Ring[19];
            for (int i = 0; i < rings.Length; i++)
            {
                float t = i / 18f, r = i == 0 ? 0f : Mathf.Lerp(.022f, .072f, Mathf.SmoothStep(0f, 1f, t * 1.5f));
                Ink ink = i % 4 < 2 ? Ink.M : Ink.M.By(0.55f);
                rings[i] = new F.Ring(P3(0f, 0f, -.62f + (t * .98f)), r * .80f, r, ink, Ink.L);
            }

            f.Loft(rings, 9, Vector3.up);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .000f, .355f), .058f, .072f, Ink.M, Ink.L),
                new F.Ring(P3(0f, .004f, .42f), .062f, .072f, Ink.M.By(0.8f), Ink.L),
                new F.Ring(P3(0f, .000f, .50f), .048f, .046f, Ink.M.By(0.8f), Ink.L),
                new F.Ring(P3(0f, -.004f, .555f), .026f, .022f, Ink.D, Ink.D),
                new F.Ring(P3(0f, -.004f, .565f), 0f, 0f, Ink.D, Ink.D),
            }, 9, Vector3.up);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Eye(P3(side * .046f, .033f, .465f), P3(side, .3f, .4f), .027f, Ink.D.By(0.4f), Ink.P);
            }

            f.Skin(F.Rays);
            var root = new Vector3[9];
            var tip = new Vector3[9];
            for (int half = -1; half <= 1; half += 2)
            {
                for (int i = 0; i < 9; i++)
                {
                    float t = i / 8f, z = .20f - (t * .86f), high = .062f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(.08f + (t * .80f)));
                    root[i] = P3(0f, half * Mathf.Lerp(.068f, .004f, t), z);
                    tip[i] = root[i] + P3(0f, half * high * (half > 0 ? 1f : .6f), -.025f);
                }

                f.Sheet(root, tip, Ink.D.By(1.6f), Ink.L);
            }

            f.Bend(first, .55f, -.62f, .12f, new Vector4(0f, 5.2f, .115f, -7f));
        }

        /// <summary>Puffer: a taut ball with a pale belly, rows of small spines, big eyes, a beak, fins that whirr.</summary>
        private static void Puffer(F f)
        {
            int first = f.Verts.Count;
            f.Skin(F.Spots, 0.35f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .015f, -.34f), .034f, .040f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .012f, -.27f), .070f, .078f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .000f, -.19f), .165f, .165f, Ink.M, Ink.P),
                new F.Ring(P3(0f, -.010f, -.06f), .240f, .235f, Ink.M, Ink.P),
                new F.Ring(P3(0f, -.010f, .07f), .245f, .240f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .000f, .19f), .190f, .180f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .010f, .27f), .105f, .095f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .010f, .315f), .050f, .040f, Ink.L, Ink.P),
                new F.Ring(P3(0f, .010f, .330f), 0f, 0f, Ink.D, Ink.D),
            }, 12, Vector3.up);
            f.Skin(F.Plain, 0.2f);
            for (int i = 0; i < 26; i++)
            {
                float y = 1f - (2f * (i + .5f) / 26f), a = i * 2.39996f, r = Mathf.Sqrt(1f - (y * y));
                var way = P3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                if (way.z > .80f || way.z < -.82f) continue; // none on the face and at the tail
                var root = P3(way.x * .238f, (way.y * .232f) - .008f, way.z * .245f);
                var across = Vector3.Cross(way, P3(.31f, .5f, .8f)).normalized * .016f;
                f.Plate(root - across, root + across, root + (way * .075f), y > -.1f ? Ink.M : Ink.P, Ink.D);
                f.Plate(root - Vector3.Cross(way, across), root + Vector3.Cross(way, across), root + (way * .075f), y > -.1f ? Ink.M : Ink.P, Ink.D);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                f.Eye(P3(side * .148f, .085f, .183f), P3(side * .8f, .3f, .55f), .062f, Ink.D.By(0.4f), Ink.P);
            }

            TailFin(f, -.33f, .17f, .115f, .1f, Ink.M, Ink.L);
            f.Bend(first, -.10f, -.50f, 0f, new Vector4(0f, 8f, .055f, -3f));
            f.Skin(F.Rays);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(side, side * .235f, .0f, new Vector4(0f, 24f, .5f, -.35f));
                f.Sheet(
                    new[] { P3(side * .230f, .035f, .075f), P3(side * .240f, .000f, .045f), P3(side * .235f, -.045f, .020f) },
                    new[] { P3(side * .345f, .060f, .010f), P3(side * .375f, -.010f, -.045f), P3(side * .325f, -.085f, -.040f) }, Ink.L, Ink.P, 0f, 1f);
            }

            f.Still();
        }

        /// <summary>Ray: one broad thin body with wings that roll from the shoulder to the tip, spots on the back, a pale belly, two
        /// horns at the mouth and a whip of a tail.</summary>
        private static void RayFish(F f)
        {
            Ink back = Ink.M.By(0.85f);
            var edge = new[] { P2(.05f, .40f), P2(.14f, .37f), P2(.27f, .27f), P2(.42f, .10f), P2(.58f, -.07f), P2(.44f, -.09f), P2(.28f, -.14f), P2(.13f, -.24f), P2(.03f, -.32f) };
            for (int under = 0; under <= 1; under++)
            {
                int flat = f.Verts.Count;
                f.Skin(under == 0 ? F.Spots : F.Plain, under == 0 ? 0.35f : 0.2f);
                float lift = under == 0 ? .012f : -.018f;
                f.Wings(edge, P2(.0f, .05f), .06f, lift, under == 0 ? .020f : .004f, under == 0 ? back : Ink.P, under == 0 ? Ink.M : Ink.L, new Vector4(0f, 2.9f, 0.42f, -0.34f));
                f.Flat(flat, 0.52f, 1.1f);
            }

            int first = f.Verts.Count;
            f.Skin(F.Plain, 0.35f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .000f, -.34f), .014f, .014f, back, Ink.P),
                new F.Ring(P3(0f, .004f, -.20f), .045f, .034f, back, Ink.P),
                new F.Ring(P3(0f, .010f, -.02f), .085f, .062f, back, Ink.P),
                new F.Ring(P3(0f, .012f, .18f), .100f, .068f, back, Ink.P),
                new F.Ring(P3(0f, .008f, .32f), .085f, .045f, back, Ink.P),
                new F.Ring(P3(0f, .002f, .40f), .060f, .014f, back, Ink.P),
            }, 9, Vector3.up, 0.7f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Eye(P3(side * .082f, .048f, .275f), P3(side * .7f, .6f, .3f), .028f, Ink.D.By(0.4f));
                f.Strand(new[] { P3(side * .062f, .000f, .37f), P3(side * .080f, -.008f, .46f), P3(side * .052f, -.015f, .53f) }, new[] { .024f, .020f, 0f }, back, Ink.D, 5);
                f.Plate(P3(side * .015f, .010f, -.24f), P3(side * .015f, .010f, -.33f), P3(side * .085f, .012f, -.36f), Ink.M, Ink.D);
            }

            f.Strand(new[] { P3(0f, .000f, -.32f), P3(0f, .004f, -.52f), P3(0f, .008f, -.72f), P3(0f, .010f, -.92f) }, new[] { .016f, .011f, .007f, 0f }, Ink.D, Ink.D, 4);
            f.Bend(first, -.28f, -.92f, 0f, new Vector4(0f, 2.9f, .10f, -5f));
        }

        /// <summary>Crab: built sideways as before, its front is +X while it walks along +Z. A domed shell with a toothed rim, eyes on
        /// stalks, two unlike claws, four pairs of jointed legs that reach out and in.</summary>
        private static void Crab(F f)
        {
            Ink under = Ink.P.By(0.8f);
            f.Skin(F.Plain, 0.6f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.050f, 0f), 0f, 0f, under, under),
                new F.Ring(P3(0f, -.050f, 0f), .160f, .200f, under, under),
                new F.Ring(P3(.005f, -.012f, 0f), .195f, .275f, Ink.M.By(0.55f), Ink.M.By(0.55f)),
                new F.Ring(P3(.005f, .022f, 0f), .190f, .262f, Ink.M, Ink.M),
                new F.Ring(P3(-.002f, .075f, 0f), .140f, .190f, Ink.M, Ink.M),
                new F.Ring(P3(-.006f, .100f, 0f), .070f, .095f, Ink.Between(Ink.M, Ink.L, .6f), Ink.L),
                new F.Ring(P3(-.006f, .106f, 0f), 0f, 0f, Ink.L, Ink.L),
            }, 14, Vector3.forward);
            for (int i = 0; i < 9; i++)
            {
                float a = (i - 4) * .30f; // teeth round the front rim
                var way = P3(Mathf.Cos(a) * .197f, 0f, Mathf.Sin(a) * .280f);
                var across = P3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * .020f;
                f.Plate(way + P3(.0f, .004f, 0f) - across, way + P3(0f, .004f, 0f) + across, (way * 1.13f) + P3(0f, .012f, 0f), Ink.M, Ink.L);
            }

            for (int end = -1; end <= 1; end += 2)
            {
                f.Strand(new[] { P3(.165f, .045f, end * .065f), P3(.195f, .125f, end * .080f) }, new[] { .015f, .013f }, Ink.M, Ink.M, 5);
                f.Eye(P3(.197f, .142f, end * .082f), P3(.8f, .35f, end * .3f), .029f, Ink.D.By(0.4f));
                Claw(f, end, end > 0 ? 1.25f : .92f);
                for (int k = 0; k < 4; k++)
                {
                    float x = .110f - (k * .075f), fan = (.045f - (k * .040f)) * 1.5f;
                    f.Move(F.Sidle, new Vector4((k * .27f) + (end > 0 ? 0f : .5f), .095f, .050f, 0f));
                    f.Strand(new[] { P3(x, -.020f, end * .22f), P3(x + (fan * .5f), .060f, end * .355f), P3(x + fan, Floor, end * .475f) }, new[] { .025f, .020f, 0f }, Ink.M.By(0.8f), Ink.D, 5);
                    f.Still();
                }
            }
        }

        private static void Claw(F f, int end, float size)
        {
            Ink dark = Ink.M.By(0.75f), tip = Ink.D.By(1.4f);
            f.Strand(new[] { P3(.140f, -.010f, end * .190f), P3(.215f, .005f, end * .300f), P3(.300f, .005f, end * .280f) }, new[] { .032f, .036f, .028f }, dark, dark, 6);
            f.Ball(P3(.355f, .010f, end * .262f), P3(.046f, .055f, .062f) * size, Ink.M, Ink.P, 8, 5);
            Vector3 palm = P3(.375f, .012f, end * .252f);
            f.Strand(new[] { palm + P3(0f, .012f, end * .035f * size), palm + (P3(.085f, .020f, end * .045f) * size), palm + (P3(.150f, .012f, end * .005f) * size) }, new[] { .032f * size, .025f * size, 0f }, Ink.M, tip, 5);
            f.Strand(new[] { palm + P3(0f, -.018f, end * -.022f * size), palm + (P3(.070f, -.025f, end * -.030f) * size), palm + (P3(.130f, -.010f, end * -.008f) * size) }, new[] { .022f * size, .018f * size, 0f }, Ink.M, tip, 5);
        }

        /// <summary>Starfish: five rounded arms that lie on the bed, their tips curled up, a row of pale knobs on each.</summary>
        private static void Star(F f)
        {
            f.Skin(F.Fuzz, 0.2f);
            f.Ball(P3(0f, -.105f, 0f), P3(.115f, .062f, .115f), Ink.M, Ink.M.By(0.7f), 10, 4, true);
            for (int i = 0; i < 5; i++)
            {
                float angle = (Mathf.PI * .5f) + (i * Mathf.PI * .4f), turn = ((i * 7) % 5 * .05f) - .10f; // no two arms lie alike
                Vector3 dir = P3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)), side = P3(-dir.z, 0f, dir.x);
                f.Move(F.Hang, new Vector4(i * 1.7f, 0.9f, .02f, 3f));
                f.Skin(F.Fuzz, 0.2f);
                f.Loft(new[]
                {
                    new F.Ring((dir * .03f) + P3(0f, -.105f, 0f), .070f, .045f, Ink.M, Ink.M.By(0.6f), 0f),
                    new F.Ring((dir * .15f) + P3(0f, -.105f, 0f), .076f, .050f, Ink.M, Ink.M.By(0.6f), 0f),
                    new F.Ring((dir * .29f) + (side * turn * .3f) + P3(0f, -.115f, 0f), .056f, .036f, Ink.M, Ink.M.By(0.6f), .2f),
                    new F.Ring((dir * .41f) + (side * turn * .8f) + P3(0f, -.118f, 0f), .036f, .025f, Ink.L, Ink.M.By(0.6f), .5f),
                    new F.Ring((dir * .50f) + (side * turn * 1.2f) + P3(0f, -.098f, 0f), .016f, .013f, Ink.L, Ink.M, 1f),
                    new F.Ring((dir * .515f) + (side * turn * 1.2f) + P3(0f, -.092f, 0f), 0f, 0f, Ink.L, Ink.M, 1f),
                }, 8, Vector3.up);
                f.Still();
                f.Skin(F.Plain, 0.3f);
                for (int k = 0; k < 4; k++)
                {
                    float far = .10f + (k * .085f), r = .019f - (k * .003f);
                    f.Ball((dir * far) + (side * turn * Mathf.Max(0f, far - .15f)) + P3(0f, -.058f - (k * .010f), 0f), P3(r, r * .8f, r), Ink.P, Ink.L, 5, 3, true);
                }
            }

            f.Ball(P3(0f, -.046f, 0f), P3(.030f, .018f, .030f), Ink.P, Ink.L, 6, 3, true);
        }
    }
}
