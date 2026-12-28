// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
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
/// The police officer hands out the wanted poster in conversation (#4501, Justus: "How do I get the police's jobs?"): his
/// talk takes this settlement's "Wanted: …" job (the very one its board offers), names the robber and marks the hideout,
/// says where the robber hides, takes the caught robber back (the reward, as at the board), and stays quiet without bandits.
/// His bubble points to the wanted poster while a job is on offer. The job itself runs in <see cref="PoliceMissionTests"/>.
/// </summary>
public sealed class PoliceTalkTests : IDisposable
{
    private const int AskJob = 0;
    private const int AskWhere = 1;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_policetalk_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly Dictionary<string, string> _en = TestLocales.Load("en");

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { /* best effort */ }
    }

    /// <summary>A world whose settlement has a mission board, a police station and its officer beside the board.</summary>
    private (SvGameServer Server, RecordingTransport Transport, SqliteWorldRepository Repo, int Officer) StartedWithOfficer(
        string savePrefix, AlienActivity bandits = AlienActivity.Normal)
    {
        for (long seed = 1; seed <= 60; seed++)
        {
            var repo = new SqliteWorldRepository(new SaveGamePaths(_root, savePrefix + seed));
            var transport = new RecordingTransport();
            var config = new ServerConfig
            {
                WorldName = savePrefix + seed,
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
            var server = new SvGameServer(config, _content, transport, repo);
            server.Start();
            if (server.SettlementMissionIds.Count > 0 && server.SetPoliceStationsForTest(true) > 0)
            {
                int officer = server.AddPoliceOfficerForTest();
                Assert.True(officer > 0);
                return (server, transport, repo, officer);
            }

            server.Stop();
            repo.Dispose();
        }

        throw new Xunit.Sdk.XunitException("No settlement with a mission board found across 60 seeds.");
    }

    private static PlayerSession OnFoot(SvGameServer server, string name)
    {
        var p = server.AddLocalPlayer(name);
        p.State.AboardShip = false;
        p.State.Position = server.SettlementMarkers.First(m => m.Type == "mission_board").Pos;
        p.State.SuitEnergy = 100f;
        var inv = p.State.Inventory;
        for (int i = 0; i < inv.SlotCount; i++)
        {
            inv.SetSlot(i, null);
        }

        return p;
    }

    /// <summary>Talks to the officer, picks <paramref name="choice"/> and returns the officer's answer.</summary>
    private static string Ask(SvGameServer server, RecordingTransport transport, PlayerSession p, int officer, int choice, bool swap = false)
    {
        server.TalkToNpcForTest(p.State.PlayerId, officer);
        Assert.Equal("police_officer", server.ActiveDialogForTest(p.State.PlayerId)?.Key);
        server.ChooseDialogForTest(p.State.PlayerId, choice, officer);
        var answer = transport.To<NpcDialogState>(p).Last(d => d.NpcId == officer);
        Assert.Equal(!swap, answer.End); // the swap is a second step with a yes and a no
        Assert.Equal(swap ? 2 : 0, answer.Choices.Length);
        return answer.Text;
    }

    /// <summary>What the officer says when he offers the swap (#4742): why, and the question.</summary>
    private string SwapOffer(string reasonKey, string missionId)
        => _en["dlg.police_officer." + reasonKey].Replace("{name}", Robber(missionId)) + "\n\n" + _en["dlg.police_officer.prompt_swap"];

    /// <summary>Answers the officer's swap question and returns what he says.</summary>
    private static string Swap(SvGameServer server, RecordingTransport transport, PlayerSession p, int officer, bool yes)
    {
        server.ChooseDialogForTest(p.State.PlayerId, yes ? 0 : 1, officer);
        var answer = transport.To<NpcDialogState>(p).Last(d => d.NpcId == officer);
        Assert.True(answer.End);
        return answer.Text;
    }

    private static MissionProgress OpenPoliceJob(PlayerSession p)
        => Assert.Single(p.State.Missions, m => PoliceMissionIds.IsPoliceMission(m.MissionId) && m.Status != MissionStatus.TurnedIn);

    private string Robber(string missionId)
    {
        Assert.True(PoliceMissionIds.TryParse(missionId, out var parsed));
        return _en[ArrestRules.NicknameKey(parsed.Nickname)];
    }

    [Fact]
    public void TheOfficer_HandsOutTheBoardsWantedJob_NamesTheRobber_AndMarksTheHideout()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkjob");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            string offered = Assert.Single(server.AvailableBoardMissions("Ada"), PoliceMissionIds.IsPoliceMission);
            p.State.Position = new Vector3f(p.State.Position.X + 40f, p.State.Position.Y, p.State.Position.Z); // away from the board…
            int there = server.AddPoliceOfficerForTest(41.2f); // …to an officer of the same station there
            server.TalkToNpcForTest("Ada", there);
            var bubble = transport.To<NpcGreeting>(p).Last(g => g.NpcId == there);
            Assert.Equal(_en["npc.police_officer.line.wanted"], bubble.Text); // the bubble points to the poster

            server.ChooseDialogForTest("Ada", AskJob, there);
            string answer = transport.To<NpcDialogState>(p).Last(d => d.NpcId == there).Text;
            var held = Assert.Single(p.State.Missions, m => PoliceMissionIds.IsPoliceMission(m.MissionId));
            Assert.Equal(offered, held.MissionId); // the very job the board offers
            Assert.Equal(MissionStatus.Active, held.Status);
            Assert.Contains(Robber(offered), answer, StringComparison.Ordinal);
            Assert.Contains(_en["dlg.police_officer.r_job_cuffs"], answer, StringComparison.Ordinal); // no cuffs in the bag
            Assert.Contains(transport.To<MarkerList>(p).Last().Markers, m => m.Id.EndsWith(offered, StringComparison.Ordinal));

            server.TickBanditsForTest(0.1);
            Assert.NotNull(server.WantedRobberForTest("Ada"));

            // Asked again: the robber is still at large; asked where: the hideout is named.
            Assert.Equal(_en["dlg.police_officer.r_busy"].Replace("{name}", Robber(offered)), Ask(server, transport, p, there, AskJob));
            Assert.Equal(_en["dlg.police_officer.r_where"].Replace("{name}", Robber(offered)), Ask(server, transport, p, there, AskWhere));
            Assert.Single(p.State.Missions, m => PoliceMissionIds.IsPoliceMission(m.MissionId)); // never a second one
            server.Stop();
        }
    }

    [Fact]
    public void TheCaughtRobber_IsTurnedInAtTheOfficer_WithTheReward()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkturnin");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            Ask(server, transport, p, officer, AskJob);
            string id = Assert.Single(p.State.Missions, m => PoliceMissionIds.IsPoliceMission(m.MissionId)).MissionId;
            server.TickBanditsForTest(0.1);
            var robber = server.WantedRobberForTest("Ada");
            Assert.NotNull(robber);

            var back = p.State.Position;
            p.State.Inventory.SetSlot(0, new ItemStack("shock_cuffs", 1));
            p.State.SelectedHotbarSlot = 0;
            p.State.Position = robber!.Position;
            server.AttackEntity("Ada", robber.Id);
            server.AdvanceUptimeForTest(1.05);
            server.AttackEntity("Ada", robber.Id);
            Assert.Null(server.WantedRobberForTest("Ada"));
            Assert.Contains(transport.TextsTo(p), t => t.StartsWith("@srv.police.caught:", StringComparison.Ordinal));

            p.State.Position = back;
            Assert.Equal(_en["dlg.police_officer.r_thanks"], Ask(server, transport, p, officer, AskJob));
            Assert.Equal(MissionStatus.TurnedIn, p.State.Missions.Single(m => m.MissionId == id).Status);
            Assert.True(p.State.Inventory.CountOf("titanium_plate") >= 2, "the reward is paid as at the board");
            Assert.Equal(_en["dlg.police_officer.r_where_none"], Ask(server, transport, p, officer, AskWhere));
            server.Stop();
        }
    }

    /// <summary>#4734: with a job from another world the officer pointed to a marker this world's map never shows.</summary>
    [Fact]
    public void AJobFromAnotherWorld_IsNamedAsThat_InsteadOfAMarker()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkfar");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            string far = PoliceMissionIds.Build("settle_1234567", 0, 3, gunner: false);
            p.State.Missions.Add(new MissionProgress { MissionId = far, Status = MissionStatus.Active, ObjectiveProgress = { 0 } });

            string expected = _en["dlg.police_officer.r_other_world"].Replace("{name}", Robber(far));
            Assert.Equal(SwapOffer("r_swap_far", far), Ask(server, transport, p, officer, AskJob, swap: true));
            Assert.Equal(expected, Ask(server, transport, p, officer, AskWhere));
            Assert.DoesNotContain(transport.To<MarkerList>(p).Last().Markers, m => m.Id.EndsWith(far, StringComparison.Ordinal));
            server.Stop();
        }
    }

    /// <summary>A second city with a police station 300 blocks away: the player stands at its board, and its job.</summary>
    private static string FarburgsJob(SvGameServer server, PlayerSession p)
    {
        var board = new Vector3f(p.State.Position.X + 300f, p.State.Position.Y, p.State.Position.Z);
        var at = board.ToBlock();
        server.RegisterTestSettlementForTest("Farburg", new Vector3i(at.X - 20, at.Y - 5, at.Z - 20), new Vector3i(at.X + 20, at.Y + 20, at.Z + 20));
        server.AddSettlementMarkerForTest("Farburg", "mission_board", board);
        server.SetPoliceStationsForTest(true);
        p.State.Position = board;
        return Assert.Single(server.AvailableBoardMissions(p.State.PlayerId), PoliceMissionIds.IsPoliceMission);
    }

    /// <summary>#4734: the robber of another city of this world is on the map, but not "just outside" this one.</summary>
    [Fact]
    public void AJobFromAnotherCityOfThisWorld_IsNamedAsThat()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkcity");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var home = p.State.Position;
            string far = FarburgsJob(server, p);
            p.State.Missions.Add(new MissionProgress { MissionId = far, Status = MissionStatus.Active, ObjectiveProgress = { 0 } });

            p.State.Position = home;
            string expected = _en["dlg.police_officer.r_other_city"].Replace("{name}", Robber(far));
            Assert.Equal(SwapOffer("r_swap_far", far), Ask(server, transport, p, officer, AskJob, swap: true));
            Assert.Equal(expected, Ask(server, transport, p, officer, AskWhere));
            Assert.Contains(transport.To<MarkerList>(p).Last().Markers, m => m.Id.EndsWith(far, StringComparison.Ordinal));
            server.Stop();
        }
    }

    /// <summary>#4734: without a spot for the robber the job could never be done and blocked every other police job.</summary>
    [Fact]
    public void WithoutASpotForTheHideout_NoJobIsOffered_AndAHeldOneSaysSo()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talknospot");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var late = server.AddLocalPlayer("Ben");
            late.State.AboardShip = false;
            late.State.Position = p.State.Position;
            Ask(server, transport, p, officer, AskJob);
            string id = Assert.Single(p.State.Missions, m => PoliceMissionIds.IsPoliceMission(m.MissionId)).MissionId;

            Assert.Contains(id, server.AvailableBoardMissions("Ben")); // the same poster for everybody
            FloodTheHideouts(server, id);
            Assert.Equal(_en["dlg.police_officer.r_hidden"].Replace("{name}", Robber(id)), Ask(server, transport, p, officer, AskWhere));
            Assert.DoesNotContain(server.AvailableBoardMissions("Ben"), PoliceMissionIds.IsPoliceMission);
            Assert.Equal(_en["dlg.police_officer.r_quiet"], Ask(server, transport, late, officer, AskJob));

            // #4742: whoever holds it gets the station's next job whose robber can be found.
            Assert.Equal(SwapOffer("r_swap_hidden", id), Ask(server, transport, p, officer, AskJob, swap: true));
            Swap(server, transport, p, officer, yes: true);
            var held = OpenPoliceJob(p);
            Assert.NotEqual(id, held.MissionId);
            Assert.True(PoliceMissionIds.TryParse(id, out var old));
            Assert.True(PoliceMissionIds.TryParse(held.MissionId, out var now));
            Assert.Equal(old.Place, now.Place);
            Assert.True(now.Slot > old.Slot);
            Assert.NotNull(server.PoliceHideoutForTest(held.MissionId));
            Assert.Equal(_en["dlg.police_officer.r_busy"].Replace("{name}", Robber(held.MissionId)), Ask(server, transport, p, officer, AskJob));
            server.Stop();
        }
    }

    /// <summary>#4742: a job from elsewhere is swapped for the very job this station offers everybody, without a penalty, and
    /// only once a day: no way to try for a better one.</summary>
    [Fact]
    public void AJobFromElsewhere_IsSwappedForTheOneFromHere_OnceADay()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkswap");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            string here = Assert.Single(server.AvailableBoardMissions("Ada"), PoliceMissionIds.IsPoliceMission);
            string far = PoliceMissionIds.Build("settle_1234567", 0, 3, gunner: false);
            var held = new MissionProgress { MissionId = far, Status = MissionStatus.Active, ObjectiveProgress = { 0 } };
            p.State.Missions.Add(held);
            var bag = p.State.Inventory.Slots.Select(s => s?.Item).ToList();
            server.SetSystemTimeDaysForTest(10.4);

            // "No": everything stays as it was, and he offers it again.
            Ask(server, transport, p, officer, AskJob, swap: true);
            Assert.Equal(_en["dlg.police_officer.r_keep"], Swap(server, transport, p, officer, yes: false));
            Assert.Same(held, OpenPoliceJob(p));

            // "Yes": the job of this station's own poster, the other one gone, nothing paid and nothing taken.
            Ask(server, transport, p, officer, AskJob, swap: true);
            string answer = Swap(server, transport, p, officer, yes: true);
            Assert.StartsWith(_en["dlg.police_officer.r_job"].Replace("{name}", Robber(here)), answer, StringComparison.Ordinal);
            Assert.Equal(here, OpenPoliceJob(p).MissionId);
            Assert.DoesNotContain(p.State.Missions, m => m.MissionId == far);
            Assert.Equal(bag, p.State.Inventory.Slots.Select(s => s?.Item));
            Assert.Contains(transport.To<MarkerList>(p).Last().Markers, m => m.Id.EndsWith(here, StringComparison.Ordinal));

            // The same day with a job from elsewhere again: not here; the next day he swaps it — for the very same job.
            p.State.Missions.Clear();
            p.State.Missions.Add(held);
            Assert.Equal(_en["dlg.police_officer.r_other_world"].Replace("{name}", Robber(far)) + " " + _en["dlg.police_officer.r_swap_again"],
                Ask(server, transport, p, officer, AskJob));
            Assert.Same(held, OpenPoliceJob(p));
            server.SetSystemTimeDaysForTest(11.4);
            Ask(server, transport, p, officer, AskJob, swap: true);
            Swap(server, transport, p, officer, yes: true);
            Assert.Equal(here, OpenPoliceJob(p).MissionId);
            Assert.Single(p.State.Milestones, m => m.StartsWith(SvGameServer.PoliceSwapMilestonePrefix, StringComparison.Ordinal));
            server.Stop();
        }
    }

    /// <summary>#4742: the robber of a job from another station is reported here — paid once, and then there is a new job.</summary>
    [Fact]
    public void ACaughtRobberFromElsewhere_IsReportedHere_Once()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkanywhere");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            var home = p.State.Position;
            string far = FarburgsJob(server, p);
            p.State.Position = home;
            server.AcceptMission("Ada", far); // at the board beside the player: the test city's board is only a marker of the settlement
            var job = OpenPoliceJob(p);
            Assert.Equal(far, job.MissionId);
            job.ObjectiveProgress[0] = 1; // caught
            KnowsTheGiver(server, p, far);

            Assert.Equal(_en["dlg.police_officer.r_thanks"], Ask(server, transport, p, officer, AskJob));
            var call = Assert.Single(transport.To<ChatMessage>(p), m => m.IsNpcCall);
            Assert.EndsWith("(Farburg)", call.Sender, StringComparison.Ordinal); // the giver calls from their own city, not from here
            Assert.Equal(MissionStatus.TurnedIn, p.State.Missions.Single(m => m.MissionId == far).Status);
            int paid = p.State.Inventory.CountOf("titanium_plate");
            Assert.True(paid >= 2, "the normal reward");

            Assert.StartsWith("Yes!", Ask(server, transport, p, officer, AskJob), StringComparison.Ordinal);
            Assert.NotEqual(far, OpenPoliceJob(p).MissionId);
            Assert.Equal(paid, p.State.Inventory.CountOf("titanium_plate"));
            server.Stop();
        }
    }

    /// <summary>A job of another world is reported here like any other, also when this server has not seen that world yet (after a
    /// restart); nobody of that world calls about "my board" here.</summary>
    [Fact]
    public void ACaughtRobberFromAnotherWorld_IsReportedHere_WithoutACall()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkworld");
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            string far = PoliceMissionIds.Build("settle_1234567", 0, 3, gunner: false);
            p.State.Missions.Add(new MissionProgress { MissionId = far, Status = MissionStatus.Active, ObjectiveProgress = { 1 } });
            KnowsTheGiver(server, p, far);

            Assert.Equal(_en["dlg.police_officer.r_thanks"], Ask(server, transport, p, officer, AskJob));
            Assert.Equal(MissionStatus.TurnedIn, p.State.Missions.Single(m => m.MissionId == far).Status);
            Assert.True(p.State.Inventory.CountOf("titanium_plate") >= 2, "the normal reward, coined again from the id");
            Assert.DoesNotContain(transport.To<ChatMessage>(p), m => m.IsNpcCall);
            server.Stop();
        }
    }

    /// <summary>The player wears a radio and knows the people of the board this job is from, so they may call.</summary>
    private static void KnowsTheGiver(SvGameServer server, PlayerSession p, string missionId)
    {
        Assert.True(PoliceMissionIds.TryParse(missionId, out var parts));
        TestGear.Wear(p.State, "comm_radio");
        p.State.NpcMemory[parts.Place + ":quartermaster"] = new NpcRelationship { Name = "Q", Role = "quartermaster", Value = 20 };
        server.SkipNpcCallCooldownsForTest(p.State.PlayerId);
    }

    /// <summary>Puts water on every spot the robber of this mission may hide at.</summary>
    private void FloodTheHideouts(SvGameServer server, string missionId)
    {
        var water = _content.GetBlock("water")!.NumericId;
        for (int i = 0; i < 64 && server.PoliceHideoutForTest(missionId) is { } spot; i++)
        {
            var feet = spot.ToBlock();
            server.World.SetBlock(feet, water);
            server.World.SetBlock(new Vector3i(feet.X, feet.Y - 1, feet.Z), water);
        }

        Assert.Null(server.PoliceHideoutForTest(missionId));
    }

    [Fact]
    public void WithoutBandits_TheOfficerHasNoJob_AndSaysHisOwnLines()
    {
        var (server, transport, repo, officer) = StartedWithOfficer("talkquiet", AlienActivity.Off);
        using (repo)
        {
            var p = OnFoot(server, "Ada");
            server.TalkToNpcForTest("Ada", officer);
            Assert.Equal(_en[KeeperBanter.OfficerKeyFor(0)], transport.To<NpcGreeting>(p).Last(g => g.NpcId == officer).Text);
            server.ChooseDialogForTest("Ada", AskJob, officer);
            Assert.Equal(_en["dlg.police_officer.r_quiet"], transport.To<NpcDialogState>(p).Last(d => d.NpcId == officer).Text);
            Assert.DoesNotContain(p.State.Missions, m => PoliceMissionIds.IsPoliceMission(m.MissionId));
            server.Stop();
        }
    }

    [Fact]
    public void TheTalkAndTheNewTexts_AreThereInEnglishAndGerman_AndThePosterNamesTheOfficer()
    {
        var de = TestLocales.Load("de");
        var talk = Assert.Single(_content.Dialogs, d => d.Key == "police_officer");
        Assert.Equal(CityPosts.PoliceOfficer, talk.Job);
        Assert.Equal(
            new[] { SvGameServer.PoliceJobConsequence, SvGameServer.PoliceWhereConsequence, string.Empty },
            talk.Nodes[0].Choices.Select(c => c.Consequence).ToArray());
        Assert.Equal(new[] { SvGameServer.PoliceSwapConsequence, string.Empty }, talk.Nodes[SvGameServer.PoliceSwapNode].Choices.Select(c => c.Consequence).ToArray());
        foreach (string key in new[]
        {
            "npc.police_officer.line.wanted", "dlg.police_officer.r_job", "dlg.police_officer.r_job_cuffs", "dlg.police_officer.r_busy",
            "dlg.police_officer.r_thanks", "dlg.police_officer.r_turnin_later",
            "dlg.police_officer.r_where", "dlg.police_officer.r_other_city", "dlg.police_officer.r_other_world", "dlg.police_officer.r_hidden",
            "dlg.police_officer.r_swap_far", "dlg.police_officer.r_swap_hidden", "dlg.police_officer.prompt_swap", "dlg.police_officer.c_swap",
            "dlg.police_officer.c_keep", "dlg.police_officer.r_keep", "dlg.police_officer.r_swap_again",
        })
        {
            Assert.True(_en.ContainsKey(key) && de.ContainsKey(key), $"{key} is missing");
        }

        Assert.Contains("{giver} or to the mission board", _en["mission.police.desc"], StringComparison.Ordinal);
        Assert.Contains("police officer", _en["srv.police.caught"], StringComparison.Ordinal);
    }
}
