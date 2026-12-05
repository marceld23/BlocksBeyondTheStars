// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The Dignarkdinner (#4275, Ben from the school club's crystal being) on a live server: it attacks a player who stands beside it
/// while planet enemies are active and never with them off; it can be defeated and its diamonds land in the inventory; the scan
/// names its crystal body and the threat; the wire carries the plan name and the arms; at most a pair of them is ever about.
/// </summary>
public sealed class DignarkdinnerServerTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public DignarkdinnerServerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_dignark_" + Guid.NewGuid().ToString("N"));
        _content = ContentLoader.LoadFromDirectory(TestPaths.DataDir());
    }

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
            // best effort
        }
    }

    private SvGameServer Started(out SqliteWorldRepository repo, bool enemiesOff = false)
    {
        // Its own world per rule set: a save's baked rules replace the launch rules.
        string world = enemiesOff ? "dignark_calm" : "dignark";
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var st = new LoopbackServerTransport(new LoopbackLink());
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 4242,
            StartPlanet = "jungle",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        };
        if (enemiesOff)
        {
            config.Rules.PlanetEnemies = AlienActivity.Off;
        }

        var server = new SvGameServer(config, _content, st, repo);
        server.Start();
        return server;
    }

    /// <summary>Puts this world's Dignarkdinner on the roster (anywhere, not only on its own ground, for the test pad) and turns
    /// every other species into a harmless grazer, so no other biter wanders into the measurement.</summary>
    private CreatureSpecies JoinDignarkdinner(SvGameServer server)
    {
        foreach (var other in server.SpeciesRoster)
        {
            other.Temperament = CreatureTemperament.Passive;
            other.AttackDamage = 0f;
            other.GuardRange = 0f;
            other.BiteDamage = 0f;
        }

        var sp = WorldGeneration.CreatureGenerator.MakeAuthored(_content.AuthoredCreatures["dignarkdinner"], _content.GetPlanet("jungle")!, 4242);
        sp.BiomeExclusive = false;
        server.JoinRosterForTest(sp);
        return sp;
    }

    private static int SurfaceTopY(SvGameServer server, int x, int z)
    {
        for (int y = 200; y > -200; y--)
        {
            if (!server.World.GetBlock(new Vector3i(x, y, z)).IsAir)
            {
                return y;
            }
        }

        return 0;
    }

    /// <summary>A flat stone pad well above the terrain, so the body checks see open ground.</summary>
    private int BuildPad(SvGameServer server, int cx, int cz, int r)
    {
        int top = int.MinValue;
        for (int dx = -r - 4; dx <= r + 4; dx++)
        {
            for (int dz = -r - 4; dz <= r + 4; dz++)
            {
                top = Math.Max(top, SurfaceTopY(server, cx + dx, cz + dz));
            }
        }

        int padY = top + 8;
        var stone = _content.GetBlock("stone")!.NumericId;
        for (int dx = -r; dx <= r; dx++)
        {
            for (int dz = -r; dz <= r; dz++)
            {
                server.World.SetBlock(new Vector3i(cx + dx, padY, cz + dz), stone);
            }
        }

        return padY;
    }

    /// <summary>The Dignarkdinner on a pad with the player held two blocks away; ticks for <paramref name="seconds"/> and returns
    /// the health the player lost.</summary>
    private float RunBeside(SvGameServer server, CreatureSpecies sp, double seconds)
    {
        var p = server.AddLocalPlayer("Ben");
        const int cx = 300, cz = 300;
        int padY = BuildPad(server, cx, cz, 12);
        p.State.AboardShip = false;
        var at = new Vector3f(cx + 2.5f, padY + 1, cz + 0.5f);
        p.State.Position = at;
        server.SpawnCreatureAtForTest(new Vector3f(cx + 0.5f, padY + 1, cz + 0.5f), sp.Id);
        float before = p.State.Health;
        for (int i = 0; i < (int)Math.Round(seconds / 0.1); i++)
        {
            p.State.Position = at; // the player stands still where the test put them
            server.TickForTest(0.1);
        }

        return before - p.State.Health;
    }

    [Fact]
    public void ItAttacksAPlayerBesideIt_WhilePlanetEnemiesAreActive()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var sp = JoinDignarkdinner(server);
            float lost = RunBeside(server, sp, 3.0);
            Assert.True(lost >= 1f, $"it should have attacked: lost {lost:0.0}");
            // About AttackDamage a second; loose, a second one may have wandered in from the spawner (the cap is two).
            Assert.True(lost <= sp.AttackDamage * 3f * 2f + 1f, $"more than a pair's bites: lost {lost:0.0}");
        }
    }

    [Fact]
    public void ItDoesNothing_WhenPlanetEnemiesAreOff()
    {
        var calm = Started(out var repo, enemiesOff: true);
        using (repo)
        {
            var sp = JoinDignarkdinner(calm);
            float lost = RunBeside(calm, sp, 3.0);
            Assert.True(lost < 0.5f, $"the family presets switch every bite off: lost {lost:0.0}");
        }
    }

    [Fact]
    public void ItCanBeDefeated_AndItsDiamondsLandInTheInventory()
    {
        var server = Started(out var repo, enemiesOff: true);
        using (repo)
        {
            var sp = JoinDignarkdinner(server);
            var p = server.AddLocalPlayer("Ben");
            const int cx = 300, cz = 300;
            int padY = BuildPad(server, cx, cz, 12);
            p.State.AboardShip = false;
            string id = server.SpawnCreatureAtForTest(new Vector3f(cx + 0.5f, padY + 1, cz + 0.5f), sp.Id);
            var creature = server.Creatures.First(c => c.Id == id);
            int before = p.State.Inventory.CountOf("diamond");

            p.State.Position = creature.Position;
            creature.Hull = 1f; // one punch puts it down — this test is about the drop, not the time to defeat it
            for (int i = 0; i < 12 && server.Creatures.Any(c => c.Id == id); i++)
            {
                server.AttackEntity("Ben", id);
            }

            Assert.DoesNotContain(server.Creatures, c => c.Id == id);
            Assert.True(p.State.Inventory.CountOf("diamond") >= before + 2, "its two diamonds");
        }
    }

    [Fact]
    public void TheScan_NamesItsCrystalBodyAndTheThreat_AndTheWireCarriesThePlan()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var sp = JoinDignarkdinner(server);
            server.AddLocalPlayer("Ben");
            var result = server.ScanSubject("Ben", "creature", sp.Id);
            Assert.Contains("ui.scan.body.crystal", result.TraitKeys);
            Assert.Equal("ui.scan.threat.hostile", result.ThreatKey);
            Assert.Contains("ui.scan.body.crystal", SvGameServer.SchoolClubScanTraits(sp));
            Assert.DoesNotContain("ui.scan.body.crystal", SvGameServer.SchoolClubScanTraits(server.SpeciesRoster.First(s => s.Id != sp.Id)));

            string id = server.SpawnCreatureAtForTest(new Vector3f(300.5f, 120, 300.5f), sp.Id);
            var net = server.NetCreatureForTest(id);
            Assert.Equal("CrystalBiped", net.BodyPlan);
            Assert.Equal(2, net.Arms);
        }
    }

    [Fact]
    public void AtMostAPair_IsEverAbout()
    {
        var server = Started(out var repo, enemiesOff: true);
        using (repo)
        {
            var sp = JoinDignarkdinner(server);
            sp.SocialGroupSize = 6; // a herd's worth of tries: only the cap may stop the group
            const int cx = 300, cz = 300;
            int padY = BuildPad(server, cx, cz, 14);

            server.SpawnCreatureAtForTest(new Vector3f(cx + 0.5f, padY + 1, cz + 0.5f), sp.Id);
            Assert.False(server.CrystalBipedCapReached(sp));
            for (int i = 0; i < 3; i++)
            {
                server.SpawnGroupAroundForTest(sp.Id, cx, cz);
            }

            Assert.InRange(server.Creatures.Count(c => c.SpeciesId == sp.Id), 1, CrystalBipedRules.MaxWildAtOnce);

            server.SpawnCreatureAtForTest(new Vector3f(cx + 4.5f, padY + 1, cz + 0.5f), sp.Id);
            Assert.True(server.CrystalBipedCapReached(sp));

            var plain = server.SpeciesRoster.First(s => s.Id != sp.Id);
            Assert.False(server.CrystalBipedCapReached(plain)); // only the crystal body has the cap
        }
    }
}
