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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4438: a Guardian wreck drifting in space is repaired cell by cell on a spacewalk and claimed into the fleet;
/// every other space wreck stays the salvage it always was.</summary>
public sealed class SpaceWreckClaimTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private const string Drone = "guardian_drone";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_swclaim_" + Guid.NewGuid().ToString("N"));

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
        catch (IOException)
        {
            // Best effort: a lingering SQLite handle on Windows can hold the directory for a moment.
        }
    }

    private SvGameServer NewServer(string name, RecordingTransport transport, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig { WorldName = name, Seed = 11, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        config.Rules.FreeSpaceFlight = true;
        config.Rules.AsteroidDestruction = AsteroidDestructionMode.MiningOnly;
        config.World.Wrecks = Frequency.Frequent;
        var server = new SvGameServer(config, Content, transport, repo);
        server.Start();
        return server;
    }

    /// <summary>Puts the player at a landable body of the first system with a wreck (home first) and returns the wreck.</summary>
    private static CelestialBody ParkNextToAWreck(SvGameServer server, PlayerSession pilot)
    {
        foreach (var sys in server.Galaxy.Systems.OrderBy(s => s.Bodies.Any(b => b.Id == server.ActiveLocationId) ? 0 : 1))
        {
            var wreck = sys.Bodies.FirstOrDefault(b => b.Kind == CelestialKind.Wreck);
            var anchor = sys.Bodies.FirstOrDefault(b =>
                b.Kind is CelestialKind.Planet or CelestialKind.Moon or CelestialKind.AsteroidField && !string.IsNullOrEmpty(b.PlanetType));
            if (wreck is null || anchor is null)
            {
                continue;
            }

            if (pilot.CurrentLocationId != anchor.Id)
            {
                if (!server.Ship.Modules.Contains("jump_generator"))
                {
                    server.Ship.Modules.Add("jump_generator");
                }

                server.Travel(pilot.State.PlayerId, anchor.Id);
            }

            return wreck;
        }

        throw new Xunit.Sdk.XunitException("the Frequent wreck setting should litter at least one system with a wreck");
    }

    /// <summary>Pins the wreck's design (the save's own pin, as the first flight would) and enters space next to it.</summary>
    private static string EnterSpaceAtPinnedWreck(SvGameServer server, SqliteWorldRepository repo, PlayerSession pilot, string design)
    {
        var wreck = ParkNextToAWreck(server, pilot);
        server.Metadata.SpaceWreckDesigns[wreck.Id] = design;
        server.Metadata.SpaceWreckLayouts.Remove(wreck.Id);
        repo.SaveMetadata(server.Metadata);
        server.EnterSpace(pilot.State.PlayerId);
        Assert.Contains(server.SpaceEntitiesFor(pilot.State.PlayerId), e => e.Id == wreck.Id);
        return wreck.Id;
    }

    /// <summary>Re-enters space after a restart: the player is back at the wreck's system, the wreck is (or is not) there.</summary>
    private static void EnterSpaceAgain(SvGameServer server, PlayerSession pilot)
    {
        ParkNextToAWreck(server, pilot);
        server.EnterSpace(pilot.State.PlayerId);
    }

    private static CombatEntity Wreck(SvGameServer server, string pid, string id) => server.SpaceEntitiesFor(pid).First(e => e.Id == id);

    /// <summary>Takes the player out on a spacewalk right beside the wreck.</summary>
    private static void SpacewalkAt(SvGameServer server, PlayerSession p, string id)
    {
        var e = Wreck(server, p.State.PlayerId, id);
        p.State.InEva = true;
        server.ShipMove(p.State.PlayerId, e.Position.X, e.Position.Y, e.Position.Z - 6f);
    }

    private static string ItemFor(string blockKey)
        => Content.Items.Values.Where(i => i.PlacesBlock == blockKey).OrderBy(i => i.Key == blockKey ? 0 : 1).ThenBy(i => i.Key, StringComparer.Ordinal).First().Key;

    private static void Place(SvGameServer server, PlayerSession p, string id, Vector3i cell, string item)
        => server.HandleStructureEditForTest(p.State.PlayerId, new StructureEditIntent { StructureId = id, X = cell.X, Y = cell.Y, Z = cell.Z, ItemKey = item });

    private static void Mine(SvGameServer server, PlayerSession p, string id, Vector3i cell)
        => server.HandleStructureEditForTest(p.State.PlayerId, new StructureEditIntent { StructureId = id, X = cell.X, Y = cell.Y, Z = cell.Z, Mine = true });

    private static string? LastRejection(RecordingTransport t, PlayerSession who) => t.To<ActionRejected>(who).LastOrDefault()?.Reason;

    /// <summary>The wreck's hull as the server generates it — the intact look of a cell, independent of the server's mask.</summary>
    private static WreckStructure DroneHull(SvGameServer server, string id)
    {
        var design = Content.GetShip(Drone)!;
        long seed = server.Metadata.Seed ^ WorldGenerator.StableHash("spacewreck:" + id);
        return WreckGenerator.GenerateFromLayout(design, Content.GetShipLayout(design.Layout)!, seed, Content, groundRow: -1);
    }

    private static (int Tint, int Glow, int Shape) IntactLook(WreckStructure hull, Vector3i cell)
    {
        int x = cell.X + hull.Width / 2, y = cell.Y + hull.Height / 2, z = cell.Z + hull.Length / 2;
        var (tint, glow) = hull.IntactModifierAt(x, y, z);
        return (tint, glow, hull.IntactShapeAt(x, y, z));
    }

    /// <summary>An empty cell of the intact hull (a breach) and the block it needs — a dyed or shaped one when there is one.
    /// A wreck without a breach gets one from the mining laser first.</summary>
    private static (Vector3i Cell, string Block) ABreach(SvGameServer server, PlayerSession p, string id)
    {
        var hull = DroneHull(server, id);
        IEnumerable<(Vector3i Cell, string BlockKey)> Breaches()
            => server.SpaceWreckRepairCellsForTest(id).Where(c => server.StructureCellForTest(id, c.Cell.X, c.Cell.Y, c.Cell.Z) == 0);
        if (!Breaches().Any())
        {
            server.Ship.Modules.Add("asteroid_breaker");
            server.FireWeapon(p.State.PlayerId, "asteroid_breaker", id);
        }

        return Breaches().OrderBy(c => IntactLook(hull, c.Cell) == (0, 0, 0) ? 1 : 0).First();
    }

    /// <summary>Repairs the whole wreck on a spacewalk: burnt or wrong blocks drilled out, every gap filled with its block.</summary>
    private static void RepairAll(SvGameServer server, PlayerSession p, string id)
    {
        p.State.Inventory.SetSlot(0, new ItemStack("diamond_drill", 1));
        p.State.SelectedHotbarSlot = 0;
        foreach (var (cell, block) in server.SpaceWreckRepairCellsForTest(id).ToList())
        {
            for (int i = 0; i < 16 && server.StructureCellForTest(id, cell.X, cell.Y, cell.Z) != 0; i++)
            {
                Mine(server, p, id, cell);
            }

            string item = ItemFor(block);
            p.State.Inventory.Add(item, 1, 1024);
            Place(server, p, id, cell, item);
        }

        Assert.Empty(server.SpaceWreckRepairCellsForTest(id));
    }

    [Fact]
    public void TheRightBlock_GoesIntoABreach_WithTheIntactLook_AndStaysThroughReentryAndARestart()
    {
        const string name = "swclaim_repair";
        var t = new RecordingTransport();
        var server = NewServer(name, t, out var repo);
        string id;
        Vector3i cell;
        (ushort Block, int Tint, int Glow, int Shape) repaired;
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            Assert.True(server.SpaceWreckClaimableForTest(id), "a wreck of a wreck-only ship is claimable");
            server.ShipMove("Mechanic", Wreck(server, "Mechanic", id).Position.X + 6f, Wreck(server, "Mechanic", id).Position.Y, Wreck(server, "Mechanic", id).Position.Z);
            (cell, string block) = ABreach(server, p, id);
            SpacewalkAt(server, p, id);

            string item = ItemFor(block);
            p.State.Inventory.Add(item, 2, 1024);
            int before = p.State.Inventory.CountOf(item);
            Place(server, p, id, cell, item);

            repaired = server.StructureCellLookForTest(id, cell);
            var expected = IntactLook(DroneHull(server, id), cell);
            Assert.Equal(Content.GetBlock(block)!.NumericId.Value, repaired.Block);
            Assert.Equal(expected, (repaired.Tint, repaired.Glow, repaired.Shape));
            Assert.Equal(before - 1, p.State.Inventory.CountOf(item)); // paid like any spacewalk build

            // The whole instance hears the cell, with its look.
            var change = t.To<StructureBlockChanged>(p).Last(m => m.StructureId == id && m.X == cell.X && m.Y == cell.Y && m.Z == cell.Z);
            Assert.Equal((repaired.Block, expected.Tint, expected.Glow, expected.Shape), (change.Block, change.Tint, change.Glow, change.Shape));

            // …and the card tells what is still missing and what the claim costs.
            var card = t.To<WreckRepairStatus>(p).Last();
            Assert.Equal(id, card.WreckId);
            Assert.Equal("titanium_ore:12,guardian_plate:6", card.Price);
            Assert.Equal(server.SpaceWreckRepairCellsForTest(id).Count, card.Remaining);

            p.State.InEva = false;
            server.LeaveSpace("Mechanic");
            server.EnterSpace("Mechanic");
            Assert.Equal(repaired, server.StructureCellLookForTest(id, cell));
            server.LeaveSpace("Mechanic");
            repo.Flush();
            server.Stop();
        }

        server = NewServer(name, new RecordingTransport(), out repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            EnterSpaceAgain(server, p);
            Assert.True(server.SpaceWreckClaimableForTest(id));
            Assert.Equal(repaired, server.StructureCellLookForTest(id, cell));
            server.Stop();
        }
    }

    [Fact]
    public void AWrongBlock_ACellOutsideTheHull_AndAnEmptyPack_AreRefused()
    {
        var t = new RecordingTransport();
        var server = NewServer("swclaim_refuse", t, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            string id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            server.ShipMove("Mechanic", Wreck(server, "Mechanic", id).Position.X + 6f, Wreck(server, "Mechanic", id).Position.Y, Wreck(server, "Mechanic", id).Position.Z);
            var (cell, block) = ABreach(server, p, id);
            SpacewalkAt(server, p, id);

            // A wrong block: refused, naming the block that belongs there; nothing is taken.
            p.State.Inventory.Add("dirt", 5, 1024);
            Place(server, p, id, cell, "dirt");
            Assert.Equal(0, server.StructureCellForTest(id, cell.X, cell.Y, cell.Z));
            Assert.Equal(5, p.State.Inventory.CountOf("dirt"));
            string reason = LastRejection(t, p)!;
            Assert.StartsWith("Repair requires", reason, StringComparison.Ordinal);
            Assert.DoesNotContain("{name}", reason, StringComparison.Ordinal);

            // A cell outside the intact hull.
            var hull = DroneHull(server, id);
            var outside = new Vector3i(hull.Width - hull.Width / 2, 0, 0);
            Place(server, p, id, outside, ItemFor(block));
            Assert.Equal("@srv.wreck.not_mask", LastRejection(t, p));
            Assert.Equal(0, server.StructureCellForTest(id, outside.X, outside.Y, outside.Z));

            // The right block without one in the pack.
            string item = ItemFor(block);
            while (p.State.Inventory.CountOf(item) > 0)
            {
                p.State.Inventory.Remove(item, p.State.Inventory.CountOf(item));
            }

            Place(server, p, id, cell, item);
            Assert.Equal("@srv.wreck.no_block", LastRejection(t, p));
            Assert.Equal(0, server.StructureCellForTest(id, cell.X, cell.Y, cell.Z));
        }
    }

    [Fact]
    public void ANormalWreck_RefusesEveryBlock_AndKeepsTheCountLedger()
    {
        var t = new RecordingTransport();
        var server = NewServer("swclaim_normal", t, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Salvager");
            string normal = Content.Ships.Values.Where(s => s.InSharedPools && Content.GetShipLayout(s.Layout) is { Cells.Count: > 0 })
                .OrderBy(s => s.Key, StringComparer.Ordinal).First().Key;
            string id = EnterSpaceAtPinnedWreck(server, repo, p, normal);
            Assert.False(server.SpaceWreckClaimableForTest(id));
            Assert.Empty(server.SpaceWreckRepairCellsForTest(id));

            var e = Wreck(server, "Salvager", id);
            server.Ship.Modules.Add("asteroid_breaker");
            server.Ship.Modules.Remove("tractor_beam");
            server.ShipMove("Salvager", e.Position.X + 6f, e.Position.Y, e.Position.Z);
            int original = server.StructureBlockCountForTest(id);
            server.FireWeapon("Salvager", "asteroid_breaker", id);
            int carved = server.StructureBlockCountForTest(id);
            Assert.True(carved < original);
            Assert.Equal(carved, server.SpaceSalvageLedgerForTest("wreck:" + id)); // the count, as before
            Assert.Empty(repo.LoadStructureEdits("spacewreck:" + id));

            // Every block is refused, as on any salvage.
            SpacewalkAt(server, p, id);
            p.State.Inventory.Add("iron_wall", 3, 1024);
            Place(server, p, id, new Vector3i(0, 0, 0), "iron_wall");
            Assert.Equal("@srv.structure.no_asteroid", LastRejection(t, p));
            Assert.Equal(3, p.State.Inventory.CountOf("iron_wall"));
            Assert.DoesNotContain(t.To<WreckRepairStatus>(p), m => m.WreckId == id);

            // Re-entry trims it to the count, as before.
            p.State.InEva = false;
            server.LeaveSpace("Salvager");
            server.EnterSpace("Salvager");
            Assert.Equal(carved, server.StructureBlockCountForTest(id));
        }
    }

    [Fact]
    public void FlyingUp_ShowsTheCard_AndFlyingOff_ClosesIt()
    {
        var t = new RecordingTransport();
        var server = NewServer("swclaim_card", t, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            string id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            var e = Wreck(server, "Mechanic", id);
            p.State.InEva = true; // a suit is never held back by the flight-speed check

            server.ShipMove("Mechanic", e.Position.X, e.Position.Y, e.Position.Z - 30f);
            var card = t.To<WreckRepairStatus>(p).Single(m => m.WreckId == id);
            Assert.False(card.Closed);
            Assert.True(card.Total > 0 && card.Remaining > 0);
            Assert.Equal(card.Remaining, card.NeedCounts.Split(',').Sum(kv => int.Parse(kv.Split(':')[1], System.Globalization.CultureInfo.InvariantCulture)));
            Assert.Equal(e.Name, card.WreckName);

            server.ShipMove("Mechanic", e.Position.X, e.Position.Y, e.Position.Z - 35f); // still there: no second card
            Assert.Single(t.To<WreckRepairStatus>(p));

            server.ShipMove("Mechanic", e.Position.X, e.Position.Y, e.Position.Z - 200f);
            Assert.True(t.To<WreckRepairStatus>(p).Last().Closed);
        }
    }

    [Fact]
    public void WhereNothingCostsAnything_TheCardNamesNoClaimPrice()
    {
        // #4850: a claim there takes nothing, but the card still asked for titanium ore and Guardian plates.
        var t = new RecordingTransport();
        var server = NewServer("swclaim_free", t, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            p.State.InstantBuild = true;
            string id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            SpacewalkAt(server, p, id);

            var card = t.To<WreckRepairStatus>(p).Single(m => m.WreckId == id);
            Assert.True(card.Remaining > 0 && card.NeedCounts.Length > 0); // which block goes where is still worth knowing
            Assert.Equal(string.Empty, card.Price);
        }
    }

    [Fact]
    public void TwoPlayers_RepairTogether_AndBothSeeIt()
    {
        var t = new RecordingTransport();
        var server = NewServer("swclaim_two", t, out var repo);
        using (repo)
        {
            var a = server.AddLocalPlayer("Mechanic");
            string id = EnterSpaceAtPinnedWreck(server, repo, a, Drone);
            var b = server.AddLocalPlayer("Helper");
            ParkNextToAWreck(server, b);
            server.EnterSpace("Helper");
            server.ShipMove("Mechanic", Wreck(server, "Mechanic", id).Position.X + 6f, Wreck(server, "Mechanic", id).Position.Y, Wreck(server, "Mechanic", id).Position.Z);
            var (cell, block) = ABreach(server, a, id);
            SpacewalkAt(server, a, id);
            SpacewalkAt(server, b, id);
            int cardsBefore = t.To<WreckRepairStatus>(b).Count;

            string item = ItemFor(block);
            b.State.Inventory.Add(item, 1, 1024);
            Place(server, b, id, cell, item);

            Assert.NotEqual(0, server.StructureCellForTest(id, cell.X, cell.Y, cell.Z));
            Assert.Contains(t.To<StructureBlockChanged>(a), m => m.StructureId == id && m.X == cell.X && m.Y == cell.Y && m.Z == cell.Z);
            Assert.Equal(server.SpaceWreckRepairCellsForTest(id).Count, t.To<WreckRepairStatus>(a).Last().Remaining);
            Assert.True(t.To<WreckRepairStatus>(b).Count > cardsBefore);
        }
    }

    [Fact]
    public void AClaim_IsRefused_WithGaps_AndWithoutThePrice()
    {
        var t = new RecordingTransport();
        var server = NewServer("swclaim_refused", t, out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            string id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            SpacewalkAt(server, p, id);
            int ships = p.Ships.Count;

            Assert.False(server.ClaimSpaceWreck("Mechanic").Ok);
            Assert.Equal("@srv.wreck.incomplete", LastRejection(t, p));
            Assert.True(t.To<WreckRepairStatus>(p).Last().Remaining > 0);

            RepairAll(server, p, id);
            Assert.True(t.To<WreckRepairStatus>(p).Last().Claimable);
            foreach (var key in new[] { "titanium_ore", "guardian_plate" })
            {
                p.State.Inventory.Remove(key, p.State.Inventory.CountOf(key));
                server.Ship.Cargo.Remove(key, server.Ship.Cargo.CountOf(key));
            }

            p.State.Inventory.Add("titanium_ore", 12, 1024); // the ore, but no plates
            Assert.False(server.ClaimSpaceWreck("Mechanic").Ok);
            string reason = LastRejection(t, p)!;
            Assert.StartsWith("Claiming this wreck also costs", reason, StringComparison.Ordinal);
            Assert.Contains("6×", reason, StringComparison.Ordinal); // the six Guardian plates still missing
            Assert.Equal(12, p.State.Inventory.CountOf("titanium_ore"));
            Assert.Equal(ships, p.Ships.Count);
            Assert.Contains(server.SpaceEntitiesFor("Mechanic"), e => e.Id == id);
        }
    }

    [Fact]
    public void AClaim_WithEverything_AddsTheShip_TakesThePrice_AndTheWreckIsGoneForGood()
    {
        const string name = "swclaim_done";
        var t = new RecordingTransport();
        var server = NewServer(name, t, out var repo);
        string id;
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            SpacewalkAt(server, p, id);
            RepairAll(server, p, id);
            p.State.Inventory.Add("titanium_ore", 15, 1024);
            p.State.Inventory.Add("guardian_plate", 6, 1024);
            int ore = p.State.Inventory.CountOf("titanium_ore") + server.Ship.Cargo.CountOf("titanium_ore");
            int plates = p.State.Inventory.CountOf("guardian_plate") + server.Ship.Cargo.CountOf("guardian_plate");

            var (ok, shipId) = server.ClaimSpaceWreck("Mechanic");
            Assert.True(ok);
            Assert.Equal(Drone, p.Ships[shipId].ShipType);
            Assert.Equal(ore - 12, p.State.Inventory.CountOf("titanium_ore") + server.Ship.Cargo.CountOf("titanium_ore"));
            Assert.Equal(plates - 6, p.State.Inventory.CountOf("guardian_plate") + server.Ship.Cargo.CountOf("guardian_plate"));
            Assert.DoesNotContain(server.SpaceEntitiesFor("Mechanic"), e => e.Id == id);
            Assert.Equal(0, server.StructureBlockCountForTest(id));
            Assert.Contains(server.Metadata.Claims, c => c.Key == "spacewreck|" + id && c.OwnerId == p.State.PlayerId);
            Assert.True(t.To<WreckRepairStatus>(p).Last().Claimed);

            // Claimed once: a second claim there is told so, and no second ship comes of it.
            int ships = p.Ships.Count;
            Assert.False(server.ClaimSpaceWreck("Mechanic").Ok);
            Assert.Equal("@srv.wreck.claimed", LastRejection(t, p));
            Assert.Equal(ships, p.Ships.Count);

            p.State.InEva = false;
            server.LeaveSpace("Mechanic");
            server.EnterSpace("Mechanic");
            Assert.DoesNotContain(server.SpaceEntitiesFor("Mechanic"), e => e.Id == id);
            server.LeaveSpace("Mechanic");
            repo.Flush();
            server.Stop();
        }

        server = NewServer(name, new RecordingTransport(), out repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            EnterSpaceAgain(server, p);
            Assert.DoesNotContain(server.SpaceEntitiesFor("Mechanic"), e => e.Id == id);
            Assert.Equal(0, server.SpaceSalvageLedgerForTest("wreck:" + id));
            Assert.Contains(p.Ships.Values, s => s.ShipType == Drone);
            server.Stop();
        }
    }

    [Fact]
    public void SalvagingAClaimableWreck_ToNothing_StillPays_AndRemovesIt()
    {
        var server = NewServer("swclaim_salvage", new RecordingTransport(), out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Salvager");
            string id = EnterSpaceAtPinnedWreck(server, repo, p, Drone);
            server.Ship.Modules.Add("asteroid_breaker");
            server.Ship.Modules.Remove("tractor_beam"); // the direct-to-inventory loot path
            var e = Wreck(server, "Salvager", id);
            server.ShipMove("Salvager", e.Position.X + 6f, e.Position.Y, e.Position.Z);

            // A carve is kept cell by cell, and the hull the laser sees follows the cells.
            int original = server.StructureBlockCountForTest(id);
            server.FireWeapon("Salvager", "asteroid_breaker", id);
            Assert.True(server.StructureBlockCountForTest(id) < original);
            Assert.NotEmpty(repo.LoadStructureEdits("spacewreck:" + id));

            var loot = e.Loot.Select(l => (l.Item, l.Count)).ToList();
            Assert.NotEmpty(loot);
            for (int i = 0; i < 120 && server.SpaceEntitiesFor("Salvager").Any(x => x.Id == id); i++)
            {
                server.TickForTest(2.0);
                server.FireWeapon("Salvager", "asteroid_breaker", id);
            }

            Assert.DoesNotContain(server.SpaceEntitiesFor("Salvager"), x => x.Id == id);
            foreach (var (item, count) in loot)
            {
                Assert.True(p.State.Inventory.CountOf(item) + server.Ship.Cargo.CountOf(item) >= count, $"the salvage pays its {item}");
            }

            Assert.Equal(0, server.SpaceSalvageLedgerForTest("wreck:" + id));
            Assert.Empty(repo.LoadStructureEdits("spacewreck:" + id));
            server.LeaveSpace("Salvager");
            server.EnterSpace("Salvager");
            Assert.DoesNotContain(server.SpaceEntitiesFor("Salvager"), x => x.Id == id);
        }
    }
    /// <summary>In space the quarters bed is the one-cell bed, never a cube and never a second cell: on a spacewalk every cell
    /// pays its own drop, and the hull points count the blocks. A bed repaired before the form existed takes it too.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuardianUfosBed_IsTheOneCellBed_AlsoWhereItWasStoredAsACube(bool storedAsCube)
    {
        const string ufo = "guardian_ufo";
        var server = NewServer("swclaim_bed_" + storedAsCube, new RecordingTransport(), out var repo);
        using (repo)
        {
            var p = server.AddLocalPlayer("Mechanic");
            string wreck = ParkNextToAWreck(server, p).Id;
            var design = Content.GetShip(ufo)!;
            var hull = WreckGenerator.GenerateFromLayout(design, Content.GetShipLayout(design.Layout)!,
                server.Metadata.Seed ^ WorldGenerator.StableHash("spacewreck:" + wreck), Content, groundRow: -1);
            var bed = Assert.Single(hull.Beds);
            var head = new Vector3i(bed.Head.X - hull.Width / 2, bed.Head.Y - hull.Height / 2, bed.Head.Z - hull.Length / 2);
            ushort bedId = Content.GetBlock("bed")!.NumericId.Value;
            if (storedAsCube)
            {
                repo.SetStructureBlock("spacewreck:" + wreck, head, bedId);
            }

            Assert.Equal(wreck, EnterSpaceAtPinnedWreck(server, repo, p, ufo));
            int blocks = 0;
            for (int x = 0; x < hull.Width; x++)
                for (int y = 0; y < hull.Height; y++)
                    for (int z = 0; z < hull.Length; z++)
                    {
                        blocks += hull.Get(x, y, z) != 0 ? 1 : 0;
                    }

            bool standing = hull.Get(bed.Head.X, bed.Head.Y, bed.Head.Z) == bedId;
            Assert.Equal(blocks + (standing || !storedAsCube ? 0 : 1), server.StructureBlockCountForTest(wreck));
            var expected = standing || storedAsCube ? (bedId, 0, 0, ShapeCode.Pack(PropShapes.BedSingleCell, bed.Yaw)) : ((ushort)0, 0, 0, 0);
            Assert.Equal(expected, server.StructureCellLookForTest(wreck, head));
            server.Stop();
        }
    }
}
