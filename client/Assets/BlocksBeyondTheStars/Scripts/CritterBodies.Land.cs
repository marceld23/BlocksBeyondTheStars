// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>#4148: the bodies of the new kinds of the land and the air — the drifting seed, the scorpion, the lizard,
    /// the frog and the walking mushroom. Boxes and plates in the kind's tones, as every body (<see cref="CritterBodies"/>).</summary>
    public static partial class CritterBodies
    {
        /// <summary>Fluff seed: a small seed under a stalk and a parachute of eight fine spokes that sways as it drifts.</summary>
        private static void Fluff(Color pale, Color light, Color dark, float phase)
        {
            var beat = new Vector4(phase, 2.2f, 0.05f, 0f);
            var sway = new Vector4(0f, 0.6f, 0f, 0f);
            Box(new Vector3(0f, -0.32f, 0f), new Vector3(0.07f, 0.16f, 0.07f), dark);
            Box(new Vector3(0f, -0.06f, 0f), new Vector3(0.025f, 0.38f, 0.025f), light, sway, beat);
            var hub = new Vector3(0f, 0.13f, 0f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var side = new Vector3(-dir.z, 0f, dir.x);
                Vector3 tip = hub + (dir * 0.42f) + (Vector3.up * 0.1f); // the spokes rise a little: an umbrella
                Plate(hub + (side * 0.015f), tip + (side * 0.035f), tip - (side * 0.035f), hub - (side * 0.015f), light, pale, sway, beat);
            }
        }

        /// <summary>Sand scorpion: a flat body, two pincers ahead, a tail that arches over its back, four legs a side.</summary>
        private static void Scorpion(Color main, Color light, Color dark)
        {
            Box(new Vector3(0f, 0f, 0.02f), new Vector3(0.3f, 0.14f, 0.46f), main);
            Box(new Vector3(0f, 0f, 0.3f), new Vector3(0.24f, 0.12f, 0.12f), dark);
            Box(new Vector3(0f, 0.05f, -0.28f), new Vector3(0.11f, 0.11f, 0.16f), main);  // the tail's root …
            Box(new Vector3(0f, 0.17f, -0.4f), new Vector3(0.09f, 0.2f, 0.09f), main);    // … rising …
            Box(new Vector3(0f, 0.31f, -0.33f), new Vector3(0.08f, 0.08f, 0.2f), light);  // … arching forward
            Box(new Vector3(0f, 0.3f, -0.2f), new Vector3(0.05f, 0.1f, 0.06f), dark);     // the sting
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.18f, 0f, 0.42f), new Vector3(0.06f, 0.06f, 0.2f), main);    // an arm
                Box(new Vector3(side * 0.2f, 0.01f, 0.58f), new Vector3(0.12f, 0.08f, 0.16f), dark); // its pincer
            }

            Legs(dark, 0.15f, 0.2f, -0.06f, new[] { -0.12f, 0f, 0.12f, 0.22f });
        }

        /// <summary>Gecko: a slim body, a broad head, four splayed legs and a tail that wags as it darts.</summary>
        private static void Lizard(Color main, Color light, Color dark, float phase)
        {
            var beat = new Vector4(phase, 6f, 0.08f, 0f);
            Box(new Vector3(0f, 0f, 0.04f), new Vector3(0.2f, 0.12f, 0.46f), main);
            Box(new Vector3(0f, 0.01f, 0.37f), new Vector3(0.18f, 0.11f, 0.2f), light);
            Box(new Vector3(0f, 0f, -0.3f), new Vector3(0.11f, 0.09f, 0.24f), main, new Vector4(0f, 0.5f, 0f, 0f), beat);
            Box(new Vector3(0f, 0f, -0.53f), new Vector3(0.06f, 0.06f, 0.24f), dark, new Vector4(0f, 1f, 0f, 0f), beat);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.08f, 0.07f, 0.42f), new Vector3(0.04f, 0.04f, 0.05f), dark);   // an eye
                Box(new Vector3(side * 0.17f, -0.06f, 0.2f), new Vector3(0.16f, 0.04f, 0.05f), dark);   // a fore leg
                Box(new Vector3(side * 0.17f, -0.06f, -0.12f), new Vector3(0.16f, 0.04f, 0.05f), dark); // a hind leg
            }
        }

        /// <summary>Frog: a squat body with a pale belly, eyes on top of the head and large folded hind legs.</summary>
        private static void Frog(Color main, Color light, Color dark)
        {
            Box(new Vector3(0f, 0.03f, -0.04f), new Vector3(0.34f, 0.2f, 0.4f), main);
            Box(new Vector3(0f, 0.07f, 0.22f), new Vector3(0.3f, 0.15f, 0.2f), main);
            Box(new Vector3(0f, -0.07f, 0.04f), new Vector3(0.26f, 0.05f, 0.4f), light);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.1f, 0.17f, 0.24f), new Vector3(0.08f, 0.08f, 0.08f), light);  // an eye bulge
                Box(new Vector3(side * 0.1f, 0.18f, 0.285f), new Vector3(0.04f, 0.04f, 0.02f), dark);  // its pupil
                Box(new Vector3(side * 0.21f, 0f, -0.18f), new Vector3(0.1f, 0.12f, 0.26f), main);     // the thigh, folded
                Box(new Vector3(side * 0.25f, -0.1f, -0.08f), new Vector3(0.1f, 0.04f, 0.3f), dark);   // the long foot
                Box(new Vector3(side * 0.16f, -0.07f, 0.2f), new Vector3(0.06f, 0.1f, 0.06f), dark);   // a fore leg
            }
        }

        /// <summary>Sporeling: a little mushroom on two feet — a pale stem with eyes, a broad cap with light spots.</summary>
        private static void CapWalker(Color main, Color light, Color dark)
        {
            Box(new Vector3(0f, 0.06f, 0f), new Vector3(0.18f, 0.28f, 0.18f), light);
            Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.52f, 0.12f, 0.52f), main);
            Box(new Vector3(0f, 0.35f, 0f), new Vector3(0.36f, 0.1f, 0.36f), main);
            Box(new Vector3(0.1f, 0.41f, 0.06f), new Vector3(0.09f, 0.02f, 0.09f), light);
            Box(new Vector3(-0.08f, 0.41f, -0.08f), new Vector3(0.07f, 0.02f, 0.07f), light);
            Box(new Vector3(0.18f, 0.32f, -0.16f), new Vector3(0.07f, 0.02f, 0.07f), light);
            Box(new Vector3(-0.19f, 0.32f, 0.14f), new Vector3(0.06f, 0.02f, 0.06f), light);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(new Vector3(side * 0.045f, 0.1f, 0.095f), new Vector3(0.03f, 0.04f, 0.02f), dark); // an eye
                Box(new Vector3(side * 0.07f, -0.11f, 0.03f), new Vector3(0.08f, 0.06f, 0.14f), dark); // a foot
            }
        }
    }
}
