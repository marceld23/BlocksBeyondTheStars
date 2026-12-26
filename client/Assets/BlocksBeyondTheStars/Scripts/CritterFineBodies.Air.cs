// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using F = BlocksBeyondTheStars.Client.CritterFineForm;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The finer bodies of the air: butterflies and moths, bees and flies, dragonflies, the drifting seed and the gas bag
    /// (<see cref="CritterFineBodies"/>).</summary>
    public static partial class CritterFineBodies
    {
        // The outlines of a fore wing and a hind wing per design (WingOutline): x = out from the body, y = along it, front edge first.
        private static readonly Vector2[][] ForeWings =
        {
            new[] { P2(.10f, .22f), P2(.30f, .40f), P2(.46f, .45f), P2(.56f, .37f), P2(.55f, .21f), P2(.46f, .08f), P2(.28f, .00f), P2(.08f, -.04f) },
            new[] { P2(.10f, .20f), P2(.30f, .41f), P2(.49f, .48f), P2(.58f, .40f), P2(.51f, .23f), P2(.42f, .08f), P2(.26f, .00f), P2(.08f, -.04f) },
            new[] { P2(.10f, .22f), P2(.28f, .39f), P2(.45f, .45f), P2(.55f, .35f), P2(.49f, .28f), P2(.55f, .18f), P2(.45f, .13f), P2(.43f, .02f), P2(.25f, .00f), P2(.08f, -.04f) },
            new[] { P2(.10f, .20f), P2(.32f, .43f), P2(.50f, .54f), P2(.60f, .49f), P2(.52f, .28f), P2(.40f, .10f), P2(.24f, .01f), P2(.08f, -.04f) },
        };

        private static readonly Vector2[][] HindWings =
        {
            new[] { P2(.08f, .01f), P2(.26f, .03f), P2(.40f, -.04f), P2(.43f, -.18f), P2(.35f, -.32f), P2(.20f, -.37f), P2(.07f, -.22f) },
            new[] { P2(.08f, .01f), P2(.26f, .02f), P2(.39f, -.06f), P2(.39f, -.20f), P2(.32f, -.31f), P2(.33f, -.53f), P2(.27f, -.56f), P2(.22f, -.35f), P2(.07f, -.21f) },
            new[] { P2(.08f, .01f), P2(.26f, .03f), P2(.41f, -.03f), P2(.36f, -.11f), P2(.43f, -.18f), P2(.35f, -.23f), P2(.36f, -.34f), P2(.25f, -.31f), P2(.19f, -.38f), P2(.07f, -.21f) },
            new[] { P2(.08f, .01f), P2(.25f, .02f), P2(.37f, -.08f), P2(.36f, -.21f), P2(.24f, -.40f), P2(.16f, -.38f), P2(.07f, -.21f) },
        };

        private static Vector2 P2(float x, float y) => new Vector2(x, y);

        private static Vector3 P3(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Butterfly, moth, prism wing: a slim body with a head, feelers and big eyes, and four drawn wings. The design is the
        /// world's (<see cref="CritterWings"/>): which outline, which pattern.</summary>
        private static void Moth(F f, string key, int design)
        {
            var wing = CritterWings.Design(design);
            bool moth = key == "moth" || key == "cavemoth" || key == "frostwing";
            float thick = moth ? 1.35f : 1f;
            Ink body = Ink.D.By(moth ? 1.5f : 1.15f), ring = moth ? Ink.P.By(0.75f) : Ink.M.By(0.55f);
            f.Skin(F.Fuzz);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.015f, -.33f), 0f, 0f, body, body),
                new F.Ring(P3(0f, -.010f, -.27f), .026f * thick, .026f * thick, ring, body),
                new F.Ring(P3(0f, -.005f, -.18f), .036f * thick, .036f * thick, body, body),
                new F.Ring(P3(0f, 0f, -.10f), .040f * thick, .040f * thick, ring, body),
                new F.Ring(P3(0f, .005f, -.03f), .034f * thick, .034f * thick, body, body),
                new F.Ring(P3(0f, .015f, .07f), .056f * thick, .060f * thick, moth ? Ink.P : body, body),
                new F.Ring(P3(0f, .015f, .17f), .045f * thick, .048f * thick, body, body),
                new F.Ring(P3(0f, .010f, .21f), .020f, .020f, body, body),
            }, 6, Vector3.up);
            f.Ball(P3(0f, .015f, .25f), P3(.046f, .044f, .050f) * (moth ? 1.12f : 1f), body, body);
            f.Eyes(P3(.032f, .024f, .275f), P3(.8f, .25f, .5f), .024f, Ink.D.By(0.6f));
            f.Skin(F.Plain);
            if (moth)
            {
                Combs(f, ring);
            }
            else
            {
                f.Feelers(P3(.015f, .05f, .28f), P3(.075f, .13f, .40f), P3(.12f, .12f, .53f), .008f, body, .020f);
            }

            // A butterfly beats slowly and high until its wings nearly meet, a moth faster and flatter.
            float speed = moth ? 21f : 13f, high = moth ? 0.95f : 1.32f, low = moth ? -0.45f : -0.38f;
            f.Skin((float)wing.Pattern + 1f);
            var outline = (int)wing.Outline;
            Ink outer = moth ? Ink.Between(Ink.M, Ink.P, 0.5f) : Ink.L;
            f.Wings(HindWings[outline], P2(.02f, -.03f), .02f, .022f, .035f, Glow(Ink.M), Glow(outer), new Vector4(-0.45f, speed, high * 0.92f, low));
            f.Wings(ForeWings[outline], P2(.02f, .10f), .02f, .034f, .045f, Glow(Ink.M), Glow(outer), new Vector4(0f, speed, high, low));
        }

        /// <summary>A moth's combed feelers: a feather to either side of the head.</summary>
        private static void Combs(F f, Ink ink)
        {
            f.Skin(F.Rays);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Sheet(
                    new[] { P3(side * .02f, .045f, .28f), P3(side * .07f, .085f, .35f), P3(side * .13f, .095f, .40f), P3(side * .18f, .085f, .42f) },
                    new[] { P3(side * .03f, .055f, .30f), P3(side * .05f, .100f, .42f), P3(side * .11f, .110f, .49f), P3(side * .19f, .088f, .45f) }, ink, ink.By(1.2f));
            }

            f.Skin(F.Plain);
        }

        /// <summary>Bee, fly, wasp of the sand, gnat, ember fly: a stout body in rings, big eyes and wings that whirr. A whirring
        /// wing is drawn where it is all the time at once: dense at both ends of its beat, thin between them.</summary>
        private static void Buzzer(F f, string key)
        {
            bool gnat = key == "gnat", fly = key == "fly", ember = key == "cinderfly", wasp = key == "sandskimmer";
            bool bee = !gnat && !fly && !ember && !wasp;
            float fat = gnat ? 0.55f : wasp ? 0.72f : fly ? 0.9f : 1f;
            Ink coat = fly || gnat ? Ink.D.By(1.3f) : Ink.M, band = ember ? Ink.D.By(0.7f) : Ink.D;
            Abdomen(f, fat, wasp ? -.56f : gnat ? -.52f : -.44f, fly || gnat ? Ink.D.By(1.9f) : coat, band, fly || ember ? 0.7f : 0.25f, ember);

            f.Skin(bee || wasp ? F.Fuzz : F.Plain, fly ? 0.6f : 0f);
            f.Ball(P3(0f, .02f, .14f), P3(.150f * fat, .145f * fat, .15f), bee ? Ink.L : coat, band.By(1.2f), 7, 4);
            f.Skin(F.Plain, 0.3f);
            f.Ball(P3(0f, 0f, .335f), P3(.105f, .095f, .080f) * (gnat ? 0.8f : 1f), band, band);
            Ink eye = fly ? new Ink(0.5f, 0f, 0.6f, 0f, 0f) : Ink.D.By(0.45f);
            f.Eyes(P3(.074f, .022f, .365f) * (gnat ? 0.9f : 1f), P3(.85f, .2f, .5f), fly || ember ? .060f : .044f, eye);
            f.Skin(F.Plain);
            f.Feelers(P3(.030f, .06f, .40f), P3(.055f, .13f, .47f), P3(.080f, .07f, .56f), .011f, band);
            HangingLegs(f, band, gnat ? 1.7f : 1f, P2(.06f * fat, .02f - (.10f * fat)));
            Whirr(f, gnat ? 0.8f : 1f, fat);
        }

        private static void Abdomen(F f, float fat, float tail, Ink coat, Ink band, float gloss, bool glows)
        {
            f.Skin(F.Plain, gloss);
            float front = .06f, step = (front - tail) / 6f;
            float[] wide = { 0f, .075f, .125f, .158f, .165f, .135f, .075f };
            for (int i = 0; i < 6; i++)
            {
                bool dark = (i & 1) == 0;
                Ink ink = dark ? band : glows ? Ink.M.Lit(1f) : coat;
                float z = tail + (i * step), droop = -.035f * (1f - (i / 5f));
                f.Loft(new[]
                {
                    new F.Ring(P3(0f, droop, z), wide[i] * fat, wide[i] * fat, ink, ink.By(0.7f)),
                    new F.Ring(P3(0f, droop * 0.8f, z + (step * 0.5f)), ((wide[i] + wide[i + 1]) * 0.5f + .012f) * fat, ((wide[i] + wide[i + 1]) * 0.5f + .012f) * fat, ink, ink.By(0.7f)),
                    new F.Ring(P3(0f, droop * 0.6f, z + step), wide[i + 1] * fat, wide[i + 1] * fat, ink, ink.By(0.7f)),
                }, 7, Vector3.up);
            }
        }

        // The root is where they leave the body, to the side and up: inside the skin, or they would float under it.
        private static void HangingLegs(F f, Ink ink, float length, Vector2 root)
        {
            for (int i = 0; i < 3; i++)
            {
                float z = .08f + (i * .07f);
                for (int side = -1; side <= 1; side += 2)
                {
                    f.Strand(new[] { P3(side * root.x, root.y, z), P3(side * .13f, -.12f * length, z - .03f), P3(side * .11f, -.20f * length, z - .10f) },
                        new[] { .014f, .012f, 0f }, ink, ink);
                }
            }
        }

        private static void Whirr(F f, float size, float fat)
        {
            var fore = new[] { P2(.14f, .13f), P2(.34f, .19f), P2(.50f, .17f), P2(.55f, .08f), P2(.46f, -.02f), P2(.26f, -.05f), P2(.10f, 0f) };
            for (int i = 0; i < fore.Length; i++) fore[i] *= size;
            float[] angles = { 0.88f, 0.30f, -0.28f };
            float[] dense = { 1f, 0.55f, 0.9f };
            for (int k = 0; k < 3; k++)
            {
                f.Skin(F.Clear, dense[k]);
                // Each of the three trembles a little, so the blur is alive and never a standing fan.
                f.Wings(fore, P2(.02f, .10f), .07f * fat, .12f * fat, .02f, Ink.P, Ink.P, new Vector4(k * 2.1f, 41f, angles[k] + 0.12f, angles[k] - 0.12f));
            }
        }

        /// <summary>Dragonfly: a long ringed tail, a stout breast, a head that is nearly all eyes, and four narrow glass wings.</summary>
        private static void Dragonfly(F f)
        {
            f.Skin(F.Plain, 0.55f);
            var tail = new F.Ring[12];
            for (int i = 0; i < tail.Length; i++)
            {
                float t = i / 11f, bulge = (i & 1) == 0 ? .020f : .029f;
                Ink ink = (i & 1) == 0 ? Ink.D : Ink.Between(Ink.M, Ink.L, t * 0.5f);
                float r = i == 0 ? 0f : i < 3 ? .034f : bulge;
                tail[i] = new F.Ring(P3(0f, .012f - (.05f * (1f - t) * (1f - t)), -.60f + (t * .64f)), r, r, ink, ink.By(0.6f));
            }

            f.Loft(tail, 6, Vector3.up);
            f.Ball(P3(0f, .02f, .15f), P3(.075f, .085f, .15f), Ink.M, Ink.D, 7, 5);
            f.Ball(P3(0f, .015f, .325f), P3(.060f, .052f, .050f), Ink.D, Ink.D);
            f.Eyes(P3(.048f, .032f, .335f), P3(.75f, .45f, .45f), .058f, new Ink(0.55f, 0f, 0.4f, 0f, 0f));
            f.Skin(F.Plain);
            HangingLegs(f, Ink.D, 0.9f, P2(.035f, -.025f));

            var fore = new[] { P2(.12f, .20f), P2(.34f, .235f), P2(.53f, .215f), P2(.56f, .17f), P2(.50f, .125f), P2(.30f, .105f), P2(.08f, .115f) };
            var hind = new[] { P2(.12f, .055f), P2(.32f, .065f), P2(.50f, .035f), P2(.53f, -.01f), P2(.46f, -.065f), P2(.26f, -.10f), P2(.07f, -.07f) };
            f.Skin(F.Clear, 1f);
            f.Wings(hind, P2(.02f, .00f), .035f, .085f, .015f, Ink.P, Ink.P, new Vector4(1.6f, 34f, 0.42f, -0.24f));
            f.Wings(fore, P2(.02f, .16f), .035f, .090f, .015f, Ink.P, Ink.P, new Vector4(0f, 34f, 0.46f, -0.22f));
            // The dark mark near each wing tip.
            f.Skin(F.Plain, 0.5f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(side, side * .035f, .09f, new Vector4(0f, 34f, 0.46f, -0.22f));
                f.Plate(P3(side * .42f, .096f, .222f), P3(side * .50f, .096f, .218f), P3(side * .49f, .096f, .190f), Ink.D, Ink.D);
            }

            f.Still();
        }

        /// <summary>The drifting seed: a seed on a stalk under a parachute of fine hairs, each with a tuft at its end.</summary>
        private static void Fluff(F f)
        {
            f.Skin(F.Plain, 0.3f);
            f.Ball(P3(0f, -.34f, 0f), P3(.034f, .085f, .034f), Ink.D.By(1.3f), Ink.D, 6, 4, true);
            f.Move(F.Hang, new Vector4(0f, 1.9f, .035f, 2.2f));
            f.Strand(new[] { P3(0f, -.26f, 0f), P3(0f, -.05f, 0f), P3(0f, .12f, 0f) }, new[] { .010f, .008f, .012f }, Ink.L.By(0.7f), Ink.P, 4);
            const int hairs = 17;
            for (int i = 0; i < hairs; i++)
            {
                float angle = i * Mathf.PI * 2f / hairs, steep = (i % 3) * 0.16f;
                var dir = P3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = P3(-dir.z, 0f, dir.x);
                Vector3 hub = P3(0f, .12f, 0f), tip = hub + (dir * (.40f - (steep * .35f))) + (Vector3.up * (.10f + (steep * .8f)));
                f.Strand(new[] { hub, Vector3.Lerp(hub, tip, 0.55f) + (Vector3.up * .03f), tip }, new[] { .009f, .007f, .006f }, Ink.L, Ink.P, 3, 0.9f);
                Vector3 outward = (tip - hub).normalized;
                for (int k = -2; k <= 2; k++)
                {
                    Vector3 end = tip + (outward * (.105f - (.018f * Mathf.Abs(k)))) + (side * (k * .042f)) + (Vector3.up * .02f);
                    f.Plate(tip - (side * .009f) - (outward * .02f), tip + (side * .009f) - (outward * .02f), end, Ink.P, Ink.P.By(1.1f));
                }
            }

            f.Still();
        }

        /// <summary>Gas bag: a balloon in gores that breathes, a frilled mouth, small eyes and curling threads.</summary>
        private static void Balloon(F f)
        {
            f.Move(F.Draw, new Vector4(0f, 1.7f, .07f, .02f));
            f.Skin(F.Bell);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .48f, 0f), 0f, 0f, Ink.L, Ink.L, 0.4f),
                new F.Ring(P3(0f, .45f, 0f), .13f, .13f, Ink.L, Ink.L, 0.6f),
                new F.Ring(P3(0f, .36f, 0f), .25f, .25f, Ink.M, Ink.M),
                new F.Ring(P3(0f, .22f, 0f), .31f, .31f, Ink.M, Ink.M),
                new F.Ring(P3(0f, .08f, 0f), .27f, .27f, Ink.M, Ink.M),
                new F.Ring(P3(0f, -.03f, 0f), .16f, .16f, Ink.L, Ink.L),
                new F.Ring(P3(0f, -.09f, 0f), .08f, .08f, Ink.D.By(1.6f), Ink.D.By(1.6f)),
                new F.Ring(P3(0f, -.12f, 0f), .13f, .13f, Ink.L, Ink.L),
            }, 16, Vector3.forward);
            f.Still();
            f.Eyes(P3(.095f, .16f, .262f), P3(.35f, .05f, 1f), .036f, Ink.D.By(0.5f));
            f.Skin(F.Plain);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f, r = .075f;
                var root = P3(Mathf.Cos(angle) * r, -.09f, Mathf.Sin(angle) * r);
                float length = (i & 1) == 0 ? .42f : .30f;
                f.Move(F.Hang, new Vector4(i * 0.9f, 1.8f, .085f, 5f));
                f.Strand(new[] { root, root + P3(root.x * .5f, -length * .35f, root.z * .5f), root + P3(root.x * .2f, -length * .7f, root.z * .2f), root + P3(0f, -length, 0f) },
                    new[] { .017f, .014f, .011f, 0f }, Ink.D.By(1.8f), Ink.L, 4);
            }

            f.Still();
        }
    }
}
