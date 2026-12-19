// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The number on the main menu's Feedback button (#4471): how many of the player's own reports wait for them — a
    /// developer question left for later, or new developer lines not read yet (<see cref="FeedbackUi.PostboxAttention"/>).
    /// Nothing while none waits; otherwise an amber pill on the button's top right corner, the same pill as the Join in
    /// button's (<see cref="UiJoinInMark"/>). A click on the button then opens the form on its "My reports" tab.
    /// <para>Asks twice a second and redraws only when the number changed; the count itself is cached by
    /// <see cref="FeedbackUi"/> (it reads a small file). The number says it without a colour, so it holds under every
    /// colour-vision palette.</para>
    /// </summary>
    public sealed class UiPostboxMark : MonoBehaviour
    {
        private const float CheckSeconds = 0.5f;
        private const float PillH = 26f, PillRim = 2f, PillOut = 9f, PillUp = 12f;

        private static readonly Color PillInk = new Color(0.16f, 0.10f, 0.01f);
        private static readonly Color PillRimCol = new Color(0.01f, 0.03f, 0.07f);

        private readonly List<GameObject> _parts = new List<GameObject>();
        private Button _button;
        private float _buttonW;
        private int _count;
        private float _nextCheck;

        /// <summary>Puts the mark on the freshly built Feedback <paramref name="button"/> of width <paramref name="buttonW"/>.</summary>
        public static UiPostboxMark Attach(Button button, float buttonW)
        {
            if (button == null)
            {
                return null;
            }

            var mark = button.gameObject.AddComponent<UiPostboxMark>();
            mark._button = button;
            mark._buttonW = buttonW;
            mark.Show(FeedbackUi.PostboxAttention);
            return mark;
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + CheckSeconds;
                Show(FeedbackUi.PostboxAttention);
            }
        }

        /// <summary>Draws the pill for <paramref name="count"/> waiting reports; a no-op when that is what it shows already.</summary>
        public void Show(int count)
        {
            if (_button == null || count == _count)
            {
                return;
            }

            _count = count;
            Clear();
            if (count <= 0)
            {
                return;
            }

            string text = JoinInMark.CountLabel(count);
            Color amber = UiKit.Warn;
            float w = Mathf.Max(PillH, Mathf.Ceil(UiKit.MeasureWidth(text, 18)) + 14f);
            float x = _buttonW - w + PillOut;
            var rim = UiKit.AddImage(_button.transform, x - PillRim, -PillUp - PillRim, w + (2f * PillRim), PillH + (2f * PillRim),
                UiKit.PillSprite, PillRimCol, Image.Type.Sliced);
            var pill = UiKit.AddImage(_button.transform, x, -PillUp, w, PillH, UiKit.PillSprite, amber, Image.Type.Sliced);
            UiKit.AddText(pill.transform, 0f, 0f, w, PillH, text, 18, PillInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            rim.raycastTarget = false;
            pill.raycastTarget = false;
            _parts.Add(rim.gameObject);
            _parts.Add(pill.gameObject);
        }

        private void Clear()
        {
            foreach (var part in _parts)
            {
                if (part == null)
                {
                    continue;
                }

                part.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(part);
                }
                else
                {
                    DestroyImmediate(part);
                }
            }

            _parts.Clear();
        }
    }
}
