// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Numerics;

namespace BlocksBeyondTheStars.Client.FlightCockpit
{
    /// <summary>
    /// The pictures on the cockpit's displays, drawn from flat quads only: an icon, the number in seven-segment digits and a
    /// bar under it — no font and no words, so nothing needs translating and all displays together are one small mesh. Every
    /// four vertices are one quad; the lists are reused from redraw to redraw.
    /// </summary>
    public sealed class CockpitDisplayMesh
    {
        /// <summary>Which of the seven segments (top, upper right, lower right, bottom, lower left, upper left, middle) each
        /// digit lights, as bits.</summary>
        private static readonly byte[] Segments = { 0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F };

        private const byte Dash = 0x40;
        private const int Glass = 0x06131D, GlassLow = 0x2A0807, SkyHalf = 0x12415C, GroundHalf = 0x3B2C1B, Ink = 0xE6F6FF;
        private const int BarCells = 10;

        private readonly byte[] _digits = new byte[3];

        public List<Vector3> Vertices { get; } = new List<Vector3>();

        /// <summary>One colour per vertex: 0xAARRGGBB, sRGB.</summary>
        public List<uint> Colours { get; } = new List<uint>();

        public void Draw(IReadOnlyList<CockpitSlot> slots, in CockpitReadout now)
        {
            Vertices.Clear();
            Colours.Clear();
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                switch (slot.Kind)
                {
                    case CockpitDisplayKind.Speed:
                        Gauge(slot, now.Speed, now.Throttle, CockpitPalette.Cyan, Glass);
                        break;
                    case CockpitDisplayKind.Hull:
                        int hull = now.HullLow ? CockpitPalette.Red : CockpitPalette.Green;
                        Gauge(slot, now.Hull, Cells(now.Hull), hull, now.HullLow ? GlassLow : Glass);
                        break;
                    case CockpitDisplayKind.Shield:
                        Gauge(slot, now.Shield, Cells(now.Shield), CockpitPalette.Cyan, Glass);
                        break;
                    case CockpitDisplayKind.Boost:
                        Gauge(slot, now.Boost, Cells(now.Boost), now.Boosting ? CockpitPalette.Amber : CockpitPalette.Cyan, Glass);
                        break;
                    default:
                        Attitude(slot, now.Pitch);
                        break;
                }
            }
        }

        private static int Cells(int percent) => percent <= 0 ? 0 : Math.Max(1, (int)Math.Ceiling(percent / (100f / BarCells)));

        // Icon on the left, the number beside it, the bar along the bottom.
        private void Gauge(in CockpitSlot slot, int number, int cells, int rgb, int glass)
        {
            Rect(slot, 0f, 0f, 1f, 1f, glass);
            // Everything keeps its shape on a slim display: x runs in units of the display's height.
            float wide = Math.Max(0.1f, slot.Width / slot.Height), u = Math.Min(1f, wide / 2f);
            Icon(slot, slot.Kind, 0.30f * u / wide, 0.64f, 0.40f * u, wide, rgb);
            Number(slot, number, wide, u, rgb);
            float x0 = 0.05f, cell = 0.90f / BarCells;
            for (int i = 0; i < BarCells; i++)
            {
                float x = x0 + (i * cell);
                Rect(slot, x, 0.10f, x + (cell * 0.8f), 0.27f, rgb, i < cells ? 1f : 0.16f);
            }
        }

        private void Number(in CockpitSlot slot, int number, float wide, float u, int rgb)
        {
            int count = 0;
            if (number < 0)
            {
                _digits[count++] = Dash;
                _digits[count++] = Dash;
            }
            else
            {
                int rest = Math.Min(number, 999);
                do
                {
                    _digits[count++] = Segments[rest % 10];
                    rest /= 10;
                }
                while (rest > 0);
            }

            float digitW = 0.30f * u, step = 0.42f * u, right = wide - (0.12f * u);
            for (int i = 0; i < count; i++) // from the last digit leftwards
            {
                float x1 = right - (i * step);
                Digit(slot, _digits[i], (x1 - digitW) / wide, x1 / wide, 0.40f, 0.90f, wide, u, rgb);
            }
        }

        private void Digit(in CockpitSlot slot, byte bits, float x0, float x1, float y0, float y1, float wide, float u, int rgb)
        {
            float ty = 0.075f * u, tx = ty / wide, mid = (y0 + y1) / 2f;
            Segment(slot, bits, 0, x0, y1 - ty, x1, y1, rgb);
            Segment(slot, bits, 1, x1 - tx, mid, x1, y1, rgb);
            Segment(slot, bits, 2, x1 - tx, y0, x1, mid, rgb);
            Segment(slot, bits, 3, x0, y0, x1, y0 + ty, rgb);
            Segment(slot, bits, 4, x0, y0, x0 + tx, mid, rgb);
            Segment(slot, bits, 5, x0, mid, x0 + tx, y1, rgb);
            Segment(slot, bits, 6, x0, mid - (ty / 2f), x1, mid + (ty / 2f), rgb);
        }

        private void Segment(in CockpitSlot slot, byte bits, int index, float x0, float y0, float x1, float y1, int rgb)
        {
            if ((bits & (1 << index)) != 0)
            {
                Rect(slot, x0, y0, x1, y1, rgb);
            }
        }

        // Icons in a square of the given size around (cx, cy): the size in display heights, cx in display widths.
        private void Icon(in CockpitSlot slot, CockpitDisplayKind kind, float cx, float cy, float size, float wide, int rgb)
        {
            float h = size / 2f, w = h / wide;
            switch (kind)
            {
                case CockpitDisplayKind.Speed: // two arrow heads
                    Quad(slot, cx - w, cy - h, cx - w, cy + h, cx, cy, cx, cy, rgb, 0.6f);
                    Quad(slot, cx, cy - h, cx, cy + h, cx + w, cy, cx + w, cy, rgb);
                    break;
                case CockpitDisplayKind.Hull: // a small ship from above
                    Quad(slot, cx - (w * 0.35f), cy - h, cx - (w * 0.35f), cy + (h * 0.3f), cx + (w * 0.35f), cy + (h * 0.3f), cx + (w * 0.35f), cy - h, rgb);
                    Quad(slot, cx - (w * 0.35f), cy + (h * 0.3f), cx, cy + h, cx, cy + h, cx + (w * 0.35f), cy + (h * 0.3f), rgb);
                    Quad(slot, cx - w, cy - (h * 0.7f), cx - (w * 0.35f), cy + (h * 0.1f), cx + (w * 0.35f), cy + (h * 0.1f), cx + w, cy - (h * 0.7f), rgb, 0.7f);
                    break;
                case CockpitDisplayKind.Shield: // a shield
                    Quad(slot, cx - (w * 0.85f), cy, cx - (w * 0.85f), cy + h, cx + (w * 0.85f), cy + h, cx + (w * 0.85f), cy, rgb);
                    Quad(slot, cx - (w * 0.85f), cy, cx + (w * 0.85f), cy, cx, cy - h, cx, cy - h, rgb);
                    break;
                default: // a bolt
                    Quad(slot, cx + (w * 0.35f), cy + h, cx - (w * 0.7f), cy - (h * 0.15f), cx, cy - (h * 0.15f), cx, cy - (h * 0.15f), rgb);
                    Quad(slot, cx - (w * 0.35f), cy - h, cx + (w * 0.7f), cy + (h * 0.15f), cx, cy + (h * 0.15f), cx, cy + (h * 0.15f), rgb);
                    break;
            }
        }

        // The horizon: a bright and a dark half that move against the ship's own mark in the middle.
        private void Attitude(in CockpitSlot slot, int pitch)
        {
            float horizon = Math.Min(0.94f, Math.Max(0.06f, 0.5f - (pitch / 120f)));
            Rect(slot, 0f, horizon, 1f, 1f, SkyHalf);
            Rect(slot, 0f, 0f, 1f, horizon, GroundHalf);
            Rect(slot, 0f, horizon - 0.015f, 1f, horizon + 0.015f, Ink, 0.7f);
            for (int step = -2; step <= 2; step++)
            {
                float y = horizon + (step * 0.25f);
                if (step != 0 && y > 0.05f && y < 0.95f)
                {
                    float half = step % 2 == 0 ? 0.10f : 0.06f;
                    Rect(slot, 0.5f - half, y - 0.012f, 0.5f + half, y + 0.012f, Ink, 0.45f);
                }
            }

            Rect(slot, 0.22f, 0.475f, 0.40f, 0.525f, CockpitPalette.Amber);
            Rect(slot, 0.60f, 0.475f, 0.78f, 0.525f, CockpitPalette.Amber);
            Rect(slot, 0.485f, 0.46f, 0.515f, 0.54f, CockpitPalette.Amber);
        }

        private void Rect(in CockpitSlot slot, float x0, float y0, float x1, float y1, int rgb, float alpha = 1f)
            => Quad(slot, x0, y0, x0, y1, x1, y1, x1, y0, rgb, alpha);

        private void Quad(in CockpitSlot slot, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, int rgb, float alpha = 1f)
        {
            Vertices.Add(slot.At(ax, ay));
            Vertices.Add(slot.At(bx, by));
            Vertices.Add(slot.At(cx, cy));
            Vertices.Add(slot.At(dx, dy));
            uint colour = ((uint)(alpha * 255f) << 24) | (uint)rgb;
            for (int i = 0; i < 4; i++)
            {
                Colours.Add(colour);
            }
        }
    }
}
