// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>What the bottom of the HUD holds right now, as far as the touch buttons around the hotbar care.</summary>
    public enum TouchBarState
    {
        /// <summary>No hotbar: at the helm, in a vehicle. The buttons keep their places from the table.</summary>
        None,

        /// <summary>The hotbar's cells.</summary>
        Hotbar,

        /// <summary>The hotbar with the melody bar above it.</summary>
        MelodyBar,
    }

    /// <summary>
    /// Where the four buttons around the hotbar stand — ◄, ►, ACT and "…" (#4748). Their places in <see cref="TouchLayout"/>
    /// follow the bottom centre of the screen, the hotbar follows the HUD's own frame, and with the screen's shape and the UI
    /// scale the two slide over each other. While the hotbar shows, a button that would lie on its cells (or on the open
    /// melody bar) takes the nearest spot that is free of them, of the other controls and of the screen's edge. ACT and "…"
    /// may keep the bare rim of a cell. Everything is in touch units.
    /// </summary>
    public static class TouchBarButtons
    {
        /// <summary>The room a moved button keeps to everything around it, and to the screen's edge.</summary>
        public const float Gap = 8f;

        /// <summary>How much of a cell's edge ACT and "…" may cover (a cell is 90 wide at UI scale 1).</summary>
        public const float Rim = 10.5f;

        private static readonly TouchControl[] Order = { TouchControl.Prev, TouchControl.Next, TouchControl.ContextActions, TouchControl.SlotActions };

        /// <summary>Whether <paramref name="control"/> is one of the four.</summary>
        public static bool Is(TouchControl control) => System.Array.IndexOf(Order, control) >= 0;

        /// <summary>The four rectangles by control, on a touch canvas of <paramref name="canvasW"/> × <paramref name="canvasH"/>
        /// at UI scale <paramref name="uiScale"/>, with the controls of <paramref name="cluster"/> around them.</summary>
        public static Dictionary<TouchControl, HudRect> Place(TouchCluster cluster, float canvasW, float canvasH, float uiScale, TouchBarState state)
        {
            float perHud = 1f / TouchLayout.HudPerTouch(uiScale);
            var row = HotbarLayout.Row.Scaled(perHud);
            var melody = HotbarLayout.MelodyBar.Scaled(perHud);

            var taken = new List<HudRect>();
            if (state != TouchBarState.None)
            {
                taken.Add(row);
            }

            if (state == TouchBarState.MelodyBar)
            {
                taken.Add(melody);
            }

            foreach (var spec in TouchLayout.All)
            {
                if (spec.Control != TouchControl.VegaNext && !Is(spec.Control) && (spec.Cluster == TouchCluster.Shared || spec.Cluster == cluster))
                {
                    taken.Add(TouchLayout.RectOnCanvas(spec, canvasW, canvasH));
                }
            }

            // The buttons whose own place is free keep it; the others then move, the arrows before the two lists.
            var placed = new Dictionary<TouchControl, HudRect>();
            var toMove = new List<TouchControl>();
            foreach (var control in Order)
            {
                var home = TouchLayout.RectOnCanvas(TouchLayout.Of(control), canvasW, canvasH);
                placed[control] = home;
                if (state != TouchBarState.None && (home.Overlaps(control == TouchControl.Prev || control == TouchControl.Next ? row : Inner(row))
                    || (state == TouchBarState.MelodyBar && home.Overlaps(melody))))
                {
                    toMove.Add(control);
                }
                else
                {
                    taken.Add(home);
                }
            }

            foreach (var control in toMove)
            {
                placed[control] = Nearest(placed[control], taken, canvasW, canvasH);
                taken.Add(placed[control]);
            }

            return placed;
        }

        /// <summary>The row without the rim ACT and "…" may cover.</summary>
        private static HudRect Inner(HudRect row) => new HudRect(row.X + Rim, row.Y + Rim, row.W - (2f * Rim), row.H - (2f * Rim));

        /// <summary>The free spot nearest to <paramref name="home"/>: straight beside, above or below what is in the way. Stays
        /// put when the screen has none.</summary>
        private static HudRect Nearest(HudRect home, List<HudRect> taken, float canvasW, float canvasH)
        {
            var xs = new List<float> { home.X };
            var ys = new List<float> { home.Y };
            foreach (var r in taken)
            {
                xs.Add(r.X - Gap - home.W);
                xs.Add(r.Right + Gap);
                ys.Add(r.Y - Gap - home.H);
                ys.Add(r.Bottom + Gap);
            }

            var best = home;
            float bestD = float.PositiveInfinity;
            foreach (float x in xs)
            {
                foreach (float y in ys)
                {
                    float dx = x - home.X, dy = y - home.Y, d = (dx * dx) + (dy * dy);
                    var spot = home.At(x, y);
                    if (d < bestD && spot.InsideCanvas(canvasW, canvasH, Gap) && !HitsAny(taken, Grown(spot)))
                    {
                        best = spot;
                        bestD = d;
                    }
                }
            }

            return best;
        }

        /// <summary>The spot with its room around it (a hair less, so a spot exactly one gap away counts as free).</summary>
        private static HudRect Grown(HudRect r)
        {
            const float Room = Gap - 0.05f;
            return new HudRect(r.X - Room, r.Y - Room, r.W + (2f * Room), r.H + (2f * Room));
        }

        private static bool HitsAny(List<HudRect> rects, HudRect spot)
        {
            foreach (var r in rects)
            {
                if (r.Overlaps(spot))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
