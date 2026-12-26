// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// Menus on a screen that is not 16:9. A menu canvas always holds the whole 1920×1080 layout (<see cref="CreateCanvas"/>) and
    /// gets the rest of the screen on top of that: more height on 16:10 (1920×1200), 3:2 (1920×1280) and 4:3 (1920×1440), more width
    /// on 21:9 (2520×1080). <see cref="Place"/> counts from the top left, so everything that should reach an edge says so here:
    /// <list type="bullet">
    /// <item><see cref="AddScreenFill"/> — a dim or backdrop that covers the screen whatever its shape;</item>
    /// <item><see cref="GrowDown"/> — a panel or list that gets longer on a taller screen;</item>
    /// <item><see cref="DockBottom"/> — a footer that stays at the bottom edge.</item>
    /// </list>
    /// All three work through anchors, so they follow a resized window by themselves, and on a 16:9 screen they change nothing.
    /// </summary>
    public static partial class UiKit
    {
        /// <summary>The size every menu is laid out in.</summary>
        public const float StageW = 1920f, StageH = 1080f;

        /// <summary>A dim or backdrop over the whole screen (<see cref="UiScreenFill"/>). Its rect is the 1920×1080 stage in the middle
        /// of <paramref name="parent"/>, which must be the canvas or fill it: what is parented to the fill keeps its 1920×1080
        /// coordinates and sits centred on a screen of any shape.</summary>
        public static UiScreenFill AddScreenFill(Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject("ScreenFill", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(StageW, StageH);
            rt.anchoredPosition = Vector2.zero;
            var fill = go.AddComponent<UiScreenFill>();
            fill.sprite = sprite;
            fill.color = color;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>Makes an element that was just laid out with <see cref="Place"/> keep its distance to the BOTTOM of its parent: it
        /// gets longer on a taller screen. The parent is full-screen, or a card that grows itself — then
        /// <paramref name="parentH"/> is the height the card was laid out with. Read the grown height from <c>rect</c>, not
        /// <c>sizeDelta</c>. Call it once after each <see cref="Place"/>, never on a button: it reads the top-left layout.</summary>
        public static RectTransform GrowDown(RectTransform rt, float parentH = StageH)
        {
            float x = rt.anchoredPosition.x, top = -rt.anchoredPosition.y, w = rt.sizeDelta.x, h = rt.sizeDelta.y;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(x, parentH - top - h);
            rt.offsetMax = new Vector2(x + w, -top);
            return rt;
        }

        /// <summary>Moves an element that was just laid out with <see cref="Place"/> along with the BOTTOM edge of its parent: a footer
        /// row stays a footer row on a taller screen. <paramref name="parentH"/> as for <see cref="GrowDown"/>.</summary>
        public static RectTransform DockBottom(RectTransform rt, float parentH = StageH)
        {
            float x = rt.anchoredPosition.x, top = -rt.anchoredPosition.y;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x, parentH - top); // the pivot is the top left corner
            return rt;
        }
    }
}
