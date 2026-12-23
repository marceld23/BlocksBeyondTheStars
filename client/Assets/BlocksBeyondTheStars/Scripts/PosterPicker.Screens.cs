// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The screen dialog (#4337): the photo picker with two tabs, "Channel | Photo". Place with a flat or a holo screen in
    /// hand opens it for a new screen (<see cref="OpenScreen(string, Vector3i, int, int, int)"/>); E at a hung screen opens
    /// it for that screen (<see cref="OpenScreen(string, NetPoster)"/>) — to switch the channel, show another photo, or take
    /// it down. The channel tab lists the five built-in channels with a moving preview; the photo tab is the poster
    /// picker's list. Where photos are off (the poster rule) the photo tab says so and channels still work. A wall screen
    /// takes one of the six poster sizes; a standing holo screen and a hung screen keep theirs.
    /// <para>The server checks the rule, the place, the owner and the caps again — nothing here decides.</para>
    /// </summary>
    public sealed partial class PosterPicker
    {
        private const float TabW = 220f, TabH = 48f;

        private int _screenStyle; // 0: a poster; else the ScreenStyles of the screen being put up or changed
        private int _screenDir;
        private NetPoster _screen; // the hung screen being changed (null: a new one)
        private bool _screenEditable;
        private bool _photoTab;
        private string _channel = ScreenChannels.Clock;
        private readonly List<(string Channel, Image Card, Color Normal)> _channelCards = new List<(string Channel, Image Card, Color Normal)>();
        private Texture2D _channelTexture;
        private ScreenChannelInput _previewInput;
        private float _previewAt;

        private bool IsScreenMode => _screenStyle != 0;

        private bool StandingScreen => SignFormat.IsStanding(_face);

        /// <summary>The size cannot change: a hung screen keeps its own, a standing holo screen is 1 × 1.</summary>
        private bool ScreenSizeFixed => _screen != null || StandingScreen;

        /// <summary>Photos on screens follow the poster rule; an older server without the rule knows no photo screens.</summary>
        private bool PhotosLocked => Game?.Rules == null || string.IsNullOrEmpty(Game.Rules.Posters) || !Game.Rules.PostersAllowed;

        /// <summary>Opens the dialog for a new screen of <paramref name="style"/> (<see cref="ScreenStyles"/>) on face
        /// <paramref name="face"/> of <paramref name="backing"/> — a wall face, or 0 for a standing holo screen looking along
        /// <paramref name="dir"/>. <paramref name="frame"/> as for a poster.</summary>
        public void OpenScreen(string frame, Vector3i backing, int face, int dir, int style)
        {
            if (IsOpen || Game == null || !ScreenStyles.IsValid(style))
            {
                return;
            }

            _screen = null;
            _screenStyle = style;
            _screenDir = dir;
            _screenEditable = true;
            _photoTab = false;
            _size = SignFormat.IsStanding(face) ? 0 : _size;
            OpenScreenDialog(frame, backing, face);
        }

        /// <summary>Opens the dialog for the hung <paramref name="screen"/> of <paramref name="frame"/>: its owner and the
        /// admins change it; anybody sees what it shows and may try "Take down" (the server decides).</summary>
        public void OpenScreen(string frame, NetPoster screen)
        {
            if (IsOpen || Game == null || screen == null || !ScreenStyles.IsValid(screen.Style))
            {
                return;
            }

            _screen = screen;
            _screenStyle = screen.Style;
            _screenDir = screen.Dir;
            _screenEditable = ClientPosters.MayChange(screen, Game.PlayerName, Game.Network?.HasAdminView == true);
            _photoTab = string.IsNullOrEmpty(screen.Text) && !PhotosLocked;
            _channel = ScreenChannels.IsKnown(screen.Text) ? screen.Text : _channel;
            _size = Math.Max(0, IndexOfSize(screen.W, screen.H));
            OpenScreenDialog(frame, new Vector3i(screen.X, screen.Y, screen.Z), screen.Face);
        }

        private void OpenScreenDialog(string frame, Vector3i backing, int face)
        {
            _frame = frame ?? string.Empty;
            _backing = backing;
            _face = face;
            _epoch = Game.WorldEpoch;
            _store = PhotoStore.Open(Game.WorldSeed);
            _photo = _store.Entries.Count > 0 ? _store.Entries[0].File : string.Empty;
            _previewInput = PosterView.ReadChannelInput(Game);
            CreateCanvasNow();
            SetMenuOwned(true);
            Build();
            PlayOpenEffect();
            ShowSelection();
        }

        private static int IndexOfSize(int w, int h)
        {
            for (int i = 0; i < PosterFormat.Sizes.Count; i++)
            {
                if (PosterFormat.Sizes[i].W == w && PosterFormat.Sizes[i].H == h)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>The screen dialog's layout: the title with the two tabs beside it, the tab's list on the left, the sizes and
        /// the preview on the right, the buttons at the bottom. A stranger sees what the screen shows and "Take down".</summary>
        private void BuildScreenDialog()
        {
            var panel = AddModal(DialogX, DialogY, DialogW, DialogH);
            bool holo = _screenStyle == ScreenStyles.Holo;
            string title = _screen == null
                ? L(holo ? "ui.screen.title_new_holo" : "ui.screen.title_new_flat")
                : L(holo ? "ui.screen.title_holo" : "ui.screen.title_flat");
            var head = UiKit.AddText(panel, 32f, 22f, DialogW - 64f - (2f * (TabW + 12f)), 44f, title, 28, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            UiKit.FitLabel(head, 16, 28);
            string sub = _screen == null ? L("ui.screen.hint") : L("ui.sign.by").Replace("{0}", _screen.Owner ?? string.Empty);
            var hint = UiKit.AddText(panel, 32f, 68f, DialogW - 64f, 36f, sub, 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            UiKit.FitLabel(hint, 12, 17);

            if (!_screenEditable)
            {
                BuildScreenInfo(panel);
                BuildScreenButtons(panel);
                return;
            }

            float tabX = DialogW - 32f - (2f * TabW) - 12f;
            var channelTab = UiKit.AddButton(panel, tabX, 22f, TabW, TabH, L("ui.screen.tab_channel"), () => SwitchTab(photo: false));
            var photoTab = UiKit.AddButton(panel, tabX + TabW + 12f, 22f, TabW, TabH, L("ui.screen.tab_photo"), () => SwitchTab(photo: true));
            UiKit.StyleTier(channelTab, _photoTab ? ButtonTier.Secondary : ButtonTier.Primary);
            UiKit.StyleTier(photoTab, _photoTab ? ButtonTier.Primary : ButtonTier.Secondary);

            if (_photoTab)
            {
                BuildPhotoTab(panel);
            }
            else
            {
                BuildChannelList(panel);
            }

            if (!ScreenSizeFixed)
            {
                BuildSizes(panel);
            }

            BuildPreview(panel);
            BuildScreenButtons(panel);
        }

        /// <summary>The photo tab: the photo list — or, where photos are off, why; or how to take a first photo.</summary>
        private void BuildPhotoTab(Transform panel)
        {
            string reason = PhotosLocked ? L("ui.screen.photo_locked")
                : _store.Entries.Count == 0 ? HudUi.ExpandKeyTokens(Game.Localizer, L("ui.poster.no_photos"))
                : null;
            if (reason == null)
            {
                BuildPhotoList(panel);
                return;
            }

            var text = UiKit.AddText(panel, ListX, ListY + 20f, ListW, 300f, reason, 20, UiKit.TextCol, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>The five channels as big cards, each with its name.</summary>
        private void BuildChannelList(Transform panel)
        {
            float y = ListY;
            foreach (string channel in ScreenChannels.All)
            {
                string key = channel;
                var card = UiKit.AddButton(panel, ListX, y, ListW - 16f, CardH, L(ScreenChannels.NameKey(channel)), () => PickChannel(key));
                var image = card.GetComponent<Image>();
                _channelCards.Add((channel, image, image != null ? image.color : Color.white));
                y += CardPitch;
            }
        }

        /// <summary>A stranger's view: what the screen shows, in one line.</summary>
        private void BuildScreenInfo(Transform panel)
        {
            string shows = string.IsNullOrEmpty(_screen.Text) ? L("ui.screen.shows_photo")
                : L("ui.screen.shows").Replace("{0}", L(ScreenChannels.NameKey(_screen.Text)));
            var text = UiKit.AddText(panel, 32f, ListY + 20f, DialogW - 64f, 200f, shows, 24, UiKit.TextCol, TextAnchor.UpperLeft);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private void BuildScreenButtons(Transform panel)
        {
            float x = PreviewX;
            if (_screenEditable)
            {
                string confirm = _screen == null ? L("ui.poster.hang") : L("ui.sign.save");
                UiKit.AddTierButton(panel, x, ButtonsY, 300f, ButtonH, confirm, ConfirmScreen, ButtonTier.Primary);
                x += 316f;
            }

            if (_screen != null)
            {
                UiKit.AddTierButton(panel, _screenEditable ? x : 32f, ButtonsY, 260f, ButtonH, L("ui.sign.take_down"), TakeDownScreen, ButtonTier.Secondary);
            }

            UiKit.AddTierButton(panel, DialogW - 32f - 260f, ButtonsY, 260f, ButtonH, L(_screenEditable ? "ui.sign.cancel" : "ui.sign.close"), () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        /// <summary>Switches the tab: the dialog is built again (shape A), the choices kept.</summary>
        private void SwitchTab(bool photo)
        {
            if (!IsOpen || _photoTab == photo)
            {
                return;
            }

            _photoTab = photo;
            DestroyOverlay();
            ForgetWidgets();
            Build();
            ShowSelection();
        }

        private void PickChannel(string channel)
        {
            _channel = channel;
            ShowSelection();
        }

        /// <summary>The channel tab's selection: the chosen card and size marked, the channel drawn into the preview.</summary>
        private void ShowChannelSelection()
        {
            foreach (var (channel, card, normal) in _channelCards)
            {
                if (card != null)
                {
                    card.color = channel == _channel ? UiKit.Cyan : normal;
                }
            }

            for (int i = 0; i < _sizeButtons.Count; i++)
            {
                if (_sizeButtons[i] != null)
                {
                    UiKit.StyleTier(_sizeButtons[i], i == _size ? ButtonTier.Primary : ButtonTier.Secondary);
                }
            }

            DrawChannelPreview();
        }

        /// <summary>Draws the chosen channel for the chosen size into the preview — again four times a second while the tab
        /// is open (still with "fewer effects"), so a fireplace moves before it goes up.</summary>
        private void DrawChannelPreview()
        {
            if (_preview == null)
            {
                return;
            }

            var (cw, ch) = PosterFormat.Sizes[_size];
            var (pw, ph) = ScreenChannelArt.PixelSize(cw, ch);
            if (_channelTexture == null || _channelTexture.width != pw || _channelTexture.height != ph)
            {
                FreeChannelPreview();
                _channelTexture = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            }

            var rgba = new byte[pw * ph * 4];
            int bucket = FxKit.ReducedEffects ? 0 : (int)(Time.unscaledTime * ScreenChannelArt.FramesPerSecond);
            ScreenChannelArt.Draw(_channel, bucket, _previewInput, rgba, pw, ph);
            _channelTexture.LoadRawTextureData(rgba);
            _channelTexture.Apply(false);
            _previewAt = Time.unscaledTime + (1f / ScreenChannelArt.FramesPerSecond);

            float scale = Mathf.Min(PreviewW / cw, PreviewH / ch);
            float w = cw * scale, h = ch * scale;
            UiKit.Place(_preview.gameObject, PreviewX + ((PreviewW - w) * 0.5f), PreviewY + ((PreviewH - h) * 0.5f), w, h);
            _preview.texture = _channelTexture;
            _preview.color = Color.white;
        }

        /// <summary>Called every frame while open: the channel preview's next frame.</summary>
        private void TickScreenPreview()
        {
            if (IsScreenMode && _screenEditable && !_photoTab && !FxKit.ReducedEffects && Time.unscaledTime >= _previewAt)
            {
                DrawChannelPreview();
            }
        }

        /// <summary>"Hang up" / "Save": a new screen at the anchor around the aimed face (or on the block it stands on), a hung
        /// one's new channel (the edit) or new photo (a placement on itself). Without room the dialog stays open.</summary>
        private void ConfirmScreen()
        {
            var net = Game?.Network;
            if (!IsOpen || net == null)
            {
                return;
            }

            if (_photoTab && (PhotosLocked || _picture == null))
            {
                SetStatus(PhotosLocked ? L("ui.screen.photo_locked") : L("ui.screen.pick_photo"));
                return;
            }

            var (w, h) = PosterFormat.Sizes[_size];
            string channel = _photoTab ? string.Empty : _channel;
            if (_screen != null)
            {
                if (!_photoTab && _channel != _screen.Text)
                {
                    net.SendEditSign(_frame, _screen.Id, _channel, 0);
                }
                else if (_photoTab)
                {
                    net.SendPlaceScreen(_frame, _screen.X, _screen.Y, _screen.Z, _screen.Face, _screen.Dir, _screen.Style, _screen.W, _screen.H, string.Empty, _picture);
                }

                Game.MarkMenuInputHandled();
                Close();
                return;
            }

            Vector3i? anchor = StandingScreen
                ? (Game.SignFits(_frame, _backing, _face) ? _backing : (Vector3i?)null)
                : Game.FitPoster(_frame, _backing, _face, w, h);
            if (anchor == null)
            {
                string noRoom = L("ui.screen.no_room");
                SetStatus(noRoom);
                Game.ShowMessage(noRoom);
                return;
            }

            var a = anchor.Value;
            net.SendPlaceScreen(_frame, a.X, a.Y, a.Z, _face, _screenDir, _screenStyle, w, h, channel, _photoTab ? _picture : null);
            Game.MarkMenuInputHandled();
            Close();
        }

        private void TakeDownScreen()
        {
            if (_screen != null)
            {
                Game?.Network?.SendRemovePoster(_frame, _screen.Id);
            }

            Game?.MarkMenuInputHandled();
            Close();
        }

        private void SetStatus(string text)
        {
            if (_status != null)
            {
                _status.text = text;
            }
        }

        /// <summary>Forgets the widgets of the destroyed layout (a rebuild, or the dialog closing).</summary>
        private void ForgetWidgets()
        {
            _cards.Clear();
            _sizeButtons.Clear();
            _channelCards.Clear();
            _frameButtons.Clear();
            _previewFrame = null;
            _preview = null;
            _status = null;
        }

        private void FreeChannelPreview()
        {
            if (_channelTexture != null)
            {
                Destroy(_channelTexture);
            }

            _channelTexture = null;
        }

        /// <summary>Leaves screen mode (the dialog closed): the next Place with a blank poster opens the plain picker.</summary>
        private void ResetScreenMode()
        {
            FreeChannelPreview();
            _channelCards.Clear();
            _screenStyle = 0;
            _screen = null;
            _previewInput = null;
        }
    }
}
