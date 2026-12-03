// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Unity side of the poster pixels (#4143): a decoded picture becomes a point-filtered texture (the picker's preview
    /// and the poster on the wall look the same — square pixels, no blur), and a gallery photo hands its raw pixels to
    /// <see cref="PosterEncoder"/>.
    /// </summary>
    public static class PosterTextures
    {
        /// <summary>A point-filtered, clamped RGBA32 texture from bottom-up rows (<c>PosterDecoder.ToRgba32</c>).
        /// With <paramref name="mipmaps"/> the chain is built and the pixels leave CPU memory (a wall poster seen from afar
        /// should not shimmer, and nobody reads it back).</summary>
        public static Texture2D Create(byte[] rgba, int width, int height, bool mipmaps)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps)
            {
                name = "Poster",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            tex.SetPixelData(rgba, 0);
            tex.Apply(mipmaps, true);
            return tex;
        }

        /// <summary>The photo's pixels as the encoder takes them: the raw bytes of an RGB24 or RGBA32 texture (bottom row
        /// first, as Unity stores them), else a copy through <c>GetPixels32</c>. False for a texture that cannot be read.</summary>
        public static bool TryReadPhoto(Texture2D photo, out byte[] pixels, out int bytesPerPixel)
        {
            pixels = null;
            bytesPerPixel = 0;
            if (photo == null || !photo.isReadable || photo.width <= 0 || photo.height <= 0)
            {
                return false;
            }

            int count = photo.width * photo.height;
            if (photo.format == TextureFormat.RGB24 || photo.format == TextureFormat.RGBA32)
            {
                bytesPerPixel = photo.format == TextureFormat.RGB24 ? 3 : 4;
                pixels = photo.GetRawTextureData(); // mip level 0 comes first; a mip chain only adds bytes after it
                if (pixels.Length >= count * bytesPerPixel)
                {
                    return true;
                }
            }

            Color32[] colours = photo.GetPixels32();
            pixels = new byte[colours.Length * 4];
            for (int i = 0, p = 0; i < colours.Length; i++, p += 4)
            {
                pixels[p] = colours[i].r;
                pixels[p + 1] = colours[i].g;
                pixels[p + 2] = colours[i].b;
                pixels[p + 3] = 255;
            }

            bytesPerPixel = 4;
            return true;
        }
    }
}
