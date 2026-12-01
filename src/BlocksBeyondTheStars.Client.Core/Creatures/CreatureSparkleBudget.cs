// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How many golden star sparks twinkle around a sparkling animal (#4124, the Glitzerpferd) per graphics tier: a desktop
    /// client on High <see cref="High"/>, Medium 9, Low 6, Potato <see cref="Potato"/>; the browser (and a phone or tablet)
    /// like Potato on every preset, and so does the Reduced effects setting. The sparks never add a light of their own on any
    /// tier — a glowing animal keeps the one point light every glowing creature has.
    /// Unity-free: the client passes <c>(int)FxKit.Preset</c> (0 Potato … 3 High) and <c>HighDetails.DesktopClass</c>.
    /// </summary>
    public static class CreatureSparkleBudget
    {
        /// <summary>The sparks on a desktop client on High.</summary>
        public const int High = 12;

        /// <summary>The sparks on Potato, in the browser and with Reduced effects on.</summary>
        public const int Potato = 4;

        /// <summary>The spark count for the preset <paramref name="presetLevel"/> (0 Potato, 1 Low, 2 Medium, 3 High).</summary>
        public static int Count(int presetLevel, bool desktopClass, bool reducedEffects)
        {
            if (!desktopClass || reducedEffects)
            {
                return Potato;
            }

            switch (presetLevel)
            {
                case 0:
                    return Potato;
                case 1:
                    return 6;
                case 2:
                    return 9;
                default:
                    return presetLevel < 0 ? Potato : High;
            }
        }
    }
}
