// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// How a mark on the planet map looks: an icon on a dark disc, or a name. Each is built once and handed to the map with its
    /// place in the world (<see cref="PlanetMapView.Add"/>); from then on the map moves it.
    /// </summary>
    public sealed partial class WorldMap
    {
        /// <summary>A map marker: a generated HUD ICON when one exists (uGUI icon pass), else the unicode
        /// glyph as fallback — both tinted with the marker colour, drawn on a dark backing disc so the
        /// marker separates from the terrain texture (#592). The icons are pure WHITE ink, so the tint
        /// renders exactly the marker colour (the old cyan-ink set multiplied red tints into grey).
        /// <paramref name="pinned"/>: its size on the map's border while the place is outside; 0 = not shown there.</summary>
        private PlanetMapView.Mark Marker(float wx, float wz, float size, Color color, string glyph, string icon = null, float pinned = 0f, float upTo = 0f)
        {
            size *= MarkerScale;

            // Anchor object at the map spot; the disc + icon are children so a caller can rotate the
            // graphic (player heading) without the anchor moving.
            var go = new GameObject("Marker", typeof(RectTransform));
            go.transform.SetParent(_view.Marks, false);
            var rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);

            float d = size * 1.3f;
            var disc = UiKit.AddImage(go.transform, -(d - size) / 2f, -(d - size) / 2f, d, d, UiKit.DiscSprite, DiscCol);
            disc.raycastTarget = false;

            var mark = new PlanetMapView.Mark
            {
                Rt = rt,
                X = wx,
                Z = wz,
                PinnedScale = pinned * MarkerScale / size,
                UpTo = upTo,
                Graphic = MarkerFace(go.transform, size, color, glyph, icon),
            };
            _view.Add(mark);
            return mark;
        }

        /// <summary>The icon, or the letter without one. It turns about its middle.</summary>
        private static Graphic MarkerFace(Transform parent, float size, Color color, string glyph, string icon)
        {
            var sprite = icon != null ? UiKit.Icon(icon) : null;
            var go = new GameObject(sprite != null ? "Icon" : "Glyph", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (sprite != null)
            {
                var img = go.AddComponent<Image>();
                img.sprite = sprite;
                img.color = color;
                img.raycastTarget = false;
                return img;
            }

            var t = go.AddComponent<Text>();
            t.font = UiKit.Font;
            t.text = glyph;
            t.fontSize = Mathf.RoundToInt(size);
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Draws a small text label centred just below a marker's world position (beacon names).</summary>
        private void MarkerLabel(float wx, float wz, string text, Color color, float upTo = 0f)
        {
            var go = new GameObject("MarkerLabel", typeof(RectTransform));
            go.transform.SetParent(_view.Marks, false);
            var rt = go.GetComponent<RectTransform>();
            rt.pivot = new Vector2(0.5f, 1f);            // hang the text below the glyph
            rt.anchoredPosition = new Vector2(0f, -20f * MarkerScale); // clears the bigger #592 markers
            rt.sizeDelta = new Vector2(140f, 18f);
            var t = go.AddComponent<Text>();
            t.font = UiKit.Font;
            t.text = text;
            t.fontSize = 14;
            t.color = color;
            t.alignment = TextAnchor.UpperCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            _view.Add(new PlanetMapView.Mark { Rt = rt, X = wx, Z = wz, Label = t, UpTo = upTo });
        }

        /// <summary>Draws a landing-pad glyph (item 38). In view → at its true spot; out of view → pinned to the
        /// map border in the pad's direction (smaller + dimmer), so a far pad is still findable on the local map.</summary>
        private void PadMarker(float wx, float wz, Color color)
        {
            var mark = Marker(wx, wz, 32f, color, "⊕", "map_pad", pinned: 22f);
            mark.Fade = mark.Rt.gameObject.AddComponent<CanvasGroup>();
            _view.Move(mark, wx, wz);
        }
    }
}
