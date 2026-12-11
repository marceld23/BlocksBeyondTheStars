// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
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
/// #4343: furniture aboard the own ship. A parked ship is a structure whose cells never enter the world grid, so the
/// furniture checks that read the world grid missed what was built into a hull. Pinned here: a crafted form built into
/// the cabin keeps its form (it used to become a plain cube) and comes back as that shaped item when it is taken out; a
/// seat form in the hull can be sat on — every seat form, a cube cannot; and a lamp in the hull is part of the ship's
/// Crystal Net, switched off and on by a switch in the hull with its dye kept.
/// </summary>
public sealed class HullFurnitureTests : IDisposable
{
    private const string Material = "wood_planks";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hullfurniture_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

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
        catch
        {
            // best-effort temp cleanup
        }
    }

    private SvGameServer NewServer(string name, RecordingTransport transport, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = true,
            PlaceSettlements = false,
        };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    /// <summary>The pilot just inside the parked starter ship's rear hatch, the free cabin cell in front of them (it rests
    /// on the cabin floor) and the ship's world origin.</summary>
    private static (PlayerSession Pilot, Vector3i Cell, Vector3i Origin) InTheCabin(SvGameServer server)
    {
        var pilot = server.AddLocalPlayer("Pilot");
        for (int i = 0; i < pilot.State.Inventory.SlotCount; i++)
        {
            pilot.State.Inventory.SetSlot(i, null);
        }

        pilot.State.InstantBuild = true;
        var hatch = server.BuildShipStructureForTest("Pilot").DoorCells.Single(c => c.Z == 0);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 1.5f);
        Assert.True(pilot.State.AboardShip);
        return (pilot, new Vector3i(hatch.X, hatch.Y, hatch.Z + 2), origin);
    }

    /// <summary>One edit of the own ship's structure; the refusal, or null.</summary>
    private static string? Edit(SvGameServer server, RecordingTransport t, PlayerSession who, Vector3i cell, string? item, bool mine = false,
        int yaw = -1)
    {
        int before = t.Sent.Count;
        server.HandleStructureEditForTest(who.State.PlayerId, new StructureEditIntent
        {
            StructureId = "ship:" + who.State.PlayerId,
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            ItemKey = item ?? string.Empty,
            Mine = mine,
            Yaw = yaw,
        });
        return t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }

    private static string? SitDown(SvGameServer server, RecordingTransport t, PlayerSession who, Vector3i worldCell)
    {
        int before = t.Sent.Count;
        server.SetSeatedForTest(who.State.PlayerId, true, worldCell);
        return t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>()
            .LastOrDefault(r => r.Action == "seat")?.Reason;
    }

    private static Vector3i World(Vector3i origin, Vector3i local) => new(origin.X + local.X, origin.Y + local.Y, origin.Z + local.Z);

    /// <summary>Every seat form the tree has: chair and bench, and the built-in seat forms (stool, sofa ends, armchair).</summary>
    public static TheoryData<int> SeatForms()
    {
        var data = new TheoryData<int>();
        foreach (int form in FurnitureShapes.SeatForms)
        {
            data.Add(form);
        }

        return data;
    }

    // ---------------- A crafted form keeps its form aboard ----------------

    /// <summary>A shaped item built into the cabin keeps its form, turned the way the build asked, and the structure
    /// edit everyone receives carries it. Taken out again it comes back as the shaped item, not as a plain block.</summary>
    [Fact]
    public void AShapedItem_BuiltIntoTheHull_KeepsItsForm_AndComesBackShaped()
    {
        var t = new RecordingTransport();
        var server = NewServer("hull_form", t, out var repo);
        using (repo)
        {
            var (pilot, cell, _) = InTheCabin(server);
            Assert.True(_content.GetBlock(Material)!.Shapeable);
            string chair = ItemKey.Compose(Material, 0, 0, (int)BlockShape.Chair);

            Assert.Null(Edit(server, t, pilot, cell, chair, yaw: 2));

            var hull = server.BuildShipStructureForTest("Pilot");
            Assert.Equal(_content.GetBlock(Material)!.NumericId, hull.Get(cell));
            int descriptor = hull.Shapes[cell];
            Assert.Equal((int)BlockShape.Chair, ShapeCode.ShapeOf(descriptor));
            Assert.Equal(2, ShapeCode.OrientationOf(descriptor));
            Assert.Contains(t.Sent.Select(s => s.Msg).OfType<StructureBlockChanged>(),
                m => m.X == cell.X && m.Y == cell.Y && m.Z == cell.Z && ShapeCode.ShapeOf(m.Shape) == (int)BlockShape.Chair);

            Assert.Null(Edit(server, t, pilot, cell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(chair));
            Assert.Equal(0, pilot.State.Inventory.CountOf(Material));
        }
    }

    /// <summary>A plain block stays a plain cube aboard — nothing changed for the blocks without a form.</summary>
    [Fact]
    public void APlainBlock_BuiltIntoTheHull_StaysACube()
    {
        var t = new RecordingTransport();
        var server = NewServer("hull_cube", t, out var repo);
        using (repo)
        {
            var (pilot, cell, _) = InTheCabin(server);

            Assert.Null(Edit(server, t, pilot, cell, Material));

            Assert.False(server.BuildShipStructureForTest("Pilot").Shapes.ContainsKey(cell));
            Assert.Null(Edit(server, t, pilot, cell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(Material));
        }
    }

    // ---------------- Sitting aboard ----------------

    /// <summary>Every seat form built into the cabin can be sat on — the server finds the seat in the hull's cells.</summary>
    [Theory]
    [MemberData(nameof(SeatForms))]
    public void ASeatFormInTheHull_CanBeSatOn(int form)
    {
        Assert.True(FurnitureShapes.IsSeat(form));
        var t = new RecordingTransport();
        var server = NewServer("hull_seat_" + form, t, out var repo);
        using (repo)
        {
            var (pilot, cell, origin) = InTheCabin(server);
            Assert.Null(Edit(server, t, pilot, cell, ItemKey.Compose(Material, 0, 0, form)));
            Assert.Equal(form, ShapeCode.ShapeOf(server.BuildShipStructureForTest("Pilot").Shapes[cell]));

            var seat = World(origin, cell);
            Assert.Null(SitDown(server, t, pilot, seat));
            Assert.True(pilot.State.Seated);
            Assert.Equal(seat, pilot.State.SeatCell);
        }
    }

    /// <summary>A cube in the hull, or an empty cabin cell, is no seat: the refusal is the one a world cell gives.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACubeOrNothingInTheHull_IsNoSeat(bool cube)
    {
        var t = new RecordingTransport();
        var server = NewServer("hull_noseat_" + cube, t, out var repo);
        using (repo)
        {
            var (pilot, cell, origin) = InTheCabin(server);
            if (cube)
            {
                Assert.Null(Edit(server, t, pilot, cell, Material));
            }

            Assert.Equal("@srv.seat.none", SitDown(server, t, pilot, World(origin, cell)));
            Assert.False(pilot.State.Seated);
        }
    }

    // ---------------- A lamp in the ship's Crystal Net ----------------

    /// <summary>The dyed lamp of the cabin (the warm living-room light, #2816) is in the ship's Crystal Net once a switch is
    /// built beside it: the OFF net darkens it, the switch lights it again — and both swaps keep the lamp's dye.</summary>
    [Fact]
    public void ADyedLampInTheHull_IsSwitchedByAHullSwitch_AndKeepsItsDye()
    {
        var t = new RecordingTransport();
        var server = NewServer("hull_lamp", t, out var repo);
        using (repo)
        {
            var (pilot, _, _) = InTheCabin(server);
            var hull = server.BuildShipStructureForTest("Pilot");
            ushort lampId = _content.GetBlock("light_white")!.NumericId.Value;
            var (lamp, dye) = hull.Mods.First(m => hull.Get(m.Key).Value == lampId && m.Value.Tint != 0);
            var sw = new[] { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) }
                .Select(d => new Vector3i(lamp.X + d.X, lamp.Y + d.Y, lamp.Z + d.Z))
                .First(c => hull.Get(c).IsAir);
            var (origin, _) = server.LandedShipBoundsForTest("Pilot");
            pilot.State.Position = new Vector3f(origin.X + sw.X + 0.5f, origin.Y + lamp.Y - 1f, origin.Z + sw.Z + 0.5f);

            Assert.Null(Edit(server, t, pilot, sw, "crystal_switch"));
            Assert.Equal("crystal_switch", server.CrystalShipDeviceKeyForTest("Pilot", sw));
            Assert.NotNull(server.CrystalShipDeviceKeyForTest("Pilot", lamp)); // the lamp joined the ship's net

            Run(server, 1.0);
            Assert.Equal("light_white_off", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            Assert.Equal(dye.Tint, LastLampChange(t, lamp).Tint);

            server.SetCrystalShipDeviceForTest(pilot, "Pilot", sw, action: 0);
            Run(server, 1.0);
            Assert.Equal("light_white", server.ParkedShipBlockKeyForTest("Pilot", lamp));
            var lit = LastLampChange(t, lamp);
            Assert.Equal(lampId, lit.Block);
            Assert.Equal(dye.Tint, lit.Tint);
        }
    }

    private static StructureBlockChanged LastLampChange(RecordingTransport t, Vector3i lamp)
        => t.Sent.Select(s => s.Msg).OfType<StructureBlockChanged>()
            .Last(m => m.StructureId == "ship:Pilot" && m.X == lamp.X && m.Y == lamp.Y && m.Z == lamp.Z);

    private static void Run(SvGameServer server, double seconds)
    {
        for (double s = 0; s < seconds; s += 0.1)
        {
            server.Tick(0.1);
        }
    }
}
