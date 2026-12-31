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
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4767: a new wreck shows the trim of the ship it was, and the trim never changes what is broken, hidden or needed for the
/// repair. A wreck that stood before the trims has no mark in its record and is rebuilt plain, as its blocks are.
/// </summary>
public sealed class WreckTrimTests : IDisposable
{
    private static readonly GameContent Content = TestContent.Shared;
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_wrecktrim_" + Guid.NewGuid().ToString("N"));

    /// <summary>The ships a wreck can be built from: those with a layout and a trim.</summary>
    public static TheoryData<string> Ships
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (string key in Content.Ships.Values.Where(s => Content.GetShipLayout(s.Layout) is not null && Content.GetShipTrim(s.Key) is not null)
                         .Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal))
            {
                data.Add(key);
            }

            return data;
        }
    }

    public void Dispose()
    {
        try
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(_root, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // best-effort temp cleanup
        }
    }

    private static WreckStructure Build(string ship, long seed, bool trimmed, int groundRow = WreckGenerator.PlanetGroundRow)
    {
        var design = Content.GetShip(ship)!;
        return WreckGenerator.GenerateFromLayout(design, Content.GetShipLayout(design.Layout)!, seed, Content, groundRow, wreckSigns: true,
            trim: trimmed ? Content.GetShipTrim(ship) : null);
    }

    private static IEnumerable<Vector3i> Cells(WreckStructure w)
        => Enumerable.Range(0, w.Width).SelectMany(x => Enumerable.Range(0, w.Height).SelectMany(y =>
            Enumerable.Range(0, w.Length).Select(z => new Vector3i(x, y, z))));

    [Theory]
    [MemberData(nameof(Ships))]
    public void TheTrim_ChangesOnlyTheLook_OfAWreck(string ship)
    {
        ushort wall = Content.GetBlock("iron_wall")!.NumericId.Value;
        for (long seed = 1; seed <= 40; seed++)
        {
            var (plain, w) = (Build(ship, seed, trimmed: false), Build(ship, seed, trimmed: true));
            Assert.Equal((plain.Width, plain.Height, plain.Length, plain.Origin), (w.Width, w.Height, w.Length, w.Origin));
            Assert.Equal(plain.LayoutOffset, w.LayoutOffset);
            Assert.Equal(plain.Markers.Select(m => (m.Type, m.LocalPos)), w.Markers.Select(m => (m.Type, m.LocalPos)));
            Assert.Equal(plain.Beds, w.Beds);
            Assert.Equal((plain.BreachCount(), plain.IntactHullCount()), (w.BreachCount(), w.IntactHullCount()));
            foreach (var c in Cells(plain))
            {
                Assert.Equal(plain.IntactAt(c.X, c.Y, c.Z), w.IntactAt(c.X, c.Y, c.Z)); // the repair asks for the same blocks
                Assert.Equal(plain.IsInterior(c.X, c.Y, c.Z), w.IsInterior(c.X, c.Y, c.Z));
                ushort before = plain.Get(c.X, c.Y, c.Z), now = w.Get(c.X, c.Y, c.Z);
                if (now != before)
                {
                    // Only a small part may be more: outside the hull, above the ground, no light.
                    Assert.True(before == 0 && plain.IntactAt(c.X, c.Y, c.Z) == 0 && !plain.IsInterior(c.X, c.Y, c.Z), $"{ship} {seed} {c}");
                    Assert.True(c.Y > WreckGenerator.PlanetGroundRow && now == (w.Origin == "alien" ? Content.GetBlock("crystal")!.NumericId.Value : wall));
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ships))]
    public void AWreck_IsTheTrimmedHull_MinusTheDecay(string ship)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "flight"));
        var config = new ServerConfig { WorldName = "flight", Seed = 1, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        var flight = server.BuildNpcShipStructureForTest(ship);
        var changes = Content.GetShipTrim(ship)!.Cells.Where(c => !c.Part).Select(c => new Vector3i(c.X, c.Y, c.Z)).ToList();
        ushort wall = Content.GetBlock("iron_wall")!.NumericId.Value;
        int formed = 0, dyed = 0, scorched = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            var w = Build(ship, seed, trimmed: true);
            bool alien = w.Origin == "alien";
            foreach (var p in changes)
            {
                var c = new Vector3i(p.X - w.LayoutOffset.X, p.Y - w.LayoutOffset.Y, p.Z - w.LayoutOffset.Z);
                var flown = flight.LookAt(p);
                ushort now = w.Get(c.X, c.Y, c.Z), intact = w.IntactAt(c.X, c.Y, c.Z);
                Assert.Equal(flown.Shape, w.IntactShapeAt(c.X, c.Y, c.Z));
                if (now != 0)
                {
                    Assert.Equal(flown.Shape, w.ShapeAt(c.X, c.Y, c.Z)); // a scorched plate keeps its slope
                    formed += flown.Shape != 0 ? 1 : 0;
                }

                if (alien)
                {
                    Assert.Equal(0, w.IntactModifierAt(c.X, c.Y, c.Z).Tint); // crystal takes the forms and no dye
                }
                else if (flown.Block == wall && now == intact)
                {
                    Assert.Equal(flown.Tint, w.ModifierAt(c.X, c.Y, c.Z).Tint);
                    dyed += flown.Tint != 0 ? 1 : 0;
                }
                else if (now != 0 && now != intact)
                {
                    Assert.Equal(0, w.ModifierAt(c.X, c.Y, c.Z).Tint); // soot has no stripe
                    scorched++;
                }
            }
        }

        bool dyes = Content.GetShipTrim(ship)!.Cells.Any(c => !c.Part && c.Tint is > 0); // the Guardians keep the dyes of their layout
        Assert.True(formed > 0 && dyed > 0 == dyes && scorched > 0, $"{formed} formed, {dyed} dyed, {scorched} scorched");
    }

    /// <summary>#4891: the engine blocks say where their exhaust goes, those the decay took get it with the repair, and nothing else changes.</summary>
    [Theory]
    [MemberData(nameof(Ships))]
    public void TheEnginesOfAWreck_KnowTheirSide_AndNothingElseChanges(string ship)
    {
        var design = Content.GetShip(ship)!;
        ushort nozzle = StandingShipEngines.BlockOf(Content);
        int marked = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            var plain = Build(ship, seed, trimmed: true);
            var w = WreckGenerator.GenerateFromLayout(design, Content.GetShipLayout(design.Layout)!, seed, Content, wreckSigns: true,
                trim: Content.GetShipTrim(ship), engines: true);
            Assert.Equal(plain.Markers.Select(m => (m.Type, m.LocalPos)), w.Markers.Select(m => (m.Type, m.LocalPos)));
            foreach (var c in Cells(plain))
            {
                Assert.Equal(plain.IntactAt(c.X, c.Y, c.Z), w.IntactAt(c.X, c.Y, c.Z));
                Assert.Equal((plain.Get(c.X, c.Y, c.Z), plain.ModifierAt(c.X, c.Y, c.Z)), (w.Get(c.X, c.Y, c.Z), w.ModifierAt(c.X, c.Y, c.Z)));
                int intact = plain.IntactShapeAt(c.X, c.Y, c.Z), stands = plain.ShapeAt(c.X, c.Y, c.Z);
                bool engine = plain.IntactAt(c.X, c.Y, c.Z) == nozzle && intact == 0;
                Assert.Equal(engine ? StandingShipEngines.MarkFor() : intact, w.IntactShapeAt(c.X, c.Y, c.Z));
                Assert.Equal(engine && plain.Get(c.X, c.Y, c.Z) == nozzle && stands == 0 ? StandingShipEngines.MarkFor() : stands, w.ShapeAt(c.X, c.Y, c.Z));
                marked += engine ? 1 : 0;
            }
        }

        Assert.True(marked > 0 || OriginOf(ship) == "alien", $"{ship} has no engine");
    }

    private static string OriginOf(string ship) => Build(ship, 1, trimmed: true).Origin;

    private SvGameServer Boot(string name, long seed, out SqliteWorldRepository repo)
    {
        repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceRuins = false,
            PlaceRailRuins = false,
            PlaceChests = false,
            PlaceVaults = false,
            PlaceDataCubes = false,
            PlaceMonuments = false,
            PlaceFactories = false,
            PlaceBanditCamps = false,
            PlaceLodges = false,
            PlacePioneers = false,
            PlaceLandmarks = false,
            PlaceWrecks = true,
        };
        config.Rules.FreeSpaceFlight = true;
        config.World.Wrecks = Frequency.Frequent;
        var server = new SvGameServer(config, Content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return server;
    }

    private void EditMetadata(string name, Action<WorldMetadata> edit)
    {
        using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        repo.Initialize();
        var meta = repo.LoadMetadata()!;
        edit(meta);
        repo.SaveMetadata(meta);
    }

    private static int Forms(WreckStructure w) => Cells(w).Count(c => w.IntactShapeAt(c.X, c.Y, c.Z) != 0);

    [Fact]
    public void ANewPlanetWreck_IsRecordedWithItsTrim_AndARecordWithoutIt_StaysThePlainWreck()
    {
        (string Name, long Seed, int Repairs, string Ship, int Forms) found = default;
        for (long seed = 1; seed <= 60 && found.Name is null; seed++)
        {
            var server = Boot("planet_" + seed, seed, out var repo);
            using (repo)
            {
                if (server.WreckForTest is { FromLayout: true } w && Content.GetShipTrim(w.ShipType) is not null)
                {
                    var pin = MarkerSettings.Parse(server.PlacementRecordsForTest.Single(r => r.Kind == "wreck").KitLayout);
                    Assert.Equal((1, 1), (pin.GetInt(WreckGenerator.TrimPin, 0), pin.GetInt(StandingShipEngines.Pin, 0)));
                    var o = server.WreckOriginForTest;
                    ushort bed = Content.GetBlock("bed")!.NumericId.Value; // takes its two-cell form in the world
                    foreach (var c in Cells(w).Where(c => w.ShapeAt(c.X, c.Y, c.Z) != 0 && w.Get(c.X, c.Y, c.Z) is var b && b != 0 && b != bed))
                    {
                        Assert.Equal(w.ShapeAt(c.X, c.Y, c.Z), server.World.GetShape(new Vector3i(o.X + c.X, o.Y + c.Y, o.Z + c.Z)));
                    }

                    found = ("planet_" + seed, seed, server.WreckRepairRemaining, w.ShipType, Forms(w));
                }

                server.Stop();
            }
        }

        Assert.NotNull(found.Name);
        for (int run = 0; run < 3; run++) // as recorded, as a build from before the trims recorded it, and as one from before the engines (#4891)
        {
            if (run > 0)
            {
                string mark = run == 1 ? WreckGenerator.TrimPin : StandingShipEngines.Pin;
                EditMetadata(found.Name!, meta =>
                {
                    var rec = meta.Placements.Single(r => r.Kind == "wreck");
                    rec.KitLayout = string.Join(";", rec.KitLayout!.Split(';').Where(p => !p.StartsWith(mark + "=", StringComparison.Ordinal)));
                });
            }

            var again = Boot(found.Name!, found.Seed, out var repo);
            using (repo)
            {
                var w = again.WreckForTest!;
                Assert.Equal(found.Ship, w.ShipType);
                Assert.Equal(found.Repairs, again.WreckRepairRemaining);
                Assert.True(run == 0 ? Forms(w) == found.Forms : Forms(w) < found.Forms, $"run {run}: {Forms(w)} of {found.Forms} forms");
                Assert.Equal(run < 2, Cells(w).Any(c => CubeFacing.FrontOf(w.IntactShapeAt(c.X, c.Y, c.Z)) >= 0));
                again.Stop();
            }
        }
    }

    [Fact]
    public void ANewSpaceWreck_KeepsItsTrim_AndOneFromBefore_DriftsPlain()
    {
        const string name = "space";
        string id;
        var server = Boot(name, 11, out var repo);
        using (repo)
        {
            id = EnterSpaceNextToAWreck(server);
            Assert.Contains(id, server.Metadata.SpaceWreckTrims);
            AssertSpaceWreck(server, id, trimmed: true);
            server.LeaveSpace("Salvager");
            repo.Flush();
            server.Stop();
        }

        for (int run = 0; run < 2; run++)
        {
            if (run == 1)
            {
                EditMetadata(name, meta => Assert.True(meta.SpaceWreckTrims.Remove(id)));
            }

            server = Boot(name, 11, out repo);
            using (repo)
            {
                Assert.Equal(id, EnterSpaceNextToAWreck(server));
                AssertSpaceWreck(server, id, trimmed: run == 0);
                Assert.Equal(run == 0, server.Metadata.SpaceWreckTrims.Contains(id)); // a pinned wreck never takes a trim later
                server.LeaveSpace("Salvager");
                repo.Flush();
                server.Stop();
            }
        }
    }

    private static void AssertSpaceWreck(SvGameServer server, string id, bool trimmed)
    {
        var w = Build(server.Metadata.SpaceWreckDesigns[id], server.Metadata.Seed ^ WorldGenerator.StableHash("spacewreck:" + id), trimmed, groundRow: -1);
        foreach (var c in Cells(w))
        {
            var at = new Vector3i(c.X - (w.Width / 2), c.Y - (w.Height / 2), c.Z - (w.Length / 2));
            var (tint, glow) = w.ModifierAt(c.X, c.Y, c.Z);
            Assert.Equal((w.Get(c.X, c.Y, c.Z), tint, glow, w.ShapeAt(c.X, c.Y, c.Z)), server.StructureCellLookForTest(id, at));
        }
    }

    private static string EnterSpaceNextToAWreck(SvGameServer server)
    {
        var pilot = server.AddLocalPlayer("Salvager");
        foreach (var sys in server.Galaxy.Systems.OrderBy(s => s.Bodies.Any(b => b.Id == server.ActiveLocationId) ? 0 : 1))
        {
            var wreck = sys.Bodies.FirstOrDefault(b => b.Kind == CelestialKind.Wreck);
            var anchor = sys.Bodies.FirstOrDefault(b => b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType));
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

            server.EnterSpace("Salvager");
            return wreck.Id;
        }

        throw new Xunit.Sdk.XunitException("the Frequent wreck setting should litter at least one system with a wreck");
    }
}
