// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Concurrent;
using System.Numerics;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Client.Film;
using BlocksBeyondTheStars.Client.Showcase;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The baked landscape of the first-start film (<c>client/FilmSet/shore.bytes</c>, #4770): every block it names exists or is replaced by
/// one of its sort, its planned cameras stand free and never see its edge on any screen, and only the desktop carries it.
/// </summary>
public sealed class FilmSetTests
{
    internal static readonly Lazy<GameContent> Content = new(() => TestContent.Shared);
    private static readonly Lazy<FilmSet> Shore = new(() => FilmSetFile.Read(File.ReadAllBytes(Repo("client", FilmSet.SourceFolder, FilmSet.FileName))));
    internal static FilmSet Set => Shore.Value;

    internal static readonly Lazy<FilmFraming> Full = new(() => Framing(small: false)), Small = new(() => Framing(small: true));

    private static readonly Lazy<FarTerrainSource> Land = new(() => FarTerrainSource.Create(Content.Value, Shore.Value.World.Seed, new FarTerrainWorldInfo
    {
        WorldId = 1,
        LocationId = Shore.Value.World.BodyId,
        PlanetType = Shore.Value.World.PlanetType,
        Circumference = Shore.Value.World.Circumference,
        ContinentsEnabled = ShowcaseMotif.Continents,
        TerrainGeneration = Shore.Value.World.TerrainGeneration,
        StartBody = true,
    })!);

    private static readonly ConcurrentDictionary<(int X, int Z), int> Heights = new();

    private static string Repo(params string[] parts) => Path.Combine(new[] { ClientTestPaths.RepoRoot() }.Concat(parts).ToArray());

    private static FilmFraming Framing(bool small)
        => new(new FilmSetBlocks(Shore.Value, Content.Value, small), (x, z) => Heights.GetOrAdd((x, z), at => Land.Value.GroundHeight(at.X, at.Z)));

    private static FilmFrame Frame(FilmView view) => new(view.Pose.Eye, view.Pose.Aim, view.Pose.Lens, null, Vector3.UnitZ, 0f);

    [Fact]
    public void EveryBlock_OfTheShippedSet_Exists()
    {
        var blocks = new FilmSetBlocks(Shore.Value, Content.Value);
        Assert.True(blocks.Missing.Count == 0, "Gone from data/blocks.json: " + string.Join(", ", blocks.Missing)
            + ". The film still plays, with other blocks in their place; bake it again (docs/developer/INTRO_FILM_SET.md).");
    }

    [Fact]
    public void Set_IsAPieceOfTheShowcasePlanet_WithATown()
    {
        var world = Shore.Value.World;
        Assert.Equal((ShowcaseMotif.WorldSeed, ShowcaseMotif.BodyId, ShowcaseMotif.PlanetType, ShowcaseMotif.FloraKey), (world.Seed, world.BodyId, world.PlanetType, world.FloraKey));
        Assert.Equal(FilmViews.TownSteps, Shore.Value.TownSteps);
        Assert.All(Enumerable.Range(1, FilmViews.TownSteps), step => Assert.Contains(Shore.Value.Town, c => c.Step == step));
    }

    [Theory]
    [InlineData("tree_leaves_gone", "tree_leaves")]
    [InlineData("some_petals", "tree_leaves")]
    [InlineData("old_log", "wood_log")]
    [InlineData("oak_planks", "wood_log")]
    [InlineData("deep_water", "water")]
    [InlineData("flora_gone", "")]
    [InlineData("a_new_kind_of_wall", "stone")]
    public void AMissingBlock_IsReplacedByOneOfItsSort(string key, string stand)
    {
        Assert.Equal(stand, FilmSetBlocks.Replacement(key));
        Assert.True(stand.Length == 0 || Content.Value.GetBlock(stand) != null, $"{stand} must exist: it stands in for others");
    }

    [Fact]
    public void ASetWithUnknownBlocks_StillFillsAWorld()
    {
        var set = Tiny("a_new_kind_of_wall", "flora_gone");
        var blocks = new FilmSetBlocks(set, Content.Value);
        var world = new ClientWorld();
        blocks.Fill(world);
        Assert.Equal(new[] { "a_new_kind_of_wall", "flora_gone" }, blocks.Missing);
        Assert.True(world.TryGetChunk(new ChunkCoord(0, 0, 0), out var chunk));
        Assert.Equal(Content.Value.GetBlock("stone")!.NumericId, chunk!.Get(3, 0, 3));
        Assert.True(chunk.Get(3, 1, 3).IsAir);
    }

    [Fact]
    public void File_KeepsEverything_AndRefusesWhatIsDamaged()
    {
        var set = Tiny("stone", "flora_moss");
        byte[] bytes = FilmSetFile.Write(set);
        var again = FilmSetFile.Read(bytes);
        Assert.Equal(bytes, FilmSetFile.Write(again));
        Assert.Equal(set.Keys, again.Keys);
        Assert.Equal(set.World.CloudTopY, again.World.CloudTopY);
        Assert.Equal(7, again.Chunks[0].Looks[5].Shape);
        Assert.Equal((2, 3), (again.Town[0].Step, again.Town[0].Look.Glow));

        Assert.Throws<InvalidDataException>(() => FilmSetFile.Read(Array.Empty<byte>()));
        Assert.Throws<InvalidDataException>(() => FilmSetFile.Read(bytes[..(bytes.Length / 2)]));
        bytes[4]++;
        Assert.Throws<InvalidDataException>(() => FilmSetFile.Read(bytes));
    }

    [Fact]
    public void Town_StandsStepByStep_AndGoesAgain()
    {
        var blocks = new FilmSetBlocks(Shore.Value, Content.Value);
        var world = new ClientWorld();
        world.SetCircumference(Shore.Value.World.Circumference);
        blocks.Fill(world);
        var lamp = Shore.Value.Town.First(c => c.Step == FilmViews.TownSteps);
        var coord = WorldConstants.WorldToChunk(lamp.At);
        ushort bare = At(world, lamp.At);
        blocks.FillTown(world, coord, FilmViews.TownSteps - 1);
        ushort dark = At(world, lamp.At);
        blocks.FillTown(world, coord, FilmViews.TownSteps);
        ushort lit = At(world, lamp.At);
        blocks.FillTown(world, coord, FilmSetBlocks.NoTown);
        Assert.Equal(bare, At(world, lamp.At));
        Assert.Equal(Content.Value.GetBlock(Shore.Value.Keys[lamp.Key])!.NumericId.Value, lit);
        Assert.Equal(Shore.Value.Keys[lamp.Dark].Length == 0 ? 0 : Content.Value.GetBlock(Shore.Value.Keys[lamp.Dark])!.NumericId.Value, dark);
        Assert.Contains(coord, blocks.LightsOf(FilmViews.TownSteps));

        // A window's deep dye belongs to its light: before that it is plain glass.
        var pane = Shore.Value.Town.First(c => c.Look.Glow != 0 && Shore.Value.Keys[c.Dark] == "glass");
        var home = WorldConstants.WorldToChunk(pane.At);
        blocks.FillTown(world, home, pane.Step - 1);
        Assert.Equal((0, 0), world.GetModifier(pane.At.X, pane.At.Y, pane.At.Z));
        blocks.FillTown(world, home, pane.Step);
        Assert.Equal((pane.Look.Tint, pane.Look.Glow), world.GetModifier(pane.At.X, pane.At.Y, pane.At.Z));
    }

    public static IEnumerable<object[]> Views()
        => Enumerable.Range(0, FilmViews.All.Count).SelectMany(i => new[] { new object[] { i, false }, new object[] { i, true } });

    [Theory]
    [MemberData(nameof(Views))]
    public void ACamera_StandsFree_AndNeverSeesTheEdgeOfTheSet(int index, bool small)
    {
        var view = FilmViews.All[index];
        var framing = small ? Small.Value : Full.Value;
        foreach (float aspect in new[] { 4f / 3f, 21f / 9f })
        {
            var seen = framing.Look(Frame(view), aspect, view.Town, columns: 48);
            string name = $"{view.Shot} #{index} {(small ? "small" : "full")} {aspect:0.00}: {seen}";
            Assert.True(seen.Inside == FilmCellKind.Air, name);
            Assert.False(seen.EdgeSeen(small ? FilmViews.SmallReach : FilmViews.Reach), name);
            Assert.True(seen.Nearest > 1.2f, name);
        }
    }

    [Fact]
    public void Shots_ShowWhatTheyAreFor()
    {
        var full = Full.Value;
        var shore = FilmViews.All.Where(v => v.Shot == "shore").Select(v => full.Look(Frame(v))).ToList();
        Assert.True(shore[0].Leaves > 0.2f && shore[0].NearestKind == FilmCellKind.Leaves, $"The shot starts behind leaves: {shore[0]}");
        Assert.True(shore[^1].Sky > 0.3f && shore[^1].Sea > 0.07f && shore[^1].Leaves > 0.05f && shore[^1].Nearest > 5f, $"and ends above them: {shore[^1]}");

        var meadow = full.Look(Frame(FilmViews.All.First(v => v.Shot == "meadow")));
        Assert.True(meadow.Sea > 0.1f && meadow.Sky > 0.18f && meadow.Land + meadow.Plants > 0.1f, $"{meadow}");

        var town = full.Look(Frame(FilmViews.All.First(v => v.Town)), town: true);
        Assert.True(town.Town > 0.05f && town.Sea > 0.2f && town.Sky > 0.25f, $"{town}");
        Assert.Equal(0f, full.Look(Frame(FilmViews.All.First(v => v.Town)), town: false).Town);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NothingThatGrows_HangsInTheAir(bool town)
    {
        // Where the town took a trunk away, its crown has to go as well. What reaches the end of the set counts as held.
        var set = Shore.Value;
        var chunks = set.Chunks.ToDictionary(c => c.Coord, c => c.Cells);
        var built = town ? set.Town.ToDictionary(c => c.At, c => c.Key) : new Dictionary<Vector3i, ushort>();
        string? At(Vector3i at)
            => built.TryGetValue(at, out ushort own) ? set.Keys[own]
                : chunks.TryGetValue(WorldConstants.WorldToChunk(at), out var cells) ? set.Keys[cells[WorldConstants.LocalIndex(at.X & 15, at.Y & 15, at.Z & 15)]]
                : null;
        static bool Grows(string? key) => key is { Length: > 0 } && (key.Contains("leaves", StringComparison.Ordinal) || key.Contains("leaf", StringComparison.Ordinal)
            || key.Contains("log", StringComparison.Ordinal) || key.Contains("petals", StringComparison.Ordinal) || key.StartsWith("flora_", StringComparison.Ordinal));

        var seen = new HashSet<Vector3i>();
        var loose = new List<string>();
        foreach (var chunk in set.Chunks.Where(c => c.Use.HasFlag(FilmChunkUse.Full)))
        {
            for (int i = 0; i < WorldConstants.BlocksPerChunk; i++)
            {
                var at = new Vector3i((chunk.Coord.X * 16) + (i & 15), (chunk.Coord.Y * 16) + ((i >> 4) & 15), (chunk.Coord.Z * 16) + (i >> 8));
                if (!Grows(At(at)) || !seen.Add(at))
                {
                    continue;
                }

                bool held = false;
                int size = 0;
                var open = new Queue<Vector3i>(new[] { at });
                while (open.TryDequeue(out var cell))
                {
                    size++;
                    for (int n = 0; n < 27; n++)
                    {
                        var next = new Vector3i(cell.X + (n % 3) - 1, cell.Y + (n / 3 % 3) - 1, cell.Z + (n / 9) - 1);
                        string? key = At(next);
                        held |= key is null || (key.Length > 0 && !Grows(key));
                        if (Grows(key) && seen.Add(next))
                        {
                            open.Enqueue(next);
                        }
                    }
                }

                if (!held)
                {
                    loose.Add($"{size} of {At(at)} at {at}");
                }
            }
        }

        Assert.True(loose.Count == 0, string.Join("; ", loose));
    }

    [Fact]
    public void TheAnimal_StandsOnTheGround_InTheLowerHalfOfItsPicture()
    {
        var full = Full.Value;
        var (at, frame) = (FilmViews.Animal, Frame(FilmViews.All.First(v => v.Shot == "meadow")));
        Assert.Equal(FilmCellKind.Ground, full.KindAt(at - new Vector3(0f, 0.5f, 0f)));
        Assert.True(full.KindAt(at + new Vector3(0f, 0.5f, 0f)) is FilmCellKind.Air or FilmCellKind.Plant);
        var body = at + new Vector3(0f, 1.2f, 0f);
        var hit = full.Between(frame.Eye, body);
        Assert.True(hit.Kind is FilmCellKind.Air or FilmCellKind.Plant, $"{hit.Kind} after {hit.Distance:0.0} blocks hides it");
        var (x, y, _) = FilmLens.Project(frame, body);
        Assert.True(Math.Abs(x) < 1f && y is > -0.8f and < 0f, $"at {x:0.00} {y:0.00}");
    }

    [Fact]
    public void Landing_IsFlat_Free_AndInFrontOfTheLowSun()
    {
        var full = Full.Value;
        var at = FilmViews.Landing;
        for (int x = -5; x <= 5; x += 2)
        {
            for (int z = -7; z <= 7; z += 2)
            {
                var ground = full.Cast(at + new Vector3(x, 12f, z), -Vector3.UnitY);
                float gap = ground.Distance + (ground.Kind == FilmCellKind.Plant ? 1f : 0f) - 12f - IntroFilm.ShipHalf.Y; // between the hull and the ground
                Assert.True(ground.Kind is FilmCellKind.Ground or FilmCellKind.Plant && gap <= 2.1f && gap >= (Math.Abs(x) < 5 ? -0.1f : -1.1f), $"{x},{z}: {ground.Kind} {gap:0.0}");
            }
        }

        var eye = FilmViews.All.First(v => v.Shot == "landing").Pose.Eye;
        foreach (float y in new[] { -2.4f, 0f, 3f })
        {
            var hit = full.Between(eye, at + new Vector3(0f, y, 0f)); // a blade of grass may stand in the way, a dune may not
            Assert.True(hit.Kind is FilmCellKind.Air or FilmCellKind.Plant, $"{y}: {hit.Kind} after {hit.Distance:0.0} blocks");
        }

        Assert.Equal(FilmCellKind.Air, full.Cast(eye, FilmLens.Way(FilmViews.SunriseYaw, 9f)).Kind); // the sun is not behind a tree
    }

    [Fact]
    public void TheWatersEdge_IsWhereTheFarLandPutsIt()
    {
        // The far land grows from today's generator, the set from the one it was baked with: at the seam they must agree.
        var blocks = new FilmSetBlocks(Shore.Value, Content.Value);
        int checkedColumns = 0, off = 0;
        foreach (var chunk in Shore.Value.Chunks.Where(c => c.Use.HasFlag(FilmChunkUse.Full)).GroupBy(c => (c.Coord.X, c.Coord.Z)))
        {
            int x = (chunk.Key.X * 16) + 8, z = (chunk.Key.Z * 16) + 8, y = Land.Value.GroundHeight(x, z);
            checkedColumns++;
            off += blocks.KindAt(x, y, z, false) == FilmCellKind.Ground && blocks.KindAt(x, y + 1, z, false) != FilmCellKind.Ground ? 0 : 1;
        }

        Assert.True(off < checkedColumns / 10, $"{off} of {checkedColumns} columns stand at another height");
    }

    [Fact]
    public void Set_IsCopiedForTheDesktop_AndKeptOutOfTheBrowserBuild()
    {
        Assert.InRange(new FileInfo(Repo("client", FilmSet.SourceFolder, FilmSet.FileName)).Length, 50_000, 700_000);
        string windows = File.ReadAllText(Repo("scripts", "sync-client-libs.ps1")), linux = File.ReadAllText(Repo("scripts", "sync-client-libs.sh"));
        Assert.Contains($"client/{FilmSet.SourceFolder}/*.bytes", windows, StringComparison.Ordinal);
        Assert.Contains($"client/{FilmSet.SourceFolder}/\"*.bytes", linux, StringComparison.Ordinal);
        Assert.Contains($"StreamingAssets/{FilmSet.StreamingFolder}", windows, StringComparison.Ordinal);
        Assert.Contains($"StreamingAssets/{FilmSet.StreamingFolder}", linux, StringComparison.Ordinal);
        string build = File.ReadAllText(Repo("client", "Assets", "BlocksBeyondTheStars", "Editor", "BuildScript.cs"));
        Assert.Contains("                StripFilmSetFromWebGLOutput(outDir);", build, StringComparison.Ordinal);
        Assert.Contains($"StripFromWebGLOutput(outDir, \"{FilmSet.StreamingFolder}\"", build, StringComparison.Ordinal);
    }

    private static ushort At(ClientWorld world, Vector3i at)
        => world.TryGetChunk(WorldConstants.WorldToChunk(at), out var chunk) ? chunk!.Get(at.X & 15, at.Y & 15, at.Z & 15).Value : (ushort)0;

    /// <summary>One chunk: a floor of the first block, one cell of the second on it, and a lamp of the first as the town.</summary>
    private static FilmSet Tiny(string floor, string growth)
    {
        var cells = new ushort[WorldConstants.BlocksPerChunk];
        for (int i = 0; i < 256; i++)
        {
            cells[WorldConstants.LocalIndex(i % 16, 0, i / 16)] = 1;
        }

        cells[WorldConstants.LocalIndex(3, 1, 3)] = 2;
        var looks = new SortedDictionary<int, FilmCellLook> { [5] = new FilmCellLook(7, 0x112233, 0) };
        var world = new FilmWorld { Seed = 5, BodyId = "b", Circumference = 6080, SeaLevel = 4, CloudTopY = 210f };
        return new FilmSet(world, new[] { string.Empty, floor, growth }, new[] { new FilmChunk(new ChunkCoord(0, 0, 0), FilmChunkUse.Full, cells, looks) },
            new[] { new FilmTownCell(new Vector3i(1, 1, 1), 1, 0, 2, new FilmCellLook(0, 0, 3)) });
    }
}
