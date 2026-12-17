// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4437: the settlements and cities the Guardian scanner marks on the landing chooser — a small framed settlement icon at
    /// the site's middle with its name under it, on the same equirect projection as the pads. Information only: a plain panel,
    /// never a button, so it takes no click, the pad's stick never walks it and the number keys never pick it. Smaller than a
    /// pad's square, lavender (a settlement) or gold (a city) rather than a pad's green/red or a base's house glyph, and drawn
    /// before the pads so a pad always lies on top. The server sends the list only with the Guardian scanner aboard.
    /// </summary>
    public static class LandMapSiteMarkers
    {
        private const float Size = 26f;
        private const string CityKind = "city";

        private static readonly Color SettlementCol = new Color(0.85f, 0.76f, 1f);
        private static readonly Color CityCol = new Color(1f, 0.84f, 0.45f);

        /// <summary>Draws one marker per site onto the chooser panel (<paramref name="left"/>/<paramref name="top"/> are the
        /// strip's corner in the panel, <paramref name="circ"/> the body's circumference, <paramref name="latP"/> its latitude
        /// period — the pads' projection). <paramref name="loc"/> names a site without a name by its kind.</summary>
        public static void Draw(Transform panel, NetLandingSite[] sites, float left, float top, float mapW, float mapH, int circ, int latP,
            Func<string, string, string> loc)
        {
            if (panel == null || sites == null || circ <= 0 || latP <= 0)
            {
                return;
            }

            var icon = UiKit.Icon("map_settlement");
            foreach (var site in sites)
            {
                float u = Mathf.Repeat(site.X / (float)circ, 1f);
                float vNorm = Mathf.Clamp01(0.5f + site.Z / (float)latP);
                float mx = Mathf.Clamp(left + u * mapW - Size * 0.5f, left, left + mapW - Size);
                float my = Mathf.Clamp(top + (1f - vNorm) * mapH - Size * 0.5f, top, top + mapH - Size);
                var col = site.Kind == CityKind ? CityCol : SettlementCol;

                var frame = UiKit.AddPanel(panel, mx, my, Size, Size, new Color(col.r * 0.28f, col.g * 0.28f, col.b * 0.28f, 0.9f));
                if (icon != null)
                {
                    UiKit.AddIconSprite(frame.transform, 3f, 3f, Size - 6f, icon, col);
                }
                else
                {
                    UiKit.AddText(frame.transform, 0f, 0f, Size, Size, "▪", 16, col, TextAnchor.MiddleCenter);
                }

                string name = string.IsNullOrEmpty(site.Name) ? loc("ui.source." + site.Kind, site.Kind) : site.Name;
                UiKit.AddText(panel, mx - 60f, my + Size, Size + 120f, 16f, name, 11, col, TextAnchor.UpperCenter, FontStyle.Italic);
            }
        }
    }
}
