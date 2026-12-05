// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using NUnit.Framework;
using UnityEngine;

namespace BlocksBeyondTheStars.Client.Tests.EditMode
{
    /// <summary>
    /// #4247 — the rows of a list built with <see cref="UiKit.AddScrollViewport"/> start where they are placed: the content
    /// is exactly as wide as its viewport, also after a caller sets its height. A new <see cref="RectTransform"/> is
    /// 100 × 100; the content used to keep that width on its stretch anchors, was 100 units wider than the viewport and hung
    /// every row 50 units out to the left — the trade screen's pictures and the start of the names were cut off. Measured
    /// with the real rects, on the trade screen's own list geometry.
    /// </summary>
    public sealed class ScrollViewportEditModeTests
    {
        private const float ColW = 770f;       // VendorTradeUI's column
        private const float ListTop = 156f;
        private const float ListH = 624f;
        private const float IconX = 18f;       // a trade row's picture

        [Test]
        public void TheContent_IsAsWideAsItsViewport_AndARowStartsWhereItIsPlaced()
        {
            var root = new GameObject("column", typeof(RectTransform));
            try
            {
                Assert.That(((RectTransform)root.transform).sizeDelta, Is.EqualTo(new Vector2(100f, 100f)),
                    "the premise of the bug: a new rect is 100 × 100");
                UiKit.Place(root, 0f, 0f, ColW, 880f);

                var content = UiKit.AddScrollViewport(root.transform, "Rows", 0f, ListTop, ColW, ListH, out var scroll);
                var viewport = scroll.viewport;
                AssertSameWidth(content, viewport, "as built");

                content.sizeDelta = new Vector2(0f, 1400f); // what the callers do: the height, with an x of 0
                AssertSameWidth(content, viewport, "after the height was set");
                Assert.That(content.rect.height, Is.EqualTo(1400f).Within(0.01f));

                var icon = new GameObject("icon", typeof(RectTransform));
                icon.transform.SetParent(content, false);
                UiKit.Place(icon, IconX, 6f, 56f, 56f);
                Assert.That(LeftIn(viewport, (RectTransform)icon.transform), Is.EqualTo(IconX).Within(0.01f),
                    "the row's picture starts inside the list, not 50 units to its left");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void AssertSameWidth(RectTransform content, RectTransform viewport, string when)
        {
            Assert.That(content.rect.width, Is.EqualTo(viewport.rect.width).Within(0.01f), when);
            Assert.That(content.offsetMin.x, Is.EqualTo(0f).Within(0.01f), when);
            Assert.That(content.offsetMax.x, Is.EqualTo(0f).Within(0.01f), when);
        }

        /// <summary>The left edge of <paramref name="rect"/> in the viewport's own space, from the viewport's left edge.</summary>
        private static float LeftIn(RectTransform viewport, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return viewport.InverseTransformPoint(corners[0]).x - viewport.rect.xMin;
        }
    }
}
