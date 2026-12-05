// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The trade screen and the server (#4235): asking for the bound counter's quote (on open, after every trade, on a new
    /// market day and every <see cref="MarketScreen.AskInterval"/> seconds while open), taking only the quotes of that counter,
    /// and how a trade went — the coin on a success, the reason on a failure.
    /// </summary>
    public sealed partial class VendorTradeUI
    {
        private MarketQuote _quote;                   // the bound counter as the server last showed it (null: none yet)
        private float _quoteAt;                       // when it arrived (unscaled seconds)
        private float _lastAsk = -1000f;              // when the screen last asked
        private string _shownSignature = string.Empty; // the quote the lists were built from (MarketScreen.Signature)

        /// <summary>The chosen number of lots per buy row ("item#lot") and of pieces per sell row (item) — kept across a
        /// refresh, clamped to what is possible on every build.</summary>
        private readonly Dictionary<string, int> _buyLots = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _sellUnits = new Dictionary<string, int>();

        /// <summary>#4248: the bound counter trades for free with this player (creative mode, <see cref="MarketQuote.Free"/>) —
        /// every sum is 0 then, and no lot is ever "not affordable".</summary>
        private bool Free => _quote != null && _quote.Free;

        /// <summary>A fresh binding: no quote, no chosen quantities, no trade line.</summary>
        private void ForgetQuote()
        {
            _quote = null;
            _quoteAt = 0f;
            _lastAsk = -1000f;
            _shownSignature = string.Empty;
            _buyLots.Clear();
            _sellUnits.Clear();
            if (_status != null)
            {
                _status.text = string.Empty;
            }
        }

        /// <summary>Asks the server for the bound counter's quote (a vendor, a machine by its theme, or the console).</summary>
        private void AskQuote()
        {
            _lastAsk = Time.unscaledTime;
            Game?.Network?.SendMarketQuote(_vendorId, CounterTheme);
        }

        /// <summary>A quote arrived: ignored unless it answers the bound counter; the screen is rebuilt only when what it shows
        /// changed (the refresh every few seconds must not tear down the rows — and the pad's focus — for nothing).</summary>
        private void OnQuote(MarketQuote q)
        {
            if (!_open || !MarketScreen.BelongsTo(q, _vendorId, CounterTheme))
            {
                return;
            }

            _quote = q;
            _quoteAt = Time.unscaledTime;
            if (MarketScreen.Signature(q) != _shownSignature)
            {
                Rebuild();
            }
            else
            {
                RefreshHeader();
            }
        }

        /// <summary>How a purchase or sale went: the coin and a line on success, the server's reason (as a toast,
        /// and in the trade line too) on failure. Asks for a fresh quote either way
        /// (the server pushes one as well).</summary>
        private void OnTradeResult(MarketTradeResult r)
        {
            if (!_open || r == null)
            {
                return;
            }

            if (r.Success)
            {
                ClientAudio.Instance?.Cue("ui_coin"); // no-op when the clip is missing
                _status.text = TradeLine(r);
                _status.color = UiKit.Ok;
            }
            else
            {
                string why = !string.IsNullOrEmpty(r.Reason) ? Game.ServerTokenText(r.Reason) : L("ui.craft.failed");
                _status.text = why;
                _status.color = ShortCol;
                Game.ShowMessage(why);
            }

            UiKit.FitLabelSingleLine(_status, PanelW - 320f, 12, 17);
            if (_shownInReach)
            {
                AskQuote();
            }
        }

        /// <summary>"Bought 4× Iron ore for 35 Cr" / "Sold 12× Iron ore for 64 Cr" / "Blueprint bought: …", with the server's
        /// note when a sale was cut short (the purse ran dry).</summary>
        private string TradeLine(MarketTradeResult r)
        {
            string amount = Cr(System.Math.Abs(r.Credits));
            string line;
            if (!r.Sell && Game.Content?.GetBlueprint(r.Item) != null && Game.Content.GetItem(r.Item) == null)
            {
                line = L("ui.market.bought_blueprint").Replace("{item}", L($"blueprint.{r.Item}.name")).Replace("{credits}", amount);
            }
            else
            {
                line = L(r.Sell ? "ui.market.sold" : "ui.market.bought")
                    .Replace("{count}", Num(r.Units)).Replace("{item}", ItemName(r.Item)).Replace("{credits}", amount);
            }

            return string.IsNullOrEmpty(r.Reason) ? line : line + " — " + Game.ServerTokenText(r.Reason);
        }
    }
}
