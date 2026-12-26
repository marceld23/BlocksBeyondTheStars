// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The growth pass on generated worlds (generation 62, <c>WorldGenerator.GrowthGen62</c>): the bundles stand in the middle of the
/// plant groups, on ground that carries them, the same whatever chunk is asked for first, and a hectare (100 × 100 blocks) still
/// gives about the fibre, berries and crystal it gave in generation 61. The stands the groups gather in: <see cref="LandGroupsTests"/>.
/// </summary>
public sealed class GrowthWorldTests
{
    private const int Gen = WorldDescription.GrowthFormsGeneration;
    private const int Size = WorldConstants.ChunkSize;

    private readonly GameContent _content = TestContent.Shared;
    private readonly ITestOutputHelper _output;

    public GrowthWorldTests(ITestOutputHelper output) => _output = output;

    private WorldGenerator Generator(long seed, int generation)
    {
        var gen = new WorldGenerator(seed, _content);
        gen.SetTerrainGeneration(generation);
        return gen;
    }

    private string Key(ushort id) => id == 0 ? "air" : _content.BlockById(new BlockId(id))?.Key ?? id.ToString();

    // --- What a hectare gives ---

    /// <summary>What picking a hectare of dry land bare gives, and how many bundles stand on it.</summary>
    private sealed class Yield
    {
        public double Land, Fibre, Berries, Crystal, Salt;
        public readonly Dictionary<string, double> Bundles = GrowthForms.Keys.ToDictionary(k => k, _ => 0.0);

        public string Line(double ha) => $"fibre {Fibre / ha:0} berries {Berries / ha:0} crystal {Crystal / ha:0.0}";
    }

    /// <summary>Picks everything on the ground of <paramref name="areas"/> × <paramref name="areas"/> areas of one chunk each, spread
    /// over the world: every small plant, every bundle and every loose crystal column. One small area says nothing — plants gather
    /// in thickets.</summary>
    private void Pick(string planetKey, long seed, int generation, int areas, Yield sum)
    {
        var planet = _content.GetPlanet(planetKey)!;
        var gen = Generator(seed, generation);
        gen.SetWorldMode(WorldConstants.Circumference, false, null, "sys1-p" + seed); // a place in a galaxy: its own landscape and roster
        var probe = new WorldProbe(gen, planet);
        for (int a = 0; a < areas * areas; a++)
        {
            int x0 = -2864 + (5760 / areas / Size * Size * (a % areas)), z0 = -1376 + (2816 / areas / Size * Size * (a / areas));
            PickVines(planet, gen, probe, x0, z0, sum);
            for (int i = 0; i < Size * Size; i++)
            {
                int x = x0 + (i % Size), z = z0 + (i / Size), ground = probe.Surface(x, z);
                string above = ground < 0 ? "water" : Key(probe.At(x, ground + 1, z).Value);
                if (above is "water" or "ice" or "lava" || FloraCatalog.Find(above) is { Aquatic: true }
                    || (above == GrowthForms.FingerCoralKey && Key(probe.At(x, ground + 2, z).Value) == "water"))
                {
                    continue; // no land: neither the sea nor its kelp and coral
                }

                sum.Land++;
                if (GrowthForms.IsGrowthForm(above))
                {
                    sum.Bundles[above]++;
                }

                bool plant = FloraCatalog.Find(above) is not null;
                for (int y = ground + 1; y <= ground + 3 && (y == ground + 1 || Key(probe.At(x, y, z).Value) == "crystal"); y++)
                {
                    if (!plant && Key(probe.At(x, y, z).Value) != "crystal")
                    {
                        break; // a trunk or a boulder is no harvest
                    }

                    Harvest(probe.At(x, y, z), sum);
                }
            }
        }
    }

    private void Harvest(BlockId block, Yield sum)
    {
        foreach (var drop in _content.BlockById(block)!.Drops)
        {
            sum.Fibre += drop.Item == "plant_fiber" ? drop.Count : 0;
            sum.Berries += drop.Item == "berries" ? drop.Count : 0;
            sum.Crystal += drop.Item == "crystal" ? drop.Count : 0;
            sum.Salt += drop.Item == "salt" ? drop.Count : 0;
        }
    }

    /// <summary>Picks the vines over one area, up to the height of its tallest trees: they hang and are missed by a look at the
    /// ground.</summary>
    private void PickVines(PlanetType planet, WorldGenerator gen, WorldProbe probe, int x0, int z0, Yield sum)
    {
        if (gen.TerrainGeneration < Gen || planet.Growth is not { } world || !world.Forms.Keys.Any(GrowthForms.Hangs))
        {
            return;
        }

        var ids = GrowthForms.Keys.Where(GrowthForms.Hangs).ToDictionary(k => _content.GetBlock(k)!.NumericId, k => k);
        var grounds = Enumerable.Range(0, Size * Size).Select(i => gen.SurfaceHeight(planet, x0 + (i % Size), z0 + (i / Size))).ToArray();
        int top = grounds.Max() + 24;
        for (int i = 0; i < grounds.Length; i++)
        {
            for (int y = grounds[i] + 2; y <= top; y++)
            {
                var cell = probe.At(x0 + (i % Size), y, z0 + (i / Size));
                if (ids.TryGetValue(cell, out string? key))
                {
                    sum.Bundles[key]++;
                    Harvest(cell, sum);
                }
            }
        }
    }

    private (Yield Before, Yield After, double Hectares) Compare(string planet, int firstSeed, int seeds, int areas)
    {
        Yield before = new(), after = new();
        for (int s = firstSeed; s < firstSeed + seeds; s++)
        {
            Pick(planet, s * 7919L, Gen - 1, areas, before);
            Pick(planet, s * 7919L, Gen, areas, after);
        }

        double ha = after.Land / 10000.0;
        _output.WriteLine($"{planet} ({ha:0.0} ha): {before.Line(before.Land / 10000.0)} -> {after.Line(ha)} | "
            + string.Join(", ", after.Bundles.Select(b => $"{b.Key} {b.Value / ha:0.0}")));
        Assert.True(before.Bundles.Values.Sum() == 0, "a world of generation 61 grows none");
        return (before, after, ha);
    }

    private static void AboutEqual(string what, double before, double after, double share, double slack)
        => Assert.True(System.Math.Abs(after - before) <= (share * before) + slack, $"{what}: {before:0.0} before, {after:0.0} now, a hectare");

    /// <summary>The savanna: 15 to 20 crystal groups a hectare on average (16 over sixty worlds when the table was tuned; a
    /// single world swings between 5 and 30 with its water and its sand), and the harvest stays. The plants of a new world stand in
    /// other places than before, so the two counts are two samples: each margin is about two standard errors of 1200 areas. Crystal
    /// has the widest one, there are only some 25 a hectare.</summary>
    [Fact]
    [Trait("Category", "Slow")] // 12 worlds in two generations
    public void OnASavanna_AHectareGrows15To20CrystalGroups_AndGivesWhatItGave()
    {
        var (before, after, ha) = Compare("savanna", 1, 12, 10);
        Assert.InRange(after.Bundles[GrowthForms.PrismClusterKey] / ha, 15.0, 20.0);
        Assert.InRange(after.Bundles[GrowthForms.OrbClusterKey] / ha, 10.0, 40.0);
        Assert.InRange(after.Bundles[GrowthForms.BigTuftKey] / ha, 35.0, 100.0);
        AboutEqual("fibre", before.Fibre / ha, after.Fibre / ha, 0.08, 0);
        AboutEqual("berries", before.Berries / ha, after.Berries / ha, 0.10, 0);
        AboutEqual("crystal", before.Crystal / ha, after.Crystal / ha, 0.30, 0);
    }

    /// <summary>Every kind of land keeps its typical bundle and about its harvest. Three worlds are a small sample of plants that stand
    /// in groups: one thicket more or less in 300 areas moves the fibre by a tenth and the scarce things by a third, so the margins
    /// only catch a rule that is wrong. The balance itself is held where it does not swing, by the shares of the zones
    /// (<see cref="LandGroupsTests"/>).</summary>
    [Theory]
    [Trait("Category", "Slow")] // three worlds in two generations each
    [InlineData("savanna", GrowthForms.BigTuftKey)]
    [InlineData("swamp", GrowthForms.OrbClusterKey)]
    [InlineData("fungal", GrowthForms.OrbClusterKey)]
    [InlineData("corrupted", GrowthForms.OrbClusterKey)]
    [InlineData("meadowlands", GrowthForms.BigTuftKey)]
    [InlineData("rocky", GrowthForms.PrismClusterKey)]
    [InlineData("lava", GrowthForms.PrismClusterKey)]
    [InlineData("jungle", GrowthForms.BlossomVineKey)]
    [InlineData("karst", GrowthForms.LedgeVineKey)]
    [InlineData("pillar_world", GrowthForms.LedgeVineKey)]
    [InlineData("archipelago", GrowthForms.FingerCoralKey)]
    [InlineData("flower_fields", null)] // no bundles, but the densest plants of all, and the props that make room for them
    public void AHectare_GivesAboutWhatItGave(string planet, string? typical)
    {
        var (before, after, ha) = Compare(planet, 2, 3, 10);
        double bundles = typical is null ? after.Bundles.Values.Sum() : after.Bundles[typical];
        Assert.True(typical is null ? bundles == 0 : bundles / ha >= 10.0, $"{typical ?? "bundles"}: {bundles / ha:0.0} a hectare");
        AboutEqual("fibre", before.Fibre / ha, after.Fibre / ha, 0.20, 5);
        AboutEqual("berries", before.Berries / ha, after.Berries / ha, 0.35, 15);
        AboutEqual("crystal", before.Crystal / ha, after.Crystal / ha, 0.25, 30);
        Assert.True(after.Crystal >= 0.4 * before.Crystal, $"crystal: {before.Crystal / ha:0.0} before, {after.Crystal / ha:0.0} now, a hectare"); // the slack above hides a loss where there is little
        Assert.Equal(0, before.Salt);
        if (_content.GetPlanet(planet)!.Growth is { } growth && growth.Grows(GrowthForms.FingerCoralKey))
        {
            Assert.True(after.Salt > 0 && after.Salt / ha < 200.0, $"salt: {after.Salt / ha:0.0} a hectare"); // the corals' gift: 24 on lava, 119 on an archipelago
        }
    }

    // --- What the pass may touch ---

    /// <summary>The chunks round one spot that hold ground, for both generations.</summary>
    private Dictionary<ChunkCoord, ushort[]> Area(WorldGenerator gen, PlanetType planet, int cx, int cz, int n)
    {
        var chunks = new Dictionary<ChunkCoord, ushort[]>();
        for (int i = 0; i < n * n; i++)
        {
            int x = cx + (i % n), z = cz + (i / n);
            var heights = Enumerable.Range(0, Size * Size).Select(c => gen.SurfaceHeight(planet, (x * Size) + (c % Size), (z * Size) + (c / Size))).ToList();
            for (int y = WorldConstants.WorldToChunk(heights.Min()); y <= WorldConstants.WorldToChunk(heights.Max() + 4); y++)
            {
                chunks[new ChunkCoord(x, y, z)] = gen.Generate(planet, new ChunkCoord(x, y, z)).ToArray();
            }
        }

        return chunks;
    }

    /// <summary>One stretch of land in one generation: its chunks, the cells its props wrote, its ordinary trees.</summary>
    private (Dictionary<ChunkCoord, ushort[]> Chunks, HashSet<Vector3i> Props, HashSet<string> Trees) Stretch(PlanetType planet, long seed,
        int generation, int cx, int cz, int n)
    {
        var props = new HashSet<Vector3i>();
        var trees = new HashSet<string>();
        var gen = Generator(seed, generation);
        gen.ClassicTreesForTest = true; // where the trees stand from 62 on: TreeStandsTests
        gen.PropCellWrittenForTest = (_, _, _, cell) => props.Add(cell);
        gen.TreeStampedForTest = (kind, x, z) => trees.Add($"{kind} at {x},{z}");
        return (Area(gen, planet, cx, cz, n), props, trees);
    }

    /// <summary>Whether a block may come or go between generation 61 and 62 where no prop stands: a plant of any size, loose crystal, a
    /// rock that catches the eye. Wood and leaves as well: a giant fern is made of them, and a crown closes where a giant plant stood
    /// in it before — the ordinary trees themselves are compared one by one.</summary>
    private static bool Moves(string key, PlanetType planet)
        => key is "air" or "crystal" or "saguaro" or "palm_frond" || key == planet.DeepBlock || key.StartsWith("paul_", System.StringComparison.Ordinal)
            || key.EndsWith("_log", System.StringComparison.Ordinal) || key.Contains("leaves", System.StringComparison.Ordinal)
            || GrowthForms.IsGrowthForm(key) || FloraCatalog.Find(key) is { Aquatic: false, Authored: false, Cultivated: false };

    /// <summary>Compares a stretch of land in both generations, the tree stands left out: what stands on it may have moved, the ground
    /// under it, the water and the ordinary trees may not. Gives the number of new bundles.</summary>
    private int AssertOnlyWhatStandsOnTheGroundMoved(PlanetType planet, long seed, int cx, int cz, int n, out Dictionary<ChunkCoord, ushort[]> newer)
    {
        var (older, propsBefore, treesBefore) = Stretch(planet, seed, Gen - 1, cx, cz, n);
        (newer, var props, var trees) = Stretch(planet, seed, Gen, cx, cz, n);
        Assert.Equal(treesBefore.OrderBy(t => t, System.StringComparer.Ordinal), trees.OrderBy(t => t, System.StringComparer.Ordinal));
        var ground = Generator(seed, Gen);
        int bundles = 0;
        foreach (var (coord, a) in older)
        {
            var b = newer[coord];
            var origin = WorldConstants.ChunkOrigin(coord);
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] == b[i])
                {
                    continue;
                }

                string was = Key(a[i]), now = Key(b[i]);
                var cell = new Vector3i(origin.X + (i % Size), origin.Y + (i / (Size * Size)), origin.Z + (i / Size % Size));
                bool reef = was == "water" && now == GrowthForms.FingerCoralKey;
                // A boulder of generation 61 could reach into a cave behind the wall it lay at, a ledge vine hangs under an overhang too,
                // and a lone great tree puts its trunk a little way into the ground.
                int above = cell.Y - ground.SurfaceHeight(planet, cell.X, cell.Z);
                bool rooted = now == "giant_log" && above > -4;
                Assert.True(above > 0 || rooted || propsBefore.Contains(cell) || GrowthForms.Hangs(now), $"{cell}: {was} -> {now} in the ground");
                Assert.True(reef || rooted || (Moves(was, planet) && Moves(now, planet)) || propsBefore.Contains(cell) || props.Contains(cell), $"{cell}: {was} -> {now}");
                bundles += GrowthForms.IsGrowthForm(now) ? 1 : 0;
            }
        }

        return bundles;
    }

    [Theory]
    [InlineData("savanna")]
    [InlineData("swamp")]
    [InlineData("ashen")]
    [InlineData("jungle")]
    [InlineData("coral_sea")]
    public void TheGroundTheWaterAndTheTrees_StayWhatTheyWere_AndBundlesAreRooted(string planetKey)
    {
        var planet = _content.GetPlanet(planetKey)!;
        int bundles = AssertOnlyWhatStandsOnTheGroundMoved(planet, 7919, 40, 20, 6, out var newer);
        Assert.True(bundles > 10, $"{planetKey}: {bundles} bundles"); // a stretch may lie on open ground
        AssertRooted(newer);
    }

    /// <summary>Every bundle of the chunks stands on a block its catalog row names, so it grows back where it was picked.</summary>
    private void AssertRooted(Dictionary<ChunkCoord, ushort[]> chunks)
    {
        foreach (var (coord, cells) in chunks)
        {
            var chunk = ChunkData.FromRaw(coord, cells);
            for (int x = 0; x < Size; x++)
            {
                for (int z = 0; z < Size; z++)
                {
                    for (int y = 1; y < Size; y++)
                    {
                        string key = Key(chunk.Get(x, y, z).Value);
                        if (GrowthForms.IsGrowthForm(key) && !GrowthForms.Hangs(key)) // what holds a vine: GrowthPlacesTests
                        {
                            var species = FloraCatalog.Find(key)!;
                            Assert.Contains(Key(chunk.Get(x, y - 1, z).Value), species.Hosts.Concat(species.LateHosts));
                        }
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("savanna", 20)]
    [InlineData("rocky", 11)]
    [InlineData("lava", 91)] // over the seam of the latitude (a savanna is frozen there)
    [InlineData("jungle", 20)]
    [InlineData("coral_sea", 11)]
    [InlineData("skylands", 20)]
    public void AHeart_IsTheSame_WhicheverChunkAsksFirst(string planetKey, int cz)
    {
        var planet = _content.GetPlanet(planetKey)!;
        int bundles = 0;
        foreach (int cx in new[] { 40, 96, 160 })
        {
            var together = Area(Generator(31, Gen), planet, cx, cz, 4);
            foreach (var (coord, cells) in together.Reverse().Where((_, i) => i % 3 == 0))
            {
                Assert.Equal(cells, Generator(31, Gen).Generate(planet, coord).ToArray()); // a generator that knows no neighbour
                bundles += cells.Count(id => GrowthForms.IsGrowthForm(Key(id)));
            }
        }

        Assert.True(bundles > 0, "no bundle in the compared chunks: nothing was compared");
    }

    [Theory]
    [InlineData("savanna", GrowthForms.BigTuftKey)]
    [InlineData("lava", GrowthForms.PrismClusterKey)]
    [InlineData("karst", GrowthForms.LedgeVineKey)]
    [InlineData("jungle", GrowthForms.BlossomVineKey)]
    public void TheWorldRepeats_AcrossItsXSeam(string planetKey, string mustShow)
    {
        var planet = _content.GetPlanet(planetKey)!;
        int around = WorldConstants.Circumference / Size;
        var gen = Generator(31, Gen);
        var across = Generator(31, Gen); // asked for the far side of the seam only
        int seen = 0;
        foreach (int cz in Enumerable.Range(0, 14).Select(i => 3 + (i * 9 / 2))) // the bundles gather, so a short stretch may hold none
        {
            foreach (int cx in new[] { -1, 0 })
            {
                var heights = Enumerable.Range(0, Size * Size)
                    .Select(i => gen.SurfaceHeight(planet, (cx * Size) + (i % Size), (cz * Size) + (i / Size))).ToList();
                int top = WorldConstants.WorldToChunk(heights.Max() + 24); // a strand hangs under a crown or down a wall
                for (int cy = WorldConstants.WorldToChunk(heights.Min() + 1); cy <= top; cy++)
                {
                    var cells = gen.Generate(planet, new ChunkCoord(cx, cy, cz)).ToArray();
                    Assert.Equal(cells, across.Generate(planet, new ChunkCoord(cx + around, cy, cz)).ToArray());
                    seen += cells.Count(id => Key(id) == mustShow);
                }
            }
        }

        Assert.True(seen > 0, $"{planetKey}: no {mustShow} at the seam, so none was compared");
    }

    [Theory]
    [InlineData("flower_fields")] // a look of its own
    [InlineData("crystal_living")] // a later step
    [InlineData("glacier")]
    [InlineData("crystal")] // no air
    public void ATypeTheTableDoesNotName_GrowsNoBundle(string planetKey)
    {
        // Its boulders, crystals and small plants stand in groups all the same (LandGroupsTests).
        var planet = _content.GetPlanet(planetKey)!;
        Assert.Equal(0, AssertOnlyWhatStandsOnTheGroundMoved(planet, 5, 12, 9, 3, out var newer));
        Assert.DoesNotContain(newer.Values.SelectMany(cells => cells).Distinct(), id => GrowthForms.IsGrowthForm(Key(id)));
    }

    [Theory]
    [InlineData("jungle", GrowthForms.LedgeVineKey)]
    [InlineData("savanna", GrowthForms.BigTuftKey)] // the corals: GrowthPlacesTests
    public void AWorldMadeWithoutPlants_HasNone_AndKeepsItsCrystals(string planetKey, string usual)
    {
        var planet = _content.GetPlanet(planetKey)!;
        var barren = Generator(5, Gen);
        barren.SetWorldOptionFactors(floraFactor: 0.0, oreFactor: 1.0);
        HashSet<string> Grown(WorldGenerator gen) => Enumerable.Range(0, 4).SelectMany(i => Area(gen, planet, 12 + (i * 30), 9, 4).Values)
            .SelectMany(cells => cells).Distinct().Select(Key).Where(GrowthForms.IsGrowthForm).ToHashSet();

        var normal = Grown(Generator(5, Gen));
        Assert.Contains(usual, normal);
        Assert.Equal(normal.Where(key => key == GrowthForms.PrismClusterKey), Grown(barren));
    }

    [Fact]
    public void AWorldMadeWithoutPlants_ShowsNoGreatTree_ButOtherEyeCatchers()
    {
        var planet = _content.GetPlanet("savanna")!;
        var barren = Generator(5, Gen);
        barren.SetWorldOptionFactors(floraFactor: 0.0, oreFactor: 1.0);
        var trees = new List<LoneGreatTree>();
        Generator(5, Gen).LoneGreatTreesIn(planet, 0, 0, 2000, trees);
        Assert.NotEmpty(trees);
        trees.Clear();
        barren.LoneGreatTreesIn(planet, 0, 0, 2000, trees);
        Assert.Empty(trees);
        Assert.Contains(barren.EyeCatchersIn(planet, 0, 0, 2000), found => found.Cells > 0);
    }
}
