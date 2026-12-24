// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Posters;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The item frame dialog (#4338). Place with an item frame in hand on a wall or the top of a block opens it for a new
    /// frame (<see cref="OpenNew"/>): pick an item from the backpack (or none) and put the frame up. E at an own frame — or
    /// as an admin at anybody's — opens it for that frame (<see cref="OpenExisting"/>): put another item in (the old one
    /// comes back), take the item out, or take the frame down. Exactly one piece of the chosen item goes into the frame; a
    /// full inventory gets it back at the player's feet. Mouse, touch and the pad all work it: every slot and button is a
    /// plain button. A modal panel of shape A; the server checks everything again.
    /// </summary>
    public sealed class ItemFrameDialog : UiPanel
    {
        private const int Cols = 9;
        private const float Cell = 76f, Pitch = 84f;
        private const float DialogW = 32f + (Cols * Pitch) + 24f, DialogH = 860f;
        private const float DialogX = (1920f - DialogW) * 0.5f, DialogY = (1080f - DialogH) * 0.5f;
        private const float GridY = 176f, ButtonsY = DialogH - 84f, ButtonH = 56f;

        private string _frame = string.Empty;
        private Vector3i _anchor;
        private int _face;
        private int _dir;
        private NetPoster _itemFrame; // null while a new frame is being put up
        private string _chosen = string.Empty;
        private int _epoch;
        private bool _subscribed;
        private Text _shows;
        private readonly List<(string Item, Image Slot, Color Normal)> _slots = new List<(string Item, Image Slot, Color Normal)>();

        protected override string CanvasName => "ItemFrameDialog";

        protected override int CanvasSortingOrder => 58; // the shelf of the other world dialogs (sign screen, photo picker)

        /// <summary>True while the dialog is open (gameplay hotkeys stand down).</summary>
        public override bool IsOpen => IsBuilt;

        /// <summary>Opens the dialog for a new frame on face <paramref name="face"/> of <paramref name="anchor"/> in
        /// <paramref name="frame"/>: a wall face hangs it, face 0 stands it on a pedestal looking along <paramref name="dir"/>.</summary>
        public void OpenNew(string frame, Vector3i anchor, int face, int dir)
        {
            _itemFrame = null;
            _anchor = anchor;
            _face = face;
            _dir = dir;
            _chosen = string.Empty;
            Open(frame);
        }

        /// <summary>Opens the dialog for the hung <paramref name="itemFrame"/> of <paramref name="frame"/>.</summary>
        public void OpenExisting(string frame, NetPoster itemFrame)
        {
            if (itemFrame == null)
            {
                return;
            }

            _itemFrame = itemFrame;
            _chosen = itemFrame.Text ?? string.Empty;
            Open(frame);
        }

        private void Open(string frame)
        {
            if (IsOpen || Game == null)
            {
                return;
            }

            _frame = frame ?? string.Empty;
            _epoch = Game.WorldEpoch;
            if (!_subscribed && Game.Network != null)
            {
                Game.Network.InventoryUpdated += OnInventory;
                _subscribed = true;
            }

            CreateCanvasNow();
            SetMenuOwned(true); // frees the cursor and pauses control — the world itself keeps running (no WorldHold)
            Build();
            PlayOpenEffect();
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }

            if (Game == null || Game.WorldEpoch != _epoch)
            {
                Close(); // the world changed under the open dialog: its frame is gone
                return;
            }

            if (CancelPressed())
            {
                ConsumeMenuInput(); // this Esc is consumed — don't also pop the quit prompt (#413 N1)
                Close();
            }
        }

        /// <summary>The backpack changed (an item went in or came back): the grid follows.</summary>
        private void OnInventory(InventoryUpdate m)
        {
            if (IsOpen)
            {
                DestroyOverlay();
                Build();
            }
        }

        private void Close()
        {
            if (IsBuilt)
            {
                DestroyCanvas();
                SetMenuOwned(false);
            }

            if (_subscribed && Game?.Network != null)
            {
                Game.Network.InventoryUpdated -= OnInventory;
            }

            _subscribed = false;
            _slots.Clear();
            _shows = null;
            _itemFrame = null;
        }

        protected override void OnDestroy()
        {
            Close();
            base.OnDestroy();
        }

        private void Build()
        {
            _slots.Clear();
            var panel = AddModal(DialogX, DialogY, DialogW, DialogH);
            string title = L(_itemFrame == null ? "ui.item_frame.title_new" : "ui.item_frame.title");
            var head = UiKit.AddText(panel, 32f, 22f, DialogW - 64f, 44f, title, 28, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddOutline(head);
            string sub = _itemFrame == null ? L("ui.item_frame.hint") : L("ui.sign.by").Replace("{0}", _itemFrame.Owner ?? string.Empty);
            var hint = UiKit.AddText(panel, 32f, 68f, DialogW - 64f, 44f, sub, 17, UiKit.CyanDim, TextAnchor.MiddleLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.FitLabel(hint, 12, 17);
            _shows = UiKit.AddText(panel, 32f, 120f, DialogW - 64f, 40f, string.Empty, 20, UiKit.TextCol, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabel(_shows, 12, 20);

            BuildGrid(panel);
            BuildButtons(panel);
            ShowChoice();
        }

        /// <summary>The backpack as the crate screen shows it (nine wide, the quick-bar row last); a slot picks its item.</summary>
        private void BuildGrid(Transform panel)
        {
            int total = Game.PersonalSlots;
            int quick = Mathf.Min(Cols, total);
            int pack = Mathf.Max(0, total - quick);
            int packRows = (pack + Cols - 1) / Cols;
            for (int i = 0; i < total; i++)
            {
                // The quick bar's row comes last, like the inventory tab.
                int row = i < quick ? packRows : (i - quick) / Cols;
                int col = i < quick ? i : (i - quick) % Cols;
                string item = Game.ItemInSlot(i);
                var button = CrateUi.AddItemSlot(Game, panel, 32f + (col * Pitch), GridY + (row * Pitch), item, Game.CountInSlot(i), () => Choose(item));
                var image = button.GetComponent<Image>();
                if (!string.IsNullOrEmpty(item) && image != null)
                {
                    _slots.Add((item, image, image.color));
                }
            }
        }

        private void BuildButtons(Transform panel)
        {
            float x = 32f;
            bool shows = _itemFrame != null && !string.IsNullOrEmpty(_itemFrame.Text);
            string confirm = L(_itemFrame == null ? "ui.sign.put_up" : "ui.item_frame.put_in");
            UiKit.AddTierButton(panel, x, ButtonsY, 220f, ButtonH, confirm, Confirm, ButtonTier.Primary);
            x += 232f;
            if (shows)
            {
                UiKit.AddTierButton(panel, x, ButtonsY, 200f, ButtonH, L("ui.item_frame.take_out"), TakeOut, ButtonTier.Secondary);
                x += 212f;
            }

            if (_itemFrame != null)
            {
                UiKit.AddTierButton(panel, x, ButtonsY, 200f, ButtonH, L("ui.sign.take_down"), TakeDown, ButtonTier.Secondary);
            }

            UiKit.AddTierButton(panel, DialogW - 32f - 160f, ButtonsY, 160f, ButtonH, L("ui.sign.cancel"), () =>
            {
                Game?.MarkMenuInputHandled();
                Close();
            }, ButtonTier.Quiet, "btn_back");
        }

        private void Choose(string item)
        {
            _chosen = item ?? string.Empty;
            ShowChoice();
        }

        /// <summary>Marks the chosen item's slots and names what the frame will show.</summary>
        private void ShowChoice()
        {
            foreach (var (item, slot, normal) in _slots)
            {
                if (slot != null)
                {
                    slot.color = item == _chosen ? UiKit.Cyan : normal;
                }
            }

            if (_shows != null)
            {
                _shows.text = _chosen.Length == 0
                    ? L("ui.item_frame.shows_nothing")
                    : L("ui.item_frame.shows").Replace("{0}", ItemNames.Display(Game.Localizer, _chosen, null, seed => Game.Bio.SpeciesName(seed), Game.Network?.DoorLocks.NameOf));
            }
        }

        /// <summary>"Put up" (a new frame, with the chosen item or empty) / "Put in" (the chosen item into a hung frame).</summary>
        private void Confirm()
        {
            var net = Game?.Network;
            if (!IsOpen || net == null)
            {
                return;
            }

            if (_itemFrame == null)
            {
                int style = SignFormat.IsStanding(_face) ? ItemFrameStyles.Pedestal : ItemFrameStyles.Wall;
                net.SendPlaceItemFrame(_frame, _anchor.X, _anchor.Y, _anchor.Z, _face, _dir, style, _chosen);
            }
            else if (_chosen != (_itemFrame.Text ?? string.Empty) && _chosen.Length > 0)
            {
                net.SendEditSign(_frame, _itemFrame.Id, _chosen, 0);
            }

            Game.MarkMenuInputHandled();
            Close();
        }

        /// <summary>"Take out": the item comes back, the frame stays up empty.</summary>
        private void TakeOut()
        {
            if (_itemFrame != null)
            {
                Game?.Network?.SendEditSign(_frame, _itemFrame.Id, string.Empty, 0);
            }

            Game?.MarkMenuInputHandled();
            Close();
        }

        /// <summary>"Take down": the frame and the item come back into the inventory.</summary>
        private void TakeDown()
        {
            if (_itemFrame != null)
            {
                Game?.Network?.SendRemovePoster(_frame, _itemFrame.Id);
            }

            Game?.MarkMenuInputHandled();
            Close();
        }
    }
}
