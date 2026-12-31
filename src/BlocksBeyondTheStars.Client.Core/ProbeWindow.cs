// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The window of a PerfProbe run (<c>-perfSize 1920x1080</c>, #4888). The game takes its size from the settings file and ignores
    /// Unity's own <c>-screen-width</c>, so without this two machines never measured the same number of pixels.
    /// </summary>
    public static class ProbeWindow
    {
        public const string Flag = "-perfSize";

        /// <summary>The smallest window the settings allow, and the largest that is a size and not a typing error.</summary>
        public const int MinWidth = 640, MinHeight = 480, MaxWidth = 7680, MaxHeight = 4320;

        /// <summary>The size on a command line; null without the flag, or when what follows it is no size.</summary>
        /// <param name="args">The command line.</param>
        /// <param name="given">Whether the flag is there at all, so that a mistyped size can be told.</param>
        public static (int Width, int Height)? SizeFrom(IReadOnlyList<string> args, out bool given)
        {
            given = false;
            for (int i = 0; i < args.Count; i++)
            {
                if (string.Equals(args[i], Flag, StringComparison.OrdinalIgnoreCase))
                {
                    given = true;
                    return i + 1 < args.Count ? Parse(args[i + 1]) : null;
                }
            }

            return null;
        }

        private static (int Width, int Height)? Parse(string text)
        {
            string[] sides = text.Trim().ToLowerInvariant().Split('x');
            if (sides.Length != 2
                || !int.TryParse(sides[0], NumberStyles.None, CultureInfo.InvariantCulture, out int width)
                || !int.TryParse(sides[1], NumberStyles.None, CultureInfo.InvariantCulture, out int height)
                || width < MinWidth || width > MaxWidth || height < MinHeight || height > MaxHeight)
            {
                return null;
            }

            return (width, height);
        }
    }
}
