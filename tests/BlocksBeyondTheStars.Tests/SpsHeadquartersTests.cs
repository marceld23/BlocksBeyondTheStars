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
using BlocksBeyondTheStars.Tests.Helpers;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #3986: the SPS headquarters in the Amazon — its five pin-only templates, and the <c>guardian_giant</c> template marker:
/// the lying body turns with its landmark exactly, and the great hall stamps one fallen giant record that never wakes and
/// replays after a restart (its body written into the hall's overlay, protected with the hall).
/// </summary>
public sealed class SpsHeadquartersTests : IDisposable
{
    private static readonly string[] Keys =
    {
        "earth_sps_hq_main", "earth_sps_hq_hangar", "earth_sps_hq_servers", "earth_sps_hq_core", "earth_sps_hq_hall",
    };

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_spshq_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort — a still-open SQLite handle on Windows
        }
    }

    [Fact]
    public void TheFiveTemplates_LoadPinOnly_TheHallAndTheCoreProtectedAndIntact_TheRestOpenRuins()
    {
        var content = TestContent.Shared;
        foreach (string key in Keys)
        {
            var t = content.LandmarkByKey(key);
            Assert.NotNull(t);
            Assert.True(t!.PinOnly, key);
            Assert.Empty(LandmarkRules.Problems(t));
            bool sealedPart = key is "earth_sps_hq_hall" or "earth_sps_hq_core";
            Assert.Equal(!sealedPart, LandmarkRules.IsRuin(t));
            Assert.Equal(sealedPart, LandmarkRules.IsProtected(t, byKind: !LandmarkRules.IsRuin(t)));
        }

        Assert.DoesNotContain(content.LandmarksFor(null, "meadowlands", atmosphere: true, inhabited: true),
            t => Keys.Contains(t.Key)); // pin-only: no world rolls them
        var hall = content.LandmarkByKey("earth_sps_hq_hall")!;
        var giant = Assert.Single(hall.Cells, c => c.Kind == "marker" && c.Id == LandmarkRules.GuardianGiantMarker);
        Assert.False(MarkerSettings.Parse(giant.Config).GetBool(LandmarkRules.GuardianGiantWakeSetting)); // it never wakes
        Assert.True(RuinMarkerRules.IsKept(LandmarkRules.GuardianGiantMarker));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AGiantMarker_TurnsWithItsLandmark_CellForCell(int turns)
    {
        var content = TestContent.Shared;
        var t = FloorWithGiant(width: 30, length: 24, facing: 3);
        var unturned = GiantCells(LandmarkGenerator.Build(t, 7, 0, content, "grass"));
        var turned = GiantCells(LandmarkGenerator.Build(t, 7, turns, content, "grass"));

        var expected = unturned.Select(c =>
        {
            var (x, z) = LandmarkGenerator.Turn(c.X, c.Z, t.Width, t.Length, turns);
            return (x, c.Y, z, c.Block);
        }).ToHashSet();
        Assert.Equal(expected.Count, turned.Count);
        Assert.True(expected.SetEquals(turned), $"turn {turns}: the lying body is not the unturned one turned");
    }

    [Fact]
    public void TheGreatHall_StampsOneFallenGiantThatNeverWakes_AndReplaysItAfterARestart()
    {
        var content = TestContent.Shared;
        GuardianGiantRecord giant;
        using (var repo = NewRepo("hall"))
        {
            var server = Start(content, repo, givenHall: true);
            var lm = Assert.Single(server.LandmarksForTest);
            Assert.Equal("earth_sps_hq_hall", lm.Key);
            giant = Assert.Single(server.StampedGuardianGiantsForTest);
            Assert.False(giant.CanWake);
            Assert.Equal(GuardianGiantRecord.Dormant, giant.State);
            Assert.Equal(SvGameServer.LandmarkGiantIndex(SvGameServer.GivenLandmarkIndexBase, 0), giant.Index);
            Assert.Equal(3, giant.Facing); // the template's facing (no turn): its head toward the pedestal, its feet to the gate

            // The body lies in the hall, written with it (lights out), and the hall's protection covers it.
            foreach (var (x, y, z, block) in GuardianGiantBuilder.Cells(giant.X, giant.Y, giant.Z, giant.Seed, giant.Facing, lit: false))
            {
                var cell = WorldConstants.CanonicalBlock(new Vector3i(x, y, z), server.World.Circumference);
                Assert.Equal(content.GetBlock(block)!.NumericId, server.World.GetBlock(cell));
                Assert.True(server.IsProtectedStructureCellForTest(cell), $"giant cell {cell} is not protected");
            }

            server.Stop();
        }

        using (var repo = NewRepo("hall"))
        {
            var again = Start(content, repo, givenHall: false); // the record replays even when no list names the hall
            var replayed = Assert.Single(again.StampedGuardianGiantsForTest);
            Assert.Equal((giant.SiteId, giant.X, giant.Y, giant.Z, giant.Seed, giant.CanWake),
                (replayed.SiteId, replayed.X, replayed.Y, replayed.Z, replayed.Seed, replayed.CanWake));
            again.Stop();
        }
    }

    [Fact]
    public void TheGreatHall_StandsARoundPedestalUnderTheBrokenSphere_AndKeepsTheGiantsBedClear()
    {
        var content = TestContent.Shared;
        var layout = LandmarkGenerator.Build(content.LandmarkByKey("earth_sps_hq_hall")!, 7, 0, content, "grass");
        var s = layout.Structure;
        int g = layout.GroundRow; // the hall's floor row: the pedestal stands on rows g+1 .. g+3

        // Round (#4465): solid all through its disc, but the corners of its square are open floor.
        for (int x = 70; x < 96; x++)
        {
            for (int z = 8; z < 32; z++)
            {
                double r = Math.Sqrt(((x - DrumX) * (x - DrumX)) + ((z - DrumZ) * (z - DrumZ)));
                for (int y = g + 1; y <= g + 3 && r <= DrumR - 0.6; y++)
                {
                    Assert.True(s.Get(x, y, z) != 0, $"the pedestal has a hole at ({x},{y},{z})");
                }
            }
        }

        foreach (var (x, z) in new[] { (75, 12), (90, 12), (75, 27), (90, 27) })
        {
            Assert.Equal(0, s.Get(x, g + 3, z));
        }

        Assert.Equal(0x3E6A8E, s.GetModifier(90, g + 3, 19).Tint); // the Service's blue band on its rim

        // The broken glass sphere sits on its middle: its lower half-shell's cells within 3 of the centre above the drum.
        ushort glass = content.GetBlock("glass")!.NumericId.Value;
        int shell = 0;
        for (int x = 79; x <= 86; x++)
        {
            for (int z = 16; z <= 23; z++)
            {
                for (int y = g + 4; y <= g + 6; y++)
                {
                    shell += s.Get(x, y, z) == glass ? 1 : 0;
                }
            }
        }

        Assert.True(shell >= 20, $"only {shell} glass cells of the sphere on the pedestal");

        // Nothing of the gate's wings, its rubble or the shards lies where the fallen giant's body goes.
        var giant = Assert.Single(s.Markers, m => m.Type == LandmarkRules.GuardianGiantMarker);
        var (minX, minZ, maxX, maxZ) = GuardianGiantBody.LyingFootprint(3);
        for (int x = giant.LocalPos.X + minX; x <= giant.LocalPos.X + maxX; x++)
        {
            for (int z = giant.LocalPos.Z + minZ; z <= giant.LocalPos.Z + maxZ; z++)
            {
                for (int y = g + 1; y <= g + 3; y++)
                {
                    Assert.True(s.Get(x, y, z) == 0, $"({x},{y},{z}) blocks the giant's bed");
                }
            }
        }
    }

    [Fact]
    public void TheGreatHall_AStairLeadsDownToFourRuinedServerRooms_AndTheirChest()
    {
        var content = TestContent.Shared;
        var layout = LandmarkGenerator.Build(content.LandmarkByKey("earth_sps_hq_hall")!, 7, 0, content, "grass");
        var s = layout.Structure;
        int g = layout.GroundRow;
        int cellar = g + 1 - CellarDepth; // the cellar's walk row
        Assert.True(cellar >= 1 && layout.CavityCount > 0, "the hall has no cellar under it");

        // Walk in through the destroyed gate (over its fallen wings), down the stair behind the pedestal, into every room.
        var reached = Walk(layout, content, (0, g + 1, 20));
        Assert.Contains(reached, p => p.Y == g + 4 && Math.Abs(p.X - DrumX) < 5 && Math.Abs(p.Z - DrumZ) < 6); // onto the pedestal
        var chest = Assert.Single(s.Markers, m => m.Type == "chest");
        Assert.Contains((chest.LocalPos.X, chest.LocalPos.Y, chest.LocalPos.Z), reached);
        Assert.Equal(cellar, chest.LocalPos.Y);

        ushort rack = content.GetBlock("server_rack")!.NumericId.Value, lit = content.GetBlock("server_rack_lit")!.NumericId.Value;
        int lights = 0;
        foreach (int x0 in CellarRoomsX)
        {
            Assert.True(reached.Count(p => p.Y == cellar && p.X >= x0 && p.X < x0 + 14) >= 60, $"the room at x {x0} is not reachable");
            int racks = 0;
            for (int x = x0; x < x0 + 14; x++)
            {
                for (int z = 14; z <= 29; z++)
                {
                    for (int y = cellar; y < cellar + 6; y++)
                    {
                        ushort id = s.Get(x, y, z);
                        racks += id == rack || id == lit ? 1 : 0;
                        lights += id == lit ? 1 : 0;
                    }
                }
            }

            Assert.True(racks > 20, $"the room at x {x0} holds no server racks");
        }

        Assert.InRange(lights, 1, 60); // a few last green status lights, dark otherwise
    }

    // ------------------------------------------------------------------------------------------------------------ helpers

    // The great hall as tools/landmarks/earth_sps_hq.py draws it (#4465): the round pedestal's centre and radius, the four
    // server rooms' low x (each 14 wide, z 14..29), and how far the cellar's walk row lies under the hall's.
    private const double DrumX = 82.5, DrumZ = 19.5, DrumR = 7.6;
    private const int CellarDepth = 11;
    private static readonly int[] CellarRoomsX = { 64, 48, 32, 16 };

    /// <summary>Every cell a walker reaches from <paramref name="from"/>: it stands in two free cells over a solid one, steps
    /// up one row (a jump) or down up to three. Underground only a cavity is free (the rest is the planet's rock); a block
    /// counts as solid whatever its shape.</summary>
    private static HashSet<(int X, int Y, int Z)> Walk(LandmarkLayout layout, GameContent content, (int X, int Y, int Z) from)
    {
        var s = layout.Structure;
        bool Free(int x, int y, int z)
        {
            if (!s.InBounds(x, y, z))
            {
                return y >= layout.GroundRow;
            }

            ushort id = s.Get(x, y, z);
            return id == 0 ? y >= layout.GroundRow || layout.IsCavity(x, y, z) : content.BlockById(new BlockId(id)) is { Solid: false };
        }

        bool Stands(int x, int y, int z) => y >= 1 && s.InBounds(x, y, z) && Free(x, y, z) && Free(x, y + 1, z) && !Free(x, y - 1, z);
        var seen = new HashSet<(int X, int Y, int Z)> { from };
        var queue = new Queue<(int X, int Y, int Z)>(seen);
        Assert.True(Stands(from.X, from.Y, from.Z), "the walk's start is no floor");
        while (queue.Count > 0)
        {
            var (x, y, z) = queue.Dequeue();
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                for (int dy = 1; dy >= -3; dy--)
                {
                    var next = (x + dx, y + dy, z + dz);
                    if ((dy < 1 || Free(x, y + 2, z)) && Stands(next.Item1, next.Item2, next.Item3))
                    {
                        if (seen.Add(next))
                        {
                            queue.Enqueue(next);
                        }

                        break; // the first floor from a jump up to a drop down is where the step lands
                    }
                }
            }
        }

        return seen;
    }

    private SqliteWorldRepository NewRepo(string name) => new(new SaveGamePaths(_root, name));

    /// <summary>A meadow world with the rolled landmark and the giants off; with <paramref name="givenHall"/> the great hall
    /// stands at a given seat well away from the first pad.</summary>
    private static SvGameServer Start(GameContent content, SqliteWorldRepository repo, bool givenHall)
    {
        var config = new ServerConfig
        {
            WorldName = "spshq",
            Seed = 20261124,
            StartPlanet = "meadowlands",
            AutoSaveIntervalMinutes = 9999,
            PlaceStarterShip = false,
            PlaceSettlements = false,
            PlaceLandmarks = false,
            PlaceGuardianGiants = false,
        };
        var server = new SvGameServer(config, content, new LoopbackServerTransport(new LoopbackLink()), repo);
        if (givenHall)
        {
            server.GivenLandmarkSource = _ =>
            {
                var (padX, _, padZ) = server.LandingPadForTest(0);
                return new List<SvGameServer.GivenLandmarkPlace> { new("earth_sps_hq_hall", new GivenSeat(padX + 160, padZ + 40)) };
            };
        }

        server.Start();
        return server;
    }

    /// <summary>A flat stone floor with one fallen giant standing on it (template facing <paramref name="facing"/>).</summary>
    private static StructureTemplate FloorWithGiant(int width, int length, int facing)
    {
        var t = new StructureTemplate
        {
            Key = "giant_floor",
            Name = "Giant Floor",
            Landmark = true,
            Ruin = LandmarkRules.RuinNever,
            Width = width,
            Height = 6,
            Length = length,
        };
        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < length; z++)
            {
                t.Cells.Add(new TemplateCell { X = x, Y = 0, Z = z, Kind = "block", Id = "stone" });
            }
        }

        t.Cells.Add(new TemplateCell
        {
            X = 8,
            Y = 1,
            Z = 12,
            Kind = "marker",
            Id = LandmarkRules.GuardianGiantMarker,
            Config = $"{LandmarkRules.GuardianGiantFacingSetting}={facing}",
        });
        return t;
    }

    private static HashSet<(int X, int Y, int Z, string Block)> GiantCells(LandmarkLayout layout)
    {
        var g = Assert.Single(LandmarkGiants.Of(layout));
        return GuardianGiantBuilder.Cells(g.Anchor.X, g.Anchor.Y, g.Anchor.Z, seed: 5, g.Facing, lit: false).ToHashSet();
    }
}
