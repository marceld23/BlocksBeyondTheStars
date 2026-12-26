// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using F = BlocksBeyondTheStars.Client.CritterFineForm;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>The small lights: what was a glowing picture turned to the camera is a little thing with a lamp in it
    /// (<see cref="CritterFineBodies"/>). The soft ball of lit air round each is drawn for all of them at once
    /// (<see cref="CritterGlows"/>).</summary>
    public static partial class CritterFineBodies
    {
        /// <summary>How many forms a light has: the glow-worm one per length of its thread, the plankton three shapes.</summary>
        internal static int LampDesigns(string key) => key == "glowworm" ? ThreadSteps : key == "glowplankton" ? 3 : 1;

        private const int ThreadSteps = 8;
        private const float ShortestThread = 1.8f, ThreadStep = 0.75f;

        /// <summary>The glow-worm whose thread reaches <paramref name="length"/> body lengths up to its ceiling; what is too long ends in
        /// the rock.</summary>
        internal static int ThreadFor(float length)
            => Mathf.Clamp(Mathf.CeilToInt((length - ShortestThread) / ThreadStep), 0, ThreadSteps - 1);

        private static void Lamp(F f, string key, int design)
        {
            switch (key)
            {
                case "firefly": Firefly(f); break;
                case "glowworm": GlowWorm(f, ShortestThread + (design * ThreadStep)); break;
                case "embermite": EmberMite(f); break;
                case "sporedrifter": SporeDrifter(f); break;
                case "glowplankton": Plankton(f, design); break;
                default: Wisp(f); break;
            }
        }

        /// <summary>Firefly: a slender dark beetle on open wing cases, its lantern in the last rings of its body, hanging a little.</summary>
        private static void Firefly(F f)
        {
            Ink dark = Ink.D.By(1.1f), coat = Ink.D.By(1.7f), lamp = Ink.M.Lit(1.35f);
            f.Skin(F.Core);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.105f, -.40f), 0f, 0f, lamp, lamp),
                new F.Ring(P3(0f, -.098f, -.36f), .070f, .066f, lamp, lamp),
                new F.Ring(P3(0f, -.080f, -.27f), .106f, .100f, lamp, lamp),
                new F.Ring(P3(0f, -.060f, -.17f), .108f, .102f, lamp, lamp),
                new F.Ring(P3(0f, -.045f, -.11f), .098f, .094f, Ink.M.Lit(0.35f), lamp),
            }, 9, Vector3.up);
            f.Skin(F.Plain, 0.5f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, -.045f, -.115f), .099f, .095f, dark, dark),
                new F.Ring(P3(0f, -.010f, .02f), .095f, .090f, dark, dark),
                new F.Ring(P3(0f, .005f, .14f), .100f, .085f, Ink.M.By(0.6f), dark),
                new F.Ring(P3(0f, .000f, .24f), .070f, .055f, Ink.M.By(0.6f), dark),
            }, 8, Vector3.up);
            f.Ball(P3(0f, -.010f, .285f), P3(.066f, .056f, .060f), dark, dark, 7, 4);
            f.Eyes(P3(.052f, .002f, .305f), P3(.85f, .1f, .5f), .034f, Ink.D.By(0.5f));
            f.Feelers(P3(.024f, .030f, .33f), P3(.075f, .085f, .42f), P3(.150f, .070f, .49f), .010f, dark);
            for (int side = -1; side <= 1; side += 2)
            {
                // The wing cases stand open like two doors.
                f.Loft(new[]
                {
                    new F.Ring(P3(side * .035f, .085f, .10f), .030f, .010f, coat, dark),
                    new F.Ring(P3(side * .125f, .165f, .03f), .062f, .016f, coat, dark),
                    new F.Ring(P3(side * .235f, .230f, -.08f), .058f, .014f, coat, dark),
                    new F.Ring(P3(side * .310f, .255f, -.17f), 0f, 0f, coat, dark),
                }, 6, Vector3.up);
            }

            HangingLegs(f, dark, 0.8f, P2(.040f, -.030f));
            var wing = new[] { P2(.08f, .08f), P2(.28f, .10f), P2(.47f, .03f), P2(.52f, -.08f), P2(.43f, -.19f), P2(.24f, -.20f), P2(.06f, -.06f) };
            f.Skin(F.Clear, 0.8f);
            f.Wings(wing, P2(.02f, .02f), .03f, .085f, .02f, Ink.P, Ink.P, new Vector4(0f, 37f, 0.75f, -0.20f));
        }

        // The twelve corners of the ball with twenty faces, on the unit ball.
        private static Vector3[] Corners()
        {
            const float a = 0.525731f, b = 0.850651f;
            return new[]
            {
                P3(-a, b, 0f), P3(a, b, 0f), P3(-a, -b, 0f), P3(a, -b, 0f), P3(0f, -a, b), P3(0f, a, b),
                P3(0f, -a, -b), P3(0f, a, -b), P3(b, 0f, -a), P3(b, 0f, a), P3(-b, 0f, -a), P3(-b, 0f, a),
            };
        }

        private static readonly int[] Faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        /// <summary>Wisp: a white heart in a shell of splinters that hang apart and turn, a second shell of a few larger ones turning
        /// the other way, sparks on their rings.</summary>
        private static void Wisp(F f)
        {
            f.Skin(F.Core);
            f.Ball(Vector3.zero, P3(.150f, .150f, .150f), Ink.L.Lit(1.3f), Ink.L.Lit(1.3f), 10, 7);
            Vector3[] corner = Corners();
            f.Skin(F.Facet, 0.9f);
            f.Move(F.Orbit, 0.35f, 0.2f, new Vector4(0f, 0.55f, 0f, 0f));
            for (int i = 0; i < Faces.Length; i += 3)
            {
                Splinter(f, corner[Faces[i]], corner[Faces[i + 1]], corner[Faces[i + 2]], .290f, 0.58f, Ink.M.Lit(0.75f));
            }

            f.Move(F.Orbit, -0.5f, 0.35f, new Vector4(0f, -0.38f, 0f, 0f));
            for (int i = 0; i < Faces.Length; i += 12)
            {
                Splinter(f, corner[Faces[i]], corner[Faces[i + 1]], corner[Faces[i + 2]], .400f, 0.40f, Ink.L.Lit(0.55f));
            }

            Sparks(f, 5, .50f, .022f);
        }

        /// <summary>One splinter of a shell: a face of it, shrunk to its middle, thick enough to have an edge.</summary>
        private static void Splinter(F f, Vector3 a, Vector3 b, Vector3 c, float radius, float size, Ink ink)
        {
            Vector3 middle = (a + b + c) / 3f;
            a = Vector3.Lerp(middle, a, size) * radius;
            b = Vector3.Lerp(middle, b, size) * radius;
            c = Vector3.Lerp(middle, c, size) * radius;
            Vector3 peak = middle * (radius * 1.22f);
            f.Plate(peak, a, b, ink, ink);
            f.Plate(peak, b, c, ink, ink);
            f.Plate(peak, c, a, ink, ink);
        }

        /// <summary>Sparks that circle a light, each on its own tilted ring at its own pace.</summary>
        private static void Sparks(F f, int count, float radius, float size)
        {
            f.Skin(F.Core);
            for (int i = 0; i < count; i++)
            {
                float tilt = -0.9f + (i * 0.47f), roll = 0.6f - (i * 0.31f), pace = (0.9f + (0.23f * ((i * 2) % 5))) * ((i & 1) == 0 ? 1f : -1f);
                f.Move(F.Orbit, tilt, roll, new Vector4(i * 2.4f, pace, 0f, 0f));
                float s = size * (1f - (0.12f * (i % 3)));
                f.Ball(P3(radius * (1f - (.09f * (i % 3))), 0f, 0f), P3(s, s, s), Glow(Ink.L), Glow(Ink.L), 5, 4);
            }

            f.Still();
        }

        /// <summary>Honey orb: a drop of light in a shell of honeycomb cells that lie apart, a band of the second colour round it, two
        /// sparks.</summary>
        private static void Orb(F f)
        {
            f.Skin(F.Core);
            f.Ball(Vector3.zero, P3(.200f, .200f, .200f), Ink.M.Lit(1.3f), Ink.M.Lit(1.1f), 10, 7);
            f.Skin(F.Facet, 1f);
            f.Move(F.Orbit, 0.25f, 0.15f, new Vector4(0f, 0.40f, 0f, 0f));
            foreach (Vector3 way in Corners())
            {
                Vector3 right = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized, up = Vector3.Cross(right, way);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f, b = (k + 1) * Mathf.PI / 3f;
                    Vector3 from = ((way * 1f) + (((right * Mathf.Cos(a)) + (up * Mathf.Sin(a))) * .46f)) * .270f;
                    Vector3 to = ((way * 1f) + (((right * Mathf.Cos(b)) + (up * Mathf.Sin(b))) * .46f)) * .270f;
                    f.Plate(way * .330f, from, to, Ink.L.Lit(0.55f), Ink.M.Lit(0.45f));
                }
            }

            f.Skin(F.Plain, 0.8f);
            f.Move(F.Orbit, 0.42f, -0.18f, new Vector4(0f, 0.7f, 0f, 0f));
            const int around = 20;
            var inner = new Vector3[around + 1];
            var outer = new Vector3[around + 1];
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around;
                var way = P3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                inner[i] = way * .400f;
                outer[i] = way * ((i & 1) == 0 ? .490f : .465f);
            }

            f.Sheet(inner, outer, Ink.D, Ink.D.By(1.2f));
            Sparks(f, 3, .50f, .024f);
        }

        /// <summary>Glow-worm: a slim grub that hangs from its thread and lets down three more, strung with drops of light.</summary>
        private static void GlowWorm(F f, float thread)
        {
            Ink skin = Ink.M.Lit(0.30f), fold = Ink.D.By(1.6f);
            f.Skin(F.Plain, 0.3f);
            f.Strand(new[] { P3(0f, thread, 0f), P3(0f, thread * .5f, 0f), P3(0f, .33f, 0f) }, new[] { .010f, .009f, .012f }, Ink.D.By(1.7f), Ink.P, 4);
            var sway = new Vector4(0f, 1.1f, .055f, 1.6f);
            var rings = new F.Ring[13];
            for (int i = 0; i < rings.Length; i++)
            {
                float t = i / 12f, r = Mathf.Sin(Mathf.PI * Mathf.Clamp01(.06f + (t * .90f))) * .072f * ((i & 1) == 0 ? .82f : 1f);
                bool lamp = i <= 4;
                Ink ink = lamp ? Ink.M.Lit(1.2f) : (i & 1) == 0 ? fold : skin;
                rings[i] = new F.Ring(P3(Mathf.Sin(t * 5.2f) * .035f, -.16f + (t * .52f), 0f), i == 0 || i == 12 ? 0f : r, i == 0 || i == 12 ? 0f : r, ink, ink, 1f - (t * .8f));
            }

            f.Move(F.Hang, sway);
            f.Skin(F.Core);
            f.Loft(rings, 8, Vector3.forward);
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 2.1f) + .4f, far = .055f + (k * .035f), length = .62f - (k * .15f);
                Vector3 root = P3(0f, -.05f + (k * .06f), 0f), low = P3(Mathf.Cos(a) * far, root.y - length, Mathf.Sin(a) * far);
                f.Move(F.Hang, new Vector4(k * 1.4f, 1.1f, .10f, 2.2f));
                f.Skin(F.Plain);
                f.Strand(new[] { root, Vector3.Lerp(root, low, .5f), low }, new[] { .006f, .005f, .005f }, Ink.P.Lit(0.15f), Ink.P.Lit(0.3f), 3, .3f);
                f.Skin(F.Core);
                for (int i = 1; i <= 4 - k; i++)
                {
                    float t = (float)i / (4 - k), s = .024f + (.012f * t);
                    f.Ball(Vector3.Lerp(root, low, t), P3(s, s * 1.25f, s), Ink.L.Lit(1.1f), Ink.M.Lit(1.3f), 6, 4, true, .3f + (.7f * t));
                }
            }

            f.Still();
        }

        /// <summary>Spore drifter: a little parasol of a cap with a bright rim, and the seed that shines under it on a thread.</summary>
        private static void SporeDrifter(F f)
        {
            f.Move(F.Draw, new Vector4(0f, 1.25f, .13f, -.03f));
            f.Skin(F.Bell);
            Ink crown = Ink.M.Lit(0.45f), rim = Ink.L.Lit(0.9f), inside = Ink.M.By(0.45f).Lit(0.35f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .400f, 0f), 0f, 0f, crown, crown, 0f),
                new F.Ring(P3(0f, .385f, 0f), .085f, .085f, crown, crown, .2f),
                new F.Ring(P3(0f, .325f, 0f), .205f, .205f, crown, crown, .5f),
                new F.Ring(P3(0f, .235f, 0f), .300f, .300f, crown, crown, .8f),
                new F.Ring(P3(0f, .165f, 0f), .345f, .345f, rim, rim, 1f),
                new F.Ring(P3(0f, .190f, 0f), .285f, .285f, inside, inside, 1f),
                new F.Ring(P3(0f, .290f, 0f), .10f, .10f, inside, inside, .4f),
            }, 14, Vector3.forward);
            f.Skin(F.Plain);
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                var root = P3(Mathf.Cos(a) * .335f, .170f, Mathf.Sin(a) * .335f);
                f.Move(F.Hang, new Vector4(i * 0.9f, 1.4f, .05f, 5f));
                f.Strand(new[] { root, P3(root.x * 1.04f, .075f, root.z * 1.04f), P3(root.x * .97f, .005f, root.z * .97f) }, new[] { .008f, .007f, .014f }, Ink.L.Lit(0.5f), Ink.L.Lit(1f), 4);
            }

            f.Move(F.Hang, new Vector4(0f, 1.4f, .07f, 2.5f));
            f.Strand(new[] { P3(0f, .330f, 0f), P3(0f, .10f, 0f), P3(0f, -.13f, 0f) }, new[] { .012f, .009f, .012f }, Ink.P.Lit(0.3f), Ink.P.Lit(0.5f), 4);
            f.Skin(F.Core);
            f.Ball(P3(0f, -.225f, 0f), P3(.088f, .118f, .088f), Ink.M.Lit(1.4f), Ink.M.Lit(1.4f), 9, 6, true);
            f.Skin(F.Plain);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * .4f; // the cup the seed sits in
                Vector3 way = P3(Mathf.Cos(a), 0f, Mathf.Sin(a)), across = P3(-way.z, 0f, way.x) * .038f;
                f.Plate((way * .030f) + P3(0f, -.105f, 0f), (way * .100f) + across + P3(0f, -.165f, 0f), (way * .105f) - across + P3(0f, -.165f, 0f), Ink.D.By(1.8f), Ink.M);
            }

            f.Still();
        }

        /// <summary>Ember mite: a round crust with fire in its cracks, a small dark head, short legs that kick as it hops.</summary>
        private static void EmberMite(F f)
        {
            f.Skin(F.Cracks, 0.25f);
            Ink fire = Ink.M.Lit(1.5f), belly = Ink.M.Lit(1.8f);
            f.Loft(new[]
            {
                new F.Ring(P3(0f, .02f, -.34f), 0f, 0f, fire, belly),
                new F.Ring(P3(0f, .02f, -.30f), .125f, .110f, fire, belly),
                new F.Ring(P3(0f, .03f, -.18f), .235f, .195f, fire, belly),
                new F.Ring(P3(0f, .035f, -.02f), .260f, .220f, fire, belly),
                new F.Ring(P3(0f, .025f, .12f), .205f, .170f, fire, belly),
                new F.Ring(P3(0f, .010f, .20f), .115f, .095f, fire, belly),
                new F.Ring(P3(0f, .010f, .22f), 0f, 0f, fire, belly),
            }, 11, Vector3.up, 0.7f);
            f.Skin(F.Plain, 0.4f);
            f.Ball(P3(0f, -.005f, .245f), P3(.095f, .078f, .085f), Ink.D.By(0.8f), Ink.D.By(0.6f), 7, 4);
            f.Skin(F.Core);
            f.Ball(P3(.056f, .022f, .300f), P3(.027f, .027f, .027f), Glow(Ink.L), Glow(Ink.L), 5, 4);
            f.Ball(P3(-.056f, .022f, .300f), P3(.027f, .027f, .027f), Glow(Ink.L), Glow(Ink.L), 5, 4);
            f.Skin(F.Plain, 0.3f);
            f.Feelers(P3(.030f, .055f, .30f), P3(.070f, .130f, .37f), P3(.115f, .125f, .44f), .013f, Ink.D);
            for (int i = 0; i < 3; i++)
            {
                float z = .12f - (i * .145f), fan = z * .7f;
                for (int side = -1; side <= 1; side += 2)
                {
                    f.Move(F.Kick, -.03f, z, new Vector4(-.03f, z, 0f, i == 0 ? 0.5f : -0.85f));
                    f.Strand(new[] { P3(side * .17f, -.03f, z), P3(side * .290f, .055f, z + fan), P3(side * .345f, Floor, z + (fan * 1.5f)) }, new[] { .030f, .024f, 0f }, Ink.D.By(0.9f), Ink.D, 4);
                }
            }

            f.Still();
        }

        /// <summary>Glow plankton: a star of glass needles, a rolled shell, or a small ring with lashes.</summary>
        private static void Plankton(F f, int design)
        {
            Ink glass = Ink.M.Lit(0.60f), heart = Ink.L.Lit(1.2f);
            f.Move(F.Orbit, 0.5f, 0.3f, new Vector4(0f, 0.45f, 0f, 0f));
            if (design == 1)
            {
                var rings = new F.Ring[18];
                for (int i = 0; i < rings.Length; i++)
                {
                    float t = i / 17f, a = t * 10.2f, far = .02f + (.27f * t * t), tube = .020f + (.105f * t);
                    Ink ink = (i & 1) == 0 ? Ink.M.Lit(0.35f + (0.75f * t)) : Ink.L.Lit(0.5f + (0.7f * t));
                    rings[i] = new F.Ring(P3(Mathf.Cos(a) * far, Mathf.Sin(a) * far, .10f * (1f - t)), tube, tube, ink, ink);
                }

                f.Skin(F.Core);
                f.Loft(rings, 7, Vector3.forward);
                f.Still();
                return;
            }

            f.Skin(F.Core);
            f.Ball(Vector3.zero, P3(.125f, .125f, .125f), heart, heart, 8, 6);
            if (design == 2)
            {
                PlanktonRing(f, glass, heart);
                return;
            }

            f.Skin(F.Facet, 0.6f);
            foreach (Vector3 way in Corners())
            {
                f.Loft(new[] { new F.Ring(way * .10f, .046f, .046f, heart, heart), new F.Ring(way * .24f, .026f, .026f, glass, glass), new F.Ring(way * .50f, 0f, 0f, glass, glass) }, 4, Mathf.Abs(way.y) > .8f ? Vector3.forward : Vector3.up);
                f.Skin(F.Core);
                f.Ball(way * .37f, P3(.020f, .020f, .020f), heart, heart, 4, 3);
                f.Skin(F.Facet, 0.6f);
            }

            f.Still();
        }

        private static void PlanktonRing(F f, Ink glass, Ink heart)
        {
            f.Skin(F.Facet, 0.6f);
            const int cells = 9;
            for (int i = 0; i < cells; i++)
            {
                float a = i * Mathf.PI * 2f / cells;
                Vector3 way = P3(Mathf.Cos(a), 0f, Mathf.Sin(a)), across = P3(-way.z, 0f, way.x);
                f.Loft(new[] { new F.Ring((way * .27f) - (across * .075f), .030f, .045f, glass, glass), new F.Ring((way * .29f), .046f, .062f, heart, heart), new F.Ring((way * .27f) + (across * .075f), .030f, .045f, glass, glass) }, 6, Vector3.up);
                f.Strand(new[] { way * .32f, (way * .43f) + (across * .03f), (way * .53f) + (across * .09f) }, new[] { .013f, .009f, 0f }, glass, glass);
                f.Strand(new[] { way * .11f, way * .25f }, new[] { .012f, .010f }, heart, glass);
            }

            f.Still();
        }
    }
}
