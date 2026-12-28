// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4749: what a mined block counts for — blocks, not plants or liquids; crystals by what the block gives — and how often the
/// achievement list goes out: once per tick, not once per block of a wide mining beam.
/// </summary>
public sealed class AchievementCountingTests : IDisposable
{
    private static readonly Vector3i Cell = new(20, 200, 20); // in the air: a wide swing reaches nothing else

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_achvcount_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly RecordingTransport _transport = new();
    private readonly SqliteWorldRepository _repo;
    private readonly SvGameServer _server;
    private readonly PlayerSession _player;

    public AchievementCountingTests()
    {
        _repo = new SqliteWorldRepository(new SaveGamePaths(_root, "count"));
        _server = new SvGameServer(new ServerConfig
        {
            WorldName = "count",
            Seed = 5,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
        }.Lean(), _content, _transport, _repo);
        _server.Start();
        _player = _server.AddLocalPlayer("Justus");
        _player.State.AboardShip = false;
        _player.State.Position = new Vector3f(Cell.X + 1.5f, Cell.Y + 2f, Cell.Z + 0.5f);
        _player.State.Inventory.SetSlot(0, new ItemStack("mining_beam", 1)); // the strongest drill, and it takes 27 blocks a swing
        _player.State.SelectedHotbarSlot = 0;
        _transport.Sent.Clear();
    }

    private int Count(string counter) => _player.State.AchievementCounters.GetValueOrDefault(counter);

    private int Lists => _transport.To<AchievementList>(_player).Count;

    private void MineOne(string block)
    {
        _server.World.SetBlock(Cell, _content.GetBlock(block)!.NumericId);
        _server.MineBlock("Justus", Cell.X, Cell.Y, Cell.Z);
    }

    [Theory]
    [InlineData("stone", true)]
    [InlineData("iron_ore", true)]
    [InlineData("grass", true)]          // the ground, not the tuft on it
    [InlineData("wood_log", true)]
    [InlineData("tree_leaves", true)]
    [InlineData("pine_needles", true)]
    [InlineData("mushroom_stem", true)]
    [InlineData("flora_prismcluster", true)] // a crystal group is a stone among the plants
    [InlineData("flora_fingercoral", true)]
    [InlineData("flora_crystal", false)]
    [InlineData("flora_grasstuft", false)]
    [InlineData("flora_daisy", false)]
    [InlineData("flora_pumpkin", false)]
    [InlineData("flora_sapling", false)]
    [InlineData("flora_hybrid", false)]
    [InlineData("chime_reed", false)]    // a plant without the prefix
    [InlineData("water", false)]
    [InlineData("lava", false)]
    [InlineData("oil", false)]
    public void PlantsAndLiquids_AreNoMinedBlocks(string block, bool counts)
        => Assert.Equal(counts, MinedBlockRules.CountsAsBlock(_content.GetBlock(block) ?? throw new InvalidOperationException(block)));

    [Fact]
    public void EveryLiquid_AndEveryCatalogPlant_StaysOut_AndOnlyThey()
    {
        foreach (var def in _content.Blocks.Values)
        {
            bool plantOrLiquid = def.Liquid || def.Key is "water" or "lava"
                || (FloraCatalog.IsPlantKey(def.Key) && !GrowthForms.IsMineral(def.Key));
            Assert.Equal(!plantOrLiquid, MinedBlockRules.CountsAsBlock(def));
        }
    }

    [Fact]
    public void APickedPlant_CountsForItself_AndLeavesTheProgressAlone()
    {
        _player.State.AchievementCounters[AchievementCounters.MineAny] = 7; // from before the change: it stays

        MineOne("flora_pumpkin");

        Assert.Equal(1, Count("mine:flora_pumpkin")); // the pumpkin harvest still advances
        Assert.Equal(7, Count(AchievementCounters.MineAny));

        MineOne("stone");
        Assert.Equal(8, Count(AchievementCounters.MineAny));
    }

    [Fact]
    public void APumpedLiquid_IsNoMinedBlock()
    {
        _player.State.Inventory.Add("fluid_pump", 1, 1);
        _server.World.SetBlock(Cell, _content.GetBlock("oil")!.NumericId);

        _server.UseGadgetForTest("Justus", "fluid_pump", new Vector3f(Cell.X + 0.5f, Cell.Y + 0.5f, Cell.Z + 0.5f));

        Assert.Equal(1, _player.State.Inventory.CountOf("oil"));
        Assert.Equal(1, Count("mine:oil"));
        Assert.Equal(0, Count(AchievementCounters.MineAny));
    }

    /// <summary>Every block that gives crystals counts once; a crystal of another kind gives another item and does not.</summary>
    [Fact]
    public void TheCrystalCounter_CountsEveryBlockThatGivesCrystals()
    {
        var givers = _content.Blocks.Values.Where(b => b.Drops.Any(d => d.Item == "crystal")).Select(b => b.Key).ToList();
        Assert.Contains("crystal", givers);
        Assert.Contains("flora_shardbloom", givers);
        Assert.True(givers.Count > 5);

        int expected = 0;
        foreach (string block in givers)
        {
            _server.SimulateMineForTest(_player, block);
            Assert.True(Count("mine:crystal") == ++expected, block);
        }

        foreach (string other in new[] { "resonance_crystal", "ressaw_crystal_ore", "crystal_conduit", "stone" })
        {
            Assert.NotNull(_content.GetBlock(other));
            _server.SimulateMineForTest(_player, other);
            Assert.True(Count("mine:crystal") == expected, other);
        }
    }

    [Fact]
    public void AMinedCrystalPlant_CountsAsACrystal_ButTheCrystalsInACrateDoNot()
    {
        MineOne("flora_crystal");
        Assert.Equal(1, Count("mine:crystal"));

        _server.World.SetBlock(Cell, _content.GetBlock("crate")!.NumericId);
        _server.AddContainerForTest(new StoredContainer
        {
            Id = "crate_crystals",
            Planet = _player.CurrentLocationId,
            Kind = "crate",
            Position = Cell,
            Items = new List<ItemStack> { new("crystal", 9) },
        });
        _server.MineBlock("Justus", Cell.X, Cell.Y, Cell.Z);
        Assert.True(_player.State.Inventory.CountOf("crystal") >= 9); // the crate handed them over
        Assert.Equal(1, Count("mine:crystal"));
    }

    [Fact]
    public void AWideSwing_SendsTheListOnce_AndTheUnlockAtOnce()
    {
        var stone = _content.GetBlock("stone")!.NumericId;
        for (int i = 0; i < 27; i++)
        {
            _server.World.SetBlock(new Vector3i(Cell.X - 1 + (i % 3), Cell.Y - 1 + (i / 3 % 3), Cell.Z - 1 + (i / 9)), stone);
        }

        _server.MineBlock("Justus", Cell.X, Cell.Y, Cell.Z);

        Assert.Equal(27, Count(AchievementCounters.MineAny));
        Assert.Contains(_transport.To<AchievementUnlocked>(_player), u => u.Key == "first_blocks"); // the award does not wait
        Assert.Equal(0, Lists);

        _server.Tick(0.05);
        var list = Assert.Single(_transport.To<AchievementList>(_player));
        Assert.Equal(27, list.Counters[AchievementCounters.MineAny]);
        Assert.True(list.Items.Single(a => a.Key == "first_blocks").Earned);

        _server.Tick(0.05);
        Assert.Equal(1, Lists); // nothing moved, nothing goes out
    }

    [Fact]
    public void ADueList_GoesOut_WhenThePlayerChangesTheWorldFirst()
    {
        MineOne("stone");
        _player.CurrentLocationId = "somewhere_not_loaded";
        _server.Tick(0.05);
        Assert.Equal(1, Lists);
    }

    [Fact]
    public void ADueList_GoesOut_WhenTheWorldIsHeldFirst()
    {
        MineOne("stone");
        _server.PauseForTest(_player, true);
        _server.Tick(0.05);
        Assert.True(_server.IsPaused);
        Assert.Equal(1, Lists);
    }

    public void Dispose()
    {
        _transport.Dispose();
        _repo.Dispose();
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
            // best-effort temp cleanup
        }
    }
}
