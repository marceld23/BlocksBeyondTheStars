// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.Story;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// P0 — the story engine wired into the server: a fresh world starts the default pack, gameplay events
/// advance the shared per-save arc by the threshold score, fragments dedupe, combat is capped, the "none"
/// sandbox disables it, and progress survives a relaunch.
/// </summary>
public sealed class GameServerStoryTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public GameServerStoryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_gsstory_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    /// <param name="older">A world from before the new pace (#4831): the authored thresholds these tests count with.</param>
    private void Run(string world, Action<SvGameServer> body, bool older = false)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 5,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
        };
        if (older)
        {
            repo.AsOlderPaceWorld(config);
        }

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        server.BeginStoryForTest(); // #4830
        try
        {
            body(server);
        }
        finally
        {
            server.Stop();
        }
    }

    [Fact]
    public void Fresh_world_defaults_to_vega_protocol_and_reveals_the_first_beat()
    {
        Run("fresh", server =>
        {
            var snap = server.StorySnapshot;
            Assert.Equal("vega_protocol", snap.StoryId);
            Assert.Equal(1, snap.BeatsRevealed); // B0 ("Systems online") at threshold 0
            Assert.False(snap.Defeated);
        });
    }

    [Fact]
    public void Fragments_advance_the_beat_arc_by_the_progress_score()
    {
        Run("frag", server =>
        {
            for (int i = 0; i < 5; i++)
            {
                server.RecordStoryFragmentForTest("frag_" + i); // 5*3 = 15 progress
            }

            var snap = server.StorySnapshot;
            Assert.Equal(5, snap.Fragments);
            Assert.Equal(3, snap.BeatsRevealed); // thresholds 0,6,14 crossed; 24 not yet
        }, older: true);
    }

    [Fact]
    public void Duplicate_fragment_keys_are_not_counted_twice()
    {
        Run("dup", server =>
        {
            server.RecordStoryFragmentForTest("same");
            server.RecordStoryFragmentForTest("same");
            Assert.Equal(1, server.StorySnapshot.Fragments);
        });
    }

    [Fact]
    public void Machine_kills_advance_the_story_but_stay_capped()
    {
        Run("kills", server =>
        {
            for (int i = 0; i < 100; i++)
            {
                server.RecordStoryMachineKillForTest();
            }

            var snap = server.StorySnapshot;
            Assert.Equal(100, snap.Kills);
            // capped at 40 -> progress 40 -> beats at thresholds 0,6,14,24,36 (B5=50 unreached) = 5
            Assert.Equal(5, snap.BeatsRevealed);
        }, older: true);
    }

    /// <summary>#4716: a player saw the number beside the task stand still after flying to another planet. The planet never matters:
    /// a machine shot down counts wherever it stood, and only the cap ends it, on every planet alike.</summary>
    [Fact]
    public void A_machine_shot_down_counts_on_every_planet_until_the_cap()
    {
        Run("kills_travel", server =>
        {
            int cap = _content.Stories[StoryRegistry.DefaultStoryId].KillContributionCap;
            var p = server.AddLocalPlayer("Hunter");
            string home = p.CurrentLocationId;
            ShootAMachine(server, p);
            Assert.Equal(1, server.StorySnapshot.Kills);

            server.SetInstantTravelForTest(true);
            string system = server.Galaxy.FindBody(home)!.SystemId; // another system needs a jump generator
            var away = server.Galaxy.AllBodies().First(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField
                && b.SystemId == system && b.Id != home && !string.IsNullOrEmpty(b.PlanetType));
            Assert.True(server.QuickTravelForTest("Hunter", away.Id));
            int before = server.StoryProgressShownForTest;
            ShootAMachine(server, p);
            Assert.Equal(2, server.StorySnapshot.Kills);
            Assert.Equal(before + 1, server.StoryProgressShownForTest);

            for (int i = 2; i < cap; i++)
            {
                server.RecordStoryMachineKillForTest();
            }

            int full = server.StoryProgressShownForTest;
            ShootAMachine(server, p); // one past the cap: counted in the journal, worth no more points
            Assert.Equal(cap + 1, server.StorySnapshot.Kills);
            Assert.Equal(full, server.StoryProgressShownForTest);
        });
    }

    private static void ShootAMachine(SvGameServer server, PlayerSession p)
    {
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(0f, 300f, 0f); // open sky: nothing ground-snaps while no tick runs
        p.State.SuitEnergy = 100f;
        p.State.Inventory.SetSlot(0, new ItemStack("laser_pistol", 1));
        p.State.SelectedHotbarSlot = 0;
        server.SpawnPlanetEnemyAtForTest(new Vector3f(8f, 300f, 0f));
        var machine = server.PlanetEnemies[^1];
        machine.Hull = 1f;
        server.AttackEntity(p.State.PlayerId, machine.Id);
        Assert.DoesNotContain(server.PlanetEnemies, e => e.Id == machine.Id);
    }

    [Fact]
    public void Selecting_none_disables_the_story()
    {
        Run("none", server =>
        {
            server.SetActiveStoryForTest("none");
            server.RecordStoryFragmentForTest("ignored");
            var snap = server.StorySnapshot;
            Assert.Equal("none", snap.StoryId);
            Assert.Equal(0, snap.Fragments);
            Assert.Equal(0, snap.BeatsRevealed);
        });
    }

    [Fact]
    public void Reselecting_the_running_pack_keeps_its_progress()
    {
        Run("switch", server =>
        {
            for (int i = 0; i < 6; i++)
            {
                server.RecordStoryFragmentForTest("f" + i);
            }

            var before = server.StorySnapshot;
            server.SetActiveStoryForTest("vega_protocol"); // #2506: re-selecting changes nothing (it used to reset in place)
            Assert.Equal(before, server.StorySnapshot);
            Assert.Equal(6, server.StorySnapshot.Fragments);
        });
    }

    [Fact]
    public void Switching_away_and_back_restores_the_progress()
    {
        Run("switch_back", server =>
        {
            for (int i = 0; i < 6; i++)
            {
                server.RecordStoryFragmentForTest("f" + i);
            }

            var before = server.StorySnapshot;
            server.SetActiveStoryForTest("none");
            server.SetActiveStoryForTest("vega_protocol"); // #2506: back where it stopped, not a fresh B0
            Assert.Equal(before, server.StorySnapshot);
        });
    }

    [Fact]
    public void Story_progress_persists_across_a_relaunch()
    {
        Run("persist", server =>
        {
            for (int i = 0; i < 4; i++)
            {
                server.RecordStoryFragmentForTest("f" + i);
            }

            server.RecordStoryMachineKillForTest();
        });

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        Run("persist", server =>
        {
            var snap = server.StorySnapshot;
            Assert.Equal("vega_protocol", snap.StoryId);
            Assert.Equal(4, snap.Fragments);
            Assert.Equal(1, snap.Kills);
        });
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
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
}
