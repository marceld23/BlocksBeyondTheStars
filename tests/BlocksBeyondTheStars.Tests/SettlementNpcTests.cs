// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Settlement NPCs: an inhabited settlement is populated with humanoid NPCs at its vendor / mission-
/// board / npc markers, while a ruin stays abandoned. NPCs idle near their home marker and drift only
/// within a short leash. Behaviour is server-authoritative; the client renders the projected avatars.
/// </summary>
public sealed class SettlementNpcTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public SettlementNpcTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_npc_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    private SvGameServer Start(long seed, out SqliteWorldRepository repo, string planet = "jungle")
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, planet + "_npc_" + seed));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = "npc_" + seed,
            Seed = seed,
            StartPlanet = planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = true,
            PlaceWrecks = false,
            PlaceLodges = false, // #2640: a hut's residents are no villagers — LodgeResidentTests has them
        };
        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        server.SetSickShareForTest(0); // somebody ill stays indoors instead of strolling (SickDayTests)
        return server;
    }

    /// <summary>Finds a world with an inhabited (populated) settlement.</summary>
    private SvGameServer StartedInhabited(out SqliteWorldRepository repo)
    {
        for (long seed = 1; seed <= 80; seed++)
        {
            var server = Start(seed, out repo);
            if (server.HasSettlement && !server.SettlementRuined && server.NpcCount > 0)
            {
                return server;
            }

            repo.Dispose();
        }

        throw new Xunit.Sdk.XunitException("No inhabited settlement with NPCs found across 80 seeds.");
    }

    [Fact]
    public void EveryVillager_WalksAtItsOwnPace_MachinesAtTheSharedOne()
    {
        // #3887: "every villager strolls at exactly the same pace" — the pace is drawn per NPC from its id and name.
        var paces = Enumerable.Range(1, 400).Select(id => SvGameServer.NpcPaceFactor(id, "Villager" + id, child: false, machine: false)).ToList();
        Assert.All(paces, f => Assert.InRange(f, SvGameServer.NpcPaceMin, SvGameServer.NpcPaceMax));
        Assert.Contains(paces, f => f < 0.92f);   // some amble …
        Assert.Contains(paces, f => f > 1.12f);   // … some walk briskly
        Assert.True(paces.Distinct().Count() > 300, "a crowd, not a handful of speeds");

        // Stable: the same person walks at the same pace every time (its look is drawn from the same id and name).
        Assert.Equal(SvGameServer.NpcPaceFactor(7, "Mara", false, false), SvGameServer.NpcPaceFactor(7, "Mara", false, false));

        // A child a little faster than a grown-up of the same draw; androids and guardians at the even shared pace.
        Assert.Equal(SvGameServer.NpcPaceFactor(7, "Mara", false, false) * SvGameServer.ChildPaceFactor,
            SvGameServer.NpcPaceFactor(7, "Mara", child: true, machine: false), 4);
        Assert.Equal(1f, SvGameServer.NpcPaceFactor(7, "Mara", child: false, machine: true));

        // The pace is what the stroll walks at: the shared gait's cruise scaled by it, the route's burst slowed by a slow
        // pace — and nobody ever faster than the shared burst (0.9), the pace the route stepping is tuned to: a guard at
        // 1.07 blocks/s wedged itself at the foot of a one-wide staircase (BaseResidentsUpstairsTests).
        for (int id = 1; id <= 400; id++)
        {
            foreach (bool child in new[] { false, true })
            {
                var npc = new SvGameServer.ServerNpc { Id = id, Name = "Villager" + id, IsChild = child };
                var profile = SvGameServer.PaceProfile(npc);
                float pace = SvGameServer.NpcPaceFactor(id, npc.Name, child, false);
                Assert.Equal(Math.Min(0.7f * pace, 0.9f), profile.CruiseSpeed, 4);
                Assert.Equal(0.9f * Math.Min(pace, 1f), profile.BurstSpeed, 4);
                Assert.True(profile.CruiseSpeed <= 0.9f + 1e-5f && profile.BurstSpeed <= 0.9f + 1e-5f);
            }
        }

        var robot = SvGameServer.PaceProfile(new SvGameServer.ServerNpc { Id = 7, Name = "Mara", IsRobot = true });
        Assert.Equal((0.7f, 0.9f), (robot.CruiseSpeed, robot.BurstSpeed));
    }

    [Fact]
    public void InhabitedSettlement_SpawnsNpcs_AtItsMarkers()
    {
        var server = StartedInhabited(out var repo);
        using (repo)
        {
            var npcs = server.NpcSnapshots;
            Assert.NotEmpty(npcs);

            var repaired = server.RepairedGuardiansForTest.Select(g => g.Id).ToHashSet(); // #4741: beside the police officer, on no marker
            foreach (var npc in npcs.Where(n => !repaired.Contains(n.Id)))
            {
                // Every NPC has a known role and stands exactly on a matching settlement marker.
                // #1887: a settler lives in a bed and starts at its post (greenhouse, workshop, tavern) or at the
                // settlers' spot nearest to home.
                string[] markerTypes = npc.Role switch
                {
                    "vendor" => new[] { "vendor", "doctor", "grocer", "arms_dealer", "sage", "tamer", "blockfarmer", "rail_dealer", CityPosts.Pharmacist, NpcProfessions.BeekeeperJob, CityPosts.PoliceOfficer, CityPosts.Waiter, CityPosts.CyborgTrader, CityPosts.ScrapDealer, CityPosts.Firefighter }, // 2026-09: trading professions; #2113 the rail dealer; #4212 the pharmacist; #4273 the beekeeper at the apiary; #4480 the police officer; #4593 the waiter; #4619 the cyborg trader; #4683, #4684 the scrap dealer and the firefighter
                    "quartermaster" => new[] { "mission_board" },
                    "settler" => new[] { "npc", "greenhouse", "workshop", "tavern", "vendor", "mission_board", "streamer", "reporter", CityPosts.Mayor, CityPosts.Mechanic, CityPosts.Teacher }, // #4208, #4213, #4682: the city posts
                    "guardian" => new[] { "guard_post" },
                    "child" => new[] { "npc" }, // the lively places: a child starts at the settlers' spot nearest to its bed
                    _ => throw new Xunit.Sdk.XunitException($"Unexpected NPC role '{npc.Role}'."),
                };

                // The NPC stands on a matching marker's column with its feet ON the floor surface: markers
                // are centred in the air cell above the floor (+0.5), so the feet must be at the marker's
                // floored Y — an NPC hovering half a block over the floor is the #711 regression.
                Assert.Contains(
                    server.SettlementMarkers,
                    m => markerTypes.Contains(m.Type)
                         && System.Math.Abs(m.Pos.X - npc.Home.X) < 0.001f
                         && System.Math.Abs(m.Pos.Z - npc.Home.Z) < 0.001f
                         && System.Math.Abs(System.Math.Floor(m.Pos.Y) - npc.Home.Y) < 0.001f);

                // Feet always land on a whole block surface — never centred inside a cell.
                Assert.Equal(System.Math.Floor(npc.Home.Y), npc.Home.Y, 3);

                // Freshly spawned (no tick yet): the NPC sits at its home marker.
                Assert.True(npc.Pos.DistanceSquared(npc.Home) < 0.001f);
            }

            // A populated settlement always staffs its market with a vendor.
            if (server.SettlementMarkers.Any(m => m.Type == "vendor"))
            {
                Assert.Contains(npcs, n => n.Role == "vendor");
            }
        }
    }

    [Fact]
    public void RuinedSettlement_IsAbandoned_NoNpcs()
    {
        // A harsh world (toxic, cold) is mostly ruins, so an all-ruin world is easy to find. When every
        // settlement on the world is a ruin, there are no inhabitants at all.
        for (long seed = 1; seed <= 160; seed++)
        {
            var server = Start(seed, out var repo, planet: "ice");
            using (repo)
            {
                if (server.HasSettlement && server.InhabitedSettlementCount == 0)
                {
                    Assert.Equal(0, server.NpcCount);
                    return;
                }
            }
        }

        throw new Xunit.Sdk.XunitException("No all-ruin world found across 160 seeds.");
    }

    [Fact]
    [Trait("Category", "Slow")]
    public void Npcs_Stroll_ButStayNearHome_WhilePlayerPresent()
    {
        // Search inhabited settlements for one that demonstrates strolling. Some settlements are cramped or sit
        // on a slope where every NPC is wall-bound by its building/terrain (a valid layout, just not a stroll
        // demo — and which settlement we land on depends on the galaxy seed/placement). For EVERY settlement we
        // simulate we still assert the stay-near-home leash holds for every NPC (the real invariant); we only
        // need ONE to also visibly stroll to prove the idle wander runs.
        for (long seed = 1; seed <= 80; seed++)
        {
            var server = Start(seed, out var repo);
            using (repo)
            {
                if (!server.HasSettlement || server.SettlementRuined || server.NpcCount == 0)
                {
                    continue; // not an inhabited settlement — skip
                }

                // Put a player on the surface beside the settlement so the NPC simulation runs.
                var p = server.AddLocalPlayer("Visitor");
                p.State.Position = server.NpcSnapshots[0].Home;

                // The stroll is a slow Lissajous arc, so check across the whole sim (not just the last frame).
                bool anyMoved = false;
                for (int i = 0; i < 60; i++)
                {
                    // #1867: midday at the settlement — at dusk the residents walk off to their chairs and beds.
                    server.SetLocalDayFractionForTest(0.45, p.State.Position.X);
                    server.TickForTest(0.5);

                    // #3866: two kinds of people are no strollers, so the home leash does not apply to them. A town's
                    // night watch sleeps until noon after its shift — at this hour it walks to its bed, which may stand
                    // on an upper floor of its house. A market day's travelling merchants arrive during the sim: their
                    // "home" is the road exit they came in by, and they walk from there to a stall on the plaza. The
                    // children, who live in every new settlement (#4681), run about and play tag.
                    var notStrolling = server.PersonKeysForTest
                        .Where(k => k.Job is SvGameServer.NightWatchJob or SvGameServer.MarketTraderJob)
                        .Select(k => k.Id).ToHashSet();
                    foreach (var n in server.NpcSnapshots)
                    {
                        if (notStrolling.Contains(n.Id) || n.Role == SvGameServer.ChildRole)
                        {
                            continue;
                        }

                        if (n.Pos.DistanceSquared(n.Home) > 0.01f) { anyMoved = true; }

                        // The leash is HORIZONTAL (the code checks XZ only); Y follows the real floor now
                        // (#711) so a doorstep is allowed but the vertical drift stays tightly bounded.
                        float dx = n.Pos.X - n.Home.X, dz = n.Pos.Z - n.Home.Z;
                        string marker = server.SettlementMarkers.FirstOrDefault(m =>
                            System.Math.Abs(m.Pos.X - n.Home.X) < 0.001f && System.Math.Abs(m.Pos.Z - n.Home.Z) < 0.001f).Type ?? "?";
                        if (NpcProfessions.ByMarker(marker) is { WorksOutside: true })
                        {
                            continue; // the blockfarmer commutes to the quarry beyond the settlement's edge by day — no home leash
                        }

                        Assert.True(dx * dx + dz * dz <= 16f, // leash ~1.6 → max ~3.6m overshoot
                            $"NPC '{n.Role}' at marker '{marker}' (seed {seed}, tick {i}) wandered too far from home ({dx * dx + dz * dz}): home {n.Home}, now {n.Pos}.");
                        Assert.True(System.Math.Abs(n.Pos.Y - n.Home.Y) <= 3f,
                            $"NPC '{n.Role}' at marker '{marker}' (seed {seed}, tick {i}) drifted vertically ({n.Pos.Y} vs home {n.Home.Y}).");
                    }
                }

                if (anyMoved)
                {
                    return; // an inhabited settlement whose NPCs stroll within the leash — intent verified
                }
            }
        }

        throw new Xunit.Sdk.XunitException("No inhabited settlement had a strolling NPC across 80 seeds.");
    }

    [Fact]
    [Trait("Category", "Slow")]
    public void AtNight_TheVillagersGoToBed_InTheirFurnishedHouses()
    {
        // #1867 (Marcel 2026-09-13: "villages too"): every furnished settlement house has a bed (#1828), and at night
        // the people who live there walk to one and lie down.
        for (long seed = 1; seed <= 80; seed++)
        {
            var server = Start(seed, out var repo);
            using (repo)
            {
                if (!server.HasSettlement || server.SettlementRuined || server.NpcCount == 0)
                {
                    continue;
                }

                var p = server.AddLocalPlayer("Visitor");
                p.State.AboardShip = false;
                p.State.Position = server.NpcSnapshots[0].Home;
                for (int i = 0; i < 360; i++)
                {
                    server.SetLocalDayFractionForTest(0.9, p.State.Position.X);
                    server.TickForTest(0.25);
                    if (server.NpcSnapshots.Any(n => server.NpcRoutineForTest(n.Id).Pose == 2))
                    {
                        return;
                    }
                }
            }
        }

        throw new Xunit.Sdk.XunitException("No villager went to bed at night across 80 seeds.");
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch { }
    }
}
