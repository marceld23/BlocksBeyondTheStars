// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Where the hotbar and the melody bar stand, in HUD units (<see cref="HudRect"/>: 1536 × 864 at UI scale 1, top-left
    /// origin). HudUi draws both from these numbers, and the touch layer asks the same numbers which slot a finger is on
    /// (<see cref="SlotAt"/>, #4748) and which spots its buttons must leave free (<see cref="TouchBarButtons"/>).
    /// </summary>
    public static class HotbarLayout
    {
        public const int Slots = 9;

        public const float SlotSize = 72f, SlotPitch = 80f;

        /// <summary>The width of the row of cells, from the first cell's left edge to the last one's right edge.</summary>
        public const float RowW = ((Slots - 1) * SlotPitch) + SlotSize;

        /// <summary>The first cell's top-left corner: centred in the HUD frame, 40 above its bottom edge.</summary>
        public const float RowX = (TouchLayout.HudRefW - RowW) / 2f, RowY = TouchLayout.HudRefH - SlotSize - 40f;

        /// <summary>How far the backplate stands out beside and above the cells.</summary>
        public const float PlateX = 12f, PlateY = 10f;

        /// <summary>The melody bar: centred like the hotbar, above its backplate.</summary>
        public const float MelodyW = 620f, MelodyH = 132f;

        public const float MelodyX = (TouchLayout.HudRefW - MelodyW) / 2f, MelodyY = RowY - PlateX - MelodyH - 10f;

        /// <summary>The nine cells as one rectangle.</summary>
        public static readonly HudRect Row = new HudRect(RowX, RowY, RowW, SlotSize);

        /// <summary>The bar the player sees: the cells on their backplate.</summary>
        public static readonly HudRect Backplate = new HudRect(RowX - PlateX, RowY - PlateY, RowW + (2f * PlateX), SlotSize + (2f * PlateY));

        public static readonly HudRect MelodyBar = new HudRect(MelodyX, MelodyY, MelodyW, MelodyH);

        /// <summary>One cell.</summary>
        public static HudRect Cell(int slot) => new HudRect(RowX + (slot * SlotPitch), RowY, SlotSize, SlotSize);

        /// <summary>
        /// The slot under a finger, or −1 beside the bar. The point is a screen pixel, y up (Unity's screen space), on a
        /// screen of <paramref name="screenW"/> × <paramref name="screenH"/> pixels at UI scale <paramref name="uiScale"/>.
        /// The whole backplate answers: a tap between two cells takes the nearer one.
        /// </summary>
        public static int SlotAt(float screenX, float screenY, float screenW, float screenH, float uiScale)
        {
            if (screenW <= 0f || screenH <= 0f || uiScale <= 0f)
            {
                return -1;
            }

            var (canvasW, canvasH) = TouchLayout.ExpandCanvas(screenW, screenH, TouchLayout.HudRefW / uiScale, TouchLayout.HudRefH / uiScale);
            float x = screenX / screenW * canvasW;
            float y = canvasH - (screenY / screenH * canvasH);
            if (x < Backplate.X || x > Backplate.Right || y < Backplate.Y || y > Backplate.Bottom)
            {
                return -1;
            }

            int slot = (int)Math.Floor((x - RowX + ((SlotPitch - SlotSize) / 2f)) / SlotPitch);
            return Math.Max(0, Math.Min(Slots - 1, slot));
        }
    }

    /// <summary>
    /// A tapped hotbar slot on its way into the game (#4748). The tap arrives whenever the event system runs; the game reads
    /// the slot for exactly one frame, however many places ask — like the press edge of a touch button.
    /// </summary>
    public sealed class HotbarTap
    {
        private int _waiting = -1;

        /// <summary>The slot tapped for this frame, or −1.</summary>
        public int Slot { get; private set; } = -1;

        /// <summary>A finger tapped <paramref name="slot"/>: the next frame step hands it out.</summary>
        public void Tap(int slot) => _waiting = slot;

        /// <summary>Once a frame, before the game reads its input.</summary>
        public void Step()
        {
            Slot = _waiting;
            _waiting = -1;
        }
    }
}
