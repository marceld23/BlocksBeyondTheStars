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
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using BlocksBeyondTheStars.WorldGeneration.Sources;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4784 — a ship with an open cockpit joins no shared draw: with and without the Star Dart in the content every pool holds
/// the same ships in the same order, so no raider, trader or wreck of an existing world changes. Also the checks its data
/// has to pass.
/// </summary>
public sealed class OpenCockpitPoolTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_opencockpit_" + Guid.NewGuid().ToString("N"));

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
            // a temp folder the OS still holds, the next run uses a new one
        }
    }

    /// <summary>The content of before the Star Dart: the same ships in the same order, without it.</summary>
    private static GameContent WithoutTheDart()
    {
        var content = TestContent.Fresh();
        Assert.True(((Dictionary<string, ShipDefinition>)content.Ships).Remove(StarDart.Key));
        return content;
    }

    /// <summary>The control: the Star Dart as an ordinary ship. The comparisons below must notice it.</summary>
    private static GameContent WithAClosedDart()
    {
        var content = TestContent.Fresh();
        content.GetShip(StarDart.Key)!.OpenCockpit = false;
        return content;
    }

    private (SvGameServer Server, SqliteWorldRepository Repo) Boot(string name, GameContent content, long seed = 5, int? generation = null, bool wrecks = false)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = "rocky",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
        }.Lean(wrecks ? new[] { nameof(ServerConfig.PlaceWrecks) } : Array.Empty<string>());
        if (generation is { } g)
        {
            config.World.TerrainGeneration = g;
        }

        var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()), repo);
        server.Start();
        return (server, repo);
    }

    /// <summary>Every pool a random draw reads, as one text.</summary>
    private string Pools(string name, GameContent content)
    {
        var (server, repo) = Boot(name, content);
        using (repo)
        {
            string Line(string pool, IEnumerable<string> keys) => pool + ": " + string.Join(",", keys);
            string text = string.Join("\n",
                Line("raiders", server.RaiderDesignPoolForTest()),
                Line("traders in space", server.TraderShipPoolForTest(landing: false)),
                Line("traders on a pad", server.TraderShipPoolForTest(landing: true)),
                Line("box wrecks", content.Ships.Values.Where(s => s.InSharedPools).Select(s => s.Key)),
                Line("planet wrecks", server.WreckDesignPoolForTest()),
                Line("layout wrecks", WreckGenerator.LayoutDesigns(content, claimable: false).Select(d => d.Design.Key)),
                Line("claimable wrecks", WreckGenerator.LayoutDesigns(content, claimable: true).Select(d => d.Design.Key)),
                Line("wreck source", StructureSources.Get("wreck")!.GetParams(content).Single().Options));
            server.Stop();
            return text;
        }
    }

    [Fact]
    public void NoPool_HoldsTheStarDart_AndEveryPoolIsTheOneOfBefore()
    {
        string now = Pools("now", TestContent.Fresh());
        Assert.DoesNotContain(StarDart.Key, now);
        Assert.Contains("raiders: ", now);
        Assert.Contains("hauler", now);
        Assert.Equal(Pools("before", WithoutTheDart()), now);

        string closed = Pools("closed", WithAClosedDart());
        Assert.All(closed.Split('\n'), line => Assert.Contains(StarDart.Key, line)); // the control: each line is a real pool
    }

    /// <summary>The wrecks of a few worlds: ship, size, origin, markers and the place.</summary>
    private List<string> Wrecks(string tag, GameContent content, int generation)
    {
        var found = new List<string>();
        for (long seed = 1; seed <= 12; seed++)
        {
            var (server, repo) = Boot($"{tag}_{seed}", content, seed, generation, wrecks: true);
            using (repo)
            {
                if (server.WreckForTest is { } wreck)
                {
                    found.Add($"{seed}: {wreck.ShipType} {wreck.Width}x{wreck.Height}x{wreck.Length} {wreck.Origin} at {server.WreckOriginForTest} "
                              + string.Join(" ", server.WreckMarkers.Select(m => $"{m.Type}@{m.Pos}")));
                }

                server.Stop();
            }
        }

        return found;
    }

    [Theory]
    [InlineData(WorldDescription.LandmarkGeneration)] // the box wrecks
    [InlineData(WorldDescription.StructurePipelineGeneration)] // the layout wrecks
    public void TheWrecksOfAWorld_AreTheOnesOfBefore(int generation)
    {
        var now = Wrecks("now" + generation, TestContent.Fresh(), generation);
        Assert.NotEmpty(now);
        Assert.Equal(Wrecks("before" + generation, WithoutTheDart(), generation), now);
    }

    [Fact]
    public void TheShippedOpenShip_PassesItsChecks_AndIsMeantForThePlayer()
    {
        var dart = TestContent.Shared.GetShip(StarDart.Key)!;
        Assert.True(dart.OpenCockpit);
        Assert.False(dart.InSharedPools);
        Assert.False(dart.WreckOnly);
        Assert.Null(dart.Wreck);
        Assert.False(string.IsNullOrEmpty(dart.RequiredBlueprint));
        Assert.Empty(OpenCockpitRules.Problems(TestContent.Shared.GetShipLayout(dart.Layout)!));
        Assert.Equal(new[] { StarDart.Key }, TestContent.Shared.Ships.Values.Where(s => s.OpenCockpit).Select(s => s.Key));
        Assert.Null(Record.Exception(() => TestContent.Fresh().Validate()));
    }

    private static void Refused(Action<ShipDefinition, ShipLayout> spoil, string words)
    {
        var content = TestContent.Fresh();
        var dart = content.GetShip(StarDart.Key)!;
        spoil(dart, content.GetShipLayout(dart.Layout)!);
        var problem = Record.Exception(content.Validate);
        Assert.NotNull(problem);
        Assert.Contains(words, problem.Message);
    }

    private static ShipLayoutCell Cell(int x, int y, int z, string id = "iron_wall", int shape = 0, string kind = "block")
        => new() { X = x, Y = y, Z = z, Kind = kind, Id = id, Shape = shape };

    [Fact]
    public void AnOpenShipThatCannotWork_IsRefusedByTheContentCheck()
    {
        Refused((d, _) => d.Layout = null, "needs a hull layout");
        Refused((d, _) => d.Wreck = new ShipWreckRules(), "never a wreck");
        Refused((_, l) => l.Cells.Add(Cell(1, 1, 0, "door_slide")), "no doors");
        Refused((_, l) => l.Cells.Add(Cell(0, 2, 12, "cockpit", kind: "station")), "exactly one cockpit station");
        Refused((_, l) => l.Cells.Remove(OpenCockpitRules.SeatOf(l)!), "exactly one seat");
        Refused((_, l) => l.Cells.Add(Cell(OpenCockpitRules.SeatOf(l)!.X, 4, OpenCockpitRules.SeatOf(l)!.Z)), "above the seat");
        Refused((_, l) =>
        {
            var helm = OpenCockpitRules.HelmOf(l)!;
            l.Cells.Add(Cell(helm.X, helm.Y, helm.Z - 1)); // the one free place is full
        }, "free place");
    }
}
