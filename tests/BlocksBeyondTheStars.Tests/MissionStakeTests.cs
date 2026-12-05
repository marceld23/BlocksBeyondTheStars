// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Missions;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Player-posted missions with a credit stake (#4238): posting takes the stake out of the wallet and holds it with the
/// mission (saved with it); whoever completes the mission receives it; the poster gets 1.5 times it back — only when
/// somebody else completed it, and when offline at the next login, exactly once. The stake is capped per mission and,
/// summed, per poster and in-game day; a stake the wallet or the day's budget cannot carry is refused with nothing taken.
/// #4252: the staked items come back by the same way — an offline poster gets them at the next login, and what finds no
/// room waits for a later login instead of being destroyed.
/// </summary>
public sealed class MissionStakeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_stake_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch
        {
            // best-effort temp cleanup
        }
    }

    private int Cap => _content.Market.Rules.MissionStakeMax;

    private SvGameServer Started(string world, RecordingTransport t, SqliteWorldRepository repo)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 1,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
        };
        var server = new SvGameServer(config, _content, t, repo);
        server.Start();
        return server;
    }

    private SqliteWorldRepository Repo(string world) => new(new SaveGamePaths(_root, world));

    private static PlayerSession Player(SvGameServer server, string name, int credits)
    {
        var s = server.AddLocalPlayer(name);
        s.State.AboardShip = false;
        server.SetCreditsForTest(name, credits);
        return s;
    }

    /// <summary>Alice posts "collect 2 iron ore" with one carbon and <paramref name="credits"/> as reward; returns its id.</summary>
    private static string Post(SvGameServer server, int credits, bool withItem = true)
    {
        var poster = server.Sessions.Values.Single(s => s.State.PlayerId == "Alice");
        if (withItem)
        {
            poster.State.Inventory.Add("carbon", 1, 99);
        }

        var before = server.PostedMissionIdsForTest("Alice").ToHashSet();
        var rewards = withItem ? new[] { new ItemAmount("carbon", 1) } : Array.Empty<ItemAmount>();
        Assert.True(server.CreatePlayerMissionWithCreditsForTest("Alice", "Ore please", "iron_ore", MissionObjectiveType.Collect, 2, credits, rewards));
        return server.PostedMissionIdsForTest("Alice").Single(id => !before.Contains(id));
    }

    private static void Complete(SvGameServer server, PlayerSession who, string missionId)
    {
        who.State.Inventory.Add("iron_ore", 2, 99);
        server.AcceptMission(who.State.PlayerId, missionId);
        server.TurnInMission(who.State.PlayerId, missionId);
        Assert.DoesNotContain(who.State.Missions, m => m.MissionId == missionId); // turned in and gone
    }

    private static MissionResult LastFailure(RecordingTransport t, PlayerSession who)
        => t.To<MissionResult>(who).Last(r => !r.Success);

    [Fact]
    public void Posting_WithoutCredits_TakesNoCredits()
    {
        var t = new RecordingTransport();
        using var repo = Repo("nocredits");
        var server = Started("nocredits", t, repo);
        Player(server, "Alice", 100);

        string id = Post(server, 0);

        Assert.Equal(100, server.CreditsForTest("Alice"));
        Assert.Equal(0, server.MissionDefForTest(id)!.CreditStake);
        Assert.Equal(0, server.MissionCreditRewardForTest(id));
        server.Stop();
    }

    [Fact]
    public void Posting_WithCredits_TakesThemAndHoldsThemWithTheMission()
    {
        var t = new RecordingTransport();
        using var repo = Repo("withcredits");
        var server = Started("withcredits", t, repo);
        var alice = Player(server, "Alice", 100);

        string id = Post(server, 60);

        Assert.Equal(40, server.CreditsForTest("Alice"));
        Assert.Equal(60, server.MissionDefForTest(id)!.CreditStake);
        Assert.Equal(60, server.MissionCreditRewardForTest(id));
        Assert.Equal(40, t.To<InventoryUpdate>(alice)[^1].Credits);
        Assert.Equal(60, repo.ListMissions().Single(m => m.Id == id).CreditStake); // saved with it

        // The mission list names it — available to others, active for whoever holds it.
        var bob = Player(server, "Bob", 0);
        server.AcceptMission("Bob", id);
        Assert.Contains(t.To<MissionList>(bob), l => l.Active.Any(m => m.Id == id && m.CreditReward == 60));
        server.Stop();
    }

    [Fact]
    public void ACreditsOnlyMission_IsAllowed()
    {
        var t = new RecordingTransport();
        using var repo = Repo("creditsonly");
        var server = Started("creditsonly", t, repo);
        Player(server, "Alice", 100);

        string id = Post(server, 30, withItem: false);

        Assert.Empty(server.MissionDefForTest(id)!.Rewards);
        Assert.Equal(30, server.MissionDefForTest(id)!.CreditStake);
        Assert.Equal(70, server.CreditsForTest("Alice"));
        server.Stop();
    }

    [Fact]
    public void TheStake_IsCappedPerMission()
    {
        var t = new RecordingTransport();
        using var repo = Repo("cap");
        var server = Started("cap", t, repo);
        Player(server, "Alice", 5000);

        string id = Post(server, Cap * 5);

        Assert.Equal(Cap, server.MissionDefForTest(id)!.CreditStake);
        Assert.Equal(5000 - Cap, server.CreditsForTest("Alice"));
        server.Stop();
    }

    [Fact]
    public void TheStakesOfOneDay_AreCappedInTotal_AndAPostingAboveIsRefused()
    {
        var t = new RecordingTransport();
        using var repo = Repo("daybudget");
        var server = Started("daybudget", t, repo);
        var alice = Player(server, "Alice", 5000);

        Post(server, Cap - 50);
        Assert.Equal(50, server.MissionStakeLeftTodayForTest("Alice"));
        alice.State.Inventory.Add("carbon", 1, 99);
        int carbon = alice.State.Inventory.CountOf("carbon");
        int open = server.PostedMissionIdsForTest("Alice").Count;

        Assert.False(server.CreatePlayerMissionWithCreditsForTest("Alice", "More", "iron_ore", MissionObjectiveType.Collect, 2, 80, new ItemAmount("carbon", 1)));

        Assert.Equal("@srv.mission.stake_day_budget:50", LastFailure(t, alice).Reason); // refused, not reduced
        Assert.Equal(5000 - (Cap - 50), server.CreditsForTest("Alice"));
        Assert.Equal(carbon, alice.State.Inventory.CountOf("carbon")); // nothing taken
        Assert.Equal(open, server.PostedMissionIdsForTest("Alice").Count);

        Post(server, 50); // the rest of the day's budget still fits
        Assert.Equal(0, server.MissionStakeLeftTodayForTest("Alice"));

        server.AdvanceSystemDaysForTest(1.0); // the next in-game day: a fresh budget
        Assert.Equal(Cap, server.MissionStakeLeftTodayForTest("Alice"));
        Post(server, Cap);
        server.Stop();
    }

    [Fact]
    public void TooFewCredits_IsRefused_AndNothingIsTaken()
    {
        var t = new RecordingTransport();
        using var repo = Repo("toofew");
        var server = Started("toofew", t, repo);
        var alice = Player(server, "Alice", 30);
        alice.State.Inventory.Add("carbon", 1, 99);

        Assert.False(server.CreatePlayerMissionWithCreditsForTest("Alice", "Ore", "iron_ore", MissionObjectiveType.Collect, 2, 50, new ItemAmount("carbon", 1)));

        Assert.Equal("@srv.mission.stake_no_credits", LastFailure(t, alice).Reason);
        Assert.Equal(30, server.CreditsForTest("Alice"));
        Assert.Equal(1, alice.State.Inventory.CountOf("carbon"));
        Assert.Equal(Cap, server.MissionStakeLeftTodayForTest("Alice")); // a refused posting uses no budget
        server.Stop();
    }

    [Fact]
    public void Completion_PaysTheCompleterTheStake_AndThePosterTheReturn()
    {
        var t = new RecordingTransport();
        using var repo = Repo("complete");
        var server = Started("complete", t, repo);
        Player(server, "Alice", 200);
        var bob = Player(server, "Bob", 10);
        string id = Post(server, 100);

        Complete(server, bob, id);

        Assert.Equal(110, server.CreditsForTest("Bob"));                // the stake
        Assert.Equal(1, bob.State.Inventory.CountOf("carbon"));         // with the items
        Assert.Equal(100 + 150, server.CreditsForTest("Alice"));        // 1.5 × the stake back, like the items
        Assert.Equal(100, t.To<MissionResult>(bob).Last(r => r.Success && r.Outcome == MissionOutcomes.Completed).Credits);
        Assert.Equal(0, server.PendingMissionCreditsForTest("Alice"));
        server.Stop();
    }

    [Fact]
    public void ThePostersOwnCompletion_ReturnsTheStake_AndNothingMore()
    {
        var t = new RecordingTransport();
        using var repo = Repo("own");
        var server = Started("own", t, repo);
        var alice = Player(server, "Alice", 200);
        string id = Post(server, 100);
        Assert.Equal(100, server.CreditsForTest("Alice"));

        Complete(server, alice, id);

        Assert.Equal(200, server.CreditsForTest("Alice")); // the own stake back — no bonus
        Assert.Equal(0, server.PendingMissionCreditsForTest("Alice"));
        server.Stop();
    }

    [Fact]
    public void AnOfflinePoster_IsPaidAtTheNextLogin_ExactlyOnce()
    {
        var t = new RecordingTransport();
        using var repo = Repo("offline");
        var server = Started("offline", t, repo);
        Player(server, "Alice", 200);
        var bob = Player(server, "Bob", 0);
        string id = Post(server, 100);
        server.DisconnectLocalPlayerForTest("Alice");

        Complete(server, bob, id);

        Assert.Equal(100, server.CreditsForTest("Bob"));
        Assert.Equal(150, server.PendingMissionCreditsForTest("Alice"));
        Assert.Equal(100, repo.LoadPlayer("Alice")!.Credits); // not paid while away

        var back = server.AddLocalPlayer("Alice");
        Assert.Equal(250, back.State.Credits);
        Assert.Equal(0, server.PendingMissionCreditsForTest("Alice"));
        Assert.Contains(t.To<ServerMessage>(back), m => m.Text.Length > 0 && m.Text.Contains("Ore please", StringComparison.Ordinal));
        Assert.Equal(250, t.To<InventoryUpdate>(back)[^1].Credits);

        server.DisconnectLocalPlayerForTest("Alice");
        var again = server.AddLocalPlayer("Alice");
        Assert.Equal(250, again.State.Credits); // only once
        server.Stop();
    }

    [Fact]
    public void APendingPayout_SurvivesARestart()
    {
        using var repo = Repo("restartpay");
        var server = Started("restartpay", new RecordingTransport(), repo);
        Player(server, "Alice", 200);
        var bob = Player(server, "Bob", 0);
        string id = Post(server, 40);
        server.DisconnectLocalPlayerForTest("Alice");
        Complete(server, bob, id);
        server.Stop();

        var restarted = Started("restartpay", new RecordingTransport(), repo);
        Assert.Equal(60, restarted.PendingMissionCreditsForTest("Alice"));
        Assert.Equal(2, restarted.PendingMissionItemsForTest("Alice", "carbon")); // #4252: the items wait as well
        var alice = restarted.AddLocalPlayer("Alice");
        Assert.Equal(160 + 60, alice.State.Credits);
        Assert.Equal(2, alice.State.Inventory.CountOf("carbon"));
        restarted.Stop();
    }

    [Fact]
    public void AnOfflinePoster_GetsTheItemsBack_AtTheNextLogin_ExactlyOnce()
    {
        var t = new RecordingTransport();
        using var repo = Repo("offlineitems");
        var server = Started("offlineitems", t, repo);
        Player(server, "Alice", 200);
        var bob = Player(server, "Bob", 0);
        string id = Post(server, 40);
        server.DisconnectLocalPlayerForTest("Alice");

        Complete(server, bob, id);

        Assert.Equal(1, bob.State.Inventory.CountOf("carbon"));                 // the completer gets the staked item
        Assert.Equal(2, server.PendingMissionItemsForTest("Alice", "carbon"));  // 1.5 × 1, rounded — it waits with the credits
        Assert.Equal(0, repo.LoadPlayer("Alice")!.Inventory.CountOf("carbon")); // not paid while away

        var back = server.AddLocalPlayer("Alice");
        Assert.Equal(2, back.State.Inventory.CountOf("carbon"));
        Assert.Equal(160 + 60, back.State.Credits);
        Assert.Equal(0, server.PendingMissionItemsForTest("Alice", "carbon"));
        Assert.Contains(t.To<ServerMessage>(back), m => m.Text.Contains("Ore please", StringComparison.Ordinal) && m.Text.Contains("2×", StringComparison.Ordinal));

        server.DisconnectLocalPlayerForTest("Alice");
        var again = server.AddLocalPlayer("Alice");
        Assert.Equal(2, again.State.Inventory.CountOf("carbon")); // only once
        server.Stop();
    }

    [Fact]
    public void AReturnWithoutRoom_Waits_AndComesAtTheNextLoginWithRoom()
    {
        var t = new RecordingTransport();
        using var repo = Repo("noroom");
        var server = Started("noroom", t, repo);
        var alice = Player(server, "Alice", 200);
        var bob = Player(server, "Bob", 0);
        string id = Post(server, 40);
        alice.State.Inventory.Add("iron_ore", 100_000, 99); // every slot of the backpack full, and not aboard: no hold

        Complete(server, bob, id);

        Assert.Equal(0, alice.State.Inventory.CountOf("carbon"));
        Assert.Equal(160 + 60, alice.State.Credits);                            // credits need no room
        Assert.Equal(2, server.PendingMissionItemsForTest("Alice", "carbon"));  // the items are kept, not destroyed
        Assert.Equal(0, server.PendingMissionCreditsForTest("Alice"));          // …and the credits are not paid twice
        Assert.Contains(t.To<ServerMessage>(alice), m => m.Text.StartsWith("No room for 2×", StringComparison.Ordinal));

        Assert.True(alice.State.Inventory.Remove("iron_ore", 2 * 99)); // make room
        server.DisconnectLocalPlayerForTest("Alice");
        var back = server.AddLocalPlayer("Alice");
        Assert.Equal(2, back.State.Inventory.CountOf("carbon"));
        Assert.Equal(160 + 60, back.State.Credits);
        Assert.Equal(0, server.PendingMissionItemsForTest("Alice", "carbon"));
        server.Stop();
    }

    [Fact]
    public void APayoutStoredBeforeTheItemsWereKept_IsStillPaid()
    {
        using var repo = Repo("oldbook");
        Started("oldbook", new RecordingTransport(), repo).Stop(); // creates the save
        repo.SaveNamedBlob("mission_credits",
            "{\"Pending\":[{\"PlayerId\":\"Alice\",\"Credits\":30,\"Title\":\"Old job\",\"Completer\":\"Bob\"}],\"Days\":{}}");
        var server = Started("oldbook", new RecordingTransport(), repo);
        Assert.Equal(30, server.PendingMissionCreditsForTest("Alice"));

        var alice = server.AddLocalPlayer("Alice"); // a new character: the starting balance, then the waiting payout
        Assert.Equal(0, server.PendingMissionCreditsForTest("Alice"));
        Assert.Equal(_content.Market.Rules.StartingCredits + 30, alice.State.Credits);
        server.Stop();
    }

    [Fact]
    public void AMission_IsSavedAndLoaded_WithItsStake()
    {
        using var repo = Repo("persist");
        var server = Started("persist", new RecordingTransport(), repo);
        Player(server, "Alice", 300);
        string id = Post(server, 80);
        server.Stop();

        var restarted = Started("persist", new RecordingTransport(), repo);
        Assert.Equal(80, restarted.MissionDefForTest(id)!.CreditStake);
        Assert.Equal(80, restarted.MissionCreditRewardForTest(id));
        var bob = Player(restarted, "Bob", 0);
        Complete(restarted, bob, id);
        Assert.Equal(80, restarted.CreditsForTest("Bob"));
        Assert.Equal(120, restarted.PendingMissionCreditsForTest("Alice")); // Alice is offline after the restart
        restarted.Stop();
    }
}
