// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The wallet on the HUD (#4236): a change of the credits runs through the pickup feed ("+35 Cr", "−60 Cr"), and — only
    /// with the setting <c>ShowCreditsTile</c> on (default off) — a small tile right under the vitals panel shows the balance
    /// all the time. The tile counts into <see cref="VitalsBottomY"/>, so everything parked under the vitals (the coordinate
    /// line, the flight view's readout, the chat window) moves down with it on every input method.
    /// </summary>
    public sealed partial class HudUi
    {
        private const float CreditsTileGap = 4f, CreditsTileH = 30f;

        /// <summary>The tint of the credit token icon — the vitals' icon tint, so the two read as one family.</summary>
        private static readonly Color CreditsIconTint = new Color(0.86f, 0.93f, 1f, 0.92f);

        private GameObject _creditsTile;
        private RectTransform _creditsTileRect;
        private TMP_Text _creditsTileName, _creditsTileAmount;
        private int _creditsTileShown = int.MinValue;
        private object _creditsTileLoc;

        /// <summary>Wallet changes waiting for the pickup feed (signed), queued by <see cref="OnCreditsChanged"/>.</summary>
        private readonly System.Collections.Generic.Queue<int> _creditGains = new System.Collections.Generic.Queue<int>();
        private bool _walletHooked;

        /// <summary>Builds the (hidden) tile and starts listening to the wallet.</summary>
        private void BuildCreditsTile(Transform root)
        {
            _creditsTile = Panel(root, 10f, VitalsBottomY + CreditsTileGap, 226f, CreditsTileH).gameObject;
            _creditsTileRect = _creditsTile.GetComponent<RectTransform>();
            float textX = 12f;
            var icon = UiKit.Icon(WalletFeed.IconName); // a missing icon leaves the text alone
            if (icon != null)
            {
                UiKit.AddImage(_creditsTile.transform, 10f, 6f, 18f, 18f, icon, CreditsIconTint);
                textX = 34f;
            }

            _creditsTileName = UiText.Add(_creditsTile.transform, textX, 1f, 110f, 28f, string.Empty, 13, UiKit.CyanDim, TextAnchor.MiddleLeft);
            _creditsTileAmount = UiText.Add(_creditsTile.transform, textX, 1f, 214f - textX, 28f, string.Empty, 15, UiKit.Cyan,
                TextAnchor.MiddleRight, FontStyle.Bold);
            _creditsTile.SetActive(false);

            if (!_walletHooked && Game != null)
            {
                Game.CreditsChanged += OnCreditsChanged;
                _walletHooked = true;
            }
        }

        /// <summary>Stops listening to the wallet (the HUD is torn down with its rig).</summary>
        private void UnhookWallet()
        {
            if (_walletHooked && Game != null)
            {
                Game.CreditsChanged -= OnCreditsChanged;
            }

            _walletHooked = false;
        }

        /// <summary>A change of the wallet: queued for the feed unless a menu is open (the item rule of the feed).</summary>
        private void OnCreditsChanged(int before, int now)
        {
            int delta = now - before;
            if (WalletFeed.ShouldAnnounce(delta, Game != null && Game.MenuOpen))
            {
                _creditGains.Enqueue(delta);
            }
        }

        /// <summary>Shows or hides the tile under the vitals, whose bottom edge is <paramref name="vitalsBottom"/>, and writes
        /// the balance when it changed. Returns the bottom edge of the whole column (the tile's while it shows).</summary>
        private float RefreshCreditsTile(BlocksBeyondTheStars.Shared.Localization.Localizer loc, float vitalsBottom)
        {
            if (_creditsTile == null)
            {
                return vitalsBottom;
            }

            bool show = Settings != null && Settings.ShowCreditsTile;
            if (_creditsTile.activeSelf != show)
            {
                _creditsTile.SetActive(show);
            }

            if (!show)
            {
                return vitalsBottom;
            }

            float top = vitalsBottom + CreditsTileGap; // the vitals panel grows and shrinks with its rows
            if (!Mathf.Approximately(_creditsTileRect.anchoredPosition.y, -top))
            {
                _creditsTileRect.anchoredPosition = new Vector2(_creditsTileRect.anchoredPosition.x, -top);
            }

            bool relabel = !ReferenceEquals(loc, _creditsTileLoc); // the language changed under the HUD
            if (relabel || Game.Credits != _creditsTileShown)
            {
                _creditsTileLoc = loc;
                _creditsTileShown = Game.Credits;
                _creditsTileName.text = loc.Get(CreditsText.NameKey);
                _creditsTileAmount.text = CreditsText.Amount(Game.Credits, loc.Get(CreditsText.UnitKey));
            }

            return top + CreditsTileH;
        }

        /// <summary>Moves the queued wallet changes into the feed: gains merge into one row, losses into another, the way
        /// repeated pickups of one item count up. Returns whether a row changed.</summary>
        private bool DrainCreditFeed()
        {
            bool changed = false;
            while (_creditGains.Count > 0)
            {
                int delta = _creditGains.Dequeue();
                string key = WalletFeed.RowKey(delta);
                var row = _pickupRows.Find(r => r.Item == key);
                if (row == null)
                {
                    if (_pickupRows.Count >= PickupMaxRows)
                    {
                        Destroy(_pickupRows[0].Go); // full: the oldest row yields
                        _pickupRows.RemoveAt(0);
                    }

                    row = MakePickupRow(key);
                    _pickupRows.Add(row);
                }

                row.Count += delta;
                row.Ttl = PickupLife;
                row.Label.text = WalletFeed.Label(row.Count, Game.Localizer.Get(CreditsText.UnitKey)); // LateUpdate checked the Localizer
                changed = true;
            }

            return changed;
        }

        /// <summary>The credit token on a wallet row of the feed (tinted like the vitals' icons); no icon when it is missing.</summary>
        private static void SetCreditsIcon(RawImage img)
        {
            var sprite = UiKit.Icon(WalletFeed.IconName);
            img.enabled = sprite != null;
            if (sprite != null)
            {
                img.texture = sprite.texture;
                img.uvRect = new Rect(0, 0, 1, 1);
                img.color = CreditsIconTint;
            }
        }
    }
}
