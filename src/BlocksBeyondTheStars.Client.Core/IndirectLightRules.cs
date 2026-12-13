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

        /// <summary>How much of the mesher's edge shade the traced light is spared (0 = shaded in full, 1 = not at
        /// all). The traced light is already weaker in a corner; the full edge shade on top darkened corners twice.</summary>
        public const float EdgeShadeSpare = 0.5f;

        /// <summary>What the interior fill aboard a ship or a station still counts as light for the eye adaptation
        /// (1 = in full): with the traced light on only the share of the fill that is left, so a room without lamps
        /// nearby earns part of the dark boost.</summary>
        public static float InteriorFillShare(bool tracedLight) => tracedLight ? ClassicFillShare : 1f;
    }
}
