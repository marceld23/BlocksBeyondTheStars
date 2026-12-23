// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The photo picker with a photo frame in hand (#4584): the poster dialog with one row more — the four frames
    /// (<see cref="PhotoFrameStyles"/>) — and the preview inside the chosen one, at the wall's own proportions.
    /// </summary>
    public sealed partial class PosterPicker
    {
        /// <summary>The row of frame buttons between the sizes and the preview, which starts lower for it.</summary>
        private const float FramesY = SizesY + SizeH + 12f, FramedPreviewY = FramesY + SizeH + 12f;

        private readonly List<Button> _frameButtons = new List<Button>();
        private bool _framing;
        private int _photoFrame = PhotoFrameStyles.Wood; // kept between opens, like the size
        private Image _previewFrame;

        private float PreviewTop => _framing ? FramedPreviewY : PreviewY;

        private float PreviewRoom => PreviewY + PreviewH - PreviewTop;

        /// <summary>Opens the picker for a photo in a frame; the parameters as for a poster.</summary>
        public void OpenFramed(string frame, Vector3i backing, int face)
        {
            if (IsOpen || Game == null)
            {
                return;
            }

            _framing = true;
            Open(frame, backing, face);
        }

        /// <summary>The four frames, each button with a patch of its colour.</summary>
        private void BuildFrameStyles(Transform panel)
        {
            if (!_framing)
            {
                return;
            }

            float pitch = PreviewW / PhotoFrameStyles.Count;
            for (int style = 1; style <= PhotoFrameStyles.Count; style++)
            {
                int pick = style;
                float x = PreviewX + ((style - 1) * pitch);
                var button = UiKit.AddButton(panel, x, FramesY, pitch - 12f, SizeH, L(PhotoFrameStyles.NameKey(style)), () => PickFrameStyle(pick));
                _frameButtons.Add(button);
                var label = button.GetComponentInChildren<Text>();
                if (label != null)
                {
                    UiKit.Place(label.gameObject, 14f, 0f, pitch - 12f - 14f - 46f, SizeH); // room for the patch beside it
                }

                var patch = UiKit.AddImage(panel, x + pitch - 12f - 40f, FramesY + 13f, 26f, 26f, UiKit.SolidSprite, PosterView.PhotoFrameColour(style));
                patch.raycastTarget = false;
            }
        }

        private void PickFrameStyle(int style)
        {
            _photoFrame = style;
            ShowSelection();
        }

        private void MarkFrameStyle()
        {
            for (int i = 0; i < _frameButtons.Count; i++)
            {
                if (_frameButtons[i] != null)
                {
                    UiKit.StyleTier(_frameButtons[i], i + 1 == _photoFrame ? ButtonTier.Primary : ButtonTier.Secondary);
                }
            }
        }

        /// <summary>The frame's bars as one rectangle behind the picture.</summary>
        private void BuildPreviewFrame(Transform panel)
        {
            if (!_framing)
            {
                return;
            }

            _previewFrame = UiKit.AddImage(panel, PreviewX, PreviewTop, PreviewW, PreviewRoom, UiKit.SolidSprite, Color.white);
            _previewFrame.raycastTarget = false;
        }

        /// <summary>Lays the frame under the preview's rectangle and returns how far the picture stands in from it (0 without
        /// a frame). <paramref name="scale"/> is one block face in pixels.</summary>
        private float PlacePreviewFrame(float x, float y, float w, float h, float scale)
        {
            if (_previewFrame == null)
            {
                return 0f;
            }

            UiKit.Place(_previewFrame.gameObject, x, y, w, h);
            _previewFrame.color = PosterView.PhotoFrameColour(_photoFrame);
            return PhotoFrameStyles.Rim * scale;
        }
    }
}
