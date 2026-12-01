// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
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
/// The school club animals on a live server (#4123–#4127): the Hai-Schwein guards its spot — it snaps at a player who comes
/// close, not at one who keeps away, and never with planet enemies off; the Glitzerpferd's calm gift is its crystal; the scan
/// names the new habits; the wire carries the new parts.
/// </summary>
public sealed class SchoolClubAnimalsServerTests : IDisposable
{
    private readonly string _root;
    private readonly GameContent _content;

    public SchoolClubAnimalsServerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_agtiere_" + Guid.NewGuid().ToString("N"));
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
        // Its own world per rule set: a save's baked rules replace the launch rules, so a second server on the first one's
        // save would keep planet enemies on.
        string world = enemiesOff ? "agtiere_calm" : "agtiere";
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

    /// <summary>Turns roster slot 0 into this world's Hai-Schwein (awake around the clock, on land for the test), and every other
    /// species into a harmless grazer, so no other biter wanders into the measurement.</summary>
    private CreatureSpecies ForcePig(SvGameServer server)
    {
        var pig = WorldGeneration.CreatureGenerator.MakeAuthored(_content.AuthoredCreatures["hai_schwein"], _content.GetPlanet("jungle")!, 4242);
        foreach (var other in server.SpeciesRoster.Skip(1))
        {
            other.Temperament = CreatureTemperament.Passive;
            other.AttackDamage = 0f;
            other.GuardRange = 0f;
        }

        var sp = server.SpeciesRoster.First();
        sp.Habitat = CreatureHabitat.Land;
        sp.BodyPlan = CreatureBodyPlan.Standard;
        sp.Activity = CreatureActivity.Cathemeral;
        sp.Temperament = pig.Temperament;
        sp.Size = pig.Size;
        sp.Speed = pig.Speed;
        sp.Legs = 4;
        sp.BodySegments = 2;
        sp.HasWings = false;
        sp.HasGasSac = false;
        sp.SocialGroupSize = 1;
        sp.LocoStyle = LocomotionStyle.Strider;
        sp.SnoutStyle = pig.SnoutStyle;
        sp.DorsalFins = pig.DorsalFins;
        sp.GuardRange = pig.GuardRange;
        sp.BiteDamage = pig.BiteDamage;
        sp.BiteInterval = pig.BiteInterval;
        sp.AttackDamage = pig.AttackDamage;
        sp.BiomeExclusive = false;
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

    /// <summary>The pig on a pad with the player held <paramref name="distance"/> blocks away; ticks for
    /// <paramref name="seconds"/> and returns the health the player lost and the pig's provocation at the end.</summary>
    private static (float Lost, double Provoked) RunBesidePig(SvGameServer server, CreatureSpecies sp,
        BlocksBeyondTheStars.GameServer.PlayerSession p, int padY, int cx, int cz, float distance, double seconds)
    {
        p.State.AboardShip = false;
        var at = new Vector3f(cx + 0.5f + distance, padY + 1, cz + 0.5f);
        p.State.Position = at;
        string id = server.SpawnCreatureAtForTest(new Vector3f(cx + 0.5f, padY + 1, cz + 0.5f), sp.Id);
        float before = p.State.Health;
        double provoked = 0;
        for (int i = 0; i < (int)Math.Round(seconds / 0.1); i++)
        {
            p.State.Position = at; // the player stands still where the test put them
            server.TickForTest(0.1);
            provoked = Math.Max(provoked, server.ProvokeTimerForTest(id));
        }

        return (before - p.State.Health, provoked);
    }

    [Fact]
    public void TheSharkPig_SnapsAtAPlayerWhoComesClose()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var sp = ForcePig(server);
            var p = server.AddLocalPlayer("Ben");
            const int cx = 300, cz = 300;
            int padY = BuildPad(server, cx, cz, 12);

            var (lost, provoked) = RunBesidePig(server, sp, p, padY, cx, cz, 2.5f, 3.2);
            Assert.True(provoked > 0, "it did not mind the player standing right beside it");
            Assert.True(lost >= sp.BiteDamage * 0.9f, $"it should have bitten at least once: lost {lost:0.0}");
            Assert.True(lost <= sp.BiteDamage * 3.1f, $"a snap now and then, not a drain: lost {lost:0.0}");
        }
    }

    [Fact]
    public void TheSharkPig_LeavesAPlayerAlone_WhoKeepsAway_OrWhenPlanetEnemiesAreOff()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var sp = ForcePig(server);
            var p = server.AddLocalPlayer("Ben");
            const int cx = 300, cz = 300;
            int padY = BuildPad(server, cx, cz, 12);

            // Well outside its range — it roams a little meanwhile, so give it room it cannot cross in the time.
            var (lost, provoked) = RunBesidePig(server, sp, p, padY, cx, cz, sp.GuardRange + 8f, 1.5);
            Assert.True(provoked == 0.0, $"provoked {provoked:0.0} s from {sp.GuardRange + 8f} blocks away");
            Assert.True(lost < 0.5f, $"lost {lost:0.0} far from it");
        }

        var calm = Started(out var repo2, enemiesOff: true);
        using (repo2)
        {
            var sp = ForcePig(calm);
            var p = calm.AddLocalPlayer("Ben");
            const int cx = 300, cz = 300;
            int padY = BuildPad(calm, cx, cz, 12);

            var (lost, provoked) = RunBesidePig(calm, sp, p, padY, cx, cz, 2.5f, 3.2);
            Assert.True(provoked == 0.0, $"provoked {provoked:0.00} with planet enemies off");
            Assert.True(lost < 0.5f, $"the family presets switch every bite off: lost {lost:0.0}");
        }
    }

    [Fact]
    public void TheScan_NamesTheNewHabits_AndTheWireCarriesTheNewParts()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var sp = ForcePig(server);
            sp.Antennae = 2;
            sp.Sparkles = true;
            sp.GiftsWhenCalm = true; // the sparkle line promises the gift, so it needs one
            sp.GiftItem = "crystal";
            sp.Legs = 5;
            sp.LocoStyle = LocomotionStyle.Crazy;
            server.AddLocalPlayer("Ben");
            var result = server.ScanSubject("Ben", "creature", sp.Id);
            foreach (string key in new[] { "five_legs", "sparkles", "guards_spot", "antennae", "crazy" })
            {
                Assert.Contains("ui.scan.body." + key, result.TraitKeys);
            }

            string id = server.SpawnCreatureAtForTest(new Vector3f(300.5f, 120, 300.5f), sp.Id);
            var net = server.NetCreatureForTest(id);
            Assert.Equal("Pig", net.SnoutStyle);
            Assert.Equal(2, net.DorsalFins);
            Assert.Equal(2, net.Antennae);
            Assert.True(net.Sparkles);
            Assert.Equal(5, net.Legs);

            var plain = server.SpeciesRoster.Skip(1).First();
            Assert.Empty(SvGameServer.SchoolClubScanTraits(plain));
        }
    }

    [Fact]
    public void TheGlitteringHorse_GivesACalmVisitorItsCrystal()
    {
        var server = Started(out var repo);
        using (repo)
        {
            var sp = ForcePig(server);
            sp.Temperament = CreatureTemperament.Passive;
            sp.GuardRange = 0f;
            sp.AttackDamage = 0f;
            sp.BiteDamage = 0f;
            sp.GiftsWhenCalm = true;
            sp.GiftItem = "crystal";
            var p = server.AddLocalPlayer("Ben");
            const int cx = 300, cz = 300;
            int padY = BuildPad(server, cx, cz, 12);
            p.State.AboardShip = false;
            p.State.Position = new Vector3f(cx + 2.5f, padY + 1, cz + 0.5f);
            server.SpawnCreatureAtForTest(new Vector3f(cx + 0.5f, padY + 1, cz + 0.5f), sp.Id);

            int before = server.DropPackets.Count;
            server.AdvanceGiftClockForTest(130);
            server.Tick(0.1);
            Assert.True(server.DropPackets.Count > before, "no gift for a calm visitor");
            var items = server.DropPackets.Skip(before).SelectMany(c => c.Items).Select(s => s.Item).ToList();
            Assert.Equal(new[] { "crystal" }, items);
        }
    }
}
