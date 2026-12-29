// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.IO.Compression;
using System.Text.Json.Nodes;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The refined look on the server (#4819): a save from before it never sees it, a new world carries it at every kind of place
/// and is the same world however it was loaded and after a restart.</summary>
public sealed class RefinedOldWorldTests
{
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    // ------------------------------------------------------------------ old saves

    /// <summary>The generators ask a profile wherever they would refine something, and the rail halls ask whether one stands in: an old
    /// world that is the same with every profile emptied, and never asked for one, is built as it always was. What that is, is pinned
    /// cell by cell in <see cref="StructurePlacementGoldenTests"/>.</summary>
    [Fact]
    public void AnOldSave_NeverAsksForTheLook_NeitherWhereItStandsNorWhereItBuildsLater()
    {
        int asked = 0;
        using var known = Arena(Refined - 1);
        string body = Moon(known);
        Assert.True(known.Server.VisitBodyForTest(body));
        using var emptied = Arena(Refined - 1);
        WithLook(Empty, () => Assert.True(emptied.Server.VisitBodyForTest(Moon(emptied))));
        WorldLoadArena.AssertSame(known.Look(body), emptied.Look(body));

        // The next start of the server: a body it knows, one nobody has been to, and what an admin sets down there.
        var stood = Edits(known, body);
        var records = Records(known, body);
        known.Server.Stop();
        using var again = Arena(Refined - 1, known);
        WithLook(Empty, () =>
        {
            Assert.True(again.Server.VisitBodyForTest(Moon(again)));
            Assert.Equal(stood, Edits(again, body));
            Assert.Equal(records, Records(again, body));
            Assert.True(again.Server.VisitBodyForTest(Moon(again, 1)));
            SetDownGiants(again);
        });
        Assert.Equal(0, asked);
        Assert.DoesNotContain(again.Server.Metadata.Placements, r => r.KitLayout.Contains(Pin, StringComparison.Ordinal));

        LookProfile Empty(LookProfile profile)
        {
            asked++;
            return new LookProfile();
        }
    }

    // ------------------------------------------------------------------ new worlds

    [Fact]
    public void ANewWorld_IsTheSame_AtOnce_InPieces_AndAfterARestart()
    {
        using var atOnce = Arena(Refined);
        string body = Moon(atOnce);
        Assert.True(atOnce.Server.VisitBodyForTest(body));
        using var inPieces = Arena(Refined);
        inPieces.CutEverywhere(tickMs: 5);
        inPieces.LoadInSteps(Moon(inPieces), inPieces.Server.AddLocalPlayer("Ada"));
        WorldLoadArena.AssertSame(atOnce.Look(body), inPieces.Look(body));

        SetDownGiants(atOnce);
        var before = atOnce.Server.ResidentWorldForTest(body)!;
        var stood = Edits(atOnce, body);
        var records = Records(atOnce, body);
        atOnce.Server.Stop();
        using var restarted = Arena(Refined, atOnce);
        Assert.True(restarted.Server.VisitBodyForTest(Moon(restarted)));
        var after = restarted.Server.ResidentWorldForTest(body)!;
        Assert.Equal(stood, Edits(restarted, body));
        Assert.Equal(records, Records(restarted, body));
        Assert.Equal(Grounds(before), Grounds(after)); // where nobody lands or builds
        Assert.Equal(before.Doors.Select(d => (d.Kind, d.Pos, d.AxisX, d.Width)), after.Doors.Select(d => (d.Kind, d.Pos, d.AxisX, d.Width)));
        Assert.Equal(before.Npcs.Select(n => (n.Role, n.Home)), after.Npcs.Select(n => (n.Role, n.Home)));

        // The giants remember that they were built with their look, and are laid out without it from then on: nothing of theirs moves.
        var giants = Giants(before);
        Assert.True(giants.Count >= 4);
        Assert.Equal(giants.Count, restarted.Server.Metadata.Placements.Count(r => r.LocationId == body && r.KitLayout.Contains(Pin, StringComparison.Ordinal)));
        Assert.All(giants.Zip(Giants(after)), pair =>
        {
            Assert.Equal((pair.First.Key, pair.First.Origin, pair.First.Max), (pair.Second.Key, pair.Second.Origin, pair.Second.Max));
            Assert.Equal(pair.First.Structure.Markers.Select(m => (m.Type, m.LocalPos)), pair.Second.Structure.Markers.Select(m => (m.Type, m.LocalPos)));
        });
    }

    /// <summary>A world built with its look beside the same world built with every profile emptied: each kind of place differs, inside its
    /// own ground and as well protected as before, and nobody lives or stands anywhere else.</summary>
    [Theory]
    [InlineData("moon", "settlement intercity ruin rail_ruin banditcamp lodge monument factory")]
    [InlineData("varied", "settlement lodge outpost")]
    [InlineData("observatory", "vault unique_site")]
    [InlineData("sounder_world", "sounder_site")]
    [InlineData("labyrinth", "intercity ruin")] // and the labyrinth itself, one of the giants
    public void EveryKindOfPlace_CarriesItsLook_OnItsOwnGround(string where, string kinds)
    {
        using var world = Arena(Refined);
        string body = Visit(world, where);
        using var bare = Arena(Refined);
        WithLook(_ => new LookProfile(), () => Visit(bare, where));
        LoadedWorld seen = world.Server.ResidentWorldForTest(body)!, plain = bare.Server.ResidentWorldForTest(body)!;
        Assert.Equal(plain.Footprints.Entries, seen.Footprints.Entries);
        Assert.Equal(plain.Npcs.Select(n => (n.Role, n.Home)), seen.Npcs.Select(n => (n.Role, n.Home)));

        var refined = new Dictionary<StructureFootprints.Footprint, bool>(); // … and whether nobody may break any of it
        Dictionary<Vector3i, (int Block, int Shape)> with = Edits(world, body), without = Edits(bare, body);
        foreach (var at in with.Keys.Union(without.Keys).Where(at => with.GetValueOrDefault(at) != without.GetValueOrDefault(at)))
        {
            var print = GroundOf(seen, at);
            Assert.True(print is not null, $"the look at {at} lies on nobody's ground");
            bool guarded = world.Server.BreakProtectedForTest(at, "somebody");
            Assert.True(guarded || !bare.Server.BreakProtectedForTest(at, "somebody"), $"{print} lost its guard at {at}");
            refined[print.Value] = guarded && refined.GetValueOrDefault(print.Value, true);
        }

        Assert.Empty(kinds.Split(' ').Except(refined.Keys.Select(place => place.Kind)));
        Assert.All(refined.Where(place => place.Key.Kind is StructureTypeRules.Lodge or StructureTypeRules.Outpost), place => Assert.True(place.Value));
        Assert.True(where != "moon" || refined.Any(place => place.Key.Kind == StructureTypeRules.Settlement && place.Value));
        Assert.All(Giants(seen), giant => AssertStandsAsBuilt(seen, giant));
        Assert.Contains(Giants(seen).Zip(Giants(plain)), pair => !Shaped(pair.First).SequenceEqual(Shaped(pair.Second)));
        Assert.Equal(where == "labyrinth", seen.CivilizationSites.Count > 0);
    }

    /// <summary>The core chamber is built when the story gets there, perhaps years after the save began.</summary>
    [Theory]
    [InlineData(Refined - 1, false)]
    [InlineData(Refined, true)]
    public void TheCoreChamber_FollowsTheSave(int generation, bool refined)
    {
        var shaped = new int[2];
        var centre = new Vector3i[2];
        for (int i = 0; i < 2; i++)
        {
            using var arena = new WorldLoadArena(c => c.Lean().World.TerrainGeneration = generation);
            WithLook(i == 0 ? null : _ => new LookProfile(), () => centre[i] = arena.Server.LoadGuardianCoreForTest());
            shaped[i] = Edits(arena, arena.Server.World.LocationId).Values.Count(cell => cell.Shape != 0);
        }

        Assert.Equal(centre[0], centre[1]);
        Assert.Equal(refined, shaped[0] > shaped[1]);
    }

    // ------------------------------------------------------------------ helpers

    private const string Pin = SvGameServer.LandmarkLookPin + "=1";

    /// <summary>A server that places everything there is, new or on the save of another one.</summary>
    private static WorldLoadArena Arena(int generation, WorldLoadArena? saveOf = null)
        => new(c =>
        {
            c.Seed = 5; // people live on the first temperate moon
            c.World.SettlementTemplateUse = Frequency.Frequent;
            c.World.TerrainGeneration = generation;
            c.IntercityRailChance = c.RailRuinChance = c.LandmarkChance = c.SpsTowerChance = 1;
        }, (MemoryWorldRepository?)saveOf?.Repo);

    private static string Moon(WorldLoadArena arena, int index = 0) => arena.Calculated(arena.Body(CelestialKind.Moon, "varied", index));

    private static string Visit(WorldLoadArena arena, string where)
    {
        string body = where switch
        {
            "moon" => Moon(arena),
            "observatory" => arena.Server.UniqueSiteBodyForTest(SvGameServer.ObservatorySiteKey)!,
            "labyrinth" => arena.Server.CivilizationHomesForTest["labyrinth_builders"].First(home => home != arena.Home),
            _ => arena.Calculated(arena.Body(CelestialKind.Planet, where)),
        };
        Assert.True(arena.Server.VisitBodyForTest(body));
        return body;
    }

    /// <summary>Runs with another choice of profiles; the switch belongs to this thread.</summary>
    private static void WithLook(Func<LookProfile, LookProfile>? swap, Action run)
    {
        LookProfiles.Swap = swap;
        try
        {
            run();
        }
        finally
        {
            LookProfiles.Swap = null;
        }
    }

    /// <summary>What an admin can set down on the active world: a standing giant, a fallen one, a guide tower.</summary>
    private static void SetDownGiants(WorldLoadArena arena)
    {
        var content = TestContent.Shared;
        foreach (bool fallen in new[] { false, true })
        {
            var template = content.Landmarks.Where(t => !t.IsSource && LandmarkRules.IsRuin(t) == fallen && t.Width < 60 && t.Length < 60)
                .MaxBy(t => t.Cells.Count)!;
            Assert.NotNull(arena.Server.ForceLandmark(template, new Vector3i(fallen ? 900 : 600, 0, 300)));
        }

        arena.Server.ForceSpsTower(content.SpsTowers[0], new Vector3i(1200, 0, 300));
    }

    private static Dictionary<Vector3i, (int Block, int Shape)> Edits(WorldLoadArena arena, string body)
    {
        using var packed = new GZipStream(new MemoryStream(((MemoryWorldRepository)arena.Repo).ExportSnapshotBlob()), CompressionMode.Decompress);
        return JsonNode.Parse(packed)!["BlockEdits"]!.AsArray()
            .Where(row => (string)row!["Planet"]! == body)
            .ToDictionary(row => new Vector3i((int)row!["X"]!, (int)row["Y"]!, (int)row["Z"]!), row => ((int)row!["Block"]!, (int)row["Shape"]!));
    }

    private static List<string> Records(WorldLoadArena arena, string body)
        => arena.Server.Metadata.Placements.Where(r => r.LocationId == body).Select(WorldDump.Text).Order(StringComparer.Ordinal).ToList();

    /// <summary>Every registered box, without its place in the list: what an admin set down comes earlier after a restart.</summary>
    private static List<string> Grounds(LoadedWorld world)
        => world.Footprints.Entries.Select(e => $"{e.Kind} {e.Cx} {e.Cz} {e.Hw} {e.Hl} {e.Margin} {e.Guard}").Order(StringComparer.Ordinal).ToList();

    /// <summary>The place whose box holds a column, its edges included.</summary>
    private static StructureFootprints.Footprint? GroundOf(LoadedWorld world, Vector3i at)
    {
        int around = world.World.Circumference;
        return world.Footprints.Covering(at.X, at.Z) ?? world.Footprints.Entries.Where(e => Math.Abs(WorldConstants.WrapDeltaX(at.X - e.Cx, around)) <= e.Hw
            && Math.Abs(at.Z - e.Cz) <= e.Hl).Cast<StructureFootprints.Footprint?>().FirstOrDefault();
    }

    private static List<SvGameServer.LandmarkInstance> Giants(LoadedWorld world)
        => world.Landmarks.Concat(world.CivilizationSites).Concat(world.SpsTowers).ToList();

    private static List<(Vector3i Local, ushort Block, int Shape)> Shaped(SvGameServer.LandmarkInstance giant)
    {
        var (s, cells) = (giant.Structure, new List<(Vector3i, ushort, int)>());
        for (int x = 0; x < s.Width; x++)
        {
            for (int y = 0; y < s.Height; y++)
            {
                for (int z = 0; z < s.Length; z++)
                {
                    if (s.GetShape(x, y, z) is var shape and not 0)
                    {
                        cells.Add((new Vector3i(x, y, z), s.Get(x, y, z), shape));
                    }
                }
            }
        }

        return cells;
    }

    /// <summary>The blocks of a giant lie in the world as one piece, not as edits: some of its shaped cells, looked up there.</summary>
    private static void AssertStandsAsBuilt(LoadedWorld world, SvGameServer.LandmarkInstance giant)
    {
        foreach (var (local, block, shape) in Shaped(giant).Where((_, i) => i % 41 == 0).Take(60))
        {
            var at = WorldConstants.CanonicalBlock(giant.Cell(local), world.World.Circumference);
            Assert.Equal((block, shape), (world.World.GetBlock(at).Value, world.World.GetShape(at)));
        }
    }
}
