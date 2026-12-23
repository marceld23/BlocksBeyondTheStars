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
    /// The photo picker (#4143): Place with a blank poster on a wall opens it. Left the photos of this world from the local
    /// gallery (<see cref="PhotoStore"/>, newest first), on the right the six sizes and a preview of the ENCODED picture —
    /// the very pixels the wall will show, point-filtered, so nobody is surprised by the pixel look. "Hang up" finds where
    /// the poster fits around the aimed face (<see cref="GameBootstrap.FitPoster"/>) and sends the intent; the server checks
    /// everything again.
    /// <para>
    /// A modal panel of shape A (build on open, destroy on close; docs/developer/UI_PANELS.md). It frees the cursor and
    /// pauses on-foot control like every panel, but never holds the singleplayer world: a held world's server would drop
    /// the intent. A photo is encoded once per (photo, size) choice, never per frame — a full-HD photo takes some
    /// milliseconds.
    /// </para>
    /// <para>With a flat or holo screen in hand the same panel is the screen dialog (#4337, <c>PosterPicker.Screens.cs</c>):
    /// a channel tab beside the photo tab. With a photo frame in hand it has a row of four frames more (#4584,
    /// <c>PosterPicker.Frames.cs</c>).</para>
    /// </summary>
    public sealed partial class PosterPicker : UiPanel
    {
        /// <summary>The newest photos the list shows: every card holds its photo as a texture (the gallery's thumbnails are
        /// the full pictures), so an endless list would cost an endless amount of memory.</summary>
        private const int MaxPhotos = 24;

        private const float DialogX = 260f, DialogY = 90f, DialogW = 1400f, DialogH = 900f;
        private const float ListX = 32f, ListY = 116f, ListW = 500f, ListH = 680f, CardH = 104f, CardPitch = 112f;
        private const float SizesY = 116f, SizeH = 52f;
        private const float PreviewX = 572f, PreviewY = 188f, PreviewW = 796f, PreviewH = 580f;
        private const float ButtonsY = 820f, ButtonH = 52f;

        private readonly List<(string File, Image Card, Color Normal)> _cards = new List<(string File, Image Card, Color Normal)>();
        private readonly List<Button> _sizeButtons = new List<Button>();
        private string _frame = string.Empty;
        private Vector3i _backing;
        private int _face;
        private int _epoch;
        private PhotoStore _store;
        private string _photo = string.Empty;
        private int _size; // index into PosterFormat.Sizes — kept between opens, a player hangs a series in one size
        private PosterPicture _picture;
        private string _pictureKey = string.Empty;
        private Texture2D _previewTexture;
        private RawImage _preview;
        private Text _status;

        protected override string CanvasName => "PosterPicker";

        protected override int CanvasSortingOrder => 58; // the shelf of the other world dialogs (crate filter, beacon label)

        /// <summary>True while the picker is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>Opens the picker for the wall face <paramref name="face"/> of <paramref name="backing"/> in
        /// <paramref name="frame"/> (empty: the world; else the structure id of the player's landed ship, ship-local cells).</summary>
        public void Open(string frame, Vector3i backing, int face)
        {
            if (IsOpen || Game == null)
            {
                return;
            }

            _frame = frame ?? string.Empty;
            _backing = backing;
            _face = face;
            _epoch = Game.WorldEpoch;
            _store = PhotoStore.Open(Game.WorldSeed);
            _photo = _store.Entries.Count > 0 ? _store.Entries[0].File : string.Empty;
            CreateCanvasNow();
            SetMenuOwned(true); // frees the cursor and pauses control — the world itself keeps running (no WorldHold)
            Build();
            PlayOpenEffect();
            ShowSelection();
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            if (Game == null || Game.WorldEpoch != _epoch)
            {
                Close(); // the world changed under the open picker: its wall is gone
                return;
            }

            if (CancelPressed())
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                Close();
                return;
            }

            TickScreenPreview(); // #4337: the channel preview moves (PosterPicker.Screens.cs)
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
            }

            FreePreview();
            _store?.UnloadTextures(); // the thumbnails are full photos — not kept past the dialog
            _store = null;
            ForgetWidgets();
            ResetScreenMode(); // #4337
            _framing = false; // #4584: the next blank poster opens the plain picker
            _picture = null;
            _pictureKey = string.Empty;
        }

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        private void Build()
        {
            if (IsScreenMode)
            {
                BuildScreenDialog(); // #4337: the screen dialog (PosterPicker.Screens.cs)
                return;
            }

            var panel = AddModal(DialogX, DialogY, DialogW, DialogH);
            var head = UiKit.AddText(panel, 32f, 22f, DialogW - 64f, 44f, L(_framing ? "ui.photo_frame.title" : "ui.poster.title"), 28, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            var hint = UiKit.AddText(panel, 32f, 68f, DialogW - 64f, 36f, L(_framing ? "ui.photo_frame.hint" : "ui.poster.hint"), 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(hint, 12, 17);

            if (_store.Entries.Count == 0)
            {
                var none = UiKit.AddText(panel, 32f, ListY + 40f, DialogW - 64f, 200f,
                    HudUi.ExpandKeyTokens(Game.Localizer, L("ui.poster.no_photos")), 22, UiKit.TextCol, TextAnchor.UpperCenter);
                none.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            else
            {
                BuildPhotoList(panel);
                BuildSizes(panel);
                BuildFrameStyles(panel); // #4584
                BuildPreview(panel);
                UiKit.AddTierButton(panel, PreviewX, ButtonsY, 320f, ButtonH, L("ui.poster.hang"), Hang, ButtonTier.Primary);
            }

            UiKit.AddTierButton(panel, DialogW - 32f - 260f, ButtonsY, 260f, ButtonH, L("ui.poster.cancel"), () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        /// <summary>The photos as a scrolling column of cards: the picture letter-boxed, the time it was taken.</summary>
        private void BuildPhotoList(Transform panel)
        {
            var content = UiKit.AddScrollViewport(panel, "PosterPhotos", ListX, ListY, ListW, ListH, out var scroll);
            UiKit.AddInlineScrollbar(scroll);
            float y = 0f;
            int shown = 0;
            foreach (var entry in _store.Entries)
            {
                if (shown++ >= MaxPhotos)
                {
                    break;
                }

                string file = entry.File;
                var card = UiKit.AddButton(content, 0f, y, ListW - 16f, CardH, string.Empty, () => Select(file, _size));
                AddPhoto(card.transform, 8f, 8f, 160f, CardH - 16f, _store.GetTexture(file));
                var when = UiKit.AddText(card.transform, 184f, 0f, ListW - 216f, CardH, TakenText(entry), 18, UiKit.TextCol, TextAnchor.MiddleLeft);
                when.raycastTarget = false;
                var image = card.GetComponent<Image>();
                _cards.Add((file, image, image != null ? image.color : Color.white));
                y += CardPitch;
            }

            content.sizeDelta = new Vector2(0f, y);
        }

        /// <summary>The six sizes, as "w × h" in block faces.</summary>
        private void BuildSizes(Transform panel)
        {
            float pitch = PreviewW / PosterFormat.Sizes.Count;
            for (int i = 0; i < PosterFormat.Sizes.Count; i++)
            {
                var (w, h) = PosterFormat.Sizes[i];
                int index = i;
                string label = string.Format(L("ui.poster.size"), w, h);
                _sizeButtons.Add(UiKit.AddButton(panel, PreviewX + (i * pitch), SizesY, pitch - 12f, SizeH, label, () => Select(_photo, index)));
            }
        }

        private void BuildPreview(Transform panel)
        {
            UiKit.AddPanel(panel, PreviewX, PreviewTop, PreviewW, PreviewRoom, new Color(0f, 0f, 0f, 0.35f));
            BuildPreviewFrame(panel); // #4584
            var go = new GameObject("PosterPreview", typeof(RectTransform));
            go.transform.SetParent(panel, false);
            UiKit.Place(go, PreviewX, PreviewTop, PreviewW, PreviewRoom);
            _preview = go.AddComponent<RawImage>();
            _preview.raycastTarget = false;
            _status = UiKit.AddText(panel, ListX, ButtonsY - 44f, ListW, 36f, string.Empty, 18, UiKit.DangerCol, TextAnchor.MiddleLeft);
            UiKit.FitLabel(_status, 12, 18);
        }

        private void Select(string file, int size)
        {
            _photo = file ?? string.Empty;
            _size = Mathf.Clamp(size, 0, PosterFormat.Sizes.Count - 1);
            ShowSelection();
        }

        /// <summary>Marks the chosen card and size, encodes the choice (once) and shows its pixels.</summary>
        private void ShowSelection()
        {
            if (IsScreenMode && (!_screenEditable || !_photoTab))
            {
                if (_screenEditable)
                {
                    ShowChannelSelection(); // #4337: the channel tab
                }

                return;
            }

            foreach (var (file, card, normal) in _cards)
            {
                if (card != null)
                {
                    card.color = file == _photo ? UiKit.Cyan : normal;
                }
            }

            for (int i = 0; i < _sizeButtons.Count; i++)
            {
                if (_sizeButtons[i] != null)
                {
                    UiKit.StyleTier(_sizeButtons[i], i == _size ? ButtonTier.Primary : ButtonTier.Secondary);
                }
            }

            MarkFrameStyle(); // #4584
            EncodeSelection();
            ShowPreview();
        }

        /// <summary>Turns the chosen photo into the chosen size — only when the choice changed.</summary>
        private void EncodeSelection()
        {
            string key = _photo + "|" + _size;
            if (_store == null || _photo.Length == 0 || key == _pictureKey)
            {
                return;
            }

            _pictureKey = key;
            _picture = null;
            FreePreview();
            if (_status != null)
            {
                _status.text = string.Empty;
            }

            var photo = _store.GetTexture(_photo);
            if (!PosterTextures.TryReadPhoto(photo, out byte[] pixels, out int bytesPerPixel))
            {
                if (_status != null)
                {
                    _status.text = L("ui.poster.photo_unreadable");
                }

                return;
            }

            var (w, h) = PosterFormat.Sizes[_size];
            _picture = PosterEncoder.Encode(pixels, photo.width, photo.height, bytesPerPixel, bottomUp: true, w, h);
            byte[] rgba = PosterDecoder.ToRgba32(_picture);
            if (rgba != null)
            {
                _previewTexture = PosterTextures.Create(rgba, w * PosterFormat.CellPixels, h * PosterFormat.CellPixels, mipmaps: false);
            }
        }

        /// <summary>The preview, letter-boxed to the poster's shape inside the preview box.</summary>
        private void ShowPreview()
        {
            if (_preview == null)
            {
                return;
            }

            var (w, h) = PosterFormat.Sizes[_size];
            float scale = Mathf.Min(PreviewW / w, PreviewRoom / h);
            float pw = w * scale, ph = h * scale;
            float px = PreviewX + ((PreviewW - pw) * 0.5f), py = PreviewTop + ((PreviewRoom - ph) * 0.5f);
            float rim = PlacePreviewFrame(px, py, pw, ph, scale); // #4584: 0 without a frame
            UiKit.Place(_preview.gameObject, px + rim, py + rim, pw - (2f * rim), ph - (2f * rim));
            _preview.texture = _previewTexture;
            _preview.color = _previewTexture != null ? Color.white : new Color(0.1f, 0.16f, 0.24f, 1f);
        }

        /// <summary>"Hang up": the anchor around the aimed face, then the intent. Without room the dialog stays open with the
        /// reason, so a smaller size can be tried.</summary>
        private void Hang()
        {
            if (_picture == null || Game == null)
            {
                return;
            }

            var anchor = Game.FitPoster(_frame, _backing, _face, _picture.W, _picture.H);
            if (anchor == null)
            {
                string noRoom = L("ui.poster.no_room");
                if (_status != null)
                {
                    _status.text = noRoom;
                }

                Game.ShowMessage(noRoom);
                return;
            }

            var a = anchor.Value;
            Game.Network?.SendPlacePoster(_frame, a.X, a.Y, a.Z, _face, _picture, _framing ? _photoFrame : PhotoFrameStyles.None);
            Close();
        }

        private void FreePreview()
        {
            if (_previewTexture != null)
            {
                Destroy(_previewTexture);
            }

            _previewTexture = null;
            if (_preview != null)
            {
                _preview.texture = null;
            }
        }

        /// <summary>A photo letter-boxed into a box (keeps its aspect), as the gallery shows it.</summary>
        private static void AddPhoto(Transform parent, float x, float y, float boxW, float boxH, Texture2D tex)
        {
            float w = boxW, h = boxH;
            if (tex != null && tex.width > 0 && tex.height > 0)
            {
                float aspect = (float)tex.width / tex.height;
                if (boxW / boxH > aspect)
                {
                    w = boxH * aspect;
                }
                else
                {
                    h = boxW / aspect;
                }
            }

            var go = new GameObject("Photo", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UiKit.Place(go, x + ((boxW - w) * 0.5f), y + ((boxH - h) * 0.5f), w, h);
            var image = go.AddComponent<RawImage>();
            image.texture = tex;
            image.color = tex != null ? Color.white : new Color(0.1f, 0.16f, 0.24f, 1f);
            image.raycastTarget = false;
        }

        private static string TakenText(PhotoStore.Entry e)
        {
            try
            {
                return new System.DateTime(e.TakenUtcTicks, System.DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            }
            catch (System.ArgumentException)
            {
                return string.Empty;
            }
        }
    }
}
