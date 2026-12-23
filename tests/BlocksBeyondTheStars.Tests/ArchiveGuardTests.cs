// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4448 — the Archive Guardian, the sentry of the SPS places: one stands at a guide-tower ruin, at an SPS lab and in the
/// server halls of Earth's headquarters once a player walks up, and not before; its post keeps clear of the tower's relay
/// console and capsule tank (the story's steps); it holds its post and walks back; nobody watching sends it off duty; a beaten
/// one stays gone, also after a restart; with the planet machines off or in Creative there is none.
/// </summary>
public sealed class ArchiveGuardTests : IDisposable
{
    private readonly SpsTowerLifeWorlds _worlds = new("bbts_archive_guard_");
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_archive_guard_w_" + Guid.NewGuid().ToString("N"));
    private readonly GameContent _content = TestContent.Shared;
    private readonly List<SqliteWorldRepository> _repos = new();

    public void Dispose()
    {
        _worlds.Dispose();
        _repos.ForEach(r => r.Dispose());
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    private static CombatEntity[] Sentries(SvGameServer server)
        => server.PlanetEnemies.Where(e => e.EnemyKey == EnemyCatalog.ArchiveGuard).ToArray();

    private static float Flat(Vector3f a, Vector3f b)
    {
        float dx = a.X - b.X, dz = a.Z - b.Z;
        return (float)Math.Sqrt((dx * dx) + (dz * dz));
    }

    private static Vector3f CellCentre(Vector3i c) => new(c.X + 0.5f, c.Y, c.Z + 0.5f);

    /// <summary>A guide tower with its guard post (console and capsule tank), the player sent far away from it.</summary>
    private static (SvGameServer Server, PlayerSession Pilot, SpsTowerRecord Tower) TowerWorld(SpsTowerLifeWorlds worlds, string name,
        Action<ServerConfig>? configure = null)
    {
        var (server, _) = worlds.Start(name, configure: configure);
        var p = SpsTowerLifeWorlds.Join(server, 1, "Pilot");
        var tower = SpsTowerLifeWorlds.Stamp(server, p, "sps_tower_leaning post");
        p.State.Position = new Vector3f(p.State.Position.X + 400f, p.State.Position.Y, p.State.Position.Z);
        return (server, p, tower);
    }

    private static void ToTower(PlayerSession p, SpsTowerRecord tower) => p.State.Position = SvGameServer.SpsTowerCentre(tower);

    [Fact]
    public void AtAGuideTower_ASentryStandsOnceAPlayerComesNear_ClearOfTheConsoleAndTheTank_AndGoesOffDutyWhenNobodyWatches()
    {
        var (server, p, tower) = TowerWorld(_worlds, "ag_tower");
        var site = Assert.Single(server.ArchiveSitesForTest());
        Assert.StartsWith("tower:", site.Key, StringComparison.Ordinal);

        server.TickArchiveGuardForTest();
        Assert.Empty(Sentries(server)); // nobody near: no sentry, and no post looked for
        Assert.Null(server.ArchivePostForTest(site.Key));

        ToTower(p, tower);
        server.TickArchiveGuardForTest();
        var guard = Assert.Single(Sentries(server));
        Assert.Equal(guard.Position, guard.Post);
        var post = guard.Post!.Value;
        Assert.Equal(CombatEntityKind.AlienMonster, guard.Kind);
        Assert.Equal(_content.Enemy(EnemyCatalog.ArchiveGuard).Tier(EnemyTiers.Normal).Hull, guard.HullMax);

        // The story's spots lie beyond its reach (14), and the post stands on the tower's own yard.
        Assert.NotNull(tower.Console);
        Assert.NotNull(tower.Tank);
        Assert.True(Flat(post, CellCentre(tower.Console!.ToVector())) >= ArchiveGuardSystem.KeepClearRange, "the post covers the relay console");
        Assert.True(Flat(post, CellCentre(tower.Tank!.ToVector())) >= ArchiveGuardSystem.KeepClearRange, "the post covers the capsule tank");
        int wx = WorldConstants.WrapDeltaX((int)Math.Floor(post.X) - tower.X, server.World.Circumference);
        Assert.InRange(wx, -10, tower.Width - 1 + 10);
        Assert.InRange((int)Math.Floor(post.Z) - tower.Z, -10, tower.Length - 1 + 10);

        server.TickArchiveGuardForTest();
        Assert.Single(Sentries(server)); // one per place

        // Everybody leaves: off duty, which is no defeat — the next visitor meets one again.
        p.State.Position = new Vector3f(post.X + 200f, post.Y, post.Z);
        server.TickArchiveGuardForTest();
        Assert.Empty(Sentries(server));
        Assert.Empty(server.Metadata.ArchiveGuardsDefeated);
        p.State.Position = post;
        server.TickArchiveGuardForTest();
        Assert.Single(Sentries(server));
    }

    [Fact]
    public void ABeatenSentry_StaysGone_AlsoAfterARestart()
    {
        var (server, p, tower) = TowerWorld(_worlds, "ag_beaten");
        ToTower(p, tower);
        server.TickArchiveGuardForTest();
        var guard = Assert.Single(Sentries(server));
        string key = Assert.Single(server.ArchiveSitesForTest()).Key;

        // Taken away unharmed with the player beside it (the win over the Guardian clears the machines, deep water strands
        // one): that is no fight won — the post is manned again.
        server.RemoveMachineForTest(guard);
        server.TickArchiveGuardForTest();
        Assert.Empty(server.Metadata.ArchiveGuardsDefeated);
        server.TickArchiveGuardForTest();
        guard = Assert.Single(Sentries(server));

        guard.Hull = 0f; // shot down
        server.RemoveMachineForTest(guard);
        server.TickArchiveGuardForTest();
        Assert.Equal(new[] { key }, server.Metadata.ArchiveGuardsDefeated);
        server.TickArchiveGuardForTest();
        Assert.Empty(Sentries(server));

        server.Stop();
        _worlds.CloseLast();
        var (again, _) = _worlds.Start("ag_beaten");
        var back = SpsTowerLifeWorlds.Join(again, 1, "Pilot");
        ToTower(back, again.Metadata.SpsTowers.Single(t => t.SiteId == tower.SiteId));
        again.TickArchiveGuardForTest();
        again.TickArchiveGuardForTest();
        Assert.Empty(Sentries(again));
        Assert.Contains(key, again.Metadata.ArchiveGuardsDefeated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithThePlanetMachinesOff_OrInCreative_NoSentryStands(bool creative)
    {
        var (server, p, tower) = TowerWorld(_worlds, creative ? "ag_creative" : "ag_peace", config =>
        {
            if (creative)
            {
                config.Rules.GameMode = GameMode.Creative;
            }
            else
            {
                config.Rules.PlanetEnemies = AlienActivity.Off;
            }
        });
        ToTower(p, tower);
        server.TickArchiveGuardForTest();
        server.TickArchiveGuardForTest();
        Assert.Empty(Sentries(server));
    }

    [Fact]
    public void AtAnSpsLab_ASentryStandsNearTheMiddleOfTheCompound()
    {
        var server = Start("ag_lab", "titas", seed: 82);
        var labs = server.SpsLabsForTest();
        Assert.NotEmpty(labs);
        var lab = labs[0];
        var p = server.AddLocalPlayer("Pilot");
        p.State.AboardShip = false;
        p.State.Position = lab.Center;
        server.TickArchiveGuardForTest();

        var guard = Assert.Single(Sentries(server), g => // the short way round: a lab's centre may lie across the world's seam
            Math.Abs(WorldConstants.WrapDeltaX((double)(g.Position.X - lab.Center.X), server.World.Circumference)) <= 12
            && Math.Abs(g.Position.Z - lab.Center.Z) <= 12f);
        Assert.Contains(server.ArchiveSitesForTest(), s => s.Key.StartsWith("lab:", StringComparison.Ordinal));
        Assert.InRange((int)Math.Floor(guard.Position.Z), lab.Min.Z, lab.Max.Z);
        Assert.InRange(guard.Position.Y, (float)lab.Min.Y, lab.Min.Y + 4f);
        server.Stop();
    }

    [Fact]
    public void InTheServerHallsOnEarth_ASentryStandsOnTheFirstLevel()
    {
        var server = Start("ag_hall", "meadowlands", seed: 20261124, given: SvGameServer.ServerHallsTemplate);
        var halls = Assert.Single(server.LandmarksForTest);
        var site = Assert.Single(server.ArchiveSitesForTest());
        Assert.StartsWith("hall:", site.Key, StringComparison.Ordinal);

        var p = server.AddLocalPlayer("Pilot");
        p.State.AboardShip = false;
        p.State.Position = new Vector3f(site.Anchor.X + 0.5f, halls.GroundY + 1, site.Anchor.Z + 0.5f + 120f);
        server.TickArchiveGuardForTest();
        Assert.Empty(Sentries(server)); // 120 blocks off: not yet

        p.State.Position = new Vector3f(site.Anchor.X + 0.5f, halls.GroundY + 1, site.Anchor.Z + 0.5f); // on the jungle floor above
        server.TickArchiveGuardForTest();
        var guard = Assert.Single(Sentries(server));
        Assert.InRange(guard.Position.Y, site.Anchor.Y - 1f, site.Anchor.Y + 2f); // down on level 1, not on the surface
        double dx = WorldConstants.WrapDeltaX(guard.Position.X - (site.Anchor.X + 0.5), server.World.Circumference);
        double dz = guard.Position.Z - (site.Anchor.Z + 0.5);
        Assert.InRange(Math.Sqrt((dx * dx) + (dz * dz)), 0.0, 24.0); // near the halls' middle (the anchor's X may be unwrapped)
        server.Stop();
    }

    [Fact]
    public void ASentry_LeavesAFarAwayPlayerAlone_AndWalksBackToItsPost()
    {
        var server = Start("ag_post", "rocky", seed: 9);
        var p = server.AddLocalPlayer("Justus");
        var iron = _content.GetBlock("iron_wall")!.NumericId;
        int px = (int)Math.Floor(p.State.Position.X), pz = (int)Math.Floor(p.State.Position.Z);
        int floor = (int)Math.Floor(p.State.Position.Y) + 20; // above the ground: nothing natural stands in it
        for (int x = px - 16; x <= px + 8; x++)
        {
            for (int z = pz - 8; z <= pz + 8; z++)
            {
                server.World.SetBlock(new Vector3i(x, floor, z), iron);
                for (int y = floor + 1; y <= floor + 9; y++)
                {
                    server.World.SetBlock(new Vector3i(x, y, z), BlockId.Air);
                }
            }
        }

        p.State.AboardShip = false;
        p.State.Position = new Vector3f(px + 0.5f, floor + 1, pz + 0.5f);
        var guard = server.SpawnGuardianForTest(EnemyCatalog.ArchiveGuard, new Vector3f(px - 8.5f, floor + 1, pz + 0.5f));
        guard.Post = guard.Position;
        for (double t = 0; t < 3; t += 0.1)
        {
            server.TickEnemiesForTest(0.1);
            p.State.Health = 100f;
        }

        Assert.True(Flat(guard.Position, p.State.Position) < 8f, "a player near the post is fought");

        p.State.Position = new Vector3f(p.State.Position.X + 8f, p.State.Position.Y, p.State.Position.Z); // 16 from the post
        for (double t = 0; t < 10; t += 0.1)
        {
            server.TickEnemiesForTest(0.1);
        }

        Assert.InRange(Math.Sqrt(guard.Position.DistanceSquared(guard.Post!.Value)), 0, 1.2);
        server.Stop();
    }

    // ------------------------------------------------------------------------------------------------------------ helpers

    private SvGameServer Start(string name, string planet, long seed, string? given = null)
    {
        var repo = new SqliteWorldRepository(new SaveGamePaths(_root, name));
        _repos.Add(repo);
        var config = new ServerConfig
        {
            WorldName = name,
            Seed = seed,
            StartPlanet = planet,
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = given is null && planet == "titas",
            PlaceLandmarks = false,
            PlaceGuardianGiants = false,
            PlaceWrecks = false,
            ViewDistanceChunks = 1,
        };
        config.Rules.CreatureAbundance = AlienActivity.Off;
        var server = new SvGameServer(config, _content, new LoopbackServerTransport(new LoopbackLink()), repo);
        if (given is not null)
        {
            server.GivenLandmarkSource = _ =>
            {
                var (padX, _, padZ) = server.LandingPadForTest(0);
                return new List<SvGameServer.GivenLandmarkPlace> { new(given, new GivenSeat(padX + 160, padZ + 40)) };
            };
        }

        server.Start();
        return server;
    }
}
