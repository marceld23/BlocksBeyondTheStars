// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using UnityEngine;
using UnityEngine.UI;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// #4237: credits in the trade window. Under the knowledge row: my offer ("You give: 35 Cr") with −10 / −1 / +1 / +10 /
    /// All, capped at the wallet (<see cref="TradeCreditsControl"/>); every press sends the new amount, and the server — which
    /// caps it again and withdraws both confirmations on a change, as with items — answers with the trade state. Above the
    /// partner's items, in bold green: what they offer ("Ana gives you 120 Cr"), so it is seen before Confirm.
    /// </summary>
    public sealed partial class PlayerInteractions
    {
        private Text _myCredits, _creditsHint, _theirCredits;
        private GameObject _creditControls;

        /// <summary>My credits row at <paramref name="y"/>: the line, the five buttons at the right (44 px tall touch targets
        /// like the knowledge row), and the hint shown instead while the wallet is empty.</summary>
        private void BuildTradeCredits(Transform panel, BlocksBeyondTheStars.Shared.Localization.Localizer loc, float y)
        {
            const float controlsW = 252f; // 48 + 40 + 40 + 48 + 60 + four 4 px gaps
            _myCredits = UiKit.AddText(panel, ColRightX, y, ColRightW - controlsW - 4f, 40f, string.Empty, 16, UiKit.Cyan, TextAnchor.MiddleLeft);
            _creditControls = new GameObject("CreditControls", typeof(RectTransform));
            _creditControls.transform.SetParent(panel, false);
            UiKit.Place(_creditControls, ColRightX + ColRightW - controlsW, y, controlsW, 40f);
            var t = _creditControls.transform;
            UiKit.AddButton(t, 0f, 0f, 48f, 40f, "−10", () => AdjustCredits(-TradeCreditsControl.BigStep));
            UiKit.AddButton(t, 52f, 0f, 40f, 40f, "−1", () => AdjustCredits(-TradeCreditsControl.SmallStep));
            UiKit.AddButton(t, 96f, 0f, 40f, 40f, "+1", () => AdjustCredits(TradeCreditsControl.SmallStep));
            UiKit.AddButton(t, 140f, 0f, 48f, 40f, "+10", () => AdjustCredits(TradeCreditsControl.BigStep));
            UiKit.AddButton(t, 192f, 0f, 60f, 40f, loc.Get("ui.trade.credits_all"), () => Game.Network.SendTradeCredits(TradeCreditsControl.All(Game.Trade.MyCredits)));
            _creditsHint = UiKit.AddText(panel, ColRightX, y, ColRightW, 40f, loc.Get(TradeCreditsControl.NoneKey), 14, UiKit.CyanDim, TextAnchor.MiddleLeft);
        }

        /// <summary>The partner's credits line at <paramref name="y"/> in the "You get" section.</summary>
        private void BuildTheirCredits(Transform panel, float y)
        {
            _theirCredits = UiKit.AddText(panel, ColRightX, y, ColRightW, 26f, string.Empty, 18, UiKit.Ok, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        /// <summary>Both credit offers from the server's trade state.</summary>
        private void RefreshTradeCredits(TradeUpdate trade, BlocksBeyondTheStars.Shared.Localization.Localizer loc)
        {
            bool canOffer = TradeCreditsControl.CanOffer(trade.MyCredits) || trade.MyCreditsOffered > 0;
            _creditControls.SetActive(canOffer);
            _myCredits.gameObject.SetActive(canOffer);
            _creditsHint.gameObject.SetActive(!canOffer);
            if (canOffer)
            {
                _myCredits.text = TradeCreditsControl.MineLine(trade.MyCreditsOffered, loc.Get);
            }

            _theirCredits.text = TradeCreditsControl.TheirsLine(trade.Partner, trade.TheirCreditsOffered, loc.Get);
        }

        /// <summary>Steps my credit offer from the server's last answer (kept between 0 and the wallet) and sends it.</summary>
        private void AdjustCredits(int delta)
        {
            var trade = Game.Trade;
            Game.Network.SendTradeCredits(TradeCreditsControl.Step(trade.MyCreditsOffered, delta, trade.MyCredits));
        }
    }
}
