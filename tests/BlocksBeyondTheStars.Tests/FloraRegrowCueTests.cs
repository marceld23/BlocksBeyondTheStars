// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The regrowth a harvest starts and the cue the clients draw it from (the plant growing back in over the regrow time):
/// #4403 a plant without ground starts none, #4404 the cue rides the same channel as the block changes it depends on, and
/// #4405 an area burst at the world seam names every cell by its one wrapped coordinate.
/// </summary>
public sealed class FloraRegrowCueTests : IDisposable
{
    private const int Y0 = 120; // a platform high above the generated ground, built by the test
    private static readonly GameContent Content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_regrowcue_" + Guid.NewGuid().ToString("N"));
    private readonly List<IDisposable> _repos = new();

    public void Dispose()
    {
        foreach (var repo in _repos)
        {
            repo.Dispose();
        }

        try
        {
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

    [Fact]
    public void HarvestingAPlantWithoutGround_StartsNoRegrowth()
    {
        var (server, transport, repo) = Boot("noground");
        var plant = new Vector3i(300, Y0 + 3, 300);
        server.World.SetBlock(new Vector3i(plant.X, Y0, plant.Z), Id("stone"));
        server.World.SetBlock(plant, Id("flora_reed")); // two cells of air under it, as over a cave mouth
        var cues = CollectCues(transport);

        Harvest(server, plant);

        Assert.True(server.World.GetBlock(plant).IsAir);
        Assert.Empty(cues);
        Assert.DoesNotContain(repo.ListFloraRegrow(server.World.LocationId), r => r.WorldPosition == plant);
    }

    [Fact]
    public void HarvestingAPlantOnItsGround_StartsTheRegrowth_AndItsCueRidesTheBlockChannel()
    {
        var (server, transport, repo) = Boot("onground");
        var plant = new Vector3i(300, Y0 + 1, 300);
        server.World.SetBlock(new Vector3i(plant.X, Y0, plant.Z), Id("mud"));
        server.World.SetBlock(plant, Id("flora_reed"));
        var modes = new List<(object Msg, DeliveryMode Mode)>();
        transport.OnSendWithMode = (_, msg, mode) =>
        {
            if (msg is FloraRegrowStarted or BlockChanged)
            {
                modes.Add((msg, mode));
            }
        };

        Harvest(server, plant);

        Assert.Contains(repo.ListFloraRegrow(server.World.LocationId), r => r.WorldPosition == plant);
        var cue = Assert.Single(modes, m => m.Msg is FloraRegrowStarted);
        var change = modes.First(m => m.Msg is BlockChanged b && b.X == plant.X && b.Y == plant.Y && b.Z == plant.Z);
        Assert.Equal(DeliveryMode.ReliableOrderedBulk, change.Mode);
        Assert.Equal(change.Mode, cue.Mode); // one channel, one order: the cue can never overtake the ground's change
    }

    [Fact]
    public void AnAreaBurstAtTheSeam_NamesEveryCellWrapped_AndTheRegrowLosesItsGroundFromTheOtherSide()
    {
        var (server, transport, repo) = Boot("seam");
        int c = server.World.Circumference;
        for (int dx = -3; dx <= 2; dx++)
            for (int z = -1; z <= 1; z++)
            {
                int x = WorldConstants.WrapX(dx, c);
                server.World.SetBlock(new Vector3i(x, Y0, z), Id("stone"));
                server.World.SetBlock(new Vector3i(x, Y0 + 1, z), Id("mud"));
            }

        var reed = new Vector3i(c - 1, Y0 + 2, 0); // the last column before the seam
        server.World.SetBlock(reed, Id("flora_reed"));
        server.World.SetBlock(new Vector3i(0, Y0 + 3, 0), Id("stone")); // the aim of the first burst, across the seam

        var miner = server.AddLocalPlayer("Miner");
        miner.State.AboardShip = false;
        miner.State.Inventory.SetSlot(6, new ItemStack("mining_beam", 1));
        miner.State.SelectedHotbarSlot = 6;
        var xs = new List<int>();
        transport.OnSend = (_, msg) =>
        {
            if (msg is BlockChanged b) xs.Add(b.X);
            if (msg is FloraRegrowStarted f) xs.Add(f.X);
        };

        // Burst 1 from the X = 0 side: its 3×3×3 reaches back over the seam and harvests the reed, its ground stays.
        Burst(server, miner, new Vector3i(0, Y0 + 3, 0), standX: 2.5f);
        Assert.True(server.World.GetBlock(reed).IsAir);
        Assert.NotEmpty(xs);
        Assert.All(xs, x => Assert.InRange(x, 0, c - 1));
        Assert.Contains(repo.ListFloraRegrow(server.World.LocationId), r => r.WorldPosition == reed);

        // Burst 2 from the other side takes the reed's ground: the regrowth waiting above it goes with it.
        Burst(server, miner, new Vector3i(c - 2, Y0 + 1, 0), standX: c - 4.5f);
        Assert.True(server.World.GetBlock(new Vector3i(c - 1, Y0 + 1, 0)).IsAir);
        Assert.All(xs, x => Assert.InRange(x, 0, c - 1));
        Assert.DoesNotContain(repo.ListFloraRegrow(server.World.LocationId), r => r.WorldPosition.Y == reed.Y && r.WorldPosition.Z == reed.Z);
    }

    private (SvGameServer Server, RecordingTransport Transport, SqliteWorldRepository Repo) Boot(string name)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var transport = new RecordingTransport();
        var config = new ServerConfig { WorldName = name, Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false }.Lean();
        var server = new SvGameServer(config, Content, transport, repo);
        server.Start();
        server.SeasonsOffForTest = true;
        return (server, transport, repo);
    }

    private static List<FloraRegrowStarted> CollectCues(RecordingTransport transport)
    {
        var cues = new List<FloraRegrowStarted>();
        transport.OnSend = (_, msg) =>
        {
            if (msg is FloraRegrowStarted f)
            {
                cues.Add(f);
            }
        };
        return cues;
    }

    /// <summary>Harvests the plant with a single-cell drill, standing beside it.</summary>
    private static void Harvest(SvGameServer server, Vector3i plant)
    {
        var picker = server.AddLocalPlayer("Picker");
        picker.State.AboardShip = false;
        picker.State.Inventory.SetSlot(6, new ItemStack("diamond_drill", 1));
        picker.State.SelectedHotbarSlot = 6;
        picker.State.Position = new Vector3f(plant.X + 1.5f, Y0 + 1f, plant.Z + 0.5f);
        server.MineBlock("Picker", plant.X, plant.Y, plant.Z);
    }

    private static void Burst(SvGameServer server, PlayerSession miner, Vector3i aim, float standX)
    {
        miner.State.Position = new Vector3f(standX, aim.Y - 0.5f, aim.Z + 0.5f);
        miner.State.SuitEnergy = 100f;
        server.MineBlock("Miner", aim.X, aim.Y, aim.Z);
    }

    private static BlockId Id(string key) => Content.GetBlock(key)!.NumericId;
}
