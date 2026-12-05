// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.Json;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// Credits on missions (docs/developer/ECONOMY.md):
/// <list type="bullet">
/// <item><b>Board missions and bounties pay credits (#4239)</b> on top of their item reward — worked out from the mission by
/// one rule (<see cref="BoardCreditReward"/>), never stored. Authored missions (story, tutorial, chains of
/// <c>data/missions.json</c>), wishes, admin/AI missions, incidents, story-pack missions and achievements pay none.</item>
/// <item><b>A player mission may carry a stake (#4238)</b>: the poster's credits, taken at posting and held with the mission
/// (<see cref="MissionDefinition.CreditStake"/>). Whoever completes it receives the stake; the poster gets
/// <see cref="MissionPosterReturn"/> times it back — only when somebody ELSE completed it, by the same rule as the staked
/// items. A poster who is offline then is paid at the next login (<see cref="PayPendingMissionCredits"/>). The stake is
/// capped per mission and, summed, per poster and in-game day (<c>MarketRules.MissionStakeMax</c>).</item>
/// </list>
/// The pending payouts and the day budgets live in one small named document (<see cref="MissionCreditsBlob"/>, written only
/// on change), so a restart loses neither.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The named document of the pending poster payouts and the posters' day budgets.</summary>
    private const string MissionCreditsBlob = "mission_credits";

    /// <summary>#4239: a board mission pays this share of the value of what it asks for (a delivery: the goods; anything else
    /// and a bounty: its item reward) — half, so delivering stays a little better than selling to the general trader (50 %)
    /// only by the item reward on top.</summary>
    internal const double BoardCreditShare = 0.5;

    /// <summary>#4239: the least a board mission or a bounty pays — so even a job asking for unvalued goods pays something.</summary>
    internal const int BoardCreditMin = 10;

    /// <summary>#4239: the most a board mission or a bounty pays — a big order cannot become a money printer.</summary>
    internal const int BoardCreditMax = 400;

    private MissionCreditsBook? _missionCredits;

    /// <summary>The stored state of mission credits (loaded on first use).</summary>
    private sealed class MissionCreditsBook
    {
        /// <summary>Poster returns waiting for their poster's next login.</summary>
        public List<PendingPosterCredits> Pending { get; set; } = new();

        /// <summary>Per poster: the in-game day of their last stake and the stakes posted on it.</summary>
        public Dictionary<string, PostedStakeDay> Days { get; set; } = new(StringComparer.Ordinal);
    }

    /// <summary>One poster return that waits for its poster (#4238).</summary>
    private sealed class PendingPosterCredits
    {
        public string PlayerId { get; set; } = string.Empty;
        public int Credits { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Completer { get; set; } = string.Empty;
    }

    /// <summary>The stakes one poster put on missions on one in-game day.</summary>
    private sealed class PostedStakeDay
    {
        public long Day { get; set; }
        public int Sum { get; set; }
    }

    private MissionCreditsBook MissionCredits => _missionCredits ??= LoadMissionCredits();

    private MissionCreditsBook LoadMissionCredits()
    {
        if (_repo.LoadNamedBlob(MissionCreditsBlob) is not { Length: > 0 } json)
        {
            return new MissionCreditsBook();
        }

        try
        {
            var book = JsonSerializer.Deserialize<MissionCreditsBook>(json) ?? new MissionCreditsBook();
            book.Days = new Dictionary<string, PostedStakeDay>(book.Days ?? new Dictionary<string, PostedStakeDay>(), StringComparer.Ordinal);
            book.Pending ??= new List<PendingPosterCredits>();
            return book;
        }
        catch (JsonException e)
        {
            _log.Warn("The stored mission credits could not be read (" + e.Message + ") — pending poster payouts are lost.");
            return new MissionCreditsBook();
        }
    }

    private void SaveMissionCredits() => _repo.SaveNamedBlob(MissionCreditsBlob, JsonSerializer.Serialize(MissionCredits));

    // ---------------- What a mission pays ----------------

    /// <summary>#4239: THE rule for the credits of a board mission or a bounty. A delivery pays <see cref="BoardCreditShare"/>
    /// of the value (<see cref="MarketValues"/>) of the goods it asks for; a mission that asks for no goods (scan, build, hunt,
    /// travel) — or for goods without a value — and every bounty (<paramref name="fromReward"/>) pays that share of the value
    /// of its item reward. Rounded to a readable number (<see cref="MarketValues.Nice"/>), at least <see cref="BoardCreditMin"/>
    /// and at most <see cref="BoardCreditMax"/>. Pure.</summary>
    internal static int BoardCreditReward(MissionDefinition def, MarketValues values, bool fromReward)
    {
        double goods = 0;
        if (!fromReward)
        {
            foreach (var o in def.Objectives)
            {
                if (o.Type == MissionObjectiveType.Deliver)
                {
                    goods += values.Of(o.Target) * System.Math.Max(0, o.Required);
                }
            }
        }

        double basis = goods > 0 ? goods : values.Of(def.Rewards);
        double nice = MarketValues.Nice(basis * BoardCreditShare);
        return (int)System.Math.Clamp(System.Math.Round(nice, System.MidpointRounding.AwayFromZero), BoardCreditMin, BoardCreditMax);
    }

    /// <summary>The credits turning this mission in pays (and <see cref="NetMission.CreditReward"/> shows): a player mission's
    /// stake, a bounty's and a generated board mission's credits by <see cref="BoardCreditReward"/>, 0 for everything
    /// else.</summary>
    private int MissionCreditReward(MissionDefinition def)
    {
        if (def.Source == MissionSource.Player)
        {
            return System.Math.Max(0, def.CreditStake);
        }

        if (def.Source != MissionSource.System)
        {
            return 0; // admin and AI missions keep their rewards
        }

        if (IsBountyMissionId(def.Id))
        {
            return BoardCreditReward(def, _content.MarketValues, fromReward: true);
        }

        return IsGeneratedBoardMission(def) ? BoardCreditReward(def, _content.MarketValues, fromReward: false) : 0;
    }

    /// <summary>A mission a board coined (a settlement's, a station's, a base's or the own ship's — deliveries, build and
    /// survey jobs, big orders), not an authored one of <c>data/missions.json</c> and not a villager's wish.</summary>
    private bool IsGeneratedBoardMission(MissionDefinition def)
        => IsBoardMissionId(def.Id) && !_content.Missions.ContainsKey(def.Id) && !IsWishMission(def.Id);

    /// <summary>Pays the credits of a turned-in mission into the completer's wallet; returns what was paid. The caller sends
    /// the inventory update.</summary>
    private int PayMissionCredits(PlayerSession completer, MissionDefinition def)
        => GrantCredits(completer.State, MissionCreditReward(def));

    /// <summary>Test seam: the credits turning this mission in would pay (0 for an unknown mission).</summary>
    internal int MissionCreditRewardForTest(string missionId)
        => GetMissionDef(missionId) is { } def ? MissionCreditReward(def) : 0;

    // ---------------- A player mission's stake ----------------

    /// <summary>#4238: the stake a posting asks for, clamped to 0..<c>MissionStakeMax</c> (the client's number is never
    /// trusted).</summary>
    private int ClampMissionStake(int credits) => System.Math.Clamp(credits, 0, System.Math.Max(0, _content.Market.Rules.MissionStakeMax));

    /// <summary>#4238: why a stake cannot be posted, or null when it can — the wallet must hold it, and the poster's stakes of
    /// this in-game day must stay within <c>MissionStakeMax</c> (refused, never silently reduced).</summary>
    private string? MissionStakeRefusal(PlayerState poster, int stake)
    {
        if (stake <= 0)
        {
            return null;
        }

        OpenWallet(poster);
        if (poster.Credits < stake)
        {
            return "@srv.mission.stake_no_credits";
        }

        int left = MissionStakeLeftToday(poster.PlayerId);
        return stake > left ? "@srv.mission.stake_day_budget:" + left.ToString(CultureInfo.InvariantCulture) : null;
    }

    /// <summary>What a poster may still stake on missions this in-game day.</summary>
    private int MissionStakeLeftToday(string playerId)
    {
        int used = MissionCredits.Days.TryGetValue(playerId, out var d) && d.Day == MarketDay ? d.Sum : 0;
        return System.Math.Max(0, _content.Market.Rules.MissionStakeMax - used);
    }

    /// <summary>#4238: takes the stake out of the poster's wallet and holds it with the mission; counts it against the day
    /// budget. <see cref="MissionStakeRefusal"/> said it fits. Called before the mission is saved.</summary>
    private void TakeMissionStake(PlayerState poster, MissionDefinition def, int stake)
    {
        if (stake <= 0 || !TrySpendCredits(poster, stake))
        {
            return;
        }

        def.CreditStake = stake;
        long day = MarketDay;
        var book = MissionCredits;
        int used = book.Days.TryGetValue(poster.PlayerId, out var d) && d.Day == day ? d.Sum : 0;
        foreach (var stale in book.Days.Where(kv => kv.Value.Day != day).Select(kv => kv.Key).ToList())
        {
            book.Days.Remove(stale); // yesterday's budgets are spent — keep the document small
        }

        book.Days[poster.PlayerId] = new PostedStakeDay { Day = day, Sum = used + stake };
        SaveMissionCredits();
    }

    /// <summary>The poster's return on a stake — the rule (and rounding) of the staked items.</summary>
    private static int MissionStakeReturn(int stake) => stake <= 0 ? 0 : (int)System.Math.Round(stake * MissionPosterReturn);

    /// <summary>Stake-with-multiplier payout (item 31): when someone ELSE completes a player's posted mission, the poster gets
    /// a multiple of their staked reward back (created — a return on a fulfilled contract) plus an in-game notice.
    /// Self-completion earns no bonus, so you can't mint items off your own mission. #4238: the staked credits come back by
    /// the same rule; a poster who is offline gets them at the next login. The staked ITEMS are paid to an online poster
    /// only — an offline poster's item return is not paid (as before the currency).</summary>
    private void RewardMissionPoster(MissionDefinition def, PlayerSession completer)
    {
        if (string.IsNullOrEmpty(def.CreatorId) || def.CreatorId == completer.State.PlayerId)
        {
            return;
        }

        int creditsBack = MissionStakeReturn(def.CreditStake);
        var poster = FindSessionByPlayerId(def.CreatorId);
        if (poster is null)
        {
            QueuePosterCredits(def.CreatorId, creditsBack, def.Title, completer.State.Name);
            return; // offline poster — the items' return is online-only; the credits wait for the next login
        }

        var posterShip = poster.Ships.TryGetValue(poster.ActiveShipId, out var ps) ? ps : _noShip;
        var posterPool = new MaterialPool(_content, poster.State, posterShip);
        var parts = new List<string>();
        foreach (var r in def.Rewards)
        {
            int back = (int)System.Math.Round(r.Count * MissionPosterReturn);
            if (back > 0)
            {
                posterPool.Add(r.Item, back);
                parts.Add($"{back}× {LocalizedName(poster.Locale, _content.GetItem(r.Item)?.NameKey, r.Item)}");
            }
        }

        if (GrantCredits(poster.State, creditsBack) > 0)
        {
            parts.Add(CreditsAmountText(poster.Locale, creditsBack));
        }

        _repo.SavePlayer(poster.State);
        SendInventory(poster);
        Send(poster, PosterPaidLine(poster.Locale, def.Title, completer.State.Name, string.Join(", ", parts)));
    }

    /// <summary>"Mission '…' completed by … — you got back …".</summary>
    private ServerMessage PosterPaidLine(string locale, string title, string completer, string items) => new()
    {
        Text = Localize(locale, "srv.mission.poster_paid")
            .Replace("{title}", title)
            .Replace("{player}", completer)
            .Replace("{items}", items),
    };

    /// <summary>An amount of credits in a server-composed line ("35 Cr").</summary>
    private string CreditsAmountText(string locale, int credits)
        => Localize(locale, "srv.credits.amount").Replace("{credits}", credits.ToString(CultureInfo.InvariantCulture));

    /// <summary>#4238: a poster return for an offline poster, kept until their next login.</summary>
    private void QueuePosterCredits(string playerId, int credits, string title, string completer)
    {
        if (credits <= 0)
        {
            return;
        }

        MissionCredits.Pending.Add(new PendingPosterCredits { PlayerId = playerId, Credits = credits, Title = title, Completer = completer });
        SaveMissionCredits();
    }

    /// <summary>#4238: pays a joining poster what their missions earned while they were away — with the line the online
    /// payout shows — exactly once (the entries leave the store as they are paid). Runs in both join paths, after the
    /// wallet was opened.</summary>
    private void PayPendingMissionCredits(PlayerSession session)
    {
        var book = MissionCredits;
        string id = session.State.PlayerId;
        var mine = book.Pending.Where(p => p.PlayerId == id).ToList();
        if (mine.Count == 0)
        {
            return;
        }

        book.Pending.RemoveAll(p => p.PlayerId == id);
        foreach (var p in mine)
        {
            GrantCredits(session.State, p.Credits);
            Send(session, PosterPaidLine(session.Locale, p.Title, p.Completer, CreditsAmountText(session.Locale, p.Credits)));
        }

        _repo.SavePlayer(session.State);
        SaveMissionCredits();
        SendInventory(session);
    }

    /// <summary>Test seam: the credits waiting for a player's next login.</summary>
    internal int PendingMissionCreditsForTest(string playerId)
        => MissionCredits.Pending.Where(p => p.PlayerId == playerId).Sum(p => p.Credits);

    /// <summary>Test seam: the ids of the player missions this player posted that are still open.</summary>
    internal IReadOnlyList<string> PostedMissionIdsForTest(string creatorId)
        => _missionDefs.Values.Where(m => m.Source == MissionSource.Player && m.CreatorId == creatorId).Select(m => m.Id).ToList();

    /// <summary>Test seam: what a poster may still stake today.</summary>
    internal int MissionStakeLeftTodayForTest(string playerId) => MissionStakeLeftToday(playerId);

    /// <summary>Test seam: posts a player mission with a credit stake through the real create handler (one objective, the
    /// given item rewards); true when it was accepted.</summary>
    internal bool CreatePlayerMissionWithCreditsForTest(string playerId, string title, string target, MissionObjectiveType type,
        int required, int credits, params ItemAmount[] rewards)
    {
        if (FindSessionByPlayerId(playerId) is not { } session)
        {
            return false;
        }

        int before = _missionDefs.Values.Count(m => m.Source == MissionSource.Player);
        HandleCreateMission(session, new CreateMissionIntent
        {
            Title = title,
            Objectives = new[] { new NetMissionObjective { Type = type.ToString(), Target = target, Required = required } },
            Rewards = rewards.Select(r => new NetReward { Item = r.Item, Count = r.Count }).ToArray(),
            Credits = credits,
        });
        return _missionDefs.Values.Count(m => m.Source == MissionSource.Player) > before;
    }
}
