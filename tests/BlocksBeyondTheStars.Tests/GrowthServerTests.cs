// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// What the server does with the growth forms (generation 62): one bare-handed hit takes a whole bundle, the same block comes back
/// — a crystal group after ten minutes, the plants after thirty seconds —, a bundle falls with its ground, the scanner calls the
/// crystal group neither food nor poison, and the gatherers leave it alone. Built high in the air column, where the world is empty.
/// </summary>
public sealed class GrowthServerTests : IDisposable
{
    private const int FloorY = 200;

    private readonly GameContent _content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_growth_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, recursive: true);
            }
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private BlockId Id(string key) => _content.GetBlock(key)!.NumericId;

    private SvGameServer Garden(string world, out SqliteWorldRepository repo, out PlayerSession picker)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig { WorldName = world, Seed = 1, StartPlanet = "savanna", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        server.SeasonsOffForTest = true; // growth timed to the second
        for (int i = 0; i < 49; i++)
        {
            server.World.SetBlock(new Vector3i((i % 7) - 3, FloorY, (i / 7) - 3), Id("stone"));
        }

        picker = server.AddLocalPlayer("Picker");
        picker.State.AboardShip = false;
        picker.State.Position = new Vector3f(2.5f, FloorY + 1f, 0.5f);
        picker.State.SelectedHotbarSlot = 8;
        picker.State.Inventory.SetSlot(8, null); // the bare hand
        return server;
    }

    /// <summary>Plants a bundle on a ground block of its own and returns its cell.</summary>
    private Vector3i Put(SvGameServer server, string key, string ground, int x = 0, int z = 0)
    {
        server.World.SetBlock(new Vector3i(x, FloorY + 1, z), Id(ground));
        var cell = new Vector3i(x, FloorY + 2, z);
        server.World.SetBlock(cell, Id(key));
        return cell;
    }

    private static int Dropped(SvGameServer server, string item)
        => server.DropPackets.SelectMany(p => p.Items).Where(s => s.Item == item).Sum(s => s.Count);

    [Theory]
    [InlineData(GrowthForms.PrismClusterKey, "stone", 600.0)]
    [InlineData(GrowthForms.PrismClusterKey, "sand", 600.0)]
    [InlineData(GrowthForms.OrbClusterKey, "grass", 30.0)]
    [InlineData(GrowthForms.BigTuftKey, "sand", 30.0)]
    public void OneBareHit_TakesTheBundle_AndTheSameBlockComesBack(string key, string ground, double seconds)
    {
        var server = Garden("pick", out var repo, out var picker);
        using (repo)
        {
            var cell = Put(server, key, ground);

            server.MineBlock("Picker", cell.X, cell.Y, cell.Z);

            Assert.True(server.World.GetBlock(cell).IsAir, "one hit takes the whole bundle");
            bool toxic = server.FloraSpeciesForBlock(key)?.Toxic == true;
            foreach (var drop in _content.GetBlock(key)!.Drops.Where(d => !toxic || d.Item != "berries"))
            {
                Assert.Equal(drop.Count, picker.State.Inventory.CountOf(drop.Item) + Dropped(server, drop.Item));
            }

            Assert.Equal(seconds, server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z), 1);

            // Half the time: nothing yet. Then the same block, whatever the weather did to the clock of a plant.
            for (int i = 0; i < (int)(seconds * 0.45); i++)
            {
                server.TickForTest(1.0);
            }

            Assert.True(server.World.GetBlock(cell).IsAir, "back too early");
            for (int i = 0; i < 700 && server.World.GetBlock(cell).IsAir; i++)
            {
                server.TickForTest(1.0);
            }

            Assert.Equal(Id(key), server.World.GetBlock(cell));
        }
    }

    [Fact]
    public void NoRain_HurriesACrystalGroup()
    {
        var server = Garden("rain", out var repo, out _);
        using (repo)
        {
            var cell = Put(server, GrowthForms.PrismClusterKey, "stone");
            server.MineBlock("Picker", cell.X, cell.Y, cell.Z);
            double before = server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z);
            for (int i = 0; i < 60; i++)
            {
                server.TickForTest(1.0);
            }

            Assert.Equal(60.0, before - server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z), 3);
        }
    }

    [Theory]
    [InlineData(GrowthForms.PrismClusterKey, "stone", "crystal", 1)] // the stone falls beside the hole
    [InlineData(GrowthForms.OrbClusterKey, "dirt", "berries", 0)] // wild plants just vanish, as ever
    [InlineData(GrowthForms.BigTuftKey, "dirt", "plant_fiber", 0)]
    public void ABundle_FallsWithItsGround(string key, string ground, string item, int left)
    {
        var server = Garden("dig", out var repo, out var picker);
        using (repo)
        {
            var cell = Put(server, key, ground);
            picker.State.Inventory.SetSlot(6, new ItemStack("diamond_drill", 1));
            picker.State.SelectedHotbarSlot = 6;

            server.MineBlock("Picker", cell.X, cell.Y - 1, cell.Z);

            Assert.True(server.World.GetBlock(cell).IsAir, "a bundle whose ground was dug away must not float");
            Assert.Equal(left, Dropped(server, item));
            Assert.True(server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z) <= 0.0, "nothing grows back in mid-air");
        }
    }

    [Fact]
    public void TheScanner_CallsACrystalGroupInert_AndABallPlantFoodOrPoison()
    {
        var server = Garden("scan", out var repo, out var picker);
        using (repo)
        {
            var prism = server.ScanSubject(picker.State.PlayerId, "block", GrowthForms.PrismClusterKey);
            Assert.Equal("ui.scan.threat.inert", prism.ThreatKey);
            Assert.Contains(prism.Drops, d => d.Item == "crystal" && d.Count == 1);

            bool toxic = server.FloraSpeciesForBlock(GrowthForms.OrbClusterKey)!.Toxic;
            var orb = server.ScanSubject(picker.State.PlayerId, "block", GrowthForms.OrbClusterKey);
            Assert.Equal(toxic ? "ui.scan.threat.toxic" : "ui.scan.threat.edible", orb.ThreatKey);
        }
    }

    [Fact]
    public void AGatherer_PicksTheTuft_AndLeavesTheCrystalGroup()
    {
        using var w = new NpcLifeWorld(_content, "growth_gather", configure: c => c.StartPlanet = "savanna");
        var tuftIsFood = w.Server.FloraSpeciesForBlock(GrowthForms.BigTuftKey)!;
        var crystal = Set(3, GrowthForms.PrismClusterKey, "stone");
        var tuft = Set(4, GrowthForms.BigTuftKey, "grass");

        var sites = w.Server.FindNpcGatherSitesForTest(new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 0.5f), 6, 8);

        Assert.DoesNotContain(crystal, sites);
        Assert.Equal(!tuftIsFood.Toxic, sites.Contains(tuft));

        Vector3i Set(int dx, string key, string ground)
        {
            var cell = new Vector3i(NpcLifeWorld.Cx + dx, w.Feet, NpcLifeWorld.Cz);
            w.Server.World.SetBlock(new Vector3i(cell.X, w.PadY, cell.Z), w.Block(ground));
            w.Server.World.SetBlock(cell, w.Block(key));
            return cell;
        }
    }

    /// <summary>The bio lab clones a crystal group like any plant of a world; the copy is as slow as the wild one, or a pot of
    /// crystals would be a mine.</summary>
    [Fact]
    public void ABredCrystalGroup_StaysAsSlowAsTheWildOne()
    {
        var server = Garden("bred", out var repo, out var picker);
        using (repo)
        {
            uint stone = server.GiveFloraSampleForTest(picker, GrowthForms.PrismClusterKey, 1);
            uint ball = server.GiveFloraSampleForTest(picker, GrowthForms.OrbClusterKey, 1);
            Assert.Equal(600.0, Harvested(stone, -1), 1);
            Assert.Equal(90.0, Harvested(ball, 1), 1); // a bred plant's own pace

            double Harvested(uint seed, int x)
            {
                string seedling = ItemKey.WithSeed(BioItems.Seedling, seed);
                picker.State.Inventory.Add(seedling, 1, 16);
                server.World.SetBlock(new Vector3i(x, FloorY + 1, 0), Id("dirt"));
                var cell = new Vector3i(x, FloorY + 2, 0);
                server.PlaceBlock("Picker", cell.X, cell.Y, cell.Z, seedling);
                Assert.Equal(Id(FloraForm.BlockKey), server.World.GetBlock(cell));
                Assert.Equal(seed == stone ? 600.0 : 30.0, server.CatchUpHarvestSecondsAt(cell)); // a tray's harvests while nobody is there
                server.MineBlock("Picker", cell.X, cell.Y, cell.Z);
                Assert.True(server.World.GetBlock(cell).IsAir);
                return server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z);
            }
        }
    }

    /// <summary>"Mine 10 crystals": on a savanna the groups have taken the place of the loose ones.</summary>
    [Fact]
    public void ACrystalGroup_CountsAsAMinedCrystal()
    {
        var server = Garden("counts", out var repo, out var picker);
        using (repo)
        {
            var cell = Put(server, GrowthForms.PrismClusterKey, "stone");
            server.MineBlock("Picker", cell.X, cell.Y, cell.Z);
            Assert.Equal(1, picker.State.AchievementCounters.GetValueOrDefault(AchievementCounters.Mine("crystal")));
            var plant = Put(server, GrowthForms.OrbClusterKey, "dirt", 1);
            server.MineBlock("Picker", plant.X, plant.Y, plant.Z);
            Assert.Equal(1, picker.State.AchievementCounters.GetValueOrDefault(AchievementCounters.Mine("crystal")));
            var coral = Put(server, GrowthForms.FingerCoralKey, "stone", 2);
            server.MineBlock("Picker", coral.X, coral.Y, coral.Z);
            Assert.Equal(1, picker.State.AchievementCounters.GetValueOrDefault(AchievementCounters.Mine(GrowthForms.FingerCoralKey)));
            Assert.Equal(1, picker.State.AchievementCounters.GetValueOrDefault(AchievementCounters.Mine("crystal"))); // it gives salt
        }
    }

    [Fact]
    public void TheOreScanner_ShowsACrystalGroup()
    {
        var server = Garden("orescan", out var repo, out var picker);
        using (repo)
        {
            var cell = Put(server, GrowthForms.PrismClusterKey, "stone");
            var pulse = server.OreScanForTest(picker.State.PlayerId);
            Assert.Contains(Enumerable.Range(0, pulse.X.Length), i => (pulse.X[i], pulse.Y[i], pulse.Z[i]) == (cell.X, cell.Y, cell.Z));
        }
    }
}
