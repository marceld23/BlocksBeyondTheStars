// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Cuts a planned torso box (<see cref="CreatureBodyLayout.Torso"/>) into the two halves that are drawn: the coat above the
    /// belly line and the pale belly below it. The belly used to be a band laid round the whole box, a hair larger than it —
    /// which read as a board under the animal, in front, behind and on both sides. Now it hangs inside the coat's outline: a
    /// step narrower where the coat ends (on a furred animal the hair hangs over that step), narrower still at its lower edge,
    /// and going up where the chest and the rump round off. Unity-free.
    /// </summary>
    public static class TrunkHalves
    {
        /// <summary>How far the belly stands back behind the coat on either side (units).</summary>
        public const float Inset = 0.028f;

        /// <summary>How far the belly reaches up into the coat: no gap, whatever the light finds.</summary>
        public const float Sunk = 0.08f;

        private const float EndWidth = 0.64f; // what the end of the chest or the rump keeps of the width
        private const float Keel = 0.72f;     // what the belly's lower edge keeps of it
        private const float Thinnest = 0.03f;

        /// <summary>The two halves of box <paramref name="index"/> (0 = the rump). Only the outer ends of the trunk round off.</summary>
        public static void Cut(BodyBox[] torso, int index, float line, out BodyBox coat, out BodyBox belly)
        {
            var box = torso[index];
            float rear = box.Rear, front = box.Front;
            bool isRump = index == 0, isChest = index == torso.Length - 1;
            line += (index & 1) == 0 ? 0f : 0.006f; // two undersides never share one height

            float round = Math.Max(0.2f, Math.Min(0.36f, 0.32f * box.Size.Y)); // how long the rounding is, in units
            float cut = Math.Min(isRump && isChest ? 0.5f : 0.6f, round / box.Size.Z);
            coat = BodySections.Between(rear, front, Above(rear), Above(front)).With(PartSoft.Trunk(isChest, isRump, cut, EndWidth, fall: 0.17f, rise: 0.04f));

            rear += isRump ? Inset : 0f;
            front -= isChest ? Inset : 0f;
            belly = BodySections.Between(rear, front, Below(rear), Below(front)).With(PartSoft.Trunk(isChest, isRump, cut, EndWidth, fall: 0f, rise: 0.75f, Keel));

            (float Bottom, float H, float W) Above(float z) => (line, Math.Max(0.1f, box.TopAt(z) - line), box.WidthAt(z));

            (float Bottom, float H, float W) Below(float z)
            {
                float bottom = Math.Min(box.BottomAt(z), line - Thinnest);
                return (bottom, line + Sunk - bottom, box.WidthAt(z) - (2f * Inset));
            }
        }
    }
}
