// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

/// <summary>#4519: a fire cell keeps what burns in it — the fuel's kind, stamped into the cell's shape descriptor.</summary>
namespace BlocksBeyondTheStars.Tests;

public sealed class FireFuelTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_firefuel_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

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
        catch (IOException)
        {
            // A handle the pool still holds: the temp folder is swept by the OS.
        }
    }

    private SvGameServer Started(SqliteWorldRepository repo, string world)
    {
        var config = new ServerConfig
        {
            WorldName = world,
            Seed = 1,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
        };
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private ushort Id(string key) => _content.GetBlock(key)!.NumericId.Value;

    // ---------------- the rule ----------------

    [Theory]
    [InlineData("flora_bush", FireFuelKind.Ground)]
    [InlineData("flora_cactus", FireFuelKind.Ground)]      // a solid plant still never fills its cell
    [InlineData("chime_reed", FireFuelKind.Ground)]        // a plant without the flora_ prefix
    [InlineData("oil", FireFuelKind.Ground)]               // a liquid has no body to char
    [InlineData("rug", FireFuelKind.Ground)]               // a sheet on the floor
    [InlineData("tree_leaves", FireFuelKind.Crown)]
    [InlineData("pine_needles", FireFuelKind.Crown)]
    [InlineData("giant_leaves", FireFuelKind.Crown)]
    [InlineData("tainted_log", FireFuelKind.Block)]
    [InlineData("mushroom_cap", FireFuelKind.Block)]
    [InlineData("saguaro", FireFuelKind.Block)]
    [InlineData("gift_box", FireFuelKind.Block)]
    public void AFuel_BurnsAsItsKind(string key, FireFuelKind expected)
        => Assert.Equal(expected, FireFuel.KindOf(_content.GetBlock(key)));

    [Fact]
    public void EveryFlammableBlock_HasAKind()
    {
        foreach (var def in _content.Blocks.Values)
        {
            if (def.Flammable)
            {
                Assert.NotEqual(FireFuelKind.Unknown, FireFuel.KindOf(def));
            }
        }

        Assert.Equal(FireFuelKind.Unknown, FireFuel.KindOf(null));
    }

    /// <summary>The stamp rides in the yaw bits of a form-0 descriptor: a plain cube for every reader of the form.</summary>
    [Theory]
    [InlineData(FireFuelKind.Ground)]
    [InlineData(FireFuelKind.Crown)]
    [InlineData(FireFuelKind.Block)]
    public void TheStamp_IsACubeDescriptor_ThatNamesTheKind(FireFuelKind kind)
    {
        int stamp = FireFuel.Stamp(kind);

        Assert.NotEqual(0, stamp);
        Assert.Equal(0, ShapeCode.ShapeOf(stamp));
        Assert.True(ShapeCode.IsCube(stamp));
        Assert.Equal(0, ShapeCode.DesignOf(stamp));
        Assert.Equal(0, ShapeCode.CellOf(stamp));
        Assert.Equal(kind, FireFuel.FromStamp(stamp));
    }

    [Fact]
    public void NoStamp_AndADescriptorWithAForm_AreUnknown()
    {
        Assert.Equal(0, FireFuel.Stamp(FireFuelKind.Unknown));
        Assert.Equal(FireFuelKind.Unknown, FireFuel.FromStamp(0));
        Assert.Equal(FireFuelKind.Unknown, FireFuel.FromStamp(ShapeCode.Pack(BlockShape.Slab, 2)));
    }

    // ---------------- the server stamps it ----------------

    [Theory]
    [InlineData("flora_bush", FireFuelKind.Ground)]
    [InlineData("tree_leaves", FireFuelKind.Crown)]
    [InlineData("tainted_log", FireFuelKind.Block)]
    public void AnIgnitedCell_CarriesItsFuelKind_UntilItBurnsOut(string fuel, FireFuelKind expected)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "stamp_" + fuel));
        var server = Started(repo, "stamp_" + fuel);
        var pos = new Vector3i(120, 80, 120);
        server.World.SetBlock(pos, new BlocksBeyondTheStars.Shared.Primitives.BlockId(Id(fuel)));

        server.IgniteForTest(pos.X, pos.Y, pos.Z);

        Assert.Equal(Id("fire"), server.World.GetBlock(pos).Value);
        Assert.Equal(expected, FireFuel.FromStamp(server.World.GetShape(pos)));

        for (int i = 0; i < 20; i++)
        {
            server.Tick(0.25); // ~5 s — past the burn time
        }

        Assert.Equal(Id("ash"), server.World.GetBlock(pos).Value);
        Assert.Equal(0, server.World.GetShape(pos)); // the ash is a plain block again
    }

    /// <summary>A flame that spreads stamps the cell it reaches with THAT cell's fuel, not its own.</summary>
    [Fact]
    public void ASpreadingFlame_StampsTheNeighbour_WithTheNeighboursFuel()
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "spread"));
        var server = Started(repo, "spread");
        var bush = new Vector3i(140, 80, 140);
        var crown = new Vector3i(141, 80, 140);
        server.World.SetBlock(bush, new BlocksBeyondTheStars.Shared.Primitives.BlockId(Id("flora_bush")));
        server.World.SetBlock(crown, new BlocksBeyondTheStars.Shared.Primitives.BlockId(Id("tree_leaves")));
        server.IgniteForTest(bush.X, bush.Y, bush.Z);

        // The spread is a per-step roll; the stamp is read in the step the crown catches (one step is 0.16 s of the
        // crown's 3.5 s burn time, so it is never missed).
        bool caught = false;
        for (int i = 0; i < 200 && !caught; i++)
        {
            server.Tick(0.05);
            caught = server.World.GetBlock(crown).Value == Id("fire");
        }

        Assert.True(caught, "the flame should reach the crown");
        Assert.Equal(FireFuelKind.Crown, FireFuel.FromStamp(server.World.GetShape(crown)));
    }

    /// <summary>The stamp is part of the saved block edit: a fire caught mid-burn by a restart still knows what burns.</summary>
    [Fact]
    public void TheFuelKind_SurvivesAServerRestart()
    {
        var pos = new Vector3i(300, 80, 300);
        var paths = new SaveGamePaths(_root, "restart");

        using (var repo = new SqliteWorldRepository(paths))
        {
            var server = Started(repo, "restart");
            server.World.SetBlock(pos, new BlocksBeyondTheStars.Shared.Primitives.BlockId(Id("tree_leaves")));
            server.IgniteForTest(pos.X, pos.Y, pos.Z);
            server.SaveAllForTest();
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        using (var repo = new SqliteWorldRepository(paths))
        {
            var server = Started(repo, "restart");
            Assert.Equal(Id("fire"), server.World.GetBlock(pos).Value);
            Assert.Equal(FireFuelKind.Crown, FireFuel.FromStamp(server.World.GetShape(pos)));
        }
    }
}
