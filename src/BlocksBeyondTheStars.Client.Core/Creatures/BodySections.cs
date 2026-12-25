// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Numerics;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a body planned by cross-sections needs beside <see cref="BodyBox"/>: the box between two sections, and the band
    /// of a colour up to one level that runs through every box of the torso. Unity-free.
    /// </summary>
    public static class BodySections
    {
        private const float Steps = 32f; // PartTaper's share steps

        /// <summary>A torso box between two cross-sections (height of the underside, height, width): the bigger one is the
        /// box, the smaller one its narrow end. What of the smaller one would stand out of the bigger one is cut off — a box
        /// has only one narrow end.</summary>
        public static BodyBox Between(float back, float front, (float Bottom, float H, float W) rear, (float Bottom, float H, float W) fore)
        {
            bool foreWide = Wider(rear.H, fore.H, rear.W, fore.W);
            var wide = foreWide ? fore : rear;
            var slim = foreWide ? rear : fore;
            float w = Math.Max(wide.W, slim.W), h = Math.Max(wide.H, slim.H), share = Math.Min(1f, slim.H / h);
            float room = h - (h * share);
            float shift = room < 1e-4f ? 0f : (slim.Bottom + (slim.H * 0.5f) - (wide.Bottom + (h * 0.5f))) / (0.5f * room);
            var taper = new PartTaper(foreWide ? TaperEnd.Back : TaperEnd.Front, slim.W / w, share, 0f, Math.Max(-1f, Math.Min(1f, shift)));
            return BodyBox.Between(back, front, wide.Bottom, wide.Bottom + h, w, taper);
        }

        /// <summary>
        /// The part of a torso box below (or above) <paramref name="level"/> from <paramref name="back"/> to
        /// <paramref name="front"/>, a hair larger than the box all round (<paramref name="proud"/>): the pale belly, a dark
        /// cape, a stripe along the spine (<paramref name="widthShare"/> narrower). The level is the same on every box, so the
        /// colour ends in ONE straight line along the animal; the other side follows the box's slope. It reads as a colour of
        /// the body, not as a plate under it. Where the box ends softly (<see cref="PartSoft"/>) a band on its back goes down with it.
        /// </summary>
        public static BodyBox BandTo(this BodyBox box, float back, float front, float level, bool below, float proud, float widthShare = 1f)
        {
            var soft = box.Taper.Soft;
            var host = box; // with its soft ends; the band is measured on the straight box and then bent the same way
            box = box.Hard;
            float Height(float z) => Math.Max(0.02f, proud + (below ? level - box.BottomAt(z) : box.TopAt(z) - level));
            float Width(float z) => (box.WidthAt(z) * widthShare) + (2f * proud);
            float rearH = Height(back), foreH = Height(front), rearW = Width(back), foreW = Width(front);
            float h = Math.Max(rearH, foreH), w = Math.Max(rearW, foreW);

            // Rounded up to the steps the taper knows: rounded down, the narrow end would sink into the body.
            var taper = new PartTaper(Wider(rearH, foreH, rearW, foreW) ? TaperEnd.Back : TaperEnd.Front, StepUp(Math.Min(rearW, foreW) / w),
                StepUp(Math.Min(rearH, foreH) / h), 0f, below ? 1f : -1f);
            var band = BodyBox.Between(back, front, below ? level - h : level, below ? level : level + h, w, taper);
            return soft.IsNone || below ? band : band.With(BandEnds(host, back, front, rearH, foreH));
        }

        /// <summary>The soft ends of a band on the back of <paramref name="host"/>: at every end it shares with the box it comes down
        /// with it, by a hair less, because a band that comes down further is swallowed by the coat.</summary>
        private static PartSoft BandEnds(BodyBox host, float back, float front, float rearH, float foreH)
        {
            var soft = host.Taper.Soft;
            var hard = host.Hard;
            bool atBack = soft.Back && back <= host.Rear + 1e-3f, atFront = soft.Front && front >= host.Front - 1e-3f;
            float fall = 1f;
            if (atBack)
            {
                fall = (hard.TopAt(back) - host.TopAt(back)) / rearH;
            }

            if (atFront)
            {
                fall = Math.Min(fall, (hard.TopAt(front) - host.TopAt(front)) / foreH);
            }

            return soft.OnBand(atFront, atBack, fall - PartSoft.HalfStep);
        }

        /// <summary>Where the front face of a box stands at the height <paramref name="y"/>: a skull that narrows upwards leans
        /// back, and what sits on it has to lean with it.</summary>
        public static float FaceAt(this BodyBox box, float y)
        {
            float x = 0f, up = box.Size.Y > 1e-6f ? Math.Max(-0.5f, Math.Min(0.5f, (y - box.At.Y) / box.Size.Y)) : 0f, z = 0.5f;
            box.Taper.Warp(ref x, ref up, ref z);
            return box.At.Z + (z * box.Size.Z);
        }

        /// <summary>Which end counts as the wide one: the front, unless it loses more in one measure than it gains in the
        /// other.</summary>
        private static bool Wider(float rearH, float foreH, float rearW, float foreW)
            => ((foreH - rearH) / Math.Max(foreH, rearH)) + ((foreW - rearW) / Math.Max(foreW, rearW)) >= 0f;

        private static float StepUp(float share) => Math.Min(1f, (float)Math.Ceiling((share * Steps) - 0.01f) / Steps);
    }
}
