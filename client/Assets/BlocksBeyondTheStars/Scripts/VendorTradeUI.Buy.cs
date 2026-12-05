// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The Buy side of the trade screen (#4235): one row per lot of the quote — picture, name, lot size, what is left, a quiet
    /// mark when the good is cheap or dear today; the price (the full price struck out beside it while the flower discount
    /// lowers it); a quantity control (−, +, Max) whose sum is the server's own rule (<see cref="MarketScreen.BuyTotal"/>);
    /// a Buy button, or "Sold out" / "Not enough credits". The blueprint on offer, if any, is a row of its own.
    /// </summary>
    public sealed partial class VendorTradeUI
    {
        /// <summary>A buy row's live parts — the quantity control updates them in place, without rebuilding the list.</summary>
        private sealed class BuyRow
        {
            public MarketOfferLine Line;
            public string Key;
            public int Lots;
            public int Max;
            public Text Price;
            public Text Full;
            public Image Strike;
            public Text Count;
        }

        /// <summary>Lists the quote's lots and its blueprint. Returns the height used.</summary>
        private float BuildBuyRows()
        {
            float y = 6f;
            foreach (var line in _quote.Offers)
            {
                y += AddBuyRow(y, line);
            }

            foreach (var bp in _quote.Blueprints)
            {
                y += AddBlueprintRow(y, bp);
            }

            if (y <= 6f)
            {
                AddListLine(_buyRows, y, L("ui.market.nothing_for_sale"));
                y += 46f;
            }

            return y;
        }

        /// <summary>One lot: the left block, the sum, the quantity control while it can be bought, and the button.</summary>
        private float AddBuyRow(float y, MarketOfferLine line)
        {
            int credits = Game.Credits;
            var state = MarketScreen.BuyState(line, credits, Discount, Rules, Free);
            var row = new BuyRow { Line = line, Key = line.Item + "#" + Num(line.Lot) };
            row.Max = MarketScreen.MaxLotsAffordable(line, credits, Discount, Rules, Free);
            row.Lots = MarketScreen.Clamp(_buyLots.TryGetValue(row.Key, out int chosen) ? chosen : 1, row.Max);
            _buyLots[row.Key] = row.Lots;

            AddRowFrame(_buyRows, y, RowInner, line.Item);
            AddRowText(_buyRows, y, 0, ItemName(line.Item), 19, UiKit.TextCol, FontStyle.Bold);
            string counts = L("ui.market.lot_left").Replace("{lot}", Num(line.Lot)).Replace("{left}", Num(System.Math.Max(0, line.Left)));
            AddRowText(_buyRows, y, 1, counts, 15, UiKit.CyanDim);
            if (state == MarketBuyState.SoldOut)
            {
                AddMark(_buyRows, y, "ui.market.sold_out", ShortCol);
            }
            else
            {
                string mark = MarketScreen.BuyMarkKey(line);
                AddMark(_buyRows, y, mark, mark == MarketScreen.CheapTodayKey ? UiKit.Ok : UiKit.Warn);
            }

            row.Price = AddMidText(_buyRows, y, 0, 22, UiKit.TextCol, FontStyle.Bold);
            row.Full = AddMidText(_buyRows, y, 1, 16, StruckCol);
            row.Strike = AddStrike(_buyRows, y);
            if (state == MarketBuyState.CanBuy)
            {
                AddLotStepper(y, row);
            }

            RefreshBuyRow(row);
            AddBuyButton(y, row, state);
            return RowH;
        }

        /// <summary>− / the count / + / Max. The count is the one pad stop (Left / Right step it, <see cref="UiKit.AddStepperValue"/>);
        /// − and + stay mouse and touch targets.</summary>
        private void AddLotStepper(float y, BuyRow row)
        {
            float top = LineTop(y, 2);
            var minus = AddSmallButton(_buyRows, MidX, y, 36f, "−", () => StepLots(row, -1));
            UiKit.NoPadStop(minus);
            UiKit.AddStepperValue(_buyRows, MidX + 40f, top, 50f, ControlH, d => StepLots(row, d));
            row.Count = UiKit.AddText(_buyRows, MidX + 40f, top, 50f, ControlH, string.Empty, 20, UiKit.TextCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            var plus = AddSmallButton(_buyRows, MidX + 94f, y, 36f, "+", () => StepLots(row, 1));
            UiKit.NoPadStop(plus);
            AddSmallButton(_buyRows, MidX + 134f, y, 70f, L("ui.market.max"), () => StepLots(row, MarketScreen.MaxLotsPerTrade));
        }

        private void StepLots(BuyRow row, int delta)
        {
            row.Lots = MarketScreen.Step(row.Lots, delta, row.Max);
            _buyLots[row.Key] = row.Lots;
            RefreshBuyRow(row);
        }

        /// <summary>The sum for the chosen lots ("Sum: 104 Cr" from two lots on), red when the wallet does not cover it, and the
        /// full price struck out while the flower discount lowers it. One lot reads the quote's own prices; a free quote
        /// (creative mode, #4248) stays at 0 for any number of lots.</summary>
        private void RefreshBuyRow(BuyRow row)
        {
            int total = row.Lots <= 1 ? row.Line.Price : MarketScreen.BuyTotal(row.Line, row.Lots, Discount, Rules, Free);
            int full = row.Lots <= 1 ? row.Line.FullPrice : MarketScreen.BuyFullTotal(row.Line, row.Lots, Rules, Free);
            SetMidText(row.Price, row.Lots > 1 ? L("ui.market.sum").Replace("{0}", Cr(total)) : Cr(total), 22);
            row.Price.color = total <= Game.Credits ? UiKit.TextCol : ShortCol;
            SetStruck(row.Full, row.Strike, full > total ? Cr(full) : string.Empty);
            if (row.Count != null)
            {
                row.Count.text = Num(row.Lots);
            }
        }

        /// <summary>Buy (the chosen lots), or the reason it cannot: sold out, not enough credits.</summary>
        private void AddBuyButton(float y, BuyRow row, MarketBuyState state)
        {
            switch (state)
            {
                case MarketBuyState.SoldOut:
                    AddRowButton(_buyRows, y, RowInner, L("ui.market.sold_out"), null);
                    break;
                case MarketBuyState.CannotAfford:
                    AddRowButton(_buyRows, y, RowInner, L("ui.market.no_credits"), null);
                    break;
                default:
                    string item = row.Line.Item;
                    int lot = row.Line.Lot;
                    AddRowButton(_buyRows, y, RowInner, L("ui.market.buy"),
                        () => Game.Network?.SendMarketBuy(_vendorId, CounterTheme, item, lot, row.Lots));
                    break;
            }
        }

        /// <summary>The blueprint on offer: its name, what buying it means, its price — and why it cannot be bought (the
        /// server's reason: the knowledge threshold, a missing prerequisite, already known …) instead of the button.</summary>
        private float AddBlueprintRow(float y, MarketBlueprintLine bp)
        {
            AddRowFrame(_buyRows, y, RowInner, bp.Blueprint, "cat_tech");
            AddRowText(_buyRows, y, 0, L($"blueprint.{bp.Blueprint}.name"), 19, UiKit.TextCol, FontStyle.Bold);
            AddRowText(_buyRows, y, 1, L("ui.market.blueprint"), 15, UiKit.CyanDim);
            bool refused = !string.IsNullOrEmpty(bp.Refusal);
            if (refused)
            {
                AddRowText(_buyRows, y, 2, Game.ServerTokenText(bp.Refusal), 15, UiKit.Warn);
            }

            bool afford = bp.Price <= Game.Credits;
            var price = AddMidText(_buyRows, y, 0, 22, afford ? UiKit.TextCol : ShortCol, FontStyle.Bold);
            SetMidText(price, Cr(bp.Price), 22);
            string key = bp.Blueprint;
            if (refused)
            {
                AddRowButton(_buyRows, y, RowInner, L("ui.market.not_yet"), null);
            }
            else if (!afford)
            {
                AddRowButton(_buyRows, y, RowInner, L("ui.market.no_credits"), null);
            }
            else
            {
                AddRowButton(_buyRows, y, RowInner, L("ui.market.buy"), () => Game.Network?.SendMarketBuyBlueprint(_vendorId, CounterTheme, key));
            }

            return RowH;
        }
    }
}
