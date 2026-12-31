// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using UnityEngine;
using UnityEngine.UI;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// The wallet in the Tab menu (#4236): the balance in the title row on every tab and a "Credits" line in the Inventory's
    /// overview — both follow the balance live (<see cref="WalletLive"/>), so a mission turned in on the open menu shows its
    /// credits at once. And the credits on the Missions pages (#4238, #4239): the stake of the "post a mission" form and what
    /// a mission pays.
    /// </summary>
    public sealed partial class CraftingTechShipUI
    {
        /// <summary>The tint of the credit token icon — the HUD vitals' icon tint.</summary>
        private static readonly Color WalletIconTint = new Color(0.86f, 0.93f, 1f, 0.92f);

        /// <summary>The width of the balance in the title row; it ends <see cref="WalletPillGap"/> left of the Pause button.</summary>
        private const float WalletPillW = 300f, WalletPillGap = 16f;

        /// <summary>The credits the "post a mission" form stakes (#4238): 0 by default, back to 0 after posting.</summary>
        private int _pmStake;

        private string WalletUnit => L(CreditsText.UnitKey);

        /// <summary>The balance in the title row, right before Pause (<paramref name="rightEdge"/> = its left edge): the credit
        /// token, "Credits" and the amount. The current goal (#4839, <see cref="MenuGoalLine"/>) ends at x 1106, Pause starts at
        /// x 1438 — the pill sits in the free space between them at 1920×1080 (the menu is laid out in that reference space and
        /// scaled as a whole).</summary>
        private void AddCreditsBalance(Transform p, float rightEdge)
        {
            float x = rightEdge - WalletPillGap - WalletPillW;
            UiKit.AddPanel(p, x, TitleY, WalletPillW, TitleH, UiKit.SlotIdle);
            float textX = x + 14f;
            if (UiKit.AddIconSprite(p, x + 12f, TitleY + 11f, 24f, UiKit.Icon(WalletFeed.IconName), WalletIconTint) != null)
            {
                textX = x + 46f;
            }

            UiKit.AddText(p, textX, TitleY, 130f, TitleH, L(CreditsText.NameKey), 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            var amount = UiKit.AddText(p, textX, TitleY, x + WalletPillW - 14f - textX, TitleH, string.Empty, 22, UiKit.Cyan,
                TextAnchor.MiddleRight, FontStyle.Bold);
            WalletLive.Attach(amount, Game, WalletUnit);
        }

        /// <summary>The Inventory overview's "Credits" line beside the slot counts: the token, the name and the balance. Not a
        /// page, so not a button. #4285: it stands in the status column beside the figure (<paramref name="x"/>,
        /// <paramref name="rowW"/>). Returns the y below it.</summary>
        private float AddOverviewCredits(float x, float y, float rowW)
        {
            const float rowH = 64f;
            UiKit.AddPanel(_detail, x, y, rowW, rowH, UiKit.SlotIdle);
            float textX = x + 16f;
            if (UiKit.AddIconSprite(_detail, x + 12f, y + 16f, 32f, UiKit.Icon(WalletFeed.IconName), WalletIconTint) != null)
            {
                textX = x + 54f;
            }

            float textW = x + rowW - 14f - textX;
            var name = UiKit.AddText(_detail, textX, y, textW * 0.5f, rowH, L(CreditsText.NameKey), 20, UiKit.TextCol, TextAnchor.MiddleLeft,
                FontStyle.Bold);
            UiKit.FitLabel(name, 12, 20);
            var amount = UiKit.AddText(_detail, textX, y, textW, rowH, string.Empty, 22, UiKit.Cyan, TextAnchor.MiddleRight,
                FontStyle.Bold);
            WalletLive.Attach(amount, Game, WalletUnit);
            return y + rowH + 8f;
        }

        /// <summary>The world's cap on a posted mission's stake (<c>market.json</c> rules); 0 before the content is loaded.</summary>
        private int WalletStakeCap => Game != null && Game.Content != null ? Game.Content.Market.Rules.MissionStakeMax : 0;

        /// <summary>The form's credits stake (#4238): −/+ in steps of 10 between 0 and min(wallet, cap), the wallet beside it,
        /// and one line on who gets the credits and when they come back. Returns the y below it.</summary>
        private float AddStakeCreditsRow(Transform c, float y, float w)
        {
            int wallet = Game.Credits;
            _pmStake = Mathf.Clamp(_pmStake, 0, MissionRewardText.StakeMax(wallet, WalletStakeCap));
            UiKit.AddText(c, 0, y, w, 22, L(MissionRewardText.StakeKey), 16, UiKit.Cyan, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 28f;
            UiKit.AddButton(c, 0, y, 44, 38, "−", () =>
            {
                _pmStake = MissionRewardText.StepStake(_pmStake, -MissionRewardText.StakeStep, Game.Credits, WalletStakeCap);
                RebuildList();
            });
            UiKit.AddText(c, 46, y, 120, 38, CreditsText.Amount(_pmStake, WalletUnit), 20, UiKit.TextCol, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddButton(c, 168, y, 44, 38, "+", () =>
            {
                _pmStake = MissionRewardText.StepStake(_pmStake, MissionRewardText.StakeStep, Game.Credits, WalletStakeCap);
                RebuildList();
            });
            UiKit.AddText(c, 228, y, w - 228f, 38, "(" + CreditsText.Amount(wallet, WalletUnit) + ")", 16, UiKit.CyanDim, TextAnchor.MiddleLeft);
            y += 44f;
            var hint = UiKit.AddText(c, 0, y, w, 40, L(MissionRewardText.StakeHintKey), 15, UiKit.CyanDim, TextAnchor.UpperLeft);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            return y + Mathf.Max(24f, hint.preferredHeight) + 14f;
        }

        /// <summary>The stake as the form sends it, then back to 0 for the next mission.</summary>
        private int TakeStakeToSend()
        {
            int stake = MissionRewardText.StakeToSend(_pmStake, Game.Credits, WalletStakeCap);
            _pmStake = 0;
            return stake;
        }

        /// <summary>What a mission pays, on its detail page (#4238, #4239): a "Reward" heading, the credits with the token, each
        /// item reward with its picture and count, the knowledge points. Nothing when it pays nothing. Returns the next y.</summary>
        private float MissionRewardBlock(float y, NetMission m)
        {
            if (!MissionRewardText.PaysAnything(m))
            {
                return y;
            }

            UiKit.AddText(_detail, 8, y, 600, 30, L(MissionRewardText.HeadingKey), 20, UiKit.Cyan, TextAnchor.LowerLeft, FontStyle.Bold);
            y += 36f;
            string credits = MissionRewardText.CreditsLine(m, WalletUnit);
            if (credits.Length > 0)
            {
                UiKit.AddIconSprite(_detail, 8, y, 44, UiKit.Icon(WalletFeed.IconName), WalletIconTint);
                UiKit.AddText(_detail, 64, y, 544, 44, credits, 20, UiKit.Ok, TextAnchor.MiddleLeft, FontStyle.Bold);
                y += 50f;
            }

            foreach (var r in MissionRewardText.ItemRewards(m))
            {
                var sprite = IconResolver.Resolve(r.Item, Game); // the achievements' reward rows (AchievementRewards)
                if (sprite != null)
                {
                    UiKit.AddIconSprite(_detail, 8, y, 44, sprite, IconResolver.Tint(r.Item, Game));
                }
                else
                {
                    UiKit.AddIcon(_detail, 8, y, 44, IconFor(r.Item));
                }

                UiKit.AddText(_detail, 64, y, 544, 44, MissionRewardText.ItemLine(ItemName(r.Item), r.Count), 20, UiKit.TextCol, TextAnchor.MiddleLeft);
                y += 50f;
            }

            if (m.KnowledgeReward > 0)
            {
                UiKit.AddText(_detail, 8, y, 620, 26, $"+{m.KnowledgeReward} {L("ui.missions.knowledge_reward")}", 17, UiKit.Cyan, TextAnchor.UpperLeft);
                y += 28f;
            }

            return y;
        }

        /// <summary>Keeps a label on the live balance: writes "1250 Cr" whenever <see cref="GameBootstrap.Credits"/> differs from
        /// what it shows — one int compare per frame, so the open menu follows a change without a rebuild.</summary>
        private sealed class WalletLive : MonoBehaviour
        {
            private GameBootstrap _game;
            private Text _text;
            private string _unit;
            private int _shown = int.MinValue;

            public static void Attach(Text text, GameBootstrap game, string unit)
            {
                var live = text.gameObject.AddComponent<WalletLive>();
                live._game = game;
                live._text = text;
                live._unit = unit;
                live.Show();
            }

            private void Update() => Show();

            private void Show()
            {
                if (_game == null || _text == null || _game.Credits == _shown)
                {
                    return;
                }

                _shown = _game.Credits;
                _text.text = CreditsText.Amount(_shown, _unit);
            }
        }
    }
}
