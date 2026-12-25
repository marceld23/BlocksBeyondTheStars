// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The clouds' silhouettes (<c>Clouds.Heap.cs</c>) as the water mirrors them (<c>WaterSurface.hlsl</c>, LOOK.md §11): all of
    /// them small in one texture array, so the water's shader can lay any cloud of the deck into its mirrored sky. Red and green
    /// hold the normal as in the large picture, alpha the plain cover: a distance to the outline cannot be averaged, and the
    /// water smears the image far beyond the size of a texel. Half a megabyte, built once, on desktop only.
    /// </summary>
    internal static class CloudShapes
    {
        private const int Wide = 128;
        private const int Tall = 64;

        private static readonly int ShapesId = Shader.PropertyToID("_Sc_CloudShapes");

        private static Texture2DArray _shapes;

        /// <summary>Builds the array from the painted silhouettes, the first <paramref name="heaps"/> of them billow heaps
        /// <paramref name="tall"/> pixels high, the rest wisps half as high. They are the same in every world, so a second deck
        /// only hands the first one's array to the shaders again.</summary>
        public static void Build(Color32[][] silhouettes, int heaps, int tall)
        {
            if (!HighDetails.DesktopClass)
            {
                return;
            }

            if (_shapes == null)
            {
                var small = new Color32[silhouettes.Length][];
                System.Threading.Tasks.Parallel.For(0, small.Length, i => small[i] = Small(silhouettes[i], i < heaps ? tall : tall / 2, i < heaps));
                _shapes = new Texture2DArray(Wide, Tall, small.Length, TextureFormat.RGBA32, true, true)
                {
                    name = "CloudShapes",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 8, // the water draws the image out up and down
                };
                for (int i = 0; i < small.Length; i++)
                {
                    _shapes.SetPixels32(small[i], i);
                }

                _shapes.Apply(true, true);
            }

            Shader.SetGlobalTexture(ShapesId, _shapes);
        }

        /// <summary>One silhouette at the array's size: the mean cover of each patch and the mean normal of what it covers.</summary>
        private static Color32[] Small(Color32[] from, int tall, bool heap)
        {
            int wide = from.Length / tall;
            var to = new Color32[Wide * Tall];
            for (int at = 0; at < to.Length; at++)
            {
                int x = at % Wide, y = at / Wide, count = 0;
                float r = 0f, g = 0f, cover = 0f;
                for (int sy = y * tall / Tall; sy < (y + 1) * tall / Tall; sy++)
                {
                    for (int sx = x * wide / Wide; sx < (x + 1) * wide / Wide; sx++)
                    {
                        Color32 c = from[(sy * wide) + sx];
                        // A heap's alpha is the distance to its outline, half = on it; a wisp's is its opacity, and it has no normal.
                        float a = heap ? Mathf.Clamp01(((c.a / 255f) - 0.42f) / 0.16f) : c.a / 255f;
                        r += a * (heap ? c.r : 128f);
                        g += a * (heap ? c.g : 160f);
                        cover += a;
                        count++;
                    }
                }

                float weight = Mathf.Max(cover, 1e-4f);
                to[at] = cover > 0f
                    ? new Color32((byte)(r / weight), (byte)(g / weight), 0, (byte)((255f * cover / count) + 0.5f))
                    : new Color32(128, 128, 0, 0);
            }

            return to;
        }
    }
}
