// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Unity-free numbers of the shade under the real-time indirect light (#4371; the light itself: #4361, ADR 0023).
    /// The traced light took the place of the block shader's two flat fills — the sky ambient by the baked skylight and
    /// the indoor fill — and alone it left shaded places far darker than they were: it counts how much sky a spot really
    /// sees (a wall half at most, a forest floor under closed crowns about a tenth), its sky is a little darker than
    /// the fill was, and the dark block textures bounce little of the sun. Calculated at noon against the classic
    /// picture: a wall in open shade 54 %, the foot of a cliff 32 %, a forest floor 23 %. With the two shares below:
    /// 82 %, 60 % and 50 %. The Unity side (<c>IndirectLight</c>, <c>AtmosphereProbe</c>) publishes and applies them.
    /// </summary>
    public static class IndirectLightRules
    {
        /// <summary>The share of the two flat fills that stays under the traced light. The fill follows the baked
        /// skylight, so a cave or a tunnel (fill ~0) stays as dark as it is.</summary>
        public const float ClassicFillShare = 0.3f;

        /// <summary>The share by day under the open sky: the shade is lighter there and shows more of the sky's hue. The
        /// sun's own share grew with it (<c>GameLook.SunShare</c>), so sun and shade stay equally far apart.</summary>
        public const float OpenDayFillShare = 0.45f;

        /// <summary>How far the open day's share counts, 0..1: nothing until the sun stands well above the horizon (at night
        /// and in the evening the shade stays deep), nothing where rooms are lit by a fill of their own
        /// (<paramref name="interiorFill"/>) and nothing underground.</summary>
        /// <param name="sunHeight">The sun's height by the clock: 1 at noon, 0 at sunrise and sunset.</param>
        /// <param name="interiorFill">The indoor fill the block shader adds, 0 in the open.</param>
        /// <param name="underground">1 under rock, 0 above ground.</param>
        public static float OpenDay(float sunHeight, float interiorFill, float underground)
        {
            float high = Clamp01((sunHeight - 0.25f) / 0.3f);
            return high * high * (3f - (2f * high)) * (1f - Clamp01(interiorFill)) * (1f - Clamp01(underground));
        }

        /// <summary>The share of the two flat fills that stays, by <see cref="OpenDay"/>.</summary>
        public static float FillShare(float openDay)
            => ClassicFillShare + ((OpenDayFillShare - ClassicFillShare) * Clamp01(openDay));

        /// <summary>How much of the mesher's edge shade the traced light is spared (0 = shaded in full, 1 = not at
        /// all). The traced light is already weaker in a corner; the full edge shade on top darkened corners twice.</summary>
        public const float EdgeShadeSpare = 0.5f;

        /// <summary>What the interior fill aboard a ship or a station still counts as light for the eye adaptation
        /// (1 = in full): with the traced light on only the share of the fill that is left, so a room without lamps
        /// nearby earns part of the dark boost.</summary>
        public static float InteriorFillShare(bool tracedLight) => tracedLight ? ClassicFillShare : 1f;

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
