// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The geometry both lists of the trade screen share (#4235): a row is a panel with the good's picture, three lines of
    /// text on the left (name, counts, the day's mark), a middle block (the sum, the struck-out full price or the rate, the
    /// quantity control) and the row's button on the right.
    /// </summary>
    public sealed partial class VendorTradeUI
    {
        private const float RowH = 112f, RowInner = 102f, HintRowH = 60f;
        private const float RowX = 6f, RowW = ColW - 22f;
        private const float IconX = 18f, IconSize = 52f;
        private const float TextX = 82f, TextW = 292f;
        private const float MidX = 384f, MidW = 204f;
        private const float ButtonW = 140f, ButtonH = 52f, ButtonX = ColW - 30f - ButtonW;
        private const float ControlH = 34f;

        /// <summary>The fallback price rules before the content is loaded (never in a running game).</summary>
        private static readonly MarketRules NoRules = new MarketRules();

        /// <summary>The market's rules (the stock factors the previews use).</summary>
        private MarketRules Rules => Game?.Content?.Market?.Rules ?? NoRules;

        /// <summary>The top of text line <paramref name="slot"/> (0 = name, 1 = counts, 2 = mark / controls) in a row at y.</summary>
        private static float LineTop(float y, int slot) => y + (slot == 0 ? 8f : slot == 1 ? 40f : 70f);

        /// <summary>A row's backing panel and the good's picture (an item's icon, or the named UI icon when
        /// <paramref name="uiIcon"/> is given — a blueprint).</summary>
        private void AddRowFrame(Transform rows, float y, float inner, string item, string uiIcon = null)
        {
            UiKit.AddPanel(rows, RowX, y, RowW, inner, RowCol);
            float iconY = y + (inner - IconSize) * 0.5f;
            if (uiIcon != null)
            {
                UiKit.AddIcon(rows, IconX, iconY, IconSize, uiIcon);
                return;
            }

            // #4076: the item's icon, or the block's in-game texture for ores and blocks; no picture (the atlas not ready on a
            // very early open) leaves the gap, so the names stay aligned.
            var icon = UiKit.AddIconSprite(rows, IconX, iconY, IconSize, IconResolver.Resolve(item, Game), IconResolver.Tint(item, Game));
            if (icon != null)
            {
                BioIcons.SyncBadge(icon, item);
            }
        }

        /// <summary>One line of the left block, shrunk to stay on its row.</summary>
        private static Text AddRowText(Transform rows, float y, int slot, string text, int size, Color color, FontStyle style = FontStyle.Normal)
        {
            float h = slot == 0 ? 28f : 24f;
            var label = UiKit.AddText(rows, TextX, LineTop(y, slot), TextW, h, text, size, color, TextAnchor.MiddleLeft, style);
            UiKit.FitLabelSingleLine(label, TextW, Mathf.Min(size, 11), size);
            return label;
        }

        /// <summary>One line of the middle block (the sum, the struck-out price or the rate).</summary>
        private static Text AddMidText(Transform rows, float y, int slot, int size, Color color, FontStyle style = FontStyle.Normal)
            => UiKit.AddText(rows, MidX, LineTop(y, slot), MidW, slot == 0 ? 28f : 24f, string.Empty, size, color, TextAnchor.MiddleLeft, style);

        /// <summary>Sets a middle line's text and keeps it on its row.</summary>
        private static void SetMidText(Text label, string text, int size)
        {
            label.text = text;
            UiKit.FitLabelSingleLine(label, MidW, Mathf.Min(size, 11), size);
        }

        /// <summary>A quiet mark under the name: the day's trend, sold out, sought …</summary>
        private void AddMark(Transform rows, float y, string key, Color color)
        {
            if (!string.IsNullOrEmpty(key))
            {
                AddRowText(rows, y, 2, L(key), 15, color, FontStyle.Italic);
            }
        }

        /// <summary>The row's button, centred on the right; off (greyed) when <paramref name="onClick"/> is null.</summary>
        private static Button AddRowButton(Transform rows, float y, float inner, string label, System.Action onClick)
        {
            var btn = UiKit.AddButton(rows, ButtonX, y + (inner - ButtonH) * 0.5f, ButtonW, ButtonH, label, onClick);
            if (onClick == null)
            {
                Disable(btn);
            }

            return btn;
        }

        /// <summary>A small button of a quantity control (− / + / Max, 1 / 10 / All): the glyph centred (<see cref="UiKit.AddFitButton"/>).</summary>
        private static Button AddSmallButton(Transform rows, float x, float y, float w, string label, System.Action onClick)
            => UiKit.AddFitButton(rows, x, LineTop(y, 2), w, ControlH, label, onClick);

        /// <summary>The line through a struck-out price: as wide as the text, through its middle; hidden when there is none.</summary>
        private static Image AddStrike(Transform rows, float y)
        {
            var strike = UiKit.AddImage(rows, MidX, LineTop(y, 1) + 12f, 1f, 2f, UiKit.SolidSprite, StruckCol);
            strike.gameObject.SetActive(false);
            return strike;
        }

        /// <summary>Shows <paramref name="text"/> struck out (the full price beside the reduced one), or hides both when empty.</summary>
        private static void SetStruck(Text label, Image strike, string text)
        {
            label.text = text;
            strike.gameObject.SetActive(text.Length > 0);
            if (text.Length > 0)
            {
                float w = Mathf.Min(UiKit.MeasureWidth(text, label.fontSize, label.fontStyle), MidW);
                var rt = (RectTransform)strike.transform;
                rt.sizeDelta = new Vector2(w, rt.sizeDelta.y);
            }
        }
    }
}
