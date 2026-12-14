// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The plate under the status toast (#3769). The toast was a bare outlined line at the top centre; the HUD draws over
    /// the name tags, so "This station is protected." ran straight through an NPC's name. It now sits on the same rounded
    /// dark plate with a light edge as the speech bubbles (<see cref="NpcBubbleFrame"/>), as wide as its text. #4384: and the
    /// box the text takes — a long message wraps, and the plate grows with its lines (<see cref="StatusToastLayout"/>).
    /// </summary>
    public sealed partial class HudUi
    {
        private Image _toastPlate;

        /// <summary>How much higher than the toast's line the plate is (half above, half below).</summary>
        private const float ToastPlatePad = 8f;

        /// <summary>Builds the plate — before the toast's text, so it draws behind it.</summary>
        private void BuildToastPlate(Transform root)
        {
            _toastPlate = UiKit.AddImage(root, (W - StatusToastLayout.LaneW) / 2f, StatusToastLayout.Top, StatusToastLayout.LaneW, StatusToastLayout.LineH,
                UiKit.PanelSprite, Color.white, Image.Type.Sliced);
            _toastPlate.gameObject.name = "ToastPlate";
            _toastPlate.gameObject.SetActive(false);
        }

        /// <summary>The toast lane's top edge: its own place, or under the taming card while that shows (#4385 — the card covered
        /// the message).</summary>
        private float ToastTop => _tamePanel != null && _tamePanel.activeSelf ? TameY + TameH + HudZones.Gap : StatusToastLayout.Top;

        /// <summary>
        /// Places the toast for the message it holds: centred in its lane, wrapped into lines of about the same length, the box
        /// growing downwards; a message longer than <see cref="StatusToastLayout.MaxLines"/> lines shrinks into the tallest box.
        /// On a touch device the lane narrows until it clears the controls beside it (<see cref="TouchHudLayout.ToastLane"/>).
        /// Ends a slide-in that is still running.
        /// </summary>
        private void PlaceToast()
        {
            var lane = TouchHudLayout.ToastLane(HudZones.Touch, W / 2f, ToastTop, StatusToastLayout.MaxH, StatusToastLayout.LaneW, StatusToastLayout.MinLaneW);
            _toast.enableAutoSizing = false; // measured at the full size
            _toast.fontSize = StatusToastLayout.FontSize;
            var box = StatusToastLayout.Fit(_toast.preferredWidth, lane.W, width => _toast.GetPreferredValues(width, H).y);
            if (box.Shrink)
            {
                _toast.fontSizeMax = StatusToastLayout.FontSize;
                _toast.fontSizeMin = StatusToastLayout.MinFontSize;
                _toast.enableAutoSizing = true;
            }

            UiTween.Kill(_toast.rectTransform);
            UiKit.Place(_toast.gameObject, lane.X + ((lane.W - box.Width) / 2f), lane.Y, box.Width, box.Height);
            _toastBasePos = _toast.rectTransform.anchoredPosition;
        }

        /// <summary>Every frame: the taming card opened or closed while a message is up — it moves out from under the card, or
        /// back to its place.</summary>
        private void FollowTamingCard()
        {
            if (_toastAge >= 0f && _toast != null && !Mathf.Approximately(_toastBasePos.y, -ToastTop))
            {
                PlaceToast();
            }
        }

        /// <summary>Every frame: the plate is up exactly while a toast is, centred on the toast's text (it follows the
        /// slide-in and the touch lane), as wide as the text and as high as its lines, and fades with it.</summary>
        private void SyncToastPlate()
        {
            if (_toastPlate == null || _toast == null)
            {
                return;
            }

            bool up = _toastAge >= 0f && !string.IsNullOrEmpty(_toast.text);
            if (_toastPlate.gameObject.activeSelf != up)
            {
                _toastPlate.gameObject.SetActive(up);
            }

            if (!up)
            {
                return;
            }

            var line = _toast.rectTransform;
            float w = NpcBubbleFrame.Plate(_toast.preferredWidth, line.rect.height, line.rect.width, StatusToastLayout.LineH).Width;
            var rt = _toastPlate.rectTransform;
            rt.anchorMin = line.anchorMin;
            rt.anchorMax = line.anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, line.rect.height + ToastPlatePad);
            rt.anchoredPosition = line.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - line.pivot, line.rect.size);
            _toastPlate.color = new Color(1f, 1f, 1f, _toastGroup != null ? _toastGroup.alpha : 1f);
        }
    }
}
