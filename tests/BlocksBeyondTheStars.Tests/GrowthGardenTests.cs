// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Bio;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// Growing the growth forms by hand (generation 62): a seed or a cutting for each, on the ground it likes, in a pot or on a hydro
/// tray — and as decoration on any solid block, where VEGA says once that it will not grow back. And what holds the vines: the
/// ledge vine the block beside it, the blossom vine the block above it. Built high in the air column, where the world is empty.
/// </summary>
public sealed class GrowthGardenTests : IDisposable
{
    private const int FloorY = 200;
    private const string Hint = "vega:hint:plant_stays_picked";

    private readonly GameContent _content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_growthgarden_" + Guid.NewGuid().ToString("N"));
    private readonly RecordingTransport _sent = new();

    public void Dispose()
    {
        _sent.Dispose();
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

    private string KeyAt(SvGameServer server, Vector3i c) => _content.BlockById(server.World.GetBlock(c))?.Key ?? "?";

    private SvGameServer Garden(string world, out SqliteWorldRepository repo, out PlayerSession gardener)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
        var config = new ServerConfig { WorldName = world, Seed = 1, StartPlanet = "savanna", AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, _content, _sent, repo);
        server.Start();
        server.SeasonsOffForTest = true; // growth timed to the second
        for (int i = 0; i < 81; i++)
        {
            server.World.SetBlock(new Vector3i((i % 9) - 4, FloorY, (i / 9) - 4), Id("stone"));
        }

        gardener = server.AddLocalPlayer("Gardener");
        server.SkipTutorialForTest(gardener); // the basic training holds some hints back
        gardener.State.AboardShip = false;
        gardener.State.Position = new Vector3f(2.5f, FloorY + 1f, 0.5f);
        gardener.State.SelectedHotbarSlot = 8;
        gardener.State.Inventory.SetSlot(8, null); // the bare hand
        return server;
    }

    private static void Plant(SvGameServer server, PlayerSession gardener, Vector3i cell, string item)
    {
        gardener.State.Inventory.Add(item, 1, 1024);
        gardener.State.Inventory.SetSlot(8, null);
        server.PlaceBlock("Gardener", cell.X, cell.Y, cell.Z, item);
    }

    private List<string> Refusals() => _sent.Sent.Select(s => s.Msg).OfType<ActionRejected>().Select(r => r.Reason).ToList();

    private static void Tick(SvGameServer server, double seconds)
    {
        for (int i = 0; i < (int)seconds; i++)
        {
            server.TickForTest(1.0);
        }
    }

    // --- Seeds and cuttings ---

    [Theory]
    [InlineData("crystal_seed", GrowthForms.PrismClusterKey, "dirt", 600.0)]
    [InlineData("crystal_seed", GrowthForms.PrismClusterKey, "hydro_tray", 600.0)]
    [InlineData("orb_seed", GrowthForms.OrbClusterKey, "grass", 30.0)]
    [InlineData("orb_seed", GrowthForms.OrbClusterKey, "flower_pot", 30.0)]
    [InlineData("tuft_seed", GrowthForms.BigTuftKey, "sand", 30.0)]
    [InlineData("tuft_seed", GrowthForms.BigTuftKey, "hydro_tray", 30.0)]
    [InlineData("coral_fragment", GrowthForms.FingerCoralKey, "sand", 600.0)]
    [InlineData("coral_fragment", GrowthForms.FingerCoralKey, "flower_pot", 600.0)]
    [InlineData("blossomvine_cutting", GrowthForms.BlossomVineKey, "tree_leaves", 120.0)]
    [InlineData("blossomvine_cutting", GrowthForms.BlossomVineKey, "hydro_tray", 120.0)]
    [InlineData("ledgevine_cutting", GrowthForms.LedgeVineKey, "stone", 30.0)]
    [InlineData("ledgevine_cutting", GrowthForms.LedgeVineKey, "steel_floor", 30.0)] // it asks for a hold and for no ground
    public void ThePlayerGrowsEveryForm_AndItComesBackThere(string item, string key, string holder, double seconds)
    {
        var server = Garden("grow", out var repo, out var gardener);
        using (repo)
        {
            var cell = new Vector3i(0, FloorY + 3, 0);
            int up = GrowthForms.Hangs(key) ? 1 : -1;
            server.World.SetBlock(key == GrowthForms.LedgeVineKey ? new Vector3i(-1, cell.Y, 0) : new Vector3i(0, cell.Y + up, 0), Id(holder));

            Plant(server, gardener, cell, item);

            Assert.Equal(key, KeyAt(server, cell));
            Assert.Equal(0, gardener.State.Inventory.CountOf(item));
            Assert.DoesNotContain(Hint, gardener.State.Milestones); // it grows here: nothing to explain

            server.MineBlock("Gardener", cell.X, cell.Y, cell.Z);
            Assert.True(server.World.GetBlock(cell).IsAir);
            Assert.Equal(seconds, server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z), 1);
            for (int i = 0; i < (int)(seconds * 2.0) && server.World.GetBlock(cell).IsAir; i++)
            {
                server.TickForTest(1.0); // a dry spell slows a plant's clock a little
            }

            Assert.Equal(key, KeyAt(server, cell));
        }
    }

    [Theory]
    [InlineData("crystal_seed", GrowthForms.PrismClusterKey)]
    [InlineData("orb_seed", GrowthForms.OrbClusterKey)]
    [InlineData("tuft_seed", GrowthForms.BigTuftKey)]
    [InlineData("coral_fragment", GrowthForms.FingerCoralKey)]
    [InlineData("blossomvine_cutting", GrowthForms.BlossomVineKey)]
    public void OnSteel_AFormIsDecoration_AndVegaSaysOnceThatItStaysPicked(string item, string key)
    {
        var server = Garden("deco", out var repo, out var gardener);
        using (repo)
        {
            int up = GrowthForms.Hangs(key) ? 1 : -1;
            for (int x = -1; x <= 1; x += 2)
            {
                var cell = new Vector3i(x, FloorY + 3, 0);
                server.World.SetBlock(new Vector3i(x, cell.Y + up, 0), Id("steel_floor"));
                Plant(server, gardener, cell, item);
                Assert.Equal(key, KeyAt(server, cell));
            }

            Assert.Empty(Refusals());
            Assert.Contains(Hint, gardener.State.Milestones);
            Assert.Single(_sent.Sent.Select(s => s.Msg).OfType<ShipAiLine>(), l => l.LineKey == "vega.hint.plant_stays_picked");

            server.MineBlock("Gardener", 1, FloorY + 3, 0);
            Tick(server, 700);
            Assert.True(server.World.GetBlock(new Vector3i(1, FloorY + 3, 0)).IsAir, "no plant grows back on steel");
            Assert.Equal(key, KeyAt(server, new Vector3i(-1, FloorY + 3, 0))); // and the other one simply stays
        }
    }

    [Theory]
    [InlineData("tuft_seed", "@srv.place.plant_ground")]
    [InlineData("ledgevine_cutting", "@srv.place.plant_wall")]
    [InlineData("blossomvine_cutting", "@srv.place.plant_hang")]
    public void WhereNothingHoldsIt_TheRefusalSaysWhereItWantsToBe(string item, string reason)
    {
        var server = Garden("refuse", out var repo, out var gardener);
        using (repo)
        {
            // Something to click on, and still no hold: a leaf ceiling for the tuft, the floor for the vines.
            var cell = item == "tuft_seed" ? new Vector3i(0, FloorY + 3, 0) : new Vector3i(0, FloorY + 1, 0);
            server.World.SetBlock(new Vector3i(0, FloorY + 4, 0), Id("tree_leaves"));

            Plant(server, gardener, cell, item);

            Assert.True(server.World.GetBlock(cell).IsAir);
            Assert.Equal(new[] { reason }, Refusals());
            Assert.Equal(1, gardener.State.Inventory.CountOf(item));
            foreach (var locale in new[] { GameLocale.English, GameLocale.German })
            {
                Assert.NotEqual(reason[1..], _content.CreateLocalizer(locale).Get(reason[1..]));
            }
        }
    }

    /// <summary>The crystal seed grows the crystal group now; a farm of the small crystal plants keeps what stands there.</summary>
    [Fact]
    public void AnOldCrystalFarm_KeepsItsSmallPlants()
    {
        var server = Garden("farm", out var repo, out _);
        using (repo)
        {
            var cell = new Vector3i(0, FloorY + 2, 0);
            server.World.SetBlock(new Vector3i(0, FloorY + 1, 0), Id("stone"));
            server.World.SetBlock(cell, Id("flora_crystal"));
            server.MineBlock("Gardener", cell.X, cell.Y, cell.Z);
            Assert.Equal(30.0, server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z), 1);
            Tick(server, 60);
            Assert.Equal("flora_crystal", KeyAt(server, cell));
        }
    }

    // --- What holds a vine ---

    /// <summary>Four cells of ledge vine before a wall of four blocks.</summary>
    private Vector3i[] Curtain(SvGameServer server)
    {
        var cells = Enumerable.Range(0, 4).Select(i => new Vector3i(0, FloorY + 5 - i, 0)).ToArray();
        foreach (var c in cells)
        {
            server.World.SetBlock(new Vector3i(-1, c.Y, 0), Id("dirt"));
            server.World.SetBlock(c, Id(GrowthForms.LedgeVineKey));
        }

        return cells;
    }

    [Fact]
    public void CuttingOneCellOfAStrand_DropsNoOther_AndItGrowsBack()
    {
        var server = Garden("cut", out var repo, out _);
        using (repo)
        {
            var cells = Curtain(server);
            server.MineBlock("Gardener", cells[1].X, cells[1].Y, cells[1].Z);

            Assert.True(server.World.GetBlock(cells[1]).IsAir);
            Assert.All(new[] { cells[0], cells[2], cells[3] }, c => Assert.Equal(GrowthForms.LedgeVineKey, KeyAt(server, c)));
            Tick(server, 60);
            Assert.All(cells, c => Assert.Equal(GrowthForms.LedgeVineKey, KeyAt(server, c)));
        }
    }

    [Fact]
    public void AVine_FallsWithTheBlockBesideIt_ButNotWhileAnotherHoldsIt()
    {
        var server = Garden("wall", out var repo, out var gardener);
        using (repo)
        {
            var cells = Curtain(server);
            server.World.SetBlock(new Vector3i(0, cells[2].Y, 1), Id("stone")); // a second hold for the third cell
            gardener.State.Inventory.SetSlot(6, new ItemStack("diamond_drill", 1));
            gardener.State.SelectedHotbarSlot = 6;

            // A cut cell waits to grow back; its wall goes, and it does not come any more.
            server.MineBlock("Gardener", cells[0].X, cells[0].Y, cells[0].Z);
            foreach (var c in cells.Take(3))
            {
                server.MineBlock("Gardener", -1, c.Y, 0);
                Assert.True(server.World.GetBlock(new Vector3i(-1, c.Y, 0)).IsAir, "the wall block is dug away");
            }

            Assert.True(server.FloraRegrowTimerForTest(cells[0].X, cells[0].Y, cells[0].Z) <= 0.0, "nothing grows back in mid-air");
            Assert.True(server.World.GetBlock(cells[1]).IsAir, "a vine without a hold must not float");
            Assert.Equal(GrowthForms.LedgeVineKey, KeyAt(server, cells[2]));
            Assert.Equal(GrowthForms.LedgeVineKey, KeyAt(server, cells[3]));
            Tick(server, 40);
            Assert.True(server.World.GetBlock(cells[0]).IsAir && server.World.GetBlock(cells[1]).IsAir);
        }
    }

    [Fact]
    public void ABlossomVine_FallsWithTheLeafAboveIt()
    {
        var server = Garden("leaf", out var repo, out _);
        using (repo)
        {
            var cell = new Vector3i(0, FloorY + 3, 0);
            server.World.SetBlock(new Vector3i(0, cell.Y + 1, 0), Id("tree_leaves"));
            server.World.SetBlock(cell, Id(GrowthForms.BlossomVineKey));
            server.MineBlock("Gardener", 0, cell.Y + 1, 0);
            Assert.True(server.World.GetBlock(cell).IsAir);
        }
    }

    /// <summary>Under water the sea runs into the cell of a broken coral at once; a coral comes back into the water, or a reef could
    /// be picked only once.</summary>
    [Fact]
    public void ACoral_IsPlantedInWater_AndGrowsBackIntoIt()
    {
        var server = Garden("reef", out var repo, out var gardener);
        using (repo)
        {
            var cell = new Vector3i(0, FloorY + 2, 0);
            server.World.SetBlock(new Vector3i(0, FloorY + 1, 0), Id("sand"));
            server.World.SetBlock(cell, Id("water"));
            Plant(server, gardener, cell, "coral_fragment");
            Assert.Equal(GrowthForms.FingerCoralKey, KeyAt(server, cell));

            server.MineBlock("Gardener", cell.X, cell.Y, cell.Z);
            server.World.SetBlock(cell, Id("water"));
            double left = server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z);
            Assert.Equal(600.0, left, 1);
            for (int i = 0; i < 620 && KeyAt(server, cell) != GrowthForms.FingerCoralKey; i++)
            {
                server.TickForTest(1.0);
                if (server.World.GetBlock(cell).IsAir)
                {
                    server.World.SetBlock(cell, Id("water")); // a single water block runs dry; the sea does not
                }
            }

            Assert.Equal(GrowthForms.FingerCoralKey, KeyAt(server, cell));
        }
    }

    // --- Bred copies ---

    /// <summary>The lab clones a coral and the vines like any plant of a world. A copy stands on soil, in a pot or on a tray, and is
    /// as slow as the wild one where that one has a pace of its own.</summary>
    [Fact]
    public void ABredCopy_StandsOnSoil_AndKeepsTheWildOnesPace()
    {
        var server = Garden("bred", out var repo, out var gardener);
        using (repo)
        {
            Assert.Equal(600.0, Harvested(GrowthForms.FingerCoralKey, -1), 1);
            Assert.Equal(120.0, Harvested(GrowthForms.BlossomVineKey, 1), 1);
            Assert.Equal(90.0, Harvested(GrowthForms.LedgeVineKey, 3), 1); // a bred plant's own pace

            double Harvested(string key, int x)
            {
                string seedling = ItemKey.WithSeed(BioItems.Seedling, server.GiveFloraSampleForTest(gardener, key, 1));
                server.World.SetBlock(new Vector3i(x, FloorY + 1, 0), Id("dirt"));
                var cell = new Vector3i(x, FloorY + 2, 0);
                Plant(server, gardener, cell, seedling);
                Assert.Equal(Id(FloraForm.BlockKey), server.World.GetBlock(cell));
                server.MineBlock("Gardener", cell.X, cell.Y, cell.Z);
                Assert.True(server.World.GetBlock(cell).IsAir);
                return server.FloraRegrowTimerForTest(cell.X, cell.Y, cell.Z);
            }
        }
    }

    [Fact]
    public void BeesFeedOnABlossomVine_AndNoGathererTakesACoral()
    {
        Assert.True(HiveRules.IsBlossomKey(GrowthForms.BlossomVineKey));
        Assert.False(HiveRules.IsBlossomKey(GrowthForms.LedgeVineKey));

        using var w = new NpcLifeWorld(_content, "coral_gather", configure: c => c.StartPlanet = "savanna");
        var coral = new Vector3i(NpcLifeWorld.Cx + 3, w.Feet, NpcLifeWorld.Cz);
        w.Server.World.SetBlock(new Vector3i(coral.X, w.PadY, coral.Z), w.Block("sand"));
        w.Server.World.SetBlock(coral, w.Block(GrowthForms.FingerCoralKey));
        Assert.DoesNotContain(coral, w.Server.FindNpcGatherSitesForTest(new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 0.5f), 6, 8));
    }
}
