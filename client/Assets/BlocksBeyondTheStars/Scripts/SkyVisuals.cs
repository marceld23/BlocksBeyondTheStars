// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Game-independent procedural textures for the sun disc + god-ray fan, shared by the in-world <see cref="Sky"/>
    /// (which drives them from the live <c>WorldEnvironment</c>) and the <see cref="MenuBackground"/> attract scene
    /// (which shows the same sun/god-rays without a running game). Pure generators — no scene/Game state — so the
    /// "build the look" half is reusable while each owner keeps its own placement/fade logic.
    /// </summary>
    public static class SkyVisuals
    {
        /// <summary>A soft glowing sun disc: a tight bright core fading into a wide halo (tinted by the sun
        /// colour through the material's <c>_Color</c> at runtime).</summary>
        public static Texture2D GlowTexture()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            var px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Clamp01(Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c);
                    float core = Mathf.Clamp01(1f - d * 4f);              // tight bright disc
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.5f); // soft surrounding glow
                    float a = Mathf.Clamp01(core * 0.8f + halo * 0.6f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>A radial god-ray texture: broad, soft beams fanning out from the centre, each fading to nothing along a
        /// length of its own — the "shafts" that get occluded by foreground terrain via the depth-tested SunRays billboard. No
        /// beam has an edge or an end one could point at, and together they never fill up to a plain disc.</summary>
        public static Texture2D RayTexture()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            float c = (n - 1) * 0.5f;
            var rng = new System.Random(20260618);
            // Beams of random widths and lengths, spread unevenly all around, so the fan looks natural, not a clean star.
            const int spokes = 17;
            var ang = new float[spokes];
            var wid = new float[spokes];
            var amp = new float[spokes];
            var reach = new float[spokes];
            for (int s = 0; s < spokes; s++)
            {
                ang[s] = (s + (0.9f * (float)rng.NextDouble())) * (360f / spokes);
                wid[s] = 5f + ((float)rng.NextDouble() * 9f); // degrees to either side: broad, soft beams, never thin lines
                amp[s] = 0.2f + ((float)rng.NextDouble() * 0.6f);
                reach[s] = 0.55f + ((float)rng.NextDouble() * 0.45f); // where the beam has faded out (1 = the rim)
            }

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float ray = 0f;
                for (int s = 0; s < spokes; s++)
                {
                    float da = Mathf.Abs(Mathf.DeltaAngle(a, ang[s]));
                    float left = Mathf.Clamp01(1f - (r / reach[s]));
                    ray += amp[s] * left * left * (3f - (2f * left)) * Mathf.Exp(-da * da / (2f * wid[s] * wid[s]));
                }

                // Where beams cross the light levels off instead of clipping, and around the sun they melt into one soft glow.
                float beams = ray / (ray + 0.7f), hub = Mathf.Clamp01(1f - (r * 1.6f));
                float v = Mathf.Lerp(0.55f * hub, beams, Mathf.SmoothStep(0f, 1f, r / 0.4f)) + (hub * hub * 0.2f);
                px[y * n + x] = new Color(1f, 1f, 1f, 1f) * v; // white; tinted by _Color (sun colour) at runtime
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
