// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// A poster picture in the wire format (#4140, <c>PosterFormat</c>): its size in block faces, the 32-colour palette as
    /// 192 hex digits and one base32 symbol per pixel, row 0 at the top. What <see cref="PosterEncoder"/> makes from a photo
    /// and what <c>PlacePosterIntent</c> carries — kept as the strings themselves so the preview, the intent and the wall
    /// texture all come from the very same text the server will validate.
    /// </summary>
    public sealed class PosterPicture
    {
        public PosterPicture(int w, int h, string palette, string pixels)
        {
            W = w;
            H = h;
            Palette = palette ?? string.Empty;
            Pixels = pixels ?? string.Empty;
        }

        /// <summary>Width in block faces.</summary>
        public int W { get; }

        /// <summary>Height in block faces.</summary>
        public int H { get; }

        /// <summary>32 colours, six lower-case hex digits each.</summary>
        public string Palette { get; }

        /// <summary>One symbol per pixel (<c>0-9a-v</c>), row 0 at the top, <c>W·64 × H·64</c> symbols.</summary>
        public string Pixels { get; }
    }
}
