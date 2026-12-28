// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The middle distance of the tree crowns (#4729): behind the near clusters every open leaf face wears a tuft of small cubes
    /// (<see cref="CrownTufts"/>), so a crown out there has an outline of leaves and not of blocks. Medium only, 24 to 48 m, on a
    /// desktop. High has none: its clusters reach 48 m, and tufts from there to 72 m took 1.54 ms of the graphics card for the few
    /// crowns out there. The tufts begin where the clusters end at this moment, also when the budget has shortened those.
    /// </summary>
    public static partial class GameLook
    {
        /// <summary>How many tufts a frame may submit before their outer range shrinks.</summary>
        private const float CrownMidBudget = 8000f;

        private const float CrownMidRange = 48f; // metres

        private const float CrownMidShrink = 8f; // the metres at the outer end over which a tuft sinks back into its face

        private static float _crownMidAdapt = 1f;

        /// <summary>The outer range the preset asks for. None where the blocks are drawn by the short shaders, which know no tufts.</summary>
        private static float CrownMidWanted
            => HighDetails.DesktopClass && FxKit.Preset == QualityPreset.Medium && !LookProbe.CrownMidOff && !PlainBlocks ? CrownMidRange : 0f;

        /// <summary>What the shader and the drawer share (<c>_Sc_LookCrownMid</c>), in metres from the eye: x = where a tuft starts
        /// to grow, y = where it is whole, z = where the last one is gone (0 = no tufts), w = the band before that over which it
        /// shrinks. They are whole before the near cluster in front of them starts to fade, so nothing shows between the two.</summary>
        public static Vector4 CrownMidNow
        {
            get
            {
                float wanted = CrownMidWanted, near = CrownRangeByPreset * _crownAdapt;
                if (wanted <= near)
                {
                    return Vector4.zero;
                }

                float outer = near + ((wanted - near) * _crownMidAdapt);
                float fade = Mathf.Clamp(CrownFade, 0.5f, Mathf.Max(0.5f, near));
                return new Vector4(Mathf.Max(0f, near - (2f * fade)), Mathf.Max(0.1f, near - fade), outer, Mathf.Min(CrownMidShrink, (outer - near) * 0.5f));
            }
        }

        /// <summary>Keeps the tufts inside their budget, by the rule of the near clusters: called once a frame with the tufts the last
        /// frame submitted.</summary>
        public static void AdaptCrownMid(int submitted)
            => _crownMidAdapt = LookProbe.CrownMidOff ? _crownMidAdapt : AdaptedRange(_crownMidAdapt, submitted, CrownMidBudget);
    }
}
