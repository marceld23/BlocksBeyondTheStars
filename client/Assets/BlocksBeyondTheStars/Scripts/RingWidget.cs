// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>A ring in the middle of the lower screen half that fills while the pilot keeps pushing, with a line under it
    /// (#4793). It only fills and empties: nothing of it pulses or flashes, so there is nothing to calm down.</summary>
    public sealed class RingWidget : MonoBehaviour
    {
        private const float Size = 72f;
        private const float BelowMiddle = 170f; // between the "land here" prompt and the flight instruments

        private Image _fill;
        private Text _text;

        /// <summary>Builds the hidden ring on a canvas; it goes with that canvas.</summary>
        public static RingWidget Create(Transform parent)
        {
            var go = new GameObject("PressRing", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = new Vector2(0f, -BelowMiddle);

            var ring = go.AddComponent<RingWidget>();
            AddImage(rt, "Ground", UiKit.DiscSprite, new Color(0.02f, 0.05f, 0.10f, 0.45f)); // readable over a bright planet
            AddImage(rt, "Track", SpaceTargetHud.RingSprite, new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, 0.28f));
            ring._fill = AddImage(rt, "Fill", SpaceTargetHud.RingSprite, new Color(UiKit.Cyan.r, UiKit.Cyan.g, UiKit.Cyan.b, 0.95f));
            ring._fill.type = Image.Type.Filled;
            ring._fill.fillMethod = Image.FillMethod.Radial360;
            ring._fill.fillOrigin = (int)Image.Origin360.Top;
            ring._fill.fillClockwise = true;
            ring._fill.fillAmount = 0f;

            ring._text = SpaceTargetFrame.NewText(rt, "Line", 18, TextAnchor.UpperCenter, new Vector2(620f, 26f));
            ring._text.color = UiKit.TextCol;
            ring._text.rectTransform.anchoredPosition = new Vector2(0f, -(Size * 0.5f) - 17f);
            go.SetActive(false);
            return ring;
        }

        /// <summary>Shows the ring filled to <paramref name="fill"/> (0 to 1).</summary>
        public void Show(float fill, string text)
        {
            _fill.fillAmount = Mathf.Clamp01(fill);
            if (_text.text != text)
            {
                _text.text = text;
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }

        private static Image AddImage(Transform parent, string name, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(Size, Size);
            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}
