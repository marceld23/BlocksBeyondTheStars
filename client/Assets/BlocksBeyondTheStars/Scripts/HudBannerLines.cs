// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using TMPro;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The lines under the name of the HUD's celebration banner: what was done (#4749, achievements only) and the reward or
    /// another detail (#3082). Shows none, one or both, moves the head and the name to make room, widens the banner for a
    /// long line and keeps it inside the canvas at a large HUD size. Where everything sits is <see cref="AchievementBannerLayout"/>.
    /// </summary>
    internal sealed class HudBannerLines
    {
        private readonly RectTransform _banner, _canvas;
        private readonly TMP_Text _head, _name, _what, _detail;

        /// <summary>Adds the two lines to the banner, hidden. The banner hangs on the top left corner of
        /// <paramref name="canvas"/>, with its pivot in its own middle.</summary>
        public HudBannerLines(RectTransform banner, RectTransform canvas, TMP_Text head, TMP_Text name)
        {
            _banner = banner;
            _canvas = canvas;
            _head = head;
            _name = name;
            _what = AddLine(UiKit.TextCol);
            _detail = AddLine(UiKit.CyanDim);
        }

        /// <summary>Shows the lines that have a text. A banner without a <paramref name="what"/> keeps its usual width.</summary>
        public void Show(string what, string detail, Color detailColor)
        {
            float widest = Mathf.Max(Fill(_what, what), Fill(_detail, detail));
            bool hasWhat = _what.gameObject.activeSelf, hasDetail = _detail.gameObject.activeSelf;
            _detail.color = detailColor;

            var (centreX, width) = AchievementBannerLayout.PlaceFor(hasWhat ? widest : 0f, HudZones.Touch, _canvas.rect.width);
            _banner.sizeDelta = new Vector2(width, AchievementBannerLayout.Height);
            _banner.anchoredPosition = new Vector2(centreX, _banner.anchoredPosition.y);

            var rows = AchievementBannerLayout.RowsFor((hasWhat ? 1 : 0) + (hasDetail ? 1 : 0));
            Place(_head, rows.Head, width);
            Place(_name, rows.Name, width);
            Place(_what, rows.First, width);
            Place(_detail, hasWhat ? rows.Second : rows.First, width);
        }

        private TMP_Text AddLine(Color color)
        {
            var line = UiText.Add(_banner, AchievementBannerLayout.TextX, 0f, AchievementBannerLayout.TextWidth(AchievementBannerLayout.Width),
                AchievementBannerLayout.LineH, string.Empty, AchievementBannerLayout.LineSize, color, TextAnchor.MiddleLeft, FontStyle.Bold,
                UiText.Look.Outline);
            UiText.Fit(line, AchievementBannerLayout.MinLineSize); // a line longer than the widest banner shrinks into it
            line.gameObject.SetActive(false);
            return line;
        }

        /// <summary>Sets a line's text, hides an empty one, and returns its width at the full size.</summary>
        private static float Fill(TMP_Text line, string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            line.text = show ? text : string.Empty;
            line.gameObject.SetActive(show);
            if (!show)
            {
                return 0f;
            }

            line.enableAutoSizing = false; // measured at the full size
            line.fontSize = AchievementBannerLayout.LineSize;
            float width = line.preferredWidth;
            line.enableAutoSizing = true;
            return width;
        }

        private static void Place(TMP_Text line, float top, float bannerWidth)
        {
            var rect = line.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -top);
            rect.sizeDelta = new Vector2(AchievementBannerLayout.TextWidth(bannerWidth), rect.sizeDelta.y);
        }
    }
}
