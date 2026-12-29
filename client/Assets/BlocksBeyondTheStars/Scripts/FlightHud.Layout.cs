// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The widgets of the flight display and where they sit, in units of a 1920 × 1080 screen measured from the bottom: the landing
    /// line in the middle, the readings above it to the left, the keys in the right corner. The rings keep the place over the landing
    /// line (<see cref="RingWidget"/>), VEGA the left corner, the touch buttons both corners.
    /// </summary>
    public sealed partial class FlightHud
    {
        private const float LineW = 610f, LineH = 56f, LineY = 84f;
        private const float ReadingsW = 280f, ReadingsH = 100f, ReadingsLeft = -380f, ReadingsGap = 10f;
        private const float HintY = 12f, HintH = 36f, HintMargin = 24f;
        private const float VegaRight = 580f;                // the right edge of VEGA's panel at UI scale 1
        private const float MaxScale = 1.25f;                // larger, and the readings would reach the rings
        private const float ScaleTop = 14f, ScaleTall = 72f; // the small height scale
        private const float ScaleMetres = 400f;

        private static readonly Color Dark = new Color(0.02f, 0.05f, 0.10f, 0.62f); // readable over snow

        private readonly GameObject[] _signs = new GameObject[(int)FlightSymbol.Pad + 1];
        private GameObject _group;
        private RectTransform _readings;
        private RectTransform _pointer;
        private TMP_Text _height;
        private TMP_Text _speed;
        private RectTransform _line;
        private TMP_Text _lineLabel;
        private TMP_Text _hint;
        private (float Width, float Scale, float Inset) _placed;

        private void Build(Transform root)
        {
            _group = new GameObject("Display", typeof(RectTransform));
            _group.transform.SetParent(root, false);
            var all = _group.GetComponent<RectTransform>();
            all.anchorMin = Vector2.zero;
            all.anchorMax = Vector2.one;
            all.offsetMin = all.offsetMax = Vector2.zero;

            BuildReadings();
            _line = Block("Landing", LineW, LineH);
            _line.pivot = new Vector2(0.5f, 0f);
            _lineLabel = UiText.Add(_line, 58f, 4f, LineW - 72f, LineH - 8f, string.Empty, 27f, UiKit.TextCol, TextAnchor.MiddleCenter);
            _lineLabel.richText = false;
            UiText.Fit(_lineLabel, 16f);
            for (var symbol = FlightSymbol.Wait; symbol <= FlightSymbol.Pad; symbol++)
            {
                _signs[(int)symbol] = BuildSign(symbol);
            }

            _line.gameObject.SetActive(false);
            _hint = UiText.Add(_group.transform, 0f, 0f, 100f, HintH, string.Empty, 24f, UiKit.TextCol, TextAnchor.MiddleRight, look: UiText.Look.Outline);
            _hint.rectTransform.anchorMin = _hint.rectTransform.anchorMax = _hint.rectTransform.pivot = new Vector2(1f, 0f);
            UiText.Fit(_hint, 14f);
            _group.SetActive(false);
        }

        /// <summary>A dark plate that hangs on the middle of the lower screen edge.</summary>
        private RectTransform Block(string name, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(_group.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = Vector2.zero;
            rt.sizeDelta = new Vector2(w, h);
            UiHolo.AddPanel(rt, 0f, 0f, w, h, Dark).raycastTarget = false;
            return rt;
        }

        private void BuildReadings()
        {
            _readings = Block("Readings", ReadingsW, ReadingsH);
            UiKit.AddImage(_readings, 30f, ScaleTop, 2f, ScaleTall, UiKit.SolidSprite, UiKit.TextCol);
            foreach (float metres in new[] { 0f, 10f, 50f, 100f, 200f, ScaleMetres })
            {
                bool end = metres == 0f || metres == ScaleMetres;
                UiKit.AddImage(_readings, 30f, ScaleTop + ScaleTall * (1f - Share(metres)) - 1f, end ? 16f : 10f, 2f, UiKit.SolidSprite, UiKit.TextCol);
            }

            _pointer = UiKit.AddImage(_readings, 0f, 0f, 16f, 16f, UiKit.TriangleSprite, UiKit.Cyan).rectTransform;
            _pointer.pivot = new Vector2(0.5f, 0.5f);
            _pointer.localRotation = Quaternion.Euler(0f, 0f, -90f); // its tip on the scale
            _height = UiText.Add(_readings, 58f, 6f, ReadingsW - 68f, 48f, string.Empty, 36f, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            _speed = UiText.Add(_readings, 58f, 54f, ReadingsW - 68f, 38f, string.Empty, 29f, UiKit.TextCol);
            UiText.Fit(_height, 20f);
            UiText.Fit(_speed, 18f);
        }

        /// <summary>Where a height stands on the scale: the low ones, where it counts, take most of the room.</summary>
        private static float Share(float metres) => Mathf.Sqrt(Mathf.Clamp01(metres / ScaleMetres));

        private void PointAt(float metres) => _pointer.anchoredPosition = new Vector2(20f, -(ScaleTop + ScaleTall * (1f - Share(metres))));

        private void ShowLine(FlightSymbol symbol, string text)
        {
            bool show = text.Length > 0;
            if (_line.gameObject.activeSelf != show)
            {
                _line.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            if (_lineLabel.text != text)
            {
                _lineLabel.text = text;
            }

            for (int i = 1; i < _signs.Length; i++)
            {
                if (_signs[i].activeSelf != (i == (int)symbol))
                {
                    _signs[i].SetActive(i == (int)symbol);
                }
            }
        }

        /// <summary>Puts everything in its place for this screen; the player's UI scale counts up to <see cref="MaxScale"/>.</summary>
        private void Arrange()
        {
            float width = ((RectTransform)_canvas.transform).rect.width;
            float scale = Mathf.Min(UiKit.UserScale, MaxScale);
            float inset = HintMargin;
            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                inset = Mathf.Max(inset, TouchHudLayout.BrowserButtonInset(_canvas.scaleFactor, Screen.dpi / 96f)); // the page's fullscreen button
            }

            var place = (width, scale, inset);
            if (place.Equals(_placed))
            {
                return;
            }

            _placed = place;
            _line.localScale = _readings.localScale = Vector3.one * scale;
            _line.anchoredPosition = new Vector2(0f, LineY);
            float left = Mathf.Max(ReadingsLeft, VegaRight * UiKit.UserScale - width * 0.5f);
            _readings.anchoredPosition = new Vector2(left, LineY + LineH * scale + ReadingsGap);
            _hint.fontSizeMax = 24f * scale;
            _hint.rectTransform.sizeDelta = new Vector2(width - inset - HintMargin, HintH * scale);
            _hint.rectTransform.anchoredPosition = new Vector2(-inset, HintY);
        }

        /// <summary>One sign, drawn from lines and dots: the font has none of them.</summary>
        private GameObject BuildSign(FlightSymbol symbol)
        {
            var go = new GameObject(symbol.ToString(), typeof(RectTransform));
            go.transform.SetParent(_line, false);
            UiKit.Place(go, 10f, 8f, 40f, 40f);
            var at = go.transform;
            switch (symbol)
            {
                case FlightSymbol.Wait:
                    for (int i = 0; i < 3; i++)
                    {
                        UiKit.AddImage(at, 4f + i * 12f, 16f, 8f, 8f, UiKit.DiscSprite, UiKit.Cyan);
                    }

                    break;
                case FlightSymbol.Check:
                    Stroke(at, 7f, 21f, 16f, 31f, 6f, UiKit.Ok);
                    Stroke(at, 16f, 31f, 34f, 9f, 6f, UiKit.Ok);
                    break;
                case FlightSymbol.Legs: // a hull on two splayed legs
                    Stroke(at, 6f, 12f, 34f, 12f, 10f, UiKit.Ok);
                    Stroke(at, 13f, 16f, 8f, 32f, 4f, UiKit.Ok);
                    Stroke(at, 27f, 16f, 32f, 32f, 4f, UiKit.Ok);
                    Stroke(at, 3f, 33f, 13f, 33f, 4f, UiKit.Ok);
                    Stroke(at, 27f, 33f, 37f, 33f, 4f, UiKit.Ok);
                    break;
                case FlightSymbol.Cross:
                    Stroke(at, 9f, 9f, 31f, 31f, 6f, UiKit.Warn);
                    Stroke(at, 31f, 9f, 9f, 31f, 6f, UiKit.Warn);
                    break;
                default: // the pad of the map
                    var icon = UiKit.Icon("map_pad");
                    UiKit.AddImage(at, 2f, 2f, 36f, 36f, icon != null ? icon : SpaceTargetHud.RingSprite, UiKit.Cyan);
                    break;
            }

            go.SetActive(false);
            return go;
        }

        /// <summary>A straight line between two points of a sign, y down.</summary>
        internal static void Stroke(Transform parent, float x1, float y1, float x2, float y2, float thick, Color color)
        {
            float dx = x2 - x1, dy = y2 - y1;
            var rt = UiKit.AddImage(parent, 0f, 0f, Mathf.Sqrt(dx * dx + dy * dy) + thick * 0.5f, thick, UiKit.SolidSprite, color).rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2((x1 + x2) * 0.5f, -(y1 + y2) * 0.5f);
            rt.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
        }
    }
}
