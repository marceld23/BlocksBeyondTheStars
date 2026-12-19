// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Missions;
using BlocksBeyondTheStars.Shared.State;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Police missions (#4482): a settlement with a police station offers one "Wanted: &lt;nickname&gt;" on its board. Taking it
/// places the named robber at his hideout outside the settlement for the holder; only an arrest with the shock cuffs
/// completes it (beaten in a fight he runs off and comes back), one at a time, the definition survives a restart.
/// </summary>
public sealed class PoliceMissionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_police_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { /* best effort */ }
    }

    private SvGameServer Start(string save, long seed, out SqliteWorldRepository repo, AlienActivity bandits = AlienActivity.Normal)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, save));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = save,
            Seed = seed,
            StartPlanet = "jungle",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = true,
            PlaceWrecks = false,
            PlaceBanditCamps = false,
        };
        config.Rules.PlanetEnemies = AlienActivity.Off;
        config.Rules.Bandits = bandits;
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    /// <summary>Finds a world whose settlement has a mission board (the seed-search pattern of the bounty tests).</summary>
    private SvGameServer StartedWithBoard(out SqliteWorldRepository repo, out long seed, string savePrefix = "police",
        AlienActivity bandits = AlienActivity.Normal)
    {
        for (seed = 1; seed <= 60; seed++)
        {
            var server = Start(savePrefix + seed, seed, out repo, bandits);
            if (server.SettlementMissionIds.Count > 0)
            {
                return server;
            }

            repo.Dispose();
        }

        throw new Xunit.Sdk.XunitException("No settlement with a mission board found across 60 seeds.");
    }

    private static Vector3f BoardPos(SvGameServer server)
        => server.SettlementMarkers.First(m => m.Type == "mission_board").Pos;

    private static PlayerSession OnFoot(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        p.State.Position = BoardPos(server);
        p.State.SuitEnergy = 100f;
        var inv = p.State.Inventory;
        for (int i = 0; i < inv.SlotCount; i++)
        {
            inv.SetSlot(i, null);
        }

        return p;
    }

    private static string PoliceOffer(SvGameServer server, string playerId)
        => Assert.Single(server.AvailableBoardMissions(playerId), PoliceMissionIds.IsPoliceMission);

    /// <summary>Takes the board's police mission and lets the bandit tick place the robber.</summary>
    private static (string MissionId, CombatEntity Robber) TakeTheJob(SvGameServer server, PlayerSession p)
    {
        server.SetPoliceStationsForTest(true);
        string id = PoliceOffer(server, p.State.PlayerId);
        server.AcceptMission(p.State.PlayerId, id);
        Assert.Contains(p.State.Missions, m => m.MissionId == id && m.Status == MissionStatus.Active);
        server.TickBanditsForTest(0.1);
        var robber = server.WantedRobberForTest(p.State.PlayerId);
        Assert.NotNull(robber);
        return (id, robber!);
    }

    /// <summary>Two cuffs hits on the robber: knocked down, then arrested.</summary>
    private static void Arrest(SvGameServer server, PlayerSession p, CombatEntity robber)
    {
        p.State.Inventory.SetSlot(0, new ItemStack("shock_cuffs", 1));
        p.State.SelectedHotbarSlot = 0;
        p.State.Position = robber.Position; // step right up (the bounty tests' way: no tree or slope in between)
        server.AttackEntity(p.State.PlayerId, robber.Id);
        Assert.True(server.IsKnockedDownForTest(robber.Id));
        server.AdvanceUptimeForTest(1.05);
        server.AttackEntity(p.State.PlayerId, robber.Id);
    }

    // ---------------- ids ----------------

    [Fact]
    public void PoliceMissionIds_RoundTrip_AndRejectOtherMissions()
    {
        string id = PoliceMissionIds.Build("settle_3_abc", 2, 7, gunner: true);
        Assert.True(PoliceMissionIds.TryParse(id, out var parsed));
        Assert.Equal("settle_3_abc", parsed.Place);
        Assert.Equal(2, parsed.Slot);
        Assert.Equal(7, parsed.Nickname);
        Assert.True(parsed.Gunner);

        Assert.False(PoliceMissionIds.IsPoliceMission("settle_3_abc_bounty_camp1"));
        Assert.False(PoliceMissionIds.IsPoliceMission("first_iron"));
        Assert.False(PoliceMissionIds.IsPoliceMission(string.Empty));
        Assert.Equal("mission.police.robber.1", ArrestRules.NicknameKey(ArrestRules.NicknameCount + 1));
    }

    // ---------------- the offer ----------------

    [Fact]
    public void Offer_OnlyWithAPoliceStation_AndTheSameForEveryone()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var a = OnFoot(server, "Ada");
            server.SetPoliceStationsForTest(false);
            Assert.DoesNotContain(server.AvailableBoardMissions("Ada"), PoliceMissionIds.IsPoliceMission);

            Assert.True(server.SetPoliceStationsForTest(true) > 0);
            string id = PoliceOffer(server, "Ada");
            OnFoot(server, "Ben");
            Assert.Equal(id, PoliceOffer(server, "Ben")); // deterministic per board and slot
            Assert.False(string.IsNullOrEmpty(server.MissionGiverName(id)), "the poster names its giver");

            var text = server.PoliceMissionTextForTest("Ada", id);
            Assert.NotNull(text);
            Assert.StartsWith("Wanted: ", text!.Title);
            Assert.DoesNotContain("{name}", text.Description);
            Assert.DoesNotContain("mission.police", text.Title + text.Description);

            a.Locale = "de";
            var german = server.PoliceMissionTextForTest("Ada", id);
            Assert.StartsWith("Gesucht: ", german!.Title);
            Assert.True(server.MissionCreditRewardForTest(id) > 0, "a police job pays credits like a bounty");
        }
    }

    [Fact]
    public void NoOffer_WhenTheWorldHasNoBandits()
    {
        var server = StartedWithBoard(out var repo, out _, savePrefix: "nobandits", bandits: AlienActivity.Off);
        using (repo)
        {
            OnFoot(server, "Ada");
            server.SetPoliceStationsForTest(true);
            Assert.DoesNotContain(server.AvailableBoardMissions("Ada"), PoliceMissionIds.IsPoliceMission);
        }
    }

    // ---------------- the wanted robber ----------------

    [Fact]
    public void Accepting_PlacesTheRobberAtHisHideout_AwayFromThePlayer_AndMarksIt()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var (id, robber) = TakeTheJob(server, p);

            var hideout = server.PoliceHideoutForTest(id);
            Assert.NotNull(hideout);
            Assert.Equal(hideout!.Value.X, robber.Position.X, 1);
            Assert.Equal(hideout.Value.Z, robber.Position.Z, 1);
            float dx = robber.Position.X - p.State.Position.X, dz = robber.Position.Z - p.State.Position.Z;
            Assert.True((dx * dx) + (dz * dz) >= ArrestRules.SpawnClearance * ArrestRules.SpawnClearance, "never on top of the player");
            Assert.Empty(robber.Loot); // nothing to win in a fight

            Assert.Contains(server.VisibleMarkersForTest("Ada"), m => m.Id == "police:" + id);

            server.TickBanditsForTest(0.1);
            Assert.Single(server.Bandits, b => b.WantedMissionId == id); // one robber, not one per tick
        }
    }

    [Fact]
    public void Arrest_CompletesTheJob_AndTurnInPaysCredits()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var (id, robber) = TakeTheJob(server, p);

            Arrest(server, p, robber);

            Assert.DoesNotContain(robber, server.Bandits);
            var pr = p.State.Missions.First(m => m.MissionId == id);
            Assert.Equal(1, pr.ObjectiveProgress[0]);
            Assert.DoesNotContain(server.VisibleMarkersForTest("Ada"), m => m.Id == "police:" + id);

            server.TickBanditsForTest(0.1);
            Assert.Null(server.WantedRobberForTest("Ada")); // caught is caught

            int credits = p.State.Credits;
            int plates = p.State.Inventory.CountOf("titanium_plate");
            p.State.Position = BoardPos(server);
            server.TurnInMission("Ada", id);
            Assert.Equal(MissionStatus.TurnedIn, pr.Status);
            Assert.True(p.State.Credits > credits, "the police pay credits");
            Assert.True(p.State.Inventory.CountOf("titanium_plate") >= plates + 2);
        }
    }

    [Fact]
    public void BeatenInAFight_HeRunsOff_AndComesBackAfterAMinute()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var (id, robber) = TakeTheJob(server, p);

            robber.Hull = 1f;
            p.State.AchievementCounters.TryGetValue(AchievementCounters.Defeat, out int defeatsBefore);
            p.State.SelectedHotbarSlot = 8; // bare hands
            p.State.Position = robber.Position;
            server.AdvanceUptimeForTest(MeleeRules.FistCooldownSeconds);
            for (int i = 0; i < 10 && server.Bandits.Contains(robber); i++)
            {
                server.AttackEntity("Ada", robber.Id);
            }

            Assert.DoesNotContain(robber, server.Bandits);
            var pr = p.State.Missions.First(m => m.MissionId == id);
            Assert.True(pr.ObjectiveProgress.Count == 0 || pr.ObjectiveProgress[0] == 0, "a fight is no arrest");
            Assert.Equal(MissionStatus.Active, pr.Status);
            p.State.AchievementCounters.TryGetValue(AchievementCounters.Defeat, out int defeatsAfter);
            Assert.Equal(defeatsBefore, defeatsAfter); // no win to farm: he only ran off

            p.State.Position = BoardPos(server);
            server.TickBanditsForTest(0.1);
            Assert.Null(server.WantedRobberForTest("Ada")); // he is still running

            server.AdvanceUptimeForTest(ArrestRules.ReturnSeconds + 1.0);
            server.TickBanditsForTest(0.1);
            Assert.NotNull(server.WantedRobberForTest("Ada")); // back at his hideout
        }
    }

    [Fact]
    public void AnotherPlayersArrest_CompletesTheHoldersJob()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var holder = OnFoot(server, "Ada");
            var (id, robber) = TakeTheJob(server, holder);
            var buddy = OnFoot(server, "Ben");

            Arrest(server, buddy, robber);

            Assert.Equal(1, holder.State.Missions.First(m => m.MissionId == id).ObjectiveProgress[0]);
        }
    }

    [Fact]
    public void OnePoliceJobAtATime()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var (id, _) = TakeTheJob(server, p);
            Assert.DoesNotContain(server.AvailableBoardMissions("Ada"), PoliceMissionIds.IsPoliceMission);

            // A forged second police id is refused at accept time too.
            Assert.True(PoliceMissionIds.TryParse(id, out var parsed));
            string other = PoliceMissionIds.Build(parsed.Place, parsed.Slot + 1, parsed.Nickname, parsed.Gunner);
            server.AcceptMission("Ada", other);
            Assert.DoesNotContain(p.State.Missions, m => m.MissionId == other);
        }
    }

    [Fact]
    public void TheRobberLeaves_WhenTheHolderLogsOff()
    {
        var server = StartedWithBoard(out var repo, out _);
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            TakeTheJob(server, p);

            OnFoot(server, "Ben"); // somebody stays on the surface for the bandit tick
            server.DisconnectLocalPlayerForTest("Ada");
            server.TickBanditsForTest(0.1);
            Assert.DoesNotContain(server.Bandits, b => b.WantedHolderId == "Ada");
        }
    }

    [Fact]
    [Trait("Category", "Slow")]
    public void HeldPoliceJob_SurvivesARestart_AndTheRobberComesBack()
    {
        var server = StartedWithBoard(out var repo, out var seed, savePrefix: "policerestart");
        string id;
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            (id, _) = TakeTheJob(server, p);
            server.Stop();
        }

        var reloaded = Start("policerestart" + seed, seed, out var repo2);
        using (repo2)
        {
            Assert.False(string.IsNullOrEmpty(reloaded.MissionGiverName(id)), "the police job's definition survives a restart");
            var p = reloaded.AddLocalPlayer("Ada");
            Assert.Contains(p.State.Missions, m => m.MissionId == id && m.Status == MissionStatus.Active);
            p.State.AboardShip = false;
            p.State.Position = BoardPos(reloaded);
            reloaded.TickBanditsForTest(0.1);
            Assert.NotNull(reloaded.WantedRobberForTest("Ada"));
        }
    }
}
