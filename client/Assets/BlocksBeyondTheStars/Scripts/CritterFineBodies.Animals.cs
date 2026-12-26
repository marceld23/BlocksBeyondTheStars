// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using F = BlocksBeyondTheStars.Client.CritterFineForm;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The finer bodies of the ground's other small animals: the scorpion, the gecko, the frog and the walking mushroom
    /// (<see cref="CritterFineBodies"/>).</summary>
    public static partial class CritterFineBodies
    {
        /// <summary>Sand scorpion: a plated body, two arms with claws, a tail of beads that arches over its back to the sting.</summary>
        private static void Scorpion(F f)
        {
            f.Skin(F.Plain, 0.6f);
            Ink top = Ink.M, edge = Ink.M.By(0.55f), under = Ink.D.By(1.3f);
            var plates = new F.Ring[11];
            for (int i = 0; i < plates.Length; i++)
            {
                float t = i / 10f, r = Mathf.Lerp(.055f, .125f, Mathf.Sin(Mathf.Clamp01(t * 1.15f) * Mathf.PI * 0.62f)) * ((i & 1) == 0 ? 0.92f : 1.04f);
                plates[i] = new F.Ring(P3(0f, -.02f, -.24f + (t * .50f)), r, r * .52f, (i & 1) == 0 ? edge : top, under);
            }

            f.Loft(plates, 9, Vector3.up, 0.7f);
            f.Ball(P3(0f, -.015f, .28f), P3(.105f, .058f, .085f), top, under, 8, 4);
            f.Eyes(P3(.030f, .038f, .305f), P3(.35f, .7f, .8f), .019f, Ink.D.By(0.4f));

            // The tail: beads on an arc from the rump over the back.
            Vector3[] beads = { P3(0f, .00f, -.29f), P3(0f, .055f, -.375f), P3(0f, .145f, -.42f), P3(0f, .245f, -.41f), P3(0f, .320f, -.345f) };
            for (int i = 0; i < beads.Length; i++)
            {
                float r = .052f - (i * .004f);
                f.Ball(beads[i], P3(r, r * 1.05f, r * 1.05f), i % 2 == 0 ? top : Ink.L, edge, 6, 3);
            }

            f.Strand(new[] { P3(0f, .345f, -.30f), P3(0f, .365f, -.25f), P3(0f, .325f, -.17f), P3(0f, .265f, -.15f) }, new[] { .030f, .036f, .018f, 0f }, Ink.D, Ink.D, 5);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Strand(new[] { P3(side * .08f, -.02f, .30f), P3(side * .20f, .01f, .36f), P3(side * .19f, .00f, .46f) }, new[] { .024f, .028f, .022f }, top, top, 5);
                f.Ball(P3(side * .185f, .005f, .505f), P3(.050f, .040f, .070f), Ink.D.By(1.6f), under, 6, 3);
                f.Strand(new[] { P3(side * .215f, .005f, .54f), P3(side * .225f, .005f, .61f), P3(side * .185f, .005f, .665f) }, new[] { .024f, .019f, 0f }, Ink.D.By(1.6f), Ink.D, 4);
                f.Strand(new[] { P3(side * .155f, .005f, .54f), P3(side * .140f, .005f, .60f), P3(side * .165f, .005f, .65f) }, new[] { .019f, .014f, 0f }, Ink.D.By(1.6f), Ink.D, 4);
            }

            f.Legs(new[] { -.10f, .01f, .12f, .21f }, P3(.10f, -.03f, 0f), P3(.23f, .055f, 0f), P3(.33f, Floor, 0f), 1.1f, .017f, edge, under);
        }

        /// <summary>Gecko: a supple scaled body, a flat broad head with great eyes, a tail that thins out and winds, toes that grip.</summary>
        private static void Lizard(F f)
        {
            f.Skin(F.Scales, 0.25f);
            var body = new F.Ring[13];
            float[] wide = { 0f, .016f, .026f, .036f, .046f, .060f, .088f, .102f, .098f, .076f, .096f, .092f, 0f };
            float[] along = { -.68f, -.58f, -.48f, -.38f, -.29f, -.20f, -.09f, .04f, .16f, .25f, .35f, .43f, .53f };
            for (int i = 0; i < body.Length; i++)
            {
                Ink ink = i > 1 && i < 10 && (i & 1) == 0 ? Ink.M.By(0.55f) : Ink.M;
                float high = i >= 10 ? .062f : wide[i] * .74f;
                body[i] = new F.Ring(P3(0f, i < 5 ? -.075f + (i * .006f) : -.045f, along[i]), wide[i], i == 12 ? 0f : high, ink, Ink.P);
            }

            f.Loft(body, 9, Vector3.up);
            f.Eyes(P3(.074f, .004f, .385f), P3(.8f, .5f, .35f), .040f, Ink.D.By(0.4f), Ink.L);
            f.Bend(0, .30f, -.66f, 0f, new Vector4(0f, 5f, .085f, -6.5f));
            f.Skin(F.Plain, 0.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                GeckoLeg(f, P3(side * .075f, -.045f, .20f), P3(side * .18f, -.010f, .24f), P3(side * .215f, Floor + .012f, .31f), side > 0 ? 0f : 0.5f, side);
                GeckoLeg(f, P3(side * .070f, -.045f, -.10f), P3(side * .18f, -.005f, -.10f), P3(side * .215f, Floor + .012f, -.16f), side > 0 ? 0.5f : 0f, side);
            }
        }

        private static void GeckoLeg(F f, Vector3 hip, Vector3 knee, Vector3 foot, float gait, int side)
        {
            f.Move(F.Leg, hip.x, hip.z, new Vector4(gait, 0.42f, .05f, 0f));
            f.Strand(new[] { hip, knee, foot }, new[] { .036f, .026f, .020f }, Ink.M, Ink.M, 5);
            for (int k = -1; k <= 2; k++)
            {
                float angle = (side > 0 ? 0f : Mathf.PI) + (side * ((k * 0.62f) + 0.35f));
                var tip = foot + P3(Mathf.Cos(angle) * .075f, -.010f, Mathf.Sin(angle) * .075f);
                f.Strand(new[] { foot, tip, tip + ((tip - foot) * .22f) }, new[] { .012f, .017f, 0f }, Ink.M, Ink.L, 3, 1f);
            }

            f.Still();
        }

        /// <summary>Frog: a squat smooth body with a pale throat, eyes high on the head, spots, and hind legs that stretch in the
        /// leap.</summary>
        private static void Frog(F f)
        {
            f.Skin(F.Spots, 0.5f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.02f, -.29f), 0f, 0f, Ink.M, Ink.P),
                new F.Ring(P3(0f, -.01f, -.25f), .090f, .070f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .01f, -.13f), .165f, .115f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .03f, .01f), .190f, .135f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .04f, .14f), .178f, .125f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .035f, .25f), .145f, .090f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .020f, .33f), .080f, .045f, Ink.M, Ink.P),
                new F.Ring(P3(0f, .015f, .355f), 0f, 0f, Ink.M, Ink.P),
            }, 10, Vector3.up, 0.85f);
            f.Skin(F.Plain, 0.5f);
            for (int side = -1; side <= 1; side += 2)
            {
                f.Ball(P3(side * .095f, .145f, .190f), P3(.054f, .056f, .058f), Ink.M, Ink.M, 8, 4);
                f.Eye(P3(side * .108f, .156f, .207f), P3(side * .75f, .28f, .70f), .049f, Ink.D.By(0.4f), Ink.P);
                // The corner of the mouth, a dark line round the lips.
                f.Strand(new[] { P3(side * .155f, .010f, .200f), P3(side * .118f, .004f, .290f), P3(side * .035f, .006f, .352f) }, new[] { .006f, .008f, .006f }, Ink.D, Ink.D);
                f.Strand(new[] { P3(side * .13f, -.03f, .17f), P3(side * .19f, -.06f, .20f), P3(side * .165f, Floor + .012f, .27f) }, new[] { .036f, .028f, .022f }, Ink.M, Ink.M.By(0.8f), 5);
                Toes(f, P3(side * .165f, Floor + .012f, .27f), side, .075f, 0.7f);
                FrogLeg(f, side);
            }
        }

        private static void FrogLeg(F f, int side)
        {
            Vector3 hip = P3(side * .13f, -.03f, -.17f), knee = P3(side * .265f, .035f, .02f), ankle = P3(side * .215f, Floor + .030f, -.24f), toe = P3(side * .30f, Floor + .012f, -.02f);
            f.Skin(F.Plain, 0.5f);
            f.Move(F.Kick, hip.y, hip.z, new Vector4(hip.y, hip.z, 0f, 2.7f));
            f.Loft(new[]
            {
                new F.Ring(hip, .060f, .066f, Ink.M, Ink.P),
                new F.Ring(Vector3.Lerp(hip, knee, 0.45f), .062f, .068f, Ink.M, Ink.L),
                new F.Ring(knee, .040f, .042f, Ink.M, Ink.M),
            }, 7, Vector3.up);
            f.Move(F.Kick, knee.y, knee.z, new Vector4(hip.y, hip.z, -2.4f, 2.7f));
            f.Strand(new[] { knee, Vector3.Lerp(knee, ankle, 0.5f), ankle, toe }, new[] { .040f, .038f, .024f, .018f }, Ink.M.By(0.9f), Ink.M.By(0.7f), 5, 1f);
            Toes(f, toe, side, .085f, 1f);
            f.Still();
        }

        private static void Toes(F f, Vector3 foot, int side, float length, float spread)
        {
            for (int k = -1; k <= 1; k++)
            {
                float angle = (k * 0.55f * spread) + (side * 0.25f);
                var way = P3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                f.Strand(new[] { foot, foot + (way * (length * .8f)), foot + (way * length) }, new[] { .014f, .017f, 0f }, Ink.M.By(0.8f), Ink.L, 4, 1f);
            }
        }

        /// <summary>Sporeling: a little mushroom that walks: a bowed cap with spots and a rolled rim, a pale stem with eyes, stubby
        /// feet.</summary>
        private static void CapWalker(F f)
        {
            f.Skin(F.Plain, 0.15f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.10f, 0f), 0f, 0f, Ink.P.By(0.8f), Ink.P.By(0.8f)),
                new F.Ring(P3(0f, -.085f, 0f), .080f, .080f, Ink.P.By(0.8f), Ink.P.By(0.8f)),
                new F.Ring(P3(0f, .00f, 0f), .105f, .105f, Ink.P, Ink.P),
                new F.Ring(P3(0f, .10f, 0f), .088f, .088f, Ink.P, Ink.P),
                new F.Ring(P3(0f, .20f, 0f), .070f, .070f, Ink.L, Ink.L),
            }, 9, Vector3.forward);
            f.Eyes(P3(.042f, .065f, .088f), P3(.3f, .1f, 1f), .026f, Ink.D.By(0.5f));
            f.Skin(F.Rays); // the gills under the cap
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .19f, 0f), .070f, .070f, Ink.L.By(0.8f), Ink.L.By(0.8f)),
                new F.Ring(P3(0f, .165f, 0f), .265f, .265f, Ink.D.By(1.8f), Ink.D.By(1.8f)),
            }, 14, Vector3.forward);
            f.Skin(F.Plain, 0.4f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .165f, 0f), .262f, .262f, Ink.M.By(0.7f), Ink.M.By(0.7f)),
                new F.Ring(P3(0f, .195f, 0f), .295f, .295f, Ink.M.By(0.8f), Ink.M.By(0.8f)),
                new F.Ring(P3(0f, .25f, 0f), .275f, .275f, Ink.M, Ink.M),
                new F.Ring(P3(0f, .34f, 0f), .190f, .190f, Ink.M, Ink.M),
                new F.Ring(P3(0f, .395f, 0f), .090f, .090f, Ink.Between(Ink.M, Ink.L, 0.5f), Ink.L),
                new F.Ring(P3(0f, .41f, 0f), 0f, 0f, Ink.L, Ink.L),
            }, 14, Vector3.forward);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 2.4f, off = i == 0 ? .03f : i < 4 ? .145f : .235f;
                float y = i == 0 ? .408f : i < 4 ? .368f : .292f, r = i % 3 == 0 ? .034f : .025f;
                f.Ball(P3(Mathf.Cos(angle) * off, y, Mathf.Sin(angle) * off), P3(r, r * .55f, r), Ink.P, Ink.P, 6, 3, true);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                f.Move(F.Sidle, new Vector4(side > 0 ? 0f : 0.5f, .095f, .05f, 0f));
                f.Ball(P3(side * .055f, -.112f, .02f), P3(.042f, .030f, .065f), Ink.D.By(1.7f), Ink.D, 6, 3);
            }

            f.Still();
        }
    }
}
