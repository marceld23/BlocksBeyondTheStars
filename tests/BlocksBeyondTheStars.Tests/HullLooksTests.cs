// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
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
using Microsoft.Data.Sqlite;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4344: a ship hull keeps the dye and the form of what is built into it. An authored hull keeps a dyed block's dye and
/// glow in its <c>structure_edit</c> row; a self-built hull keeps form, facing, dye and glow in its cell blob — on the
/// construction site, through commissioning, a restart and the block-id remap — and a cell taken out gives back the shaped
/// or dyed item. Old rows and old blobs read as before. And a stove in the own ship is the cooking place at the helm.
/// </summary>
public sealed class HullLooksTests : IDisposable
{
    private const string Material = "wood_planks";
    private const int Dye = 0x3366CC;
    private const int GlowColour = 0x22FF88;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_hulllooks_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;

    public void Dispose()
    {
        try
        {
            SqliteConnection.ClearAllPools();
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

    // ---------------- Harness ----------------

    /// <summary>A server on a SQLite save: with the parked starter ship (the authored hull), or — for a self-built ship —
    /// without it, on the classic terrain the keel tests use (<paramref name="selfBuilt"/>). A self-built ship's save
    /// reopens with <paramref name="starterShip"/> on: that is what parks the active ship — the self-built one — on join.</summary>
    private SvGameServer NewServer(string name, RecordingTransport transport, out SqliteWorldRepository repo, bool starterShip,
        bool selfBuilt = false)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = 7,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = starterShip,
            PlaceSettlements = false,
        };
        if (selfBuilt || !starterShip)
        {
            config.World.TerrainGeneration = 0;
        }

        config.Rules.FreeSpaceFlight = true;
        config.Rules.SpaceNpcEnemies = AlienActivity.Off;
        var server = new SvGameServer(config, _content, transport, repo);
        server.Start();
        return server;
    }

    private static void Restart(SvGameServer server, SqliteWorldRepository repo)
    {
        server.Stop();
        repo.Dispose();
        SqliteConnection.ClearAllPools();
    }

    private BlockId Block(string key) => _content.GetBlock(key)!.NumericId;

    private static void EmptyPack(PlayerSession p)
    {
        for (int i = 0; i < p.State.Inventory.SlotCount; i++)
        {
            p.State.Inventory.SetSlot(i, null);
        }
    }

    /// <summary>The pilot just inside the parked starter ship's rear hatch, and the free cabin cell in front of them.</summary>
    private static (PlayerSession Pilot, Vector3i Cell) InTheCabin(SvGameServer server)
    {
        var pilot = server.AddLocalPlayer("Pilot");
        EmptyPack(pilot);
        pilot.State.InstantBuild = true;
        var hatch = server.BuildShipStructureForTest("Pilot").DoorCells.Single(c => c.Z == 0);
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = new Vector3f(origin.X + hatch.X + 0.5f, origin.Y + 1f, origin.Z + 1.5f);
        Assert.True(pilot.State.AboardShip);
        return (pilot, new Vector3i(hatch.X, hatch.Y, hatch.Z + 2));
    }

    /// <summary>One edit of a structure (build, or mine with <paramref name="mine"/>); the refusal, or null.</summary>
    private static string? Edit(SvGameServer server, RecordingTransport t, PlayerSession who, string structureId, Vector3i cell, string? item,
        bool mine = false, int yaw = -1)
    {
        int before = t.Sent.Count;
        server.HandleStructureEditForTest(who.State.PlayerId, new StructureEditIntent
        {
            StructureId = structureId,
            X = cell.X,
            Y = cell.Y,
            Z = cell.Z,
            ItemKey = item ?? string.Empty,
            Mine = mine,
            Yaw = yaw,
        });
        return t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<ActionRejected>().LastOrDefault()?.Reason;
    }

    private static string? Craft(SvGameServer server, RecordingTransport t, PlayerSession who, string recipe)
    {
        int before = t.Sent.Count;
        server.Craft(who.State.PlayerId, recipe);
        var result = t.Sent.Skip(before).Where(s => s.Conn == who.ConnectionId).Select(s => s.Msg).OfType<CraftResult>().Last();
        return result.Success ? null : result.Reason;
    }

    private static HullCellLook LookOf(SpaceStructure s, Vector3i cell) => HullCellLook.Of(s, cell);

    /// <summary>What the clients were last told about one cell of a placed hull (the whole-hull message a joining or
    /// watching client builds the hull from): block, form, dye and glow — or null when no message named the cell.</summary>
    private static (ushort Block, HullCellLook Look)? SeenByClients(IEnumerable<(int Conn, object Msg)> sent, string structureId, Vector3i cell)
    {
        var msg = sent.Select(s => s.Msg).OfType<LandedShipState>().LastOrDefault(m => m.StructureId == structureId && !m.Removed && m.X.Length > 0);
        if (msg is null)
        {
            return null;
        }

        for (int i = 0; i < msg.X.Length; i++)
        {
            if (msg.X[i] == cell.X && msg.Y[i] == cell.Y && msg.Z[i] == cell.Z)
            {
                int At(int[] a) => a.Length > i ? a[i] : 0;
                return (msg.Block[i], new HullCellLook(At(msg.Shape), At(msg.Tint), At(msg.Glow)));
            }
        }

        return null;
    }

    private static void Run(SvGameServer server, double seconds)
    {
        for (double s = 0; s < seconds; s += 0.1)
        {
            server.Tick(0.1);
        }
    }

    // ---------------- An authored hull keeps the dye ----------------

    /// <summary>A dyed cushion built into the starter ship keeps its dye: in the structure, in the edit everyone receives,
    /// in the hull a player who joins later is sent, after a restart — and mined, it comes back as the dyed cushion.</summary>
    [Fact]
    public void ADyedCushion_InTheAuthoredHull_KeepsItsDye_ThroughARestart_AndMinesBackDyed()
    {
        string cushion = ItemKey.Compose("cushion", Dye, 0);
        Assert.True(_content.GetBlock("cushion")!.Tintable);
        Vector3i cell;
        var t = new RecordingTransport();
        var server = NewServer("authored_dye", t, out var repo, starterShip: true);
        using (repo)
        {
            (var pilot, cell) = InTheCabin(server);
            Assert.Null(Edit(server, t, pilot, "ship:Pilot", cell, cushion));

            var hull = server.BuildShipStructureForTest("Pilot");
            Assert.Equal(Block("cushion"), hull.Get(cell));
            Assert.Equal(new HullCellLook(0, Dye, 0), LookOf(hull, cell));
            Assert.Equal(Dye, server.PlacedHullForTest("Pilot", construction: false)!.Mods[cell].Tint);
            Assert.Contains(t.Sent.Select(s => s.Msg).OfType<StructureBlockChanged>(),
                m => m.StructureId == "ship:Pilot" && m.X == cell.X && m.Y == cell.Y && m.Z == cell.Z && m.Tint == Dye);
            Restart(server, repo);
        }

        var t2 = new RecordingTransport();
        var again = NewServer("authored_dye", t2, out var repo2, starterShip: true);
        using (repo2)
        {
            var (pilot, cell2) = InTheCabin(again);
            Assert.Equal(cell, cell2);
            Assert.Equal(Dye, LookOf(again.BuildShipStructureForTest("Pilot"), cell).Tint);
            Assert.Equal(Dye, LookOf(again.PlacedHullForTest("Pilot", construction: false)!, cell).Tint);
            Assert.Equal(Dye, SeenByClients(t2.Sent, "ship:Pilot", cell)!.Value.Look.Tint);

            Assert.Null(Edit(again, t2, pilot, "ship:Pilot", cell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(cushion));
            Assert.Equal(0, pilot.State.Inventory.CountOf("cushion"));
            again.Stop();
        }
    }

    /// <summary>A dyed, glowing lamp in the starter ship's cabin, switched off by the ship's Crystal Net (it becomes the
    /// <c>light_white_off</c> twin), keeps dye and glow — and mined while it is dark it gives back the dyed, glowing LIT
    /// lamp, the item the twin stands for.</summary>
    [Fact]
    public void ADyedLamp_SwitchedOffInTheAuthoredHull_MinesBackAsTheDyedLitLamp()
    {
        string lamp = ItemKey.Compose("light_white", Dye, GlowColour);
        var t = new RecordingTransport();
        var server = NewServer("authored_lamp", t, out var repo, starterShip: true);
        using (repo)
        {
            var (pilot, cell) = InTheCabin(server);
            Assert.Null(Edit(server, t, pilot, "ship:Pilot", cell, lamp));
            var hull = server.BuildShipStructureForTest("Pilot");
            Assert.Equal(new HullCellLook(0, Dye, GlowColour), LookOf(hull, cell));

            var sw = new[] { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1) }
                .Select(d => new Vector3i(cell.X + d.X, cell.Y + d.Y, cell.Z + d.Z))
                .First(c => hull.Get(c).IsAir);
            Assert.Null(Edit(server, t, pilot, "ship:Pilot", sw, "crystal_switch"));
            Run(server, 1.0);
            Assert.Equal("light_white_off", server.ParkedShipBlockKeyForTest("Pilot", cell));
            Assert.Equal(new HullCellLook(0, Dye, GlowColour), LookOf(server.PlacedHullForTest("Pilot", construction: false)!, cell));

            Assert.Null(Edit(server, t, pilot, "ship:Pilot", cell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(lamp));
            Assert.Equal(0, pilot.State.Inventory.CountOf("light_white"));
            Assert.Equal(0, pilot.State.Inventory.CountOf("light_white_off"));
            server.Stop();
        }
    }

    // ---------------- A self-built hull keeps form, facing and dye ----------------

    /// <summary>The furniture of the self-built ship test: a chair turned to 2, a sofa end (form 254 — its packed
    /// descriptor is negative) turned to 1, a stove whose front faces the way quarter turn 3 asks, a dyed cushion and a
    /// dyed, glowing lamp on top of it. All inside the 5×4×5 hull of <see cref="CustomShipTests.BuildValidHull"/>, away
    /// from the pilot's cells at the helm.</summary>
    private static readonly Vector3i ChairCell = new(3, 1, 1);
    private static readonly Vector3i SofaCell = new(3, 1, 3);
    private static readonly Vector3i StoveCell = new(1, 1, 3);
    private static readonly Vector3i CushionCell = new(2, 1, 3);
    private static readonly Vector3i LampCell = new(2, 2, 3);

    private static string ChairItem => ItemKey.Compose(Material, 0, 0, (int)BlockShape.Chair);

    private static string SofaItem => ItemKey.Compose(Material, 0, 0, (int)BlockShape.SofaLeft);

    private static string CushionItem => ItemKey.Compose("cushion", Dye, 0);

    private static string LampItem => ItemKey.Compose("light_white", Dye, GlowColour);

    /// <summary>Lays the keel, builds the valid hull and the furniture on the construction site; returns the pilot and the
    /// keel's world cell.</summary>
    private static (PlayerSession Pilot, Vector3i Core) BuildFurnishedSite(SvGameServer server, RecordingTransport t)
    {
        server.AddLocalPlayer("Host");
        var pilot = server.AddLocalPlayer("Pilot");
        EmptyPack(pilot);
        var core = CustomShipTests.LayKeel(server, pilot);
        CustomShipTests.BuildValidHull(server);
        const string yard = "shipyard:Pilot";
        Assert.Null(Edit(server, t, pilot, yard, ChairCell, ChairItem, yaw: 2));
        Assert.Null(Edit(server, t, pilot, yard, SofaCell, SofaItem, yaw: 1));
        Assert.Null(Edit(server, t, pilot, yard, StoveCell, "stove", yaw: 3));
        Assert.Null(Edit(server, t, pilot, yard, CushionCell, CushionItem));
        Assert.Null(Edit(server, t, pilot, yard, LampCell, LampItem));
        return (pilot, core);
    }

    /// <summary>The looks the site gave the furniture, checked against what the build asked for.</summary>
    private Dictionary<Vector3i, (string Block, HullCellLook Look)> SiteLooks(SpaceStructure site)
    {
        var chair = LookOf(site, ChairCell);
        Assert.Equal((int)BlockShape.Chair, ShapeCode.ShapeOf(chair.Shape));
        Assert.Equal(2, ShapeCode.OrientationOf(chair.Shape));
        var sofa = LookOf(site, SofaCell);
        Assert.Equal((int)BlockShape.SofaLeft, ShapeCode.ShapeOf(sofa.Shape));
        Assert.True(sofa.Shape < 0, "a form of 128 or more packs into a negative descriptor");
        Assert.Equal(new HullCellLook(CubeFacing.Pack(CubeFacing.FrontForPlacement("toward", 3, 0f)), 0, 0), LookOf(site, StoveCell));
        Assert.Equal(new HullCellLook(0, Dye, 0), LookOf(site, CushionCell));
        Assert.Equal(new HullCellLook(0, Dye, GlowColour), LookOf(site, LampCell));
        return new()
        {
            [ChairCell] = (Material, chair),
            [SofaCell] = (Material, sofa),
            [StoveCell] = ("stove", LookOf(site, StoveCell)),
            [CushionCell] = ("cushion", LookOf(site, CushionCell)),
            [LampCell] = ("light_white", LookOf(site, LampCell)),
        };
    }

    private void AssertLooks(SpaceStructure s, Dictionary<Vector3i, (string Block, HullCellLook Look)> want, string where)
    {
        foreach (var (cell, (block, look)) in want)
        {
            Assert.True(_content.BlockById(s.Get(cell))?.Key == block, $"{where}: {cell} holds {_content.BlockById(s.Get(cell))?.Key}, not {block}");
            Assert.True(LookOf(s, cell) == look, $"{where}: {cell} wears {LookOf(s, cell)}, not {look}");
        }
    }

    private void AssertSeenByClients(IEnumerable<(int Conn, object Msg)> sent, string structureId,
        Dictionary<Vector3i, (string Block, HullCellLook Look)> want, string where)
    {
        foreach (var (cell, (block, look)) in want)
        {
            var seen = SeenByClients(sent, structureId, cell);
            Assert.True(seen is not null, $"{where}: no hull message names {cell}");
            Assert.Equal(Block(block).Value, seen!.Value.Block);
            Assert.True(seen.Value.Look == look, $"{where}: clients see {cell} as {seen.Value.Look}, not {look}");
        }
    }

    /// <summary>A self-built ship with a chair, a sofa end, a stove with a front, a dyed cushion and a dyed lamp keeps
    /// every form, facing and dye on the construction site, in its blob, through commissioning, in the hull message the
    /// clients get, through a restart — and taken out, each cell gives back the shaped or dyed item.</summary>
    [Fact]
    public void ASelfBuiltShip_KeepsFormFacingAndDye_FromTheSite_ThroughCommissioningAndARestart()
    {
        Dictionary<Vector3i, (string Block, HullCellLook Look)> want;
        var t = new RecordingTransport();
        var server = NewServer("selfbuilt_looks", t, out var repo, starterShip: false);
        using (repo)
        {
            var (pilot, core) = BuildFurnishedSite(server, t);
            want = SiteLooks(server.PlacedHullForTest("Pilot", construction: true)!);
            var blobLooks = new Dictionary<Vector3i, HullCellLook>();
            SvGameServer.ParseCustomCells(pilot.Ships.Values.Single(s => s.IsCustom).BuiltCells, blobLooks);
            Assert.All(want, w => Assert.Equal(w.Value.Look, blobLooks[w.Key]));

            pilot.State.Position = new Vector3f(core.X + 2.5f, core.Y + 1f, core.Z + 2.5f); // at the helm
            int before = t.Sent.Count;
            server.CommissionShipForTest("Pilot");
            Assert.True(pilot.Ships.Values.Single(s => s.IsCustom).Commissioned);
            AssertLooks(server.PlacedHullForTest("Pilot", construction: false)!, want, "parked after commissioning");
            AssertLooks(server.BuildShipStructureForTest("Pilot"), want, "flight hull after commissioning");
            AssertSeenByClients(t.Sent.Skip(before), "ship:Pilot", want, "commissioning broadcast");
            Restart(server, repo);
        }

        var t2 = new RecordingTransport();
        var again = NewServer("selfbuilt_looks", t2, out var repo2, starterShip: true, selfBuilt: true);
        using (repo2)
        {
            again.AddLocalPlayer("Host");
            var pilot = again.AddLocalPlayer("Pilot");
            Assert.NotNull(again.PlacedHullForTest("Pilot", construction: false));
            AssertLooks(again.PlacedHullForTest("Pilot", construction: false)!, want, "parked after the restart");
            AssertLooks(again.BuildShipStructureForTest("Pilot"), want, "flight hull after the restart");
            AssertSeenByClients(t2.Sent, "ship:Pilot", want, "join after the restart");
            MineTheFurnitureBack(again, t2, pilot);
            again.Stop();
        }
    }

    private void MineTheFurnitureBack(SvGameServer server, RecordingTransport t, PlayerSession pilot)
    {
        EmptyPack(pilot);
        pilot.State.InstantBuild = true;
        var (origin, _) = server.LandedShipBoundsForTest("Pilot");
        pilot.State.Position = new Vector3f(origin.X + 2.5f, origin.Y + 1f, origin.Z + 2.5f);
        foreach (var (cell, item) in new[] { (LampCell, LampItem), (ChairCell, ChairItem), (SofaCell, SofaItem), (StoveCell, "stove"), (CushionCell, CushionItem) })
        {
            Assert.Null(Edit(server, t, pilot, "ship:Pilot", cell, null, mine: true));
            Assert.True(pilot.State.Inventory.CountOf(item) == 1, $"mining {cell} should give back {item}");
        }

        Assert.Equal(0, pilot.State.Inventory.CountOf(Material));
        Assert.Equal(0, pilot.State.Inventory.CountOf("cushion"));
        Assert.Equal(0, pilot.State.Inventory.CountOf("light_white"));
        var cells = SvGameServer.ParseCustomCells(pilot.Ships.Values.Single(s => s.IsCustom).BuiltCells);
        Assert.DoesNotContain(ChairCell, cells.Where(c => !c.Value.IsAir).Select(c => c.Key));
    }

    /// <summary>Taken out on the construction site itself, a shaped cell gives back the shaped item and a dyed one the dyed
    /// item; the looks of the cells that stay are untouched.</summary>
    [Fact]
    public void OnTheConstructionSite_MiningGivesBackTheShapedAndTheDyedItem()
    {
        var t = new RecordingTransport();
        var server = NewServer("selfbuilt_site_mine", t, out var repo, starterShip: false);
        using (repo)
        {
            var (pilot, _) = BuildFurnishedSite(server, t);
            var want = SiteLooks(server.PlacedHullForTest("Pilot", construction: true)!);
            EmptyPack(pilot);

            Assert.Null(Edit(server, t, pilot, "shipyard:Pilot", SofaCell, null, mine: true));
            Assert.Null(Edit(server, t, pilot, "shipyard:Pilot", LampCell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(SofaItem));
            Assert.Equal(1, pilot.State.Inventory.CountOf(LampItem));

            want.Remove(SofaCell);
            want.Remove(LampCell);
            AssertLooks(server.PlacedHullForTest("Pilot", construction: true)!, want, "site after mining two cells");

            // Growing the hull towards -X re-anchors the blob one cell over: every look moves with its cell.
            Assert.Null(Edit(server, t, pilot, "shipyard:Pilot", new Vector3i(-1, 0, 0), "iron_wall"));
            var moved = want.ToDictionary(w => new Vector3i(w.Key.X + 1, w.Key.Y, w.Key.Z), w => w.Value);
            AssertLooks(server.PlacedHullForTest("Pilot", construction: true)!, moved, "site after growing towards -X");
            var blobLooks = new Dictionary<Vector3i, HullCellLook>();
            SvGameServer.ParseCustomCells(pilot.Ships.Values.Single(s => s.IsCustom).BuiltCells, blobLooks);
            Assert.Equal(moved.Count, blobLooks.Count);
            Assert.All(moved, w => Assert.Equal(w.Value.Look, blobLooks[w.Key]));
            server.Stop();
        }
    }

    // ---------------- The stove at the helm ----------------

    /// <summary>At the helm of the starter ship in flight (not walking its interior) the meat is refused with the line that
    /// names the stove — until a stove is built into the hull: then it cooks there, and the station list names the
    /// campfire station.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AtTheHelmInFlight_AStoveInTheAuthoredHull_Cooks(bool withStove)
    {
        var t = new RecordingTransport();
        var server = NewServer("helm_stove_" + withStove, t, out var repo, starterShip: true);
        using (repo)
        {
            var (pilot, cell) = InTheCabin(server);
            if (withStove)
            {
                Assert.Null(Edit(server, t, pilot, "ship:Pilot", cell, "stove"));
            }

            Assert.Equal(0, pilot.State.Inventory.Add("creature_meat", 1, 1024));
            server.EnterSpace("Pilot");
            Assert.True(server.InSpace("Pilot"));
            Assert.False(server.InShipInterior("Pilot"));
            Assert.False(pilot.State.InEva);

            if (withStove)
            {
                Assert.Contains("campfire", server.StationsInReachForTest("Pilot").Available);
                Assert.Null(Craft(server, t, pilot, "cooked_meat"));
                Assert.Equal(1, pilot.State.Inventory.CountOf("cooked_meat"));
            }
            else
            {
                Assert.DoesNotContain("campfire", server.StationsInReachForTest("Pilot").Available);
                Assert.Equal("@srv.craft.need_block_aboard:Stove", Craft(server, t, pilot, "cooked_meat"));
            }

            server.Stop();
        }
    }

    /// <summary>A stove built into a self-built ship cooks at its helm in flight too.</summary>
    [Fact]
    public void AtTheHelmInFlight_AStoveInASelfBuiltHull_Cooks()
    {
        var t = new RecordingTransport();
        var server = NewServer("helm_stove_selfbuilt", t, out var repo, starterShip: false);
        using (repo)
        {
            server.AddLocalPlayer("Host");
            var pilot = server.AddLocalPlayer("Pilot");
            EmptyPack(pilot);
            var core = CustomShipTests.LayKeel(server, pilot);
            CustomShipTests.BuildValidHull(server);
            Assert.Null(Edit(server, t, pilot, "shipyard:Pilot", StoveCell, "stove", yaw: 3));
            pilot.State.Position = new Vector3f(core.X + 2.5f, core.Y + 1f, core.Z + 2.5f);
            server.CommissionShipForTest("Pilot");
            Assert.True(pilot.Ships.Values.Single(s => s.IsCustom).Commissioned);

            Assert.Equal(0, pilot.State.Inventory.Add("creature_meat", 1, 1024));
            server.EnterSpace("Pilot");
            Assert.True(server.InSpace("Pilot"));
            Assert.False(server.InShipInterior("Pilot"));
            Assert.Contains("campfire", server.StationsInReachForTest("Pilot").Available);
            Assert.Null(Craft(server, t, pilot, "cooked_meat"));
            Assert.Equal(1, pilot.State.Inventory.CountOf("cooked_meat"));
            server.Stop();
        }
    }

    // ---------------- Out and back in: no material is made ----------------

    /// <summary>A shaped cell taken out of the own self-built hull on a spacewalk gives the shaped item — and asking for
    /// the cell back takes exactly that item again, never a plain block, so out and back in makes no material.</summary>
    [Fact]
    public void ACellTakenOutOnASpacewalk_TakesItsOwnItemBack()
    {
        var t = new RecordingTransport();
        var server = NewServer("selfbuilt_roundtrip", t, out var repo, starterShip: false);
        using (repo)
        {
            var (pilot, core) = BuildFurnishedSite(server, t);
            pilot.State.Position = new Vector3f(core.X + 2.5f, core.Y + 1f, core.Z + 2.5f);
            server.CommissionShipForTest("Pilot");
            var chairLook = LookOf(server.PlacedHullForTest("Pilot", construction: false)!, ChairCell);
            pilot.State.InstantBuild = false; // repairs cost their block
            EmptyPack(pilot);
            server.EnterSpace("Pilot");
            pilot.State.InEva = true;

            Assert.Null(Edit(server, t, pilot, "ship:Pilot", ChairCell, null, mine: true));
            Assert.Equal(1, pilot.State.Inventory.CountOf(ChairItem));
            Assert.Equal(BlockId.AirValue, server.StructureBlockForTest("Pilot", ChairCell.X, ChairCell.Y, ChairCell.Z));

            // A plain plank does not buy the chair back.
            var ask = new RepairShipIntent { Mode = "cell", X = ChairCell.X, Y = ChairCell.Y, Z = ChairCell.Z };
            Assert.True(pilot.State.Inventory.Remove(ChairItem, 1));
            Assert.Equal(0, pilot.State.Inventory.Add(Material, 1, 64));
            server.RepairShipForTest("Pilot", ask);
            Assert.Equal(BlockId.AirValue, server.StructureBlockForTest("Pilot", ChairCell.X, ChairCell.Y, ChairCell.Z));
            Assert.Equal(1, pilot.State.Inventory.CountOf(Material));

            // The chair itself does, and comes back as the chair it was.
            Assert.Equal(0, pilot.State.Inventory.Add(ChairItem, 1, 64));
            int before = t.Sent.Count;
            server.RepairShipForTest("Pilot", ask);
            Assert.Equal(Block(Material).Value, server.StructureBlockForTest("Pilot", ChairCell.X, ChairCell.Y, ChairCell.Z));
            Assert.Equal((0, 1), (pilot.State.Inventory.CountOf(ChairItem), pilot.State.Inventory.CountOf(Material)));
            var back = t.Sent.Skip(before).Select(s => s.Msg).OfType<StructureBlockChanged>()
                .Last(m => m.StructureId == "ship:Pilot" && m.X == ChairCell.X && m.Y == ChairCell.Y && m.Z == ChairCell.Z);
            Assert.Equal(chairLook, new HullCellLook(back.Shape, back.Tint, back.Glow));
            server.Stop();
        }
    }

    /// <summary>A cell of the parked self-built hull that is already out of the live hull — as a spacewalk leaves it, the
    /// design still listing it — is nothing to mine on foot: it gave its item when it was taken out.</summary>
    [Fact]
    public void ACellAlreadyOutOfTheParkedHull_IsNotMinedASecondTime()
    {
        var t = new RecordingTransport();
        var server = NewServer("selfbuilt_minedtwice", t, out var repo, starterShip: false);
        using (repo)
        {
            var (pilot, core) = BuildFurnishedSite(server, t);
            pilot.State.Position = new Vector3f(core.X + 2.5f, core.Y + 1f, core.Z + 2.5f);
            server.CommissionShipForTest("Pilot");
            EmptyPack(pilot);
            var hull = server.PlacedHullForTest("Pilot", construction: false)!;
            hull.Set(ChairCell, BlockId.Air);
            hull.OwnerRemoved.Add(ChairCell);
            string blob = pilot.Ships.Values.Single(s => s.IsCustom).BuiltCells;

            Assert.Equal("@srv.structure.nothing", Edit(server, t, pilot, "ship:Pilot", ChairCell, null, mine: true));

            Assert.Equal(0, pilot.State.Inventory.CountOf(ChairItem));
            Assert.Equal(0, pilot.State.Inventory.CountOf(Material));
            Assert.Equal(blob, pilot.Ships.Values.Single(s => s.IsCustom).BuiltCells);
            server.Stop();
        }
    }

    /// <summary>Only a full cube seals a self-built hull, the rule of a base room: with a wall cell cut into a chair the
    /// cabin holds no air and the ship is not commissioned; with the plain block there it is.</summary>
    [Fact]
    public void AShapedWallCell_DoesNotSealASelfBuiltHull()
    {
        var t = new RecordingTransport();
        var server = NewServer("selfbuilt_seal", t, out var repo, starterShip: false);
        using (repo)
        {
            server.AddLocalPlayer("Host");
            var pilot = server.AddLocalPlayer("Pilot");
            EmptyPack(pilot);
            var core = CustomShipTests.LayKeel(server, pilot);
            CustomShipTests.BuildValidHull(server);
            var wall = new Vector3i(4, 1, 2);
            const string yard = "shipyard:Pilot";
            Assert.Null(Edit(server, t, pilot, yard, wall, null, mine: true));
            Assert.Null(Edit(server, t, pilot, yard, wall, ChairItem));
            pilot.State.Position = new Vector3f(core.X + 2.5f, core.Y + 1f, core.Z + 2.5f);
            server.CommissionShipForTest("Pilot");
            Assert.False(pilot.Ships.Values.Single(s => s.IsCustom).Commissioned);

            Assert.Null(Edit(server, t, pilot, yard, wall, null, mine: true));
            Assert.Null(Edit(server, t, pilot, yard, wall, Material));
            server.CommissionShipForTest("Pilot");
            Assert.True(pilot.Ships.Values.Single(s => s.IsCustom).Commissioned);
            server.Stop();
        }
    }

    // ---------------- Blobs: the old form reads as before ----------------

    private static readonly int SofaDescriptor = ShapeCode.Pack((int)BlockShape.SofaLeft, 1);
    private static readonly int StoveFacing = CubeFacing.Pack(CubeFacing.FrontForPlacement("toward", 3, 0f));

    /// <summary>A blob written before #4344 parses to the same cells as before and is written back byte for byte; a blob
    /// with looks parses to the same cells as its plain twin, with the looks beside them; a look field that does not read
    /// or an extra field never drops a cell.</summary>
    [Fact]
    public void Blobs_OldFormReadsAsBefore_AndLooksNeverDropACell()
    {
        const string old = "0:0:0:5;1:0:0:6;-2:3:0:7;2:0:0:5";
        var plain = SvGameServer.ParseCustomCells(old);
        Assert.Equal(4, plain.Count);
        var none = new Dictionary<Vector3i, HullCellLook>();
        Assert.Equal(plain, SvGameServer.ParseCustomCells(old, none));
        Assert.Empty(none);
        Assert.Equal(old, SvGameServer.SerializeCustomCells(plain, none));

        string withLooks = $"0:0:0:5;1:0:0:{SofaDescriptor}:6;-2:3:0:{StoveFacing}:7;2:0:0:0:{Dye}:{GlowColour}:5";
        var looks = new Dictionary<Vector3i, HullCellLook>();
        Assert.Equal(plain, SvGameServer.ParseCustomCells(withLooks, looks));
        Assert.Equal(new HullCellLook(SofaDescriptor, 0, 0), looks[new Vector3i(1, 0, 0)]);
        Assert.Equal(new HullCellLook(StoveFacing, 0, 0), looks[new Vector3i(-2, 3, 0)]);
        Assert.Equal(new HullCellLook(0, Dye, GlowColour), looks[new Vector3i(2, 0, 0)]);
        Assert.False(looks.ContainsKey(Vector3i.Zero));
        Assert.Equal(withLooks, SvGameServer.SerializeCustomCells(plain, looks));

        var odd = new Dictionary<Vector3i, HullCellLook>();
        var oddCells = SvGameServer.ParseCustomCells("0:0:0:x:5;1:0:0:1:2:3:4:5:6", odd);
        Assert.Equal(new BlockId(5), oddCells[Vector3i.Zero]);
        Assert.Equal(new BlockId(6), oddCells[new Vector3i(1, 0, 0)]);
        Assert.False(odd.ContainsKey(Vector3i.Zero));
        Assert.Equal(new HullCellLook(1, 2, 3), odd[new Vector3i(1, 0, 0)]);
    }

    /// <summary>The hull's numbers do not see the looks: a self-built ship's stats and launch check are the same for the
    /// blob with looks as for its plain twin.</summary>
    [Fact]
    public void CustomShipStats_AreTheSame_WithAndWithoutLooks()
    {
        ushort wall = Block("iron_wall").Value;
        ushort engine = Block("ship_engine").Value;
        ushort cushion = Block("cushion").Value;
        string plain = $"0:0:0:{wall};1:0:0:{wall};2:0:0:{wall};0:1:0:{engine};1:1:0:{cushion};2:1:0:{wall}";
        string dressed = $"0:0:0:{wall};1:0:0:0:{Dye}:{wall};2:0:0:{SofaDescriptor}:{wall};0:1:0:{StoveFacing}:{engine};1:1:0:0:{Dye}:{GlowColour}:{cushion};2:1:0:{wall}";
        var t = new RecordingTransport();
        var server = NewServer("stats_looks", t, out var repo, starterShip: false);
        using (repo)
        {
            var pilot = server.AddLocalPlayer("Pilot");
            pilot.Ships["custom_plain"] = new ShipState { ShipType = ShipState.CustomShipType, BuiltCells = plain, Commissioned = true };
            pilot.Ships["custom_dressed"] = new ShipState { ShipType = ShipState.CustomShipType, BuiltCells = dressed, Commissioned = true };
            Assert.Equal(server.CustomShipStatsForTest("Pilot", "custom_plain"), server.CustomShipStatsForTest("Pilot", "custom_dressed"));
            Assert.Equal(server.CustomShipLaunchProblemForTest(pilot.Ships["custom_plain"]),
                server.CustomShipLaunchProblemForTest(pilot.Ships["custom_dressed"]));
            server.Stop();
        }
    }

    // ---------------- Saves: old rows, the remap ----------------

    private static readonly Dictionary<ushort, string> PaletteA = new() { [5] = "steel_wall", [6] = "torch", [7] = "gone_block" };

    // A block sorts in at 5: steel_wall and torch move up by one, gone_block is no longer in the game.
    private static readonly Dictionary<ushort, string> PaletteB = new() { [5] = "new_block", [6] = "steel_wall", [7] = "torch" };

    private static string DressedHull => $"0:0:0:5;1:0:0:{SofaDescriptor}:6;2:0:0:0:{Dye}:5;3:0:0:0:{Dye}:{GlowColour}:6;-2:3:0:{StoveFacing}:7";

    private static string DressedHullRemapped => $"0:0:0:6;1:0:0:{SofaDescriptor}:7;2:0:0:0:{Dye}:6;3:0:0:0:{Dye}:{GlowColour}:7;-2:3:0:{StoveFacing}:0";

    private static readonly Vector3i A = new(1, 2, 3);

    private static void WriteBeforeTheRemap(IWorldRepository repo)
    {
        repo.SaveShip("ship_Pilot#built", new ShipState { ShipType = ShipState.CustomShipType, BuiltCells = DressedHull });
        repo.SetStructureBlock("ship:Pilot", A, 5, shape: 0, tint: Dye, glow: GlowColour);
        repo.EnsureBlockPalette(PaletteA);
    }

    private static void AssertRemapped(IWorldRepository repo)
    {
        Assert.Equal(DressedHullRemapped, repo.LoadShip("ship_Pilot#built")!.BuiltCells);
        var edit = Assert.Single(repo.LoadStructureEdits("ship:Pilot"));
        Assert.Equal(((ushort)6, 0, Dye, GlowColour), (edit.Block, edit.Shape, edit.Tint, edit.Glow));
    }

    /// <summary>The block-id remap of a save opened by a build with another block set rewrites the block of every cell
    /// and carries form, facing, dye and glow along — in a self-built hull's blob and in an authored hull's edit rows.</summary>
    [Fact]
    public void ThePaletteRemap_CarriesTheLooks_Sqlite()
    {
        var paths = new SaveGamePaths(_root, "remap_sqlite");
        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            WriteBeforeTheRemap(repo);
        }

        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            Assert.True(repo.BlockPaletteNeedsRemap(PaletteB));
            repo.EnsureBlockPalette(PaletteB);
        }

        using var reopened = new SqliteWorldRepository(paths);
        reopened.Initialize();
        AssertRemapped(reopened);
    }

    [Fact]
    public void ThePaletteRemap_CarriesTheLooks_InTheBrowserSave()
    {
        var paths = new SaveGamePaths(_root, "remap_mem");
        var first = new MemoryWorldRepository(paths);
        first.Initialize();
        WriteBeforeTheRemap(first);

        var second = new MemoryWorldRepository(paths);
        second.Initialize();
        second.ImportSnapshotBlob(first.ExportSnapshotBlob());
        Assert.True(second.BlockPaletteNeedsRemap(PaletteB));
        second.EnsureBlockPalette(PaletteB);

        var third = new MemoryWorldRepository(paths);
        third.Initialize();
        third.ImportSnapshotBlob(second.ExportSnapshotBlob());
        AssertRemapped(third);
    }

    /// <summary>A SQLite save from before the form and dye columns (an edit row of block and cell only) opens: the new
    /// columns are added with their defaults, the old row reads as the undyed cube it stored, and a dyed edit written
    /// afterwards keeps its dye.</summary>
    [Fact]
    public void AnOldSqliteSave_WithoutTheLookColumns_ReadsItsRowsAsBefore()
    {
        var paths = new SaveGamePaths(_root, "old_columns");
        Directory.CreateDirectory(paths.WorldDirectory);
        using (var raw = new SqliteConnection($"Data Source={paths.DatabaseFile};Pooling=False"))
        {
            raw.Open();
            using var cmd = raw.CreateCommand();
            cmd.CommandText =
                "CREATE TABLE structure_edit (structure TEXT NOT NULL, x INTEGER NOT NULL, y INTEGER NOT NULL, z INTEGER NOT NULL, " +
                "block INTEGER NOT NULL, PRIMARY KEY (structure, x, y, z)); " +
                "INSERT INTO structure_edit (structure, x, y, z, block) VALUES ('ship:Pilot', 1, 2, 3, 42);";
            cmd.ExecuteNonQuery();
        }

        SqliteConnection.ClearAllPools();
        using (var repo = new SqliteWorldRepository(paths))
        {
            repo.Initialize();
            var edit = Assert.Single(repo.LoadStructureEdits("ship:Pilot"));
            Assert.Equal((A, (ushort)42, 0, 0, 0), (edit.WorldPosition, edit.Block, edit.Shape, edit.Tint, edit.Glow));
            repo.SetStructureBlock("ship:Pilot", new Vector3i(4, 5, 6), 43, shape: 7, tint: Dye, glow: GlowColour);
        }

        using var reopened = new SqliteWorldRepository(paths);
        reopened.Initialize();
        var edits = reopened.LoadStructureEdits("ship:Pilot").OrderBy(e => e.Block).ToList();
        Assert.Equal(2, edits.Count);
        Assert.Equal(((ushort)42, 0, 0, 0), (edits[0].Block, edits[0].Shape, edits[0].Tint, edits[0].Glow));
        Assert.Equal(((ushort)43, 7, Dye, GlowColour), (edits[1].Block, edits[1].Shape, edits[1].Tint, edits[1].Glow));
    }

    /// <summary>A browser save whose edit rows predate the dye (no Tint, no Glow in the snapshot) reads them as undyed.</summary>
    [Fact]
    public void AnOldBrowserSave_WithoutTheDyeFields_ReadsItsRowsAsBefore()
    {
        const string snapshot = "{\"StructureEdits\":[{\"StructureId\":\"ship:Pilot\",\"X\":1,\"Y\":2,\"Z\":3,\"Block\":42,\"Shape\":5}]}";
        byte[] blob;
        using (var buffer = new MemoryStream())
        {
            using (var gzip = new System.IO.Compression.GZipStream(buffer, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
            {
                byte[] json = System.Text.Encoding.UTF8.GetBytes(snapshot);
                gzip.Write(json, 0, json.Length);
            }

            blob = buffer.ToArray();
        }

        var repo = new MemoryWorldRepository(new SaveGamePaths(_root, "old_snapshot"));
        repo.Initialize();
        repo.ImportSnapshotBlob(blob);
        var edit = Assert.Single(repo.LoadStructureEdits("ship:Pilot"));
        Assert.Equal((A, (ushort)42, 5, 0, 0), (edit.WorldPosition, edit.Block, edit.Shape, edit.Tint, edit.Glow));
    }
}
