// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using BlocksBeyondTheStars.Networking.Transport;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The grown structure-template pools (#1115): four settlement and four station layouts, per-planet-type
/// restriction, and — the load-safety half — template PINNING: a stamped instance replays its exact
/// template forever, and structures from before pinning existed replay against ONLY the legacy pool,
/// which reproduces the old selection stream draw-for-draw. A bigger pool must never morph an existing
/// world's layout under its stamped blocks.
/// </summary>
public sealed class StructureTemplatePoolTests : IDisposable
{
    private static readonly string[] KnownMarkers =
    {
        "vendor", "mission_board", "hangar", "heal_tank", "quarters", "npc", "spawn", "loot",
        "door_slide", "door_hinge", "data_terminal", "bandit_stash", "relic_cache", "chest", "module",
        "greenhouse", "room", // room = furnish this floor procedurally (#1828)
        "cabin", "lounge", "door_energy", // #1874: one resident sleeps here / the crew's evening seats / the airtight door
        "tavern", "workshop", "guard_post", // #1885: the innkeeper's and the craftsman's posts, the G.D.S. guardians
        "doctor", "grocer", "arms_dealer", "sage", "tamer", "blockfarmer", "streamer", "reporter", // 2026-09: profession posts
        "rail_dealer", // #2113: the monorail's dealer at the depot
        "entrance", // #3585: the road side of a module without a door (fields, gardens, pens)
        "sps_console", "sps_lamp", "sps_tank", "sps_guard_post", // #3893: a guide tower's relay console, lamps, tank and guard post box
        // #3864/#3867/#3869, the lively places: a child's small bed, a chimney's smoke, a bench, a market stall's customer
        // side, and a room's own sound (a station's laboratory and observatory)
        "child", "chimney", "bench", "stall", "sound",
        CityLandingFields.Marker, // #4190: a spaceport's landing fields
        "mayor", "pharmacist", "mechanic", "clock", // #4223: the city buildings' keepers and the clock tower's dials
        "police_officer", // #4480: the police station's keeper
        "waiter", // #4593: the restaurant's keeper
        "cyborg_trader", // #4619: the implant shop's keeper
        "teacher", "pupil", "schoolyard", "scrap_dealer", "firefighter", // #4682-#4684: school, scrapyard and fire station
        "training", // #4376: a training Guardian's post in a station's training room
        "sign", // #4220: the door sign of a city building in an Earth district (a rolled city's baker adds its own)
    };

    private readonly string _root;
    private readonly GameContent _content;

    public StructureTemplatePoolTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bbts_tmplpool_" + Guid.NewGuid().ToString("N"));
        _content = TestContent.Shared;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_root, recursive: true); } catch { /* best-effort temp cleanup */ }
    }

    [Fact]
    public void Pools_CarryTheNewTemplates_AndEveryCellResolves()
    {
        Assert.True(_content.SettlementTemplates.Count >= 4, "settlement pool should hold river_hamlet + 3 new");
        Assert.True(_content.StationTemplates.Count >= 4, "station pool should hold hub_outpost + 3 new");

        // Tier coverage: a rolled tier should have a real chance of a template on both sides.
        foreach (var tier in new[] { "hamlet", "village", "town" })
        {
            Assert.Contains(_content.SettlementTemplates, t => t.Tier == tier);
        }

        foreach (var tier in new[] { "small", "medium", "large" })
        {
            Assert.Contains(_content.StationTemplates, t => t.Tier == tier);
        }

        // Exactly ONE legacy template per pool — the frozen pre-#1115 selection universe.
        Assert.Equal("river_hamlet", Assert.Single(_content.SettlementTemplates.Where(t => t.LegacyPool)).Key);
        Assert.Equal("hub_outpost", Assert.Single(_content.StationTemplates.Where(t => t.LegacyPool)).Key);

        foreach (var t in _content.SettlementTemplates.Concat(_content.StationTemplates))
        {
            Assert.True(t.Cells.Count > 0, t.Key + " has no cells");
            foreach (var c in t.Cells)
            {
                if (c.Kind == "marker")
                {
                    Assert.Contains(c.Id, KnownMarkers);
                }
                else
                {
                    // a typo'd block key must fail loudly here; a material token (#1885) resolves at stamp time
                    Assert.True(MaterialTokens.IsToken(c.Id) || _content.GetBlock(c.Id) != null, $"{t.Key}: unknown block '{c.Id}'");
                }
            }
        }
    }

    [Fact]
    public void LegacyOnlyPick_ReturnsExactlyThePreExpansionUniverse()
    {
        var rng = new Random(1);
        for (int i = 0; i < 20; i++)
        {
            Assert.Equal("river_hamlet", _content.PickSettlementTemplate("village", null, rng, null, legacyOnly: true)!.Key);
            Assert.Null(_content.PickSettlementTemplate("hamlet", null, rng, null, legacyOnly: true));
            Assert.Null(_content.PickSettlementTemplate("town", null, rng, null, legacyOnly: true));
            Assert.Equal("hub_outpost", _content.PickStationTemplate("medium", null, rng, legacyOnly: true)!.Key);
            Assert.Null(_content.PickStationTemplate("small", null, rng, legacyOnly: true));
        }
    }

    [Fact]
    public void PlanetTypeRestriction_FiltersTheStiltHamlet()
    {
        var rng = new Random(7);
        for (int i = 0; i < 60; i++)
        {
            var picked = _content.PickSettlementTemplate("village", null, rng, "desert");
            Assert.NotNull(picked);
            Assert.False(picked!.Key.StartsWith("stilt_hamlet", StringComparison.Ordinal)); // wet-world template never lands in the dunes
        }

        bool seenOnJungle = false;
        for (int i = 0; i < 200 && !seenOnJungle; i++)
        {
            // #1889: new worlds roll the furnished copy; the original stays for the worlds that pinned it
            seenOnJungle = _content.PickSettlementTemplate("village", null, rng, "jungle")?.Key == "stilt_hamlet_home";
        }

        Assert.True(seenOnJungle, "the stilt hamlet should be pickable on its listed worlds");
    }

    [Fact]
    public void StampedTemplate_IsPinned_AndSurvivesARestart()
    {
        // The known hit first (since terrain generation 46 seeds 1..16 hold no whole-template settlement, and every seed
        // tried costs a world boot — the scan took 17 boots and broke the CI's 120-s fast-tier budget); the scan stays behind
        // it should a later generation move the hit.
        foreach (long seed in new long[] { 17 }.Concat(Enumerable.Range(1, 60).Select(i => (long)i).Where(s => s != 17)))
        {
            string world = $"tmplpin_{seed}";
            string pinnedTemplate;
            {
                var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
                var st = new LoopbackServerTransport(new LoopbackLink());
                var config = new ServerConfig { WorldName = world, Seed = seed, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
                config.World.SettlementTemplateUse = Shared.World.Frequency.Frequent; // make hits common for the scan
                var server = new SvGameServer(config, _content, st, repo);
                server.Start();
                using (repo)
                {
                    var rec = server.PlacementRecordsForTest.FirstOrDefault(r =>
                        r.Kind == "settlement" && r.Placed && IsWholeTemplatePin(r.Template));
                    if (rec is null)
                    {
                        server.Stop();
                        continue; // no template settlement on this world — next seed
                    }

                    pinnedTemplate = rec.Template;
                    Assert.NotNull(_content.SettlementTemplateByKey(pinnedTemplate)); // the pin points at a real layout
                    server.Stop();
                }
            }

            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

            // The restart replays the very same template (the pin, not a fresh roll against the pool).
            {
                var repo = new SqliteWorldRepository(new SaveGamePaths(_root, world));
                var st = new LoopbackServerTransport(new LoopbackLink());
                var config = new ServerConfig { WorldName = world, Seed = seed, AutoSaveIntervalMinutes = 9999, PlaceStarterShip = false };
                config.World.SettlementTemplateUse = Shared.World.Frequency.Frequent;
                var server = new SvGameServer(config, _content, st, repo);
                server.Start();
                using (repo)
                {
                    var again = server.PlacementRecordsForTest.First(r =>
                        r.Kind == "settlement" && r.Placed && IsWholeTemplatePin(r.Template));
                    Assert.Equal(pinnedTemplate, again.Template);
                    server.Stop();
                }
            }

            return;
        }

        Assert.Fail("no seed in 1..60 produced a template settlement at Frequent — the pool should make this common");
    }

    /// <summary>Whether a settlement record pins a whole template — neither empty (procedural or legacy) nor the explicit
    /// procedural marker a generation-38 world writes (#3513).</summary>
    private static bool IsWholeTemplatePin(string template)
        => !string.IsNullOrEmpty(template) && template != Shared.State.StructurePlacementRecord.ProceduralTemplate;
}
