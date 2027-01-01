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
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Localization;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4926: the settlers' rumour that names the Grand Technicians' world and its system and charts it on a hidden star map, told
/// only to a player who can get there in one jump and never where these ruins do not exist; the other rumour once somebody
/// speaks down there; and the mark on that player's maps.
/// </summary>
public sealed class AquarisRumourTests : IDisposable
{
    private const string Civ = SvGameServer.TechnicianCivilization;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly Localizer English = Content.CreateLocalizer(GameLocale.English);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_aquaris_rumour_" + Guid.NewGuid().ToString("N"));
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    private SvGameServer World(long seed, out RecordingTransport t, int generation = WorldDescription.CurrentTerrainGeneration, bool hidden = true,
        GameContent? content = null)
    {
        t = new RecordingTransport();
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, "w" + seed + "_" + generation));
        _repos.Add(repo);
        var config = new ServerConfig { WorldName = "w", Seed = seed, AutoSaveIntervalMinutes = 9999 }.Lean();
        if (hidden)
        {
            config.ApplyNewWorldDefaults(); // the hidden star map
        }

        config.World.StarSystemCount = 36;
        config.World.TerrainGeneration = generation;
        config.Rules.FreeSpaceFlight = true;
        var server = new SvGameServer(config, content ?? Content, t, repo);
        server.Start();
        return server;
    }

    private static string Line(string key, CelestialBody home, StarSystem system)
        => English.Get("npc.rumour.civ.grosstechniker." + key).Replace("{place}", home.Name, StringComparison.Ordinal)
            .Replace("{system}", system.Name, StringComparison.Ordinal);

    [Theory]
    [InlineData(42)]
    [InlineData(7)]
    [InlineData(1234)]
    [InlineData(20261114)]
    public void TheRumour_NamesTheWorldAndItsSystem_AndOneJumpLeadsThere(long seed)
    {
        var server = World(seed, out var t);
        var home = server.Galaxy.FindBody(Assert.Single(server.Metadata.CivilizationHomes[Civ]))!;
        var system = server.Galaxy.Systems.First(s => s.Id == home.SystemId);
        var p = server.AddLocalPlayer("Eve");
        string told = Line("place", home, system);

        // Out of reach — another system, no jump generator, no lane — the two vague rumours come, and never the way there.
        if (server.Galaxy.FindBody(server.ActiveLocationId)!.SystemId != home.SystemId)
        {
            for (int i = 0; i < 6; i++)
            {
                Assert.DoesNotContain(home.Name, server.CivilizationRumourForTest("Eve"), StringComparison.Ordinal);
            }

            Assert.DoesNotContain(SvGameServer.CivilizationRumourPrefix + "npc.rumour.civ.grosstechniker.place", p.State.Milestones);
        }

        server.Ship.Modules.Add("jump_generator");
        Assert.Equal(told, server.CivilizationRumourForTest("Eve"));
        Assert.False(server.ChartHiddenForTest(p, system.Id));
        var map = t.To<StarMapData>(p)[^1]; // sent with the rumour: the map may show the name, and no worlds yet
        Assert.Equal(new[] { system.Id }, map.NamedSystemIds);
        Assert.Contains(map.Systems, s => s.Id == system.Id && s.Name == system.Name);
        Assert.Equal(CurrentSystem(server) == system.Id, map.KnownSystemIds.Contains(system.Id));
        Assert.DoesNotContain(home.Name, server.CivilizationRumourForTest("Eve"), StringComparison.Ordinal); // once per player

        // One jump, and the landing map of that world shows the great ruin as soon as somebody has been there.
        Assert.Empty(Ruins(server, t, p, home.Id));
        server.Metadata.Placements.Add(new StructurePlacementRecord
        {
            LocationId = home.Id,
            Kind = CivilizationRules.RecordKind(Civ),
            Placed = true,
            Template = "gt_giant_dwelling",
            X = 300,
            Z = 200,
        });
        var ruin = Assert.Single(Ruins(server, t, p, home.Id));
        Assert.True(ruin.X > 300 && ruin.Z > 200, $"the middle of the ruin, not its corner ({ruin.X}, {ruin.Z})");
        Assert.NotEmpty(ruin.Name);
        var bob = server.AddLocalPlayer("Bob");
        Assert.Empty(Ruins(server, t, bob, home.Id)); // nobody told Bob
        server.SendStarMapForTest("Bob");
        Assert.Empty(t.To<StarMapData>(bob)[^1].NamedSystemIds);
        server.Travel("Eve", home.Id);
        Assert.Equal(home.Id, p.CurrentLocationId);
    }

    private static string CurrentSystem(SvGameServer server) => server.Galaxy.FindBody(server.ActiveLocationId)!.SystemId;

    private static NetPoi[] Ruins(SvGameServer server, RecordingTransport t, PlayerSession p, string body)
    {
        t.Sent.Clear();
        server.RequestLandingPadsForTest(p, body);
        return t.To<LandingPadList>(p).Last(l => l.BodyId == body).Signals.Where(s => s.Type == SvGameServer.CivilizationMapType).ToArray();
    }

    /// <summary>The map of a world without the hidden star map charts nothing, and it still learns the name.</summary>
    [Fact]
    public void OnAnOpenStarMap_TheNameArrivesToo()
    {
        var server = World(42, out var t, hidden: false);
        var home = server.Galaxy.FindBody(server.Metadata.CivilizationHomes[Civ][0])!;
        var p = server.AddLocalPlayer("Eve");
        server.Ship.Modules.Add("jump_generator");
        t.Sent.Clear();
        Assert.Contains(home.Name, server.CivilizationRumourForTest("Eve"), StringComparison.Ordinal);
        Assert.Equal(new[] { home.SystemId }, Assert.Single(t.To<StarMapData>(p)).NamedSystemIds);
    }

    /// <summary>Nobody is sent to a world without a ruin: no site found a place there, or the kind is switched off and nobody has
    /// been there. A ruin that stands already stays worth telling, whatever the switch says now.</summary>
    [Theory]
    [InlineData(true, null, true)]
    [InlineData(true, false, false)]
    [InlineData(false, null, false)]
    [InlineData(false, true, true)]
    public void TheRumour_IsToldOnlyWhereARuinStands_OrCanStand(bool kindOn, bool? placed, bool told)
    {
        var content = TestContent.Fresh();
        content.SetStructureTypes(StructureTypeRules.Parse($$"""{ "{{StructureTypeRules.Civilization}}": { "enabled": {{(kindOn ? "true" : "false")}} } }"""));
        var server = World(42, out _, content: content);
        string home = server.Metadata.CivilizationHomes[Civ][0];
        if (placed is { } stands)
        {
            server.Metadata.Placements.Add(new StructurePlacementRecord { LocationId = home, Kind = CivilizationRules.RecordKind(Civ), Placed = stands });
        }

        var p = server.AddLocalPlayer("Eve");
        server.Ship.Modules.Add("jump_generator");
        for (int i = 0; i < 6; i++)
        {
            server.CivilizationRumourForTest("Eve");
        }

        Assert.Equal(told, p.State.Milestones.Contains(SvGameServer.CivilizationRumourPrefix + "npc.rumour.civ.grosstechniker.place"));
    }

    [Fact]
    public void OnceSomebodySpeaksThere_TheRumourTellsOfTheShop_ToWhoeverItHasNotToldItsName()
    {
        var server = World(42, out _);
        var home = server.Galaxy.FindBody(server.Metadata.CivilizationHomes[Civ][0])!;
        var system = server.Galaxy.Systems.First(s => s.Id == home.SystemId);
        var eve = server.AddLocalPlayer("Eve");
        server.Ship.Modules.Add("jump_generator");
        server.Metadata.AquarisAwake.Add(new AquarisRecord { LocationId = home.Id, Y = 40f, Speaks = true });
        Assert.Equal(Line("plans", home, system), server.CivilizationRumourForTest("Eve"));
        Assert.False(server.ChartHiddenForTest(eve, system.Id));

        eve.State.Milestones.RemoveWhere(m => m.StartsWith(SvGameServer.CivilizationRumourPrefix, StringComparison.Ordinal));
        eve.State.Milestones.Add(AquarisSystem.NamedMilestone);
        eve.State.Milestones.Add(AquarisSystem.MetMilestone);
        for (int i = 0; i < 6; i++)
        {
            Assert.DoesNotContain(home.Name, server.CivilizationRumourForTest("Eve"), StringComparison.Ordinal); // they know it already
        }
    }

    [Fact]
    public void AWorldOlderThanTheseRuins_OrWithoutThem_NeverTellsIt()
    {
        var older = World(42, out _, WorldDescription.CivilizationsGeneration - 1);
        older.AddLocalPlayer("Eve");
        older.Ship.Modules.Add("jump_generator");
        var without = World(7, out _);
        without.AddLocalPlayer("Eve");
        without.Ship.Modules.Add("jump_generator");
        without.Metadata.CivilizationHomes.Remove(Civ);
        foreach (var server in new[] { older, without })
        {
            for (int i = 0; i < 6; i++)
            {
                string told = server.CivilizationRumourForTest("Eve");
                Assert.DoesNotContain("eye down there", told, StringComparison.Ordinal);
                Assert.DoesNotContain("sells plans", told, StringComparison.Ordinal);
            }
        }
    }
}
