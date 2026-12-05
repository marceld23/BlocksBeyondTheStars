// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Sell side of the trade screen (#4235): the goods of the quote the counter buys from the player — picture, name, how
    /// many the player holds, the rate for the next piece, a mark for "pays well today", "pays little" or "sought"; a quantity
    /// control (1, 10, All) whose sum is the server's own rule (<see cref="MarketScreen.SellPayout"/>); and, when the purse
    /// covers only part, how many the vendor can take. The sought good the player does not hold is a hint row.
    /// </summary>
    public sealed partial class VendorTradeUI
    {
        /// <summary>A sell row's live parts — the quantity buttons update them in place.</summary>
        private sealed class SellRow
        {
            public MarketBuyLine Line;
            public int Units;
            public int All;
            public Text Sum;
        }

        /// <summary>Lists what the counter buys: #4250 first a line that names it all ("Buys: ores, metals"), then the goods the
        /// player carries. Returns the height used.</summary>
        private float BuildSellRows()
        {
            float y = 6f;
            float listTop = y;
            if (MarketBuysSummary.Of(Game.Content?.Market, _quote) is { } buys)
            {
                y += AddBuysLine(y, buys.Line(L, ItemName));
                listTop = y;
            }

            foreach (var line in _quote.Buys)
            {
                int held = Held(line.Item);
                y += held <= 0 && line.Sought ? AddSoughtHint(y, line) : AddSellRow(y, line, held);
            }

            if (y <= listTop)
            {
                AddListLine(_sellRows, y, L(MarketScreen.EmptySellKey(_quote)));
                y += 46f;
            }

            return y;
        }

        /// <summary>#4250: "Buys: ores, metals" — two lines at most, wrapped within the column. Returns the height used.</summary>
        private float AddBuysLine(float y, string text)
        {
            const float h = 50f;
            var line = UiKit.AddText(_sellRows, 20f, y + 4f, ColW - 50f, h - 6f, text, 16, UiKit.CyanDim, TextAnchor.UpperLeft);
            line.horizontalOverflow = HorizontalWrapMode.Wrap;
            line.verticalOverflow = VerticalWrapMode.Truncate;
            return h;
        }

        /// <summary>"Looking for: X — pays full price" — the place's sought good, which the player has none of.</summary>
        private float AddSoughtHint(float y, MarketBuyLine line)
        {
            float inner = HintRowH - 8f;
            AddRowFrame(_sellRows, y, inner, line.Item);
            var text = UiKit.AddText(_sellRows, TextX, y, ButtonX - TextX - 10f, inner,
                L("ui.market.looking_for").Replace("{0}", ItemName(line.Item)), 17, UiKit.Ok, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.FitLabelSingleLine(text, ButtonX - TextX - 10f, 12, 17);
            return HintRowH;
        }

        /// <summary>One good the counter buys: the left block, the sum and the rate, the 1 / 10 / All buttons while it can be
        /// sold, and the button.</summary>
        private float AddSellRow(float y, MarketBuyLine line, int held)
        {
            var state = MarketScreen.SellState(_quote, line, held, Rules);
            var row = new SellRow { Line = line, All = MarketScreen.SellAll(_quote, line, held, Rules) };
            row.Units = MarketScreen.Clamp(_sellUnits.TryGetValue(line.Item, out int chosen) ? chosen : 1, row.All);
            _sellUnits[line.Item] = row.Units;

            AddRowFrame(_sellRows, y, RowInner, line.Item);
            AddRowText(_sellRows, y, 0, ItemName(line.Item), 19, UiKit.TextCol, FontStyle.Bold);
            string counts = L("ui.market.you_have").Replace("{0}", Num(held));
            bool part = state == MarketSellState.CanSell && MarketScreen.PurseCoversPart(_quote, line, held, Rules);
            if (part)
            {
                counts += " · " + L("ui.market.takes_only").Replace("{0}", Num(row.All));
            }

            AddRowText(_sellRows, y, 1, counts, 15, part ? UiKit.Warn : UiKit.CyanDim);
            string mark = MarketScreen.SellMarkKey(line);
            AddMark(_sellRows, y, mark, mark == MarketScreen.PaysLittleKey ? UiKit.Warn : UiKit.Ok);

            row.Sum = AddMidText(_sellRows, y, 0, 22, UiKit.TextCol, FontStyle.Bold);
            var rate = AddMidText(_sellRows, y, 1, 15, UiKit.CyanDim);
            SetMidText(rate, L("ui.market.next_piece").Replace("{0}", Cr(line.Price)), 15);
            if (state == MarketSellState.CanSell)
            {
                AddUnitButtons(y, row);
            }

            RefreshSellRow(row);
            AddSellButton(y, row, state);
            return RowH;
        }

        /// <summary>1 / 10 / All — each sets the quantity, never past what the purse pays for (<see cref="MarketScreen.SellQuantity"/>).</summary>
        private void AddUnitButtons(float y, SellRow row)
        {
            AddSmallButton(_sellRows, MidX, y, 64f, "1", () => PickUnits(row, MarketSellChoice.One));
            AddSmallButton(_sellRows, MidX + 70f, y, 64f, Num(MarketScreen.TenPieces), () => PickUnits(row, MarketSellChoice.Ten));
            AddSmallButton(_sellRows, MidX + 140f, y, 64f, L("ui.market.all"), () => PickUnits(row, MarketSellChoice.All));
        }

        private void PickUnits(SellRow row, MarketSellChoice choice)
        {
            row.Units = MarketScreen.SellQuantity(choice, row.All);
            _sellUnits[row.Line.Item] = row.Units;
            RefreshSellRow(row);
        }

        /// <summary>The payout for the chosen pieces: the next piece's rate for one, "12 for 64 Cr" for more.</summary>
        private void RefreshSellRow(SellRow row)
        {
            int sum = row.Units <= 1 ? row.Line.Price : MarketScreen.SellPayout(row.Line, row.Units, Rules);
            string text = row.Units > 1
                ? L("ui.market.sell_sum").Replace("{count}", Num(row.Units)).Replace("{0}", Cr(sum))
                : Cr(sum);
            SetMidText(row.Sum, text, 22);
        }

        /// <summary>Sell (the chosen pieces), or why not: the purse is empty, or the player holds none.</summary>
        private void AddSellButton(float y, SellRow row, MarketSellState state)
        {
            switch (state)
            {
                case MarketSellState.PurseEmpty:
                    AddRowButton(_sellRows, y, RowInner, L("ui.market.purse_empty"), null);
                    break;
                case MarketSellState.NotHeld:
                    AddRowButton(_sellRows, y, RowInner, L("ui.market.none_held"), null);
                    break;
                default:
                    string item = row.Line.Item;
                    AddRowButton(_sellRows, y, RowInner, L("ui.market.sell"),
                        () => Game.Network?.SendMarketSell(_vendorId, CounterTheme, item, row.Units));
                    break;
            }
        }
    }
}
