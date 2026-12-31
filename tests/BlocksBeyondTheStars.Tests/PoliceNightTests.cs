// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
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
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The police at night (#4741): the officer walks the watch's round on about five nights of seven and is back at the
/// counter a little later in the morning; a repaired Guardian stands in about one station of three and walks every night.
/// Nobody waits before a door, and whoever comes with a caught robber finds the officer at the counter.
/// </summary>
public sealed class PoliceNightTests : IDisposable
{
    private const string City = "Laternau";
    private const double Night = 0.92;
    private const double LateNight = 0.05;
    private const double Morning = 0.28;
    private const double Day = 0.45;
    private const double Dusk = 0.70;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_policenight_" + Guid.NewGuid().ToString("N"));
    private readonly ITestOutputHelper _out;

    public PoliceNightTests(ITestOutputHelper output) => _out = output;

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    // ---- the draw ------------------------------------------------------------------------------------------------------

    private sealed class Clock : IPoliceNightHost
    {
        /// <summary>The shared clock in days: its fraction is the local hour.</summary>
        public double Days { get; set; }

        public bool Report { get; set; }

        public long WorldSeed => 7;

        public double CalendarSeconds => Days * DayLength;

        public double DayLength => 1200;

        public double LocalDayFraction(Vector3f pos) => Days - Math.Floor(Days);

        public string? RoundPlace(SvGameServer.ServerNpc npc) => npc.Settlement.Length > 0 ? npc.Settlement : null;

        public bool ReportWaits(SvGameServer.ServerNpc npc) => Report;
    }

    private static SvGameServer.ServerNpc Officer() => new() { Job = CityPosts.PoliceOfficer, Settlement = City };

    [Fact]
    public void TheOfficer_WalksOnAboutFiveNightsOfSeven_AndTheDrawHoldsUntilTheMorning()
    {
        var clock = new Clock();
        var police = new PoliceNightSystem(clock);
        var officer = Officer();
        SvGameServer.NpcPhase? At(double days)
        {
            clock.Days = days;
            return police.PhaseFor(officer, eveningStart: 0.64, nightStart: 0.82, nightEnd: 0.22);
        }

        int walks = 0;
        const int Nights = 700;
        for (int d = 1; d <= Nights; d++)
        {
            var evening = At(d + 0.83);
            Assert.True(evening is null or SvGameServer.NpcPhase.NightRound);
            Assert.Equal(evening, At(d + 0.999)); // the same before midnight …
            Assert.Equal(evening, At(d + 1.001)); // … and after it
            Assert.Equal(evening, At(d + 1.21));
            Assert.Equal(evening is null ? null : SvGameServer.NpcPhase.Night, At(d + 1.30)); // asleep a little longer after a night out
            Assert.Null(At(d + 1.35)); // back to the ordinary day
            Assert.Null(At(d + 1.5));
            walks += evening is null ? 0 : 1;
        }

        Assert.InRange(walks / (double)Nights, 0.66, 0.77);

        clock.Report = true;
        Assert.All(new[] { 3.66, 3.78, 3.9, 4.1, 4.3 }, d => Assert.Equal(SvGameServer.NpcPhase.Day, At(d))); // somebody waits with a caught robber
        Assert.Null(At(4.5)); // by day the officer stands there anyway
        clock.Report = false;

        officer.Settlement = string.Empty; // no round there: the ordinary night
        Assert.All(Enumerable.Range(0, 30), d => Assert.Null(At(d + 0.9)));
    }

    [Fact]
    public void TheRepairedGuardian_StandsInAboutAThirdOfTheStations_AndWalksEveryNight()
    {
        var clock = new Clock();
        var police = new PoliceNightSystem(clock);
        int with = Enumerable.Range(0, 900).Count(i => police.HasGuardian("settle_" + i));
        Assert.InRange(with / 900.0, 0.28, 0.39);

        var machine = new SvGameServer.ServerNpc { Job = RepairedGuardian.Job, Settlement = City };
        for (int d = 0; d < 60; d++)
        {
            clock.Days = d + 0.9;
            Assert.Equal(SvGameServer.NpcPhase.NightRound, police.PhaseFor(machine, 0.64, 0.82, 0.22));
            clock.Days = d + 0.5;
            Assert.Equal(SvGameServer.NpcPhase.Day, police.PhaseFor(machine, 0.64, 0.82, 0.22));
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(9)]
    [InlineData(10)]
    public void EverybodyOnTheRound_BeginsAtAnotherStop(int stops)
    {
        var taken = new List<int> { 0, stops / 2 };
        for (int i = 0; i < 2; i++)
        {
            int next = PoliceNightSystem.FarthestStart(taken, stops);
            Assert.InRange(next, 0, stops - 1);
            Assert.DoesNotContain(next, taken);
            taken.Add(next);
        }
    }

    // ---- on the round ----------------------------------------------------------------------------------------------------

    private static Vector3f At(NpcLifeWorld w, float dx, float dz) => new(NpcLifeWorld.Cx + dx + 0.5f, w.Feet, NpcLifeWorld.Cz + dz + 0.5f);

    private static double Dist(Vector3f a, Vector3f b) => Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    /// <summary>A little city on the pad with four lamps, two exits and a police station at (3, 3).</summary>
    private static NpcLifeWorld CityWorld(string name, double nightShare = 1)
    {
        var w = new NpcLifeWorld(TestContent.Shared, name);
        w.Server.RegisterTestSettlementForTest(City,
            new Vector3i(NpcLifeWorld.Cx - 20, w.PadY, NpcLifeWorld.Cz - 20), new Vector3i(NpcLifeWorld.Cx + 20, w.PadY + 10, NpcLifeWorld.Cz + 20));
        w.Server.SetSettlementTierForTest(City, "city");
        foreach (var (dx, dz) in new[] { (12f, 12f), (-12f, 12f), (-12f, -12f), (12f, -12f) })
        {
            w.Server.AddSettlementMarkerForTest(City, SettlementPlanBaker.LampMarker, At(w, dx, dz));
        }

        w.Server.AddSettlementMarkerForTest(City, SettlementPlanBaker.RoadExitMarker, At(w, 0, -17), "side=0");
        w.Server.AddSettlementMarkerForTest(City, SettlementPlanBaker.RoadExitMarker, At(w, 0, 17), "side=2");
        w.Server.AddSettlementMarkerForTest(City, CityPosts.PoliceOfficer, At(w, 3, 3));
        w.Server.SetPoliceNightForTest(nightShare, 0);
        w.Server.RespawnSettlementNpcsForTest(7);
        w.Server.SetLocalDayFractionForTest(Day, NpcLifeWorld.Cx);
        return w;
    }

    private static int OfficerOf(NpcLifeWorld w) => Assert.Single(w.Server.CityPostResidentsForTest, p => p.Job == CityPosts.PoliceOfficer).Id;

    [Fact]
    public void AtNight_TheOfficerWalksTheRound_LanternInHand_CanBeSpokenTo_AndIsBackAtTheCounterLater()
    {
        using var w = CityWorld("police_round");
        int officer = OfficerOf(w);
        string weapon = w.Server.NpcRoutineForTest(officer).Held;
        Assert.Contains(weapon, CityPosts.PoliceWeapons);
        Assert.True(w.Server.OfficerWalksTonightForTest(officer));

        var home = At(w, 3, 3);
        var stops = new HashSet<Vector3i>();
        w.TickAt(Night, 400, until: () => stops.Count >= 3, every: () =>
        {
            var r = w.Server.NpcRoutineForTest(officer);
            if (r.Held == "npc_lantern" && Dist(r.Pos, home) > 6 && !w.Server.NpcHasGoalForTest(officer))
            {
                stops.Add(r.Pos.ToBlock());
            }
        });
        Assert.True(stops.Count >= 3, $"the officer stood at only {stops.Count} stop(s)");
        Assert.Equal("npc.activity.night_watch", w.Server.NpcRoutineForTest(officer).Activity);
        Assert.Equal("NightRound", w.Server.NightRoundForTest(officer).Phase);

        // Whoever needs the police at night finds them on the round: the ordinary talk.
        w.Player.State.Position = w.Server.NpcRoutineForTest(officer).Pos;
        w.Server.TalkToNpcForTest(w.Player.State.PlayerId, officer);
        Assert.Equal("police_officer", w.Server.ActiveDialogForTest(w.Player.State.PlayerId)?.Key);
        w.Server.ChooseDialogForTest(w.Player.State.PlayerId, -1, officer);
        w.Player.State.Position = At(w, -1.5f, -1.5f);

        // The same night after midnight, asleep in the early morning, at the counter by day — the weapon back in the hand.
        w.TickAt(LateNight, 5);
        Assert.Equal("NightRound", w.Server.NightRoundForTest(officer).Phase);
        w.TickAt(Morning, 5);
        Assert.Equal("Night", w.Server.NightRoundForTest(officer).Phase);
        Assert.Equal(weapon, w.Server.NpcRoutineForTest(officer).Held);
        w.TickAt(Day, 200, until: () => Dist(w.Server.NpcRoutineForTest(officer).Pos, home) < 1.5);
        Assert.Equal("Day", w.Server.NightRoundForTest(officer).Phase);
        Assert.True(Dist(w.Server.NpcRoutineForTest(officer).Pos, home) < 1.5);
    }

    /// <summary>The night can begin while the officer still walks to an evening seat (a player who lands shortly before): the
    /// walk ends there, but nobody sits down for the night.</summary>
    [Fact]
    public void OnTheWayToAChair_WhenTheNightBegins_TheOfficerDoesNotSitDown()
    {
        using var w = CityWorld("police_late_chair");
        w.Server.SetWeatherForTest("clear");
        int officer = OfficerOf(w);
        w.Server.GiveBenchSeatForTest(officer, w.Chair(NpcLifeWorld.Cx - 9, NpcLifeWorld.Cz + 3));
        w.TickAt(Dusk, 90, until: () => w.Server.NpcRoutineForTest(officer).Pose != 0);
        Assert.Equal(1, w.Server.NpcRoutineForTest(officer).Pose); // that is where the evening goes

        w.TickAt(Day, 200, until: () => Dist(w.Server.NpcRoutineForTest(officer).Pos, At(w, 3, 3)) < 1.5);
        w.TickAt(Dusk, 20, until: () => Dist(w.Server.NpcRoutineForTest(officer).Pos, At(w, 3, 3)) > 2);
        Assert.True(w.Server.NpcHasGoalForTest(officer));
        bool sat = false;
        w.TickAt(Night, 120, every: () => sat |= w.Server.NpcRoutineForTest(officer).Pose != 0);
        Assert.False(sat);
        Assert.True(Dist(w.Server.NpcRoutineForTest(officer).Pos, At(w, 3, 3)) > 2);
    }

    [Fact]
    public void OnANightOff_TheOfficerSleeps_AndInATownNobodyOfThePoliceWalks()
    {
        using var w = CityWorld("police_nightoff", nightShare: 0);
        int officer = OfficerOf(w);
        w.TickAt(Night, 5);
        Assert.Equal("Night", w.Server.NightRoundForTest(officer).Phase);

        w.Server.SetPoliceNightForTest(1, 0);
        w.TickAt(Night, 5);
        Assert.Equal("NightRound", w.Server.NightRoundForTest(officer).Phase);
        w.Server.SetSettlementTierForTest(City, "metropolis"); // no night watch there
        int machine = w.Server.AddRepairedGuardianForTest(City, At(w, 0, 0));
        w.TickAt(Night, 5);
        Assert.Equal("Night", w.Server.NightRoundForTest(officer).Phase);

        // The machine stays at the counter there, and does not speak of a round.
        Assert.Equal("Day", w.Server.NightRoundForTest(machine).Phase);
        string round = TestLocales.Load("en")[RepairedGuardian.LineKey(RepairedGuardian.RoundLine)];
        for (int i = 0; i < RepairedGuardian.Lines; i++)
        {
            w.Server.TalkToNpcForTest(w.Player.State.PlayerId, machine);
        }

        var said = w.Transport.To<NpcGreeting>(w.Player).Where(g => g.NpcId == machine).ToList();
        Assert.Equal(RepairedGuardian.Lines, said.Count);
        Assert.DoesNotContain(said, g => g.Text == round);
    }

    [Fact]
    public void ACaughtRobberAtTheCounter_BringsTheOfficerBack_AndAfterwardsTheRoundGoesOn()
    {
        using var w = CityWorld("police_report");
        int officer = OfficerOf(w);
        var home = At(w, 3, 3);
        w.TickAt(Night, 200, until: () => Dist(w.Server.NpcRoutineForTest(officer).Pos, home) > 8);
        Assert.True(Dist(w.Server.NpcRoutineForTest(officer).Pos, home) > 8);

        var held = new MissionProgress { MissionId = PoliceMissionIds.Build("settle_99", 0, 3, gunner: false), Status = MissionStatus.Active, ObjectiveProgress = { 1 } };
        w.Player.State.Missions.Add(held);
        w.TickAt(Night, 200, until: () => Dist(w.Server.NpcRoutineForTest(officer).Pos, home) < 1.5);
        Assert.Equal("Day", w.Server.NightRoundForTest(officer).Phase);
        Assert.True(Dist(w.Server.NpcRoutineForTest(officer).Pos, home) < 1.5, "the counter stayed empty");

        held.Status = MissionStatus.TurnedIn;
        w.TickAt(Night, 5);
        Assert.Equal("NightRound", w.Server.NightRoundForTest(officer).Phase);
    }

    [Fact]
    public void TheFourOnTheRound_BeginApart_AndNobodyWaitsBeforeADoor()
    {
        using var w = CityWorld("police_doors");
        // A player's door right at a lamp, and one before an exit hung while the round is on.
        var door = new Vector3i(NpcLifeWorld.Cx + 12, w.Feet, NpcLifeWorld.Cz + 11);
        Hang(w, door);
        w.Server.AddSettlementMarkerForTest(City, "mission_board", At(w, 5, 5)); // reads the anchors again
        int officer = OfficerOf(w);
        int machine = w.Server.AddRepairedGuardianForTest(City, At(w, 4, 3));
        int[] all = { w.Server.SpawnVillagerForTest(City, At(w, 2, 3), job: "watch"), w.Server.SpawnVillagerForTest(City, At(w, 1, 3), job: "watch"), officer, machine };

        w.TickAt(Night, 40, until: () => all.All(id => w.Server.NightRoundForTest(id).Round.Count > 0));
        var round = w.Server.NightRoundForTest(machine).Round;
        Assert.True(round.Count >= 5, $"only {round.Count} stops are left");
        Assert.DoesNotContain(round, s => Near(s, door));
        Assert.Equal(4, all.Select(id => w.Server.NightRoundForTest(id).Stop).Distinct().Count());

        var exit = round.OrderBy(s => Dist(s, At(w, 0, 17))).First().ToBlock();
        Hang(w, new Vector3i(exit.X, exit.Y, exit.Z + 1));
        bool waited = false;
        w.TickAt(Night, 300, every: () =>
        {
            foreach (int id in all.Where(id => !w.Server.NpcHasGoalForTest(id)))
            {
                var at = w.Server.NpcRoutineForTest(id).Pos;
                waited |= Dist(at, new Vector3f(exit.X + 0.5f, 0, exit.Z + 0.5f)) < 1.5 || Near(at, door);
            }
        });
        Assert.False(waited, "somebody waited before a player's door");
        Assert.Equal(string.Empty, w.Server.NpcRoutineForTest(machine).Held); // no lantern: its own lights

        bool Near(Vector3f s, Vector3i d) => Math.Abs(s.X - d.X - 0.5f) < 1.5 && Math.Abs(s.Z - d.Z - 0.5f) < 2.5;
    }

    /// <summary>The residents have been walking since the evening when the police set out: wherever they are by then, the officer
    /// and the machine begin somewhere else.</summary>
    [Fact]
    public void ThePolice_BeginAwayFromTheResidents_WhereverThoseAreByThen()
    {
        using var w = CityWorld("police_apart");
        int officer = OfficerOf(w);
        int machine = w.Server.AddRepairedGuardianForTest(City, At(w, 4, 3));
        int[] all = { w.Server.SpawnVillagerForTest(City, At(w, 2, 3), job: "watch"), w.Server.SpawnVillagerForTest(City, At(w, 1, 3), job: "watch"), officer, machine };
        int StopOf(int id) => w.Server.NightRoundForTest(id) is { Round.Count: > 0 } r ? r.Stop : -1;

        w.TickAt(Dusk, 60, until: () => StopOf(all[0]) >= 0 && StopOf(all[1]) >= 0);
        var seen = new HashSet<int>();
        for (int evening = 0; evening < 8; evening++)
        {
            int was = StopOf(all[0]);
            w.TickAt(Dusk, 120, until: () => StopOf(all[0]) != was);
            Assert.Equal((-1, -1), (StopOf(officer), StopOf(machine))); // not on the round before the night

            var before = all.ToDictionary(id => id, StopOf);
            seen.Add(before[all[0]]);
            w.TickAt(Night, 90, until: () => StopOf(officer) >= 0 && StopOf(machine) >= 0, every: () =>
            {
                foreach (int id in new[] { officer, machine }.Where(id => before[id] < 0 && StopOf(id) >= 0))
                {
                    _out.WriteLine($"{(id == officer ? "officer" : "machine")} begins at {StopOf(id)}, the others are at {string.Join(", ", all.Where(o => o != id).Select(o => before[o]))}");
                    Assert.DoesNotContain(all.Where(o => o != id), o => before[o] == StopOf(id));
                }

                before = all.ToDictionary(id => id, StopOf);
            });
            Assert.True(StopOf(officer) >= 0 && StopOf(machine) >= 0, "the police did not set out");
        }

        Assert.True(seen.Count >= 5, "the residents went round");
    }

    private static void Hang(NpcLifeWorld w, Vector3i cell)
    {
        var back = w.Player.State.Position;
        w.Player.State.Position = new Vector3f(cell.X + 0.5f, cell.Y, cell.Z - 1.5f);
        w.Player.State.Inventory.Add("door_wood", 1, 16);
        w.Server.PlaceBlock(NpcLifeWorld.Owner, cell.X, cell.Y, cell.Z, "door_wood");
        Assert.Equal(0, w.Player.State.Inventory.CountOf("door_wood"));
        w.Player.State.Position = back;
    }

    // ---- the repaired Guardian ---------------------------------------------------------------------------------------------

    [Fact]
    public void TheRepairedGuardian_SaysItsThreeLines_AndIsNoTarget_NoEnemy_AndNoKill()
    {
        using var w = CityWorld("police_machine");
        int machine = w.Server.AddRepairedGuardianForTest(City, At(w, 0, 0));
        string me = w.Player.State.PlayerId;
        w.Player.State.Position = At(w, 1, 0);
        var en = TestLocales.Load("en");
        for (int i = 0; i < RepairedGuardian.Lines + 1; i++)
        {
            w.Server.TalkToNpcForTest(me, machine);
            var said = w.Transport.To<NpcGreeting>(w.Player).Last(g => g.NpcId == machine);
            Assert.Equal(en[RepairedGuardian.LineKey(i)], said.Text);
            Assert.Null(w.Server.ActiveDialogForTest(me));
        }

        Assert.DoesNotContain("core", string.Join(" ", Enumerable.Range(0, RepairedGuardian.Lines).Select(i => en[RepairedGuardian.LineKey(i)])), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(w.Player.State.NpcMemory);

        // One of the people, never a combat entity: there is nothing on any list that a weapon, a sentry or a beast could pick.
        w.TickAt(Day, 3);
        string wire = machine.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.DoesNotContain(w.Transport.Sent.Select(s => s.Msg).OfType<PlanetEnemyList>().SelectMany(l => l.Enemies), e => e.Id == wire);
        w.Player.State.Inventory.SetSlot(0, new ItemStack("machete", 1));
        w.Player.State.SelectedHotbarSlot = 0;
        w.Server.AttackEntity(NpcLifeWorld.Owner, wire);
        w.TickAt(Day, 3);
        Assert.Contains(w.Server.RepairedGuardiansForTest, g => g.Id == machine);
        Assert.Equal("Day", w.Server.NightRoundForTest(machine).Phase);

        var look = Assert.Single(w.Server.NpcLooksForTest, n => n.Id == machine);
        Assert.Equal((RepairedGuardian.Look, true), (look.Look, look.IsRobot));
        Assert.NotEqual(SvGameServer.GuardianLook, look.Look); // never the red eyes of the G.D.S.
    }

    // ---- a real city ----------------------------------------------------------------------------------------------------

    private SvGameServer Boot(string name, long seed, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = "meadowlands",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            LandmarkChance = 0.0,
        };
        config.World.Settlements = Frequency.Frequent;
        var server = new SvGameServer(config, TestContent.Shared, new RecordingTransport(), repo);
        server.Start();
        return server;
    }

    /// <summary>In a generated city the machine stands beside the officer behind the counter, out of every door's way — and with
    /// it or without it everybody else is who they were.</summary>
    [Fact]
    public void InARealCity_TheMachineStandsBesideTheOfficer_AndChangesNobodyElse()
    {
        for (long seed = 1; seed <= 12; seed++)
        {
            var server = Boot("city" + seed, seed, out var repo);
            using (repo)
            {
                var cities = server.SettlementInstancesForTest.Where(s => !s.Ruined && s.Tier == "city" && s.Markers.Any(m => m.Type == CityPosts.PoliceOfficer)).ToList();
                if (cities.Count == 0)
                {
                    server.Stop();
                    continue;
                }

                _out.WriteLine($"seed {seed}: {cities.Count} cities with a police station");
                server.SetPoliceNightForTest(1, 0);
                server.RespawnSettlementNpcsForTest(7);
                Assert.Empty(server.RepairedGuardiansForTest);
                var before = server.NpcFingerprintForTest();

                server.SetPoliceNightForTest(1, 1);
                server.RespawnSettlementNpcsForTest(7);
                var machines = server.RepairedGuardiansForTest;
                Assert.Equal(cities.Select(c => c.Name).OrderBy(n => n, StringComparer.Ordinal), machines.Select(m => m.Settlement).OrderBy(n => n, StringComparer.Ordinal));
                var after = server.NpcFingerprintForTest();
                Assert.Equal(before, after.Take(before.Count));
                Assert.Equal(before.Count + machines.Count, after.Count);
                int nextId = server.AddCityPostResidentForTest(machines[0].Spot, CityPosts.Teacher);
                Assert.True(nextId < 1_000_000, "the ids of the people go on where they were");

                foreach (var m in machines)
                {
                    var city = cities.First(c => c.Name == m.Settlement);
                    var post = city.Markers.First(k => k.Type == CityPosts.PoliceOfficer).Pos;
                    Assert.InRange(Dist(m.Spot, post), 0.9, 3.0);
                    Assert.DoesNotContain(server.DoorSnapshots, d => Math.Abs(d.Pos.Y - m.Spot.Y) < 2 && Dist(d.Pos, m.Spot) < 1.2);
                    var cell = m.Spot.ToBlock();
                    Assert.True(server.World.GetBlock(cell).IsAir && server.World.GetBlock(new Vector3i(cell.X, cell.Y + 1, cell.Z)).IsAir, "the machine stands in a block");
                    Assert.False(server.World.GetBlock(new Vector3i(cell.X, cell.Y - 1, cell.Z)).IsAir);
                }

                server.Stop();
                return;
            }
        }

        throw new Xunit.Sdk.XunitException("No city with a police station across 12 seeds.");
    }

    [Fact]
    public void TheTexts_AreThereInEveryLanguage()
    {
        string folder = Path.Combine(TestPaths.DataDir(), "locales");
        var keys = Enumerable.Range(0, RepairedGuardian.Lines).Select(RepairedGuardian.LineKey).Append(RepairedGuardian.NameKey)
            .Append(GadgetRules.NoEnergyGadgetKey).ToList();
        var files = Directory.GetFiles(folder, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)!).ToList();
        Assert.Equal(14, files.Count);
        foreach (string code in files)
        {
            var texts = TestLocales.Load(code);
            Assert.All(keys, k => Assert.True(texts.TryGetValue(k, out string? t) && t.Length is > 0 and <= 140, $"{code}: {k}"));
        }
    }

    /// <summary>The refusal of a hand gadget names no drill; the drill and an unknown action keep the drill's sentence.</summary>
    [Theory]
    [InlineData("gadget", "srv.gadget.no_energy")]
    [InlineData("mine", "ui.mine.no_energy")]
    [InlineData("structure", "ui.mine.no_energy")]
    [InlineData(null, "ui.mine.no_energy")]
    public void AnEmptySuit_ReadsTheSentenceOfTheToolInHand(string? action, string key) => Assert.Equal(key, GadgetRules.NoEnergyKey(action));
}
