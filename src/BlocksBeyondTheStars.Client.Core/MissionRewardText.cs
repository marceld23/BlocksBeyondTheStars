// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Globalization;
using BlocksBeyondTheStars.Networking.Messages;

namespace BlocksBeyondTheStars.Client
{
    /// <summary>
    /// What a mission pays, as the Missions tab writes it (#4238, #4239): its credits (a player's stake, a board mission's or
    /// a bounty's reward) and its item rewards with their counts — the detail page used to name only the knowledge reward.
    /// Also the stake control of the "post a mission" form: 0 by default, steps of 10, at most what the wallet holds and the
    /// world's cap per mission (<c>MarketRules.MissionStakeMax</c>). Unity-free so the lines and the clamping are covered by
    /// plain .NET tests.
    /// </summary>
    public static class MissionRewardText
    {
        /// <summary>The step of the stake's −/+ buttons.</summary>
        public const int StakeStep = 10;

        /// <summary>"Reward" — the heading over the reward lines.</summary>
        public const string HeadingKey = "ui.missions.reward";

        /// <summary>"Credits stake" — the label of the form's stake control.</summary>
        public const string StakeKey = "ui.missions.stake_credits";

        /// <summary>The explaining line under the stake control (who gets it, when it comes back).</summary>
        public const string StakeHintKey = "ui.missions.stake_credits_hint";

        /// <summary>The reward lines of a mission, credits first: "35 Cr", then "Iron plate ×3" per item reward. A credit
        /// reward of 0 and item rewards without a count or a key give no line — a mission that pays nothing gives none.</summary>
        public static IReadOnlyList<string> Lines(NetMission? mission, Func<string, string> itemName, string unit)
        {
            var lines = new List<string>();
            if (mission is null)
            {
                return lines;
            }

            string credits = CreditsLine(mission, unit);
            if (credits.Length > 0)
            {
                lines.Add(credits);
            }

            foreach (var r in ItemRewards(mission))
            {
                lines.Add(ItemLine(itemName(r.Item), r.Count));
            }

            return lines;
        }

        /// <summary>The credits a mission pays, "35 Cr" — empty when it pays none.</summary>
        public static string CreditsLine(NetMission? mission, string unit)
            => mission is null || mission.CreditReward <= 0 ? string.Empty : CreditsText.Amount(mission.CreditReward, unit);

        /// <summary>The item rewards worth a line: a key and a count above 0, in the server's order.</summary>
        public static IReadOnlyList<NetReward> ItemRewards(NetMission? mission)
        {
            var list = new List<NetReward>();
            foreach (var r in mission?.Rewards ?? Array.Empty<NetReward>())
            {
                if (r is not null && r.Count > 0 && !string.IsNullOrEmpty(r.Item))
                {
                    list.Add(r);
                }
            }

            return list;
        }

        /// <summary>Whether the mission pays anything at all: credits, items or knowledge (the detail page's "Reward" block).</summary>
        public static bool PaysAnything(NetMission? mission)
            => mission is not null && (mission.CreditReward > 0 || mission.KnowledgeReward > 0 || ItemRewards(mission).Count > 0);

        /// <summary>"Iron plate ×3" — one item reward, the way the Tab menu's reward lists write it (the achievements').</summary>
        public static string ItemLine(string name, int count) => name + " ×" + count.ToString(CultureInfo.InvariantCulture);

        /// <summary>The credits a board card adds to its status ("0/5 · 35 Cr"): empty when the mission pays none.</summary>
        public static string CardSuffix(NetMission? mission, string unit) => CreditsLine(mission, unit);

        /// <summary>A board card's status with the credits the mission pays appended ("0/5  ·  35 Cr").</summary>
        public static string CardStatus(string? status, NetMission? mission, string unit)
        {
            string credits = CardSuffix(mission, unit);
            if (credits.Length == 0)
            {
                return status ?? string.Empty;
            }

            return string.IsNullOrEmpty(status) ? credits : status + "  ·  " + credits;
        }

        /// <summary>The most a poster can stake: what the wallet holds, at most the world's cap per mission; never below 0.</summary>
        public static int StakeMax(int wallet, int cap) => Math.Max(0, Math.Min(wallet, cap));

        /// <summary>The stake after a −/+ step, kept between 0 and <see cref="StakeMax"/>.</summary>
        public static int StepStake(int stake, int delta, int wallet, int cap)
            => (int)Math.Max(0L, Math.Min(StakeMax(wallet, cap), (long)stake + delta));

        /// <summary>The stake as it is sent: the chosen one, cut down to what the wallet and the cap allow right now (the
        /// wallet may have shrunk since the form was drawn; the server checks again anyway).</summary>
        public static int StakeToSend(int stake, int wallet, int cap) => Math.Max(0, Math.Min(stake, StakeMax(wallet, cap)));
    }
}
