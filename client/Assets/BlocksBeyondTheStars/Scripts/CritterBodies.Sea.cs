// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4149: the bodies of the new kinds of the water — jellyfish, seahorse, shrimp, eel, puffer, ray, crab and
    /// starfish, and two more fish (the tall reef fish, the lantern fish with its glowing lure). Boxes and plates in the
    /// kind's tones, as every body (<see cref="CritterBodies"/>).</summary>
    public static partial class CritterBodies
    {
        /// <summary>The three fish: the small fish and the tadpole (#3933), the reef fish and the lantern fish.</summary>
        private static void FishOf(string key, Tones t, float phase)
        {
            switch (key)
            {
                case "reeffish": ReefFish(t.Main, t.Light, t.Dark, phase); break;
                case "lanternfish": LanternFish(t.Main, t.Dim, t.Dark, phase); break;
                default: Fish(t.Main, t.Light, t.Dark, phase, key == "tadpole"); break;
            }
        }

        /// <summary>Reef fish: a tall, flat disc of a body with two bands, a high back fin and a tail that wags.</summary>
        private static void ReefFish(Color main, Color light, Color dark, float phase)
        {
            var beat = new Vector4(phase, 10f, 0.1f, 0f);
            Box(new Vector3(0f, 0f, 0.1f), new Vector3(0.14f, 0.44f, 0.4f), main);
            Box(new Vector3(0f, 0f, 0.16f), new Vector3(0.15f, 0.46f, 0.07f), dark);
            Box(new Vector3(0f, 0f, -0.02f), new Vector3(0.15f, 0.46f, 0.06f), light);
            Box(new Vector3(0f, 0f, 0.34f), new Vector3(0.12f, 0.24f, 0.1f), main);
            Box(new Vector3(0f, 0f, -0.18f), new Vector3(0.1f, 0.2f, 0.16f), light, new Vector4(0f, 0.45f, 0f, 0f), beat);
            Plate(new Vector3(0f, -0.2f, -0.5f), new Vector3(0f, 0.2f, -0.5f), new Vector3(0f, 0.07f, -0.26f), new Vector3(0f, -0.07f, -0.26f),
                dark, light, new Vector4(0f, 1f, 0f, 0f), beat);
            Plate(new Vector3(0f, 0.22f, 0.04f), new Vector3(0f, 0.36f, -0.08f), new Vector3(0f, 0.34f, 0.12f), new Vector3(0f, 0.22f, 0.24f),
                dark, dark, Vector4.zero, beat);
        }

        /// <summary>Lantern fish: a dark body with a heavy jaw — only the lure on its rod and its eyes give light
        /// (<paramref name="glow"/> carries the kind's glow, the other tones none).</summary>
        private static void LanternFish(Color glow, Color dim, Color dark, float phase)
        {
            var beat = new Vector4(phase, 8f, 0.12f, 0f);
            Box(new Vector3(0f, 0f, 0.12f), new Vector3(0.2f, 0.3f, 0.4f), dim);
            Box(new Vector3(0f, -0.05f, 0.36f), new Vector3(0.18f, 0.2f, 0.12f), dark);
            Box(new Vector3(0f, 0f, -0.16f), new Vector3(0.13f, 0.2f, 0.26f), dark, new Vector4(0f, 0.45f, 0f, 0f), beat);
            Plate(new Vector3(0f, -0.18f, -0.52f), new Vector3(0f, 0.18f, -0.52f), new Vector3(0f, 0.06f, -0.28f), new Vector3(0f, -0.06f, -0.28f),
                dark, dim, new Vector4(0f, 1f, 0f, 0f), beat);
            Box(new Vector3(0f, 0.22f, 0.3f), new Vector3(0.025f, 0.16f, 0.025f), dark); // the rod …
            Box(new Vector3(0f, 0.31f, 0.4f), new Vector3(0.025f, 0.025f, 0.2f), dark);  // … bent forward
            Box(new Vector3(0f, 0.29f, 0.52f), new Vector3(0.09f, 0.09f, 0.09f), glow);  // the lantern
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.1f, 0.06f, 0.26f), new Vector3(0.02f, 0.05f, 0.05f), glow);
            }
        }

        /// <summary>Jellyfish: a bell with a crown and a rim, and five threads that sway under it.</summary>
        private static void Jelly(Color main, Color light, Color threads, float phase)
        {
            Box(new Vector3(0f, 0.17f, 0f), new Vector3(0.5f, 0.2f, 0.5f), main);
            Box(new Vector3(0f, 0.31f, 0f), new Vector3(0.34f, 0.1f, 0.34f), light);
            Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.56f, 0.05f, 0.56f), light);
            var sway = new Vector4(0f, 1f, 0f, 0f);
            for (int i = 0; i < 5; i++)
            {
                bool middle = i == 4;
                float x = middle ? 0f : ((i & 1) == 0 ? -0.15f : 0.15f), z = middle ? 0f : ((i & 2) == 0 ? -0.15f : 0.15f);
                float length = middle ? 0.5f : 0.38f;
                Box(new Vector3(x, 0.02f - (length * 0.5f), z), new Vector3(0.04f, length, 0.04f), threads, sway, new Vector4(phase + i, 2.4f, 0.06f, 0f));
            }
        }

        /// <summary>Seahorse: upright — a trunk with a pale belly, a bent neck, a long snout, a curled tail and a back fin
        /// that whirrs.</summary>
        private static void Seahorse(Color main, Color light, Color dark, float phase)
        {
            Box(new Vector3(0f, 0f, 0f), new Vector3(0.14f, 0.34f, 0.16f), main);
            Box(new Vector3(0f, 0f, 0.085f), new Vector3(0.1f, 0.24f, 0.03f), light);
            Box(new Vector3(0f, 0.21f, 0.04f), new Vector3(0.12f, 0.14f, 0.12f), main);
            Box(new Vector3(0f, 0.31f, 0.1f), new Vector3(0.12f, 0.12f, 0.18f), main);
            Box(new Vector3(0f, 0.29f, 0.26f), new Vector3(0.06f, 0.06f, 0.16f), light);
            Box(new Vector3(0f, 0.39f, 0.05f), new Vector3(0.04f, 0.06f, 0.1f), dark);
            Box(new Vector3(0f, -0.24f, -0.02f), new Vector3(0.1f, 0.16f, 0.1f), main);
            Box(new Vector3(0f, -0.35f, 0.03f), new Vector3(0.08f, 0.08f, 0.16f), dark);
            Box(new Vector3(0f, -0.29f, 0.12f), new Vector3(0.06f, 0.1f, 0.06f), dark);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.065f, 0.33f, 0.14f), new Vector3(0.02f, 0.04f, 0.04f), dark);
            }

            Plate(new Vector3(0f, 0.1f, -0.08f), new Vector3(0f, 0.12f, -0.2f), new Vector3(0f, -0.04f, -0.2f), new Vector3(0f, -0.06f, -0.08f),
                light, light, new Vector4(0f, 1f, 0f, 0f), new Vector4(phase, 16f, 0.03f, 0f));
        }

        /// <summary>Shrimp and krill: a head shield, two body rings that bend down, a tail fan that flicks, long feelers
        /// and a comb of legs.</summary>
        private static void Shrimp(Color main, Color light, Color dark, float phase)
        {
            var beat = new Vector4(phase, 10f, 0.05f, 0f);
            Box(new Vector3(0f, 0.03f, 0.18f), new Vector3(0.15f, 0.15f, 0.28f), main);
            Box(new Vector3(0f, 0.01f, -0.04f), new Vector3(0.13f, 0.13f, 0.18f), light);
            Box(new Vector3(0f, -0.03f, -0.2f), new Vector3(0.11f, 0.11f, 0.16f), main, new Vector4(0f, 0.5f, 0f, 0f), beat);
            Plate(new Vector3(-0.02f, -0.06f, -0.28f), new Vector3(-0.12f, -0.07f, -0.44f), new Vector3(0.12f, -0.07f, -0.44f), new Vector3(0.02f, -0.06f, -0.28f),
                light, light, new Vector4(0f, 1f, 0f, 0f), beat);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.04f, 0.08f, 0.44f), new Vector3(0.02f, 0.02f, 0.26f), dark);
                Box(new Vector3(side * 0.07f, -0.09f, 0.08f), new Vector3(0.03f, 0.1f, 0.26f), dark);
            }
        }

        /// <summary>Eel: a dark head and a long body of eight tapering rings; a wave runs down it, stronger toward the tail.</summary>
        private static void Eel(Color main, Color light, Color dark, float phase)
        {
            var beat = new Vector4(phase, 6f, 0.1f, 0f);
            Box(new Vector3(0f, 0f, 0.44f), new Vector3(0.13f, 0.11f, 0.16f), dark);
            for (int i = 0; i < 8; i++)
            {
                float thick = 0.12f - (i * 0.009f);
                float weight = Mathf.Min(1f, 0.25f + (i * 0.12f));
                Box(new Vector3(0f, 0f, 0.3f - (i * 0.115f)), new Vector3(thick, thick * 1.1f, 0.12f), (i % 3) == 2 ? light : main,
                    new Vector4(0f, weight, 0f, 0f), beat);
            }

            Plate(new Vector3(0f, -0.05f, -0.56f), new Vector3(0f, -0.02f, -0.7f), new Vector3(0f, 0.02f, -0.7f), new Vector3(0f, 0.05f, -0.56f),
                dark, dark, new Vector4(0f, 1f, 0f, 0f), beat);
        }

        /// <summary>Puffer: a ball of crossed boxes with a pale belly, short spines, small side fins that whirr and a
        /// little tail.</summary>
        private static void Puffer(Color main, Color light, Color dark, float phase)
        {
            var beat = new Vector4(phase, 7f, 0.07f, 0f);
            Box(Vector3.zero, new Vector3(0.5f, 0.36f, 0.36f), main);
            Box(Vector3.zero, new Vector3(0.36f, 0.36f, 0.5f), main);
            Box(Vector3.zero, new Vector3(0.36f, 0.5f, 0.36f), main);
            Box(new Vector3(0f, -0.15f, 0f), new Vector3(0.4f, 0.14f, 0.4f), light);
            Box(new Vector3(0f, -0.02f, 0.27f), new Vector3(0.1f, 0.08f, 0.05f), dark);
            Box(new Vector3(0f, 0.28f, 0f), new Vector3(0.05f, 0.07f, 0.05f), dark);
            Box(new Vector3(0f, 0.2f, -0.2f), new Vector3(0.05f, 0.07f, 0.05f), dark);
            Box(new Vector3(0f, 0.2f, 0.18f), new Vector3(0.05f, 0.07f, 0.05f), dark);
            Box(new Vector3(0f, 0f, -0.31f), new Vector3(0.08f, 0.1f, 0.14f), main, new Vector4(0f, 0.6f, 0f, 0f), beat);
            Plate(new Vector3(0f, -0.12f, -0.52f), new Vector3(0f, 0.12f, -0.52f), new Vector3(0f, 0.05f, -0.36f), new Vector3(0f, -0.05f, -0.36f),
                dark, light, new Vector4(0f, 1f, 0f, 0f), beat);
            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                Box(new Vector3(s * 0.19f, 0.09f, 0.17f), new Vector3(0.05f, 0.08f, 0.08f), dark);
                Plate(new Vector3(s * 0.24f, 0f, 0.08f), new Vector3(s * 0.4f, 0f, 0.04f), new Vector3(s * 0.4f, 0f, -0.08f), new Vector3(s * 0.24f, 0f, -0.06f),
                    light, light, new Vector4(s, 0f, s * 0.24f, 0f), new Vector4(phase, 30f, 0.5f, -0.3f));
            }
        }

        /// <summary>Ray: a flat body with a pale underside, two broad wings that beat slowly and a thin tail.</summary>
        private static void RayFish(Color main, Color light, Color dark, float phase)
        {
            Box(new Vector3(0f, 0f, 0.04f), new Vector3(0.26f, 0.07f, 0.5f), main);
            Box(new Vector3(0f, 0f, 0.33f), new Vector3(0.18f, 0.06f, 0.12f), main);
            Box(new Vector3(0f, -0.03f, 0.04f), new Vector3(0.2f, 0.02f, 0.44f), light);
            Box(new Vector3(0f, 0f, -0.44f), new Vector3(0.03f, 0.03f, 0.46f), dark, new Vector4(0f, 0.6f, 0f, 0f), new Vector4(phase, 3.2f, 0.05f, 0f));
            var beat = new Vector4(phase, 3.2f, 0.35f, -0.35f);
            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                Box(new Vector3(s * 0.07f, 0.045f, 0.3f), new Vector3(0.04f, 0.03f, 0.04f), dark);
                Plate(new Vector3(s * 0.13f, 0f, 0.3f), new Vector3(s * 0.52f, 0f, 0.02f), new Vector3(s * 0.52f, 0f, -0.06f), new Vector3(s * 0.13f, 0f, -0.2f),
                    main, light, new Vector4(s, 0f, s * 0.13f, 0f), beat);
            }
        }

        /// <summary>Crab: built SIDEWAYS — its front (eyes, claws) is the body's +X while it walks along +Z, so a crab
        /// walks sideways as crabs do. A broad shell, two eye stalks, two claws and three legs at either end.</summary>
        private static void Crab(Color main, Color light, Color dark)
        {
            Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.16f, 0.5f), main);
            Box(new Vector3(-0.01f, 0.11f, 0f), new Vector3(0.24f, 0.05f, 0.36f), light);
            for (int end = -1; end <= 1; end += 2)
            {
                Box(new Vector3(0.16f, 0.14f, end * 0.09f), new Vector3(0.04f, 0.1f, 0.04f), dark);  // an eye stalk
                Box(new Vector3(0.2f, 0f, end * 0.3f), new Vector3(0.16f, 0.08f, 0.1f), main);       // a claw's arm
                Box(new Vector3(0.34f, 0.02f, end * 0.32f), new Vector3(0.16f, 0.12f, 0.14f), dark); // the claw
                for (int k = -1; k <= 1; k++)
                {
                    Box(new Vector3((k * 0.1f) - 0.02f, -0.06f, end * 0.35f), new Vector3(0.04f, 0.04f, 0.2f), dark);
                }
            }
        }

        /// <summary>Starfish: a flat hub and five arms that slope down to their tips, lying on the bed.</summary>
        private static void Star(Color main, Color light)
        {
            const float lies = -0.1f; // a walker's legs end 0.14 under its middle: the star lies that low
            Box(new Vector3(0f, lies, 0f), new Vector3(0.2f, 0.08f, 0.2f), main);
            Box(new Vector3(0f, lies + 0.045f, 0f), new Vector3(0.09f, 0.02f, 0.09f), light);
            for (int i = 0; i < 5; i++)
            {
                float angle = (Mathf.PI * 0.5f) + (i * Mathf.PI * 0.4f);
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-dir.z, 0f, dir.x);
                Vector3 root = new Vector3(0f, lies + 0.035f, 0f) + (dir * 0.07f);
                Vector3 tip = new Vector3(0f, lies - 0.03f, 0f) + (dir * 0.5f);
                Plate(root + (side * 0.08f), tip + (side * 0.02f), tip - (side * 0.02f), root - (side * 0.08f), main, light, Vector4.zero, Vector4.zero);
            }
        }
    }
}
