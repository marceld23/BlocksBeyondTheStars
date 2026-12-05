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
/// Board missions and bounties pay credits (#4239) on top of their item reward: a delivery half the value of the goods it
/// asks for, anything else and every bounty half the value of its item reward — a readable number between
/// <see cref="SvGameServer.BoardCreditMin"/> and <see cref="SvGameServer.BoardCreditMax"/>. The credits are paid once, on
/// the turn-in, and named in its result. Authored missions, wishes and admin missions keep their rewards (no credits).
/// </summary>
public sealed class MissionCreditRewardTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_missioncr_" + Guid.NewGuid().ToString("N"));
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

    private MarketValues Values => _content.MarketValues;

    private SvGameServer Started(string world, RecordingTransport t, SqliteWorldRepository repo, bool settlements = false, long seed = 1, string? planet = null)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = seed,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = settlements,
            PlaceWrecks = false,
        };
        if (planet is not null)
        {
            config.StartPlanet = planet;
        }

        var server = new SvGameServer(config, _content, t, repo);
        server.Start();
        return server;
    }

    private static MissionDefinition Delivery(string id, string need, int count, string reward, int rewardCount) => new()
    {
        Id = id,
        Source = MissionSource.System,
        Objectives = { new MissionObjective { Type = MissionObjectiveType.Deliver, Target = need, Required = count } },
        Rewards = { new ItemAmount(reward, rewardCount) },
        Active = true,
    };

    private static MissionDefinition Survey(string id, string reward, int rewardCount) => new()
    {
        Id = id,
        Source = MissionSource.System,
        Objectives = { new MissionObjective { Type = MissionObjectiveType.Scan, Target = "creature:any", Required = 3 } },
        Rewards = { new ItemAmount(reward, rewardCount) },
        Active = true,
    };

    private static int Readable(double raw)
        => (int)Math.Clamp(Math.Round(MarketValues.Nice(raw), MidpointRounding.AwayFromZero), SvGameServer.BoardCreditMin, SvGameServer.BoardCreditMax);

    // ---------------- The rule ----------------

    [Fact]
    public void ADelivery_PaysHalfTheValueOfTheGoodsItAsksFor()
    {
        Assert.Equal(10, Values.Of("iron_ore")); // ECONOMY.md's anchor
        var def = Delivery("settle_1_0", "iron_ore", 10, "iron_plate", 3);

        Assert.Equal(50, SvGameServer.BoardCreditReward(def, Values, fromReward: false));
    }

    [Fact]
    public void AMissionThatAsksForNoGoods_PaysHalfTheValueOfItsItemReward()
    {
        var def = Survey("settle_1_s0", "titanium_plate", 4);
        double reward = Values.Of("titanium_plate") * 4;
        Assert.True(reward > 0);

        Assert.Equal(Readable(reward * 0.5), SvGameServer.BoardCreditReward(def, Values, fromReward: false));
    }

    [Fact]
    public void ABounty_PaysHalfTheValueOfItsItemReward_EvenWhenItAsksForGoods()
    {
        var def = Delivery("station_1_bounty", "iron_ore", 30, "gold_ingot", 2);
        double reward = Values.Of("gold_ingot") * 2;

        Assert.Equal(Readable(reward * 0.5), SvGameServer.BoardCreditReward(def, Values, fromReward: true));
    }

    [Fact]
    public void TheCredits_StayBetweenTheBounds_AndAreReadable()
    {
        var huge = Delivery("settle_1_c0", "iron_ore", 10_000, "iron_plate", 1);
        Assert.Equal(SvGameServer.BoardCreditMax, SvGameServer.BoardCreditReward(huge, Values, fromReward: false));

        var worthless = new MissionDefinition { Id = "settle_1_b0", Objectives = { new MissionObjective { Type = MissionObjectiveType.Build, Target = "any", Required = 20 } } };
        Assert.Equal(SvGameServer.BoardCreditMin, SvGameServer.BoardCreditReward(worthless, Values, fromReward: false));

        for (int n = 1; n <= 60; n++)
        {
            int credits = SvGameServer.BoardCreditReward(Delivery("settle_1_" + n, "copper_ore", n, "cable", 1), Values, fromReward: false);
            Assert.InRange(credits, SvGameServer.BoardCreditMin, SvGameServer.BoardCreditMax);
            Assert.Equal(MarketValues.Nice(credits), credits); // a readable number already
        }
    }

    // ---------------- Which missions pay ----------------

    [Fact]
    public void TheBoardsOfASettlement_OfferCredits_ByTheRule()
    {
        for (long seed = 1; seed <= 8; seed++)
        {
            using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "board_" + seed));
            var server = Started("board_" + seed, new RecordingTransport(), repo, settlements: true, seed, "jungle");
            if (server.SettlementMissionIds.Count == 0)
            {
                server.Stop();
                continue;
            }

            int deliveries = 0;
            foreach (string id in server.SettlementMissionIds.Where(id => !_content.Missions.ContainsKey(id)))
            {
                var def = server.MissionDefForTest(id)!;
                bool bounty = id.Contains("_bounty", StringComparison.Ordinal);
                int credits = server.MissionCreditRewardForTest(id);
                Assert.Equal(SvGameServer.BoardCreditReward(def, Values, fromReward: bounty), credits);
                Assert.InRange(credits, SvGameServer.BoardCreditMin, SvGameServer.BoardCreditMax);

                var need = def.Objectives.FirstOrDefault(o => o.Type == MissionObjectiveType.Deliver);
                if (!bounty && need is not null && Values.Of(need.Target) > 0)
                {
                    deliveries++;
                    Assert.Equal(Readable(Values.Of(need.Target) * need.Required * 0.5), credits); // by the goods, not the reward
                }
            }

            Assert.True(deliveries > 0, "a settlement board opens with delivery jobs");
            server.Stop();
            return;
        }

        throw new Xunit.Sdk.XunitException("No settlement board in 8 seeds.");
    }

    [Fact]
    public void ABoardMission_PaysItsCreditsOnTheTurnIn_ExactlyOnce()
    {
        var t = new RecordingTransport();
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "payonce"));
        var server = Started("payonce", t, repo);
        var p = server.AddLocalPlayer("Pilot");
        p.State.AboardShip = false;
        server.SetCreditsForTest("Pilot", 0);
        var def = Delivery("settle_4242_7", "iron_ore", 10, "iron_plate", 3); // a settlement board's id
        server.AddMissionDefForTest(def);
        server.AcceptMission("Pilot", def.Id);
        p.State.Inventory.Add("iron_ore", 20, 99);
        int credits = SvGameServer.BoardCreditReward(def, Values, fromReward: false);
        Assert.Equal(credits, server.MissionCreditRewardForTest(def.Id));
        Assert.Contains(t.To<MissionList>(p), l => l.Active.Any(m => m.Id == def.Id && m.CreditReward == credits)); // the mission page names it

        server.TurnInMission("Pilot", def.Id);
        server.TurnInMission("Pilot", def.Id); // a second hand-in of the same job is refused

        Assert.Equal(credits, server.CreditsForTest("Pilot"));
        Assert.Equal(10, p.State.Inventory.CountOf("iron_ore")); // delivered once
        Assert.Equal(3, p.State.Inventory.CountOf("iron_plate")); // the item reward stays
        var done = Assert.Single(t.To<MissionResult>(p), r => r.Success && r.Outcome == MissionOutcomes.Completed);
        Assert.Equal(credits, done.Credits); // the completion names the credits
        Assert.Equal(credits, t.To<InventoryUpdate>(p)[^1].Credits);
        server.Stop();
    }

    [Fact]
    public void ABounty_PaysCreditsBesideItsGold_Once()
    {
        var t = new RecordingTransport();
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "bounty"));
        var server = Started("bounty", t, repo);
        var p = server.AddLocalPlayer("Hunter");
        p.State.AboardShip = false;
        server.SetCreditsForTest("Hunter", 0);
        string id = server.GrantShipBountyForTest("Hunter");
        var def = server.MissionDefForTest(id)!;
        int credits = SvGameServer.BoardCreditReward(def, Values, fromReward: true);
        Assert.Equal(credits, server.MissionCreditRewardForTest(id));
        Assert.True(credits >= SvGameServer.BoardCreditMin);

        p.State.Missions.Single(m => m.MissionId == id).ObjectiveProgress[0] = 1; // the raider was driven off
        server.TurnInMission("Hunter", id);
        server.TurnInMission("Hunter", id);

        Assert.Equal(credits, server.CreditsForTest("Hunter"));
        Assert.Equal(credits, t.To<MissionResult>(p).Single(r => r.Success && r.Outcome == MissionOutcomes.Completed).Credits);
        server.Stop();
    }

    [Fact]
    public void AuthoredMissions_Wishes_AndAdminMissions_PayNoCredits()
    {
        var t = new RecordingTransport();
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "authored"));
        var server = Started("authored", t, repo);
        var p = server.AddLocalPlayer("Pilot");
        p.State.AboardShip = false;

        Assert.Equal(0, server.MissionCreditRewardForTest("first_iron"));
        Assert.Equal(0, server.MissionCreditRewardForTest("supply_cables")); // an authored delivery
        Assert.Equal(0, server.MissionCreditRewardForTest("chain_needs_1"));

        var wish = Delivery("wish_1_2_3_4", "iron_ore", 5, "iron_plate", 1);
        server.AddMissionDefForTest(wish);
        Assert.Equal(0, server.MissionCreditRewardForTest(wish.Id));

        var admin = Delivery("settle_1_99", "iron_ore", 5, "iron_plate", 1);
        admin.Source = MissionSource.Admin;
        server.AddMissionDefForTest(admin);
        Assert.Equal(0, server.MissionCreditRewardForTest(admin.Id));

        // Turning the authored delivery in pays its items as before — and no credits.
        int before = server.CreditsForTest("Pilot");
        p.State.Inventory.Add("cable", 5, 99);
        p.State.Missions.Add(new MissionProgress { MissionId = "supply_cables", Status = MissionStatus.Active, ObjectiveProgress = new() { 0 } });
        server.TurnInMission("Pilot", "supply_cables");
        Assert.Equal(before, server.CreditsForTest("Pilot"));
        Assert.Equal(0, t.To<MissionResult>(p).Single(r => r.Success && r.Outcome == MissionOutcomes.Completed).Credits);
        server.Stop();
    }
}
