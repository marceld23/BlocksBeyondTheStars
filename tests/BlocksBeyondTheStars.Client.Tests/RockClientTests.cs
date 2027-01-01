// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.Core;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4921, #4922 — the rocks of a flight on the client: kept between two states, built from a recipe, a crater block by
/// block, near and far, and the menus.</summary>
[Trait("Suite", "ClientCore")]
public sealed class RockClientTests
{
    private readonly ITestOutputHelper _output;

    public RockClientTests(ITestOutputHelper output) => _output = output;

    private static string Script(string name)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", name));

    private static NetCombatEntity Rock(string id, float hull) => new() { Id = id, Kind = "Asteroid", Hull = hull, HullMax = 100 };

    private static NetCombatEntity Drone(float x) => new() { Id = "d1", Kind = "Drone", X = x, Hull = 5, HullMax = 5, Hostile = true };

    [Fact]
    public void AStateWithoutTheRocksTheClientKnows_ReadsLikeACompleteOne()
    {
        var wire = new RecordingClientTransport();
        using var client = new NetworkClient(wire) { KeepsRocks = true };
        Assert.Contains(ClientFeatures.Rocks1, client.Features);
        var states = new List<SpaceState>();
        client.SpaceStateReceived += states.Add;
        client.Connect("server", 0);

        wire.Deliver(new SpaceState { InstanceId = "space:a", Entities = new[] { Rock("r1", 100), Rock("r2", 100), Drone(1) } });
        wire.Deliver(new SpaceState { InstanceId = "space:a", RocksKept = true, Entities = new[] { Rock("r2", 40), Drone(2) } });
        wire.Deliver(new SpaceState { InstanceId = "space:a", RocksKept = true, RocksGone = new[] { "r2" }, Entities = new[] { Drone(3) } });
        wire.Deliver(new SpaceState { InstanceId = "space:b", Entities = new[] { Rock("r9", 7) } });
        client.Poll();

        string Of(SpaceState s) => string.Join(" ", s.Entities.OrderBy(e => e.Id, StringComparer.Ordinal).Select(e => e.Id + ":" + (e.Kind == "Drone" ? e.X : e.Hull)));
        Assert.Equal(new[] { "d1:1 r1:100 r2:100", "d1:2 r1:100 r2:40", "d1:3 r1:100", "r9:7" }, states.Select(Of));
    }

    [Fact]
    public void ARecipe_BecomesTheBlocksTheServerHas()
    {
        var wire = new RecordingClientTransport();
        using var client = new NetworkClient(wire);
        var designs = new List<SpaceShipDesign>();
        client.SpaceShipDesignReceived += designs.Add;
        client.Connect("server", 0);

        var recipe = new RockRecipe(4711, 6, AsteroidRocks.Metallic, 5);
        var whole = RockShape.Build(recipe);
        var gone = whole.Take(100).Select(b => b.Key).ToHashSet();
        var palette = RockShape.Palette.Select((_, i) => (ushort)(i + 40)).ToArray();
        wire.Deliver(new SpaceShipDesign { Id = "r1", Kind = "asteroid", Block = palette, Rock = recipe.ToString(), RockGone = RockShape.PackGone(whole, c => !gone.Contains(c)) });
        wire.Deliver(new SpaceShipDesign { Id = "r2", Kind = "asteroid", Block = palette, Rock = "9|1|6|stony|0" }); // of a builder this client does not have
        client.Poll();

        var design = Assert.Single(designs);
        Assert.Equal(whole.Count - 100, design.X.Length);
        Assert.Equal(
            whole.Skip(100).Select(b => (b.Key, palette[Array.IndexOf(RockShape.Palette, b.Value)])),
            design.X.Select((x, i) => (new Vector3i(x, design.Y[i], design.Z[i]), design.Block[i])));
    }

    [Fact]
    public void ACrater_ArrivesBlockByBlock()
    {
        var wire = new RecordingClientTransport();
        using var client = new NetworkClient(wire);
        var changes = new List<StructureBlockChanged>();
        client.StructureBlockChangedReceived += changes.Add;
        client.Connect("server", 0);
        wire.Deliver(new StructureBlockChanged { StructureId = "r1", X = 1, Y = 2, Z = 3, MoreX = new[] { 4, 7 }, MoreY = new[] { 5, 8 }, MoreZ = new[] { 6, 9 } });
        wire.Deliver(new StructureBlockChanged { StructureId = "st", X = 1, Y = 1, Z = 1, Block = 9 });
        client.Poll();
        Assert.Equal(new[] { (1, 2, 3), (4, 5, 6), (7, 8, 9), (1, 1, 1) }, changes.Select(c => (c.X, c.Y, c.Z)));
        Assert.All(changes.Take(3), c => Assert.Equal("r1", c.StructureId));
    }

    [Fact]
    public void ARockOfUpToRadius7_IsOneMesh_WhereverItLies()
    {
        for (uint seed = 1; seed < 40; seed++)
        {
            var cells = RockShape.Build(new RockRecipe(seed * 977, 7, AsteroidRocks.Stony, 0)).Select(b => b.Key).ToList();
            var corner = RockViewRules.OneChunkCorner(cells);
            Assert.NotNull(corner);
            Assert.All(cells, c => Assert.True(
                c.X - corner!.Value.X is >= 0 and < WorldConstants.ChunkSize && c.Y - corner.Value.Y is >= 0 and < WorldConstants.ChunkSize
                && c.Z - corner.Value.Z is >= 0 and < WorldConstants.ChunkSize));
        }

        Assert.Null(RockViewRules.OneChunkCorner(new[] { new Vector3i(-8, 0, 0), new Vector3i(8, 0, 0) }));
        Assert.Null(RockViewRules.OneChunkCorner(Array.Empty<Vector3i>()));
    }

    /// <summary>What a field asks of the graphics card, from the real far skins and the visible faces of the near rocks.</summary>
    [Fact]
    public void AFullField_StaysSmall_OnEveryPreset()
    {
        var rocks = AsteroidFieldRules.Rocks(4711, AsteroidFieldRules.NormalRocks);
        var random = new Random(5);
        var places = rocks.Select(_ => (X: (random.NextDouble() * 240) - 120, Z: (random.NextDouble() * 400) - 200)).ToList();
        foreach (var (name, tier, browser) in new[] { ("Potato", 0, false), ("Low", 1, false), ("Medium", 2, false), ("High", 3, false), ("browser", 2, true) })
        {
            int near = 0, skins = 0, hidden = 0, nearTriangles = 0, skinTriangles = 0;
            for (int i = 0; i < rocks.Count; i++)
            {
                var blocks = RockShape.Build(rocks[i]);
                float extent = Extent(blocks.Select(b => b.Key).ToList());
                if (Math.Sqrt((places[i].X * places[i].X) + (places[i].Z * places[i].Z)) <= RockViewRules.BlocksWithin(tier, browser))
                {
                    near++;
                    nearTriangles += 2 * Faces(blocks.Select(b => b.Key).ToHashSet());
                }
                else if (RockViewRules.HasSkin(tier, extent))
                {
                    skins++;
                    int triangles = SkinTriangles(blocks);
                    Assert.InRange(triangles, 12, 1200);
                    skinTriangles += triangles;
                }
                else
                {
                    hidden++;
                }
            }

            _output.WriteLine($"{name}: {near} rocks with blocks ({nearTriangles} triangles), {skins} skins ({skinTriangles} triangles), {hidden} not drawn.");
            Assert.True(near + skins <= 90 && nearTriangles + skinTriangles < 120_000, name);
        }
    }

    private static float Extent(List<Vector3i> c)
        => Math.Max(c.Max(v => v.X) - c.Min(v => v.X), Math.Max(c.Max(v => v.Y) - c.Min(v => v.Y), c.Max(v => v.Z) - c.Min(v => v.Z))) + 1;

    private static int Faces(HashSet<Vector3i> cells)
        => cells.Sum(c => new[]
        {
            new Vector3i(c.X + 1, c.Y, c.Z), new Vector3i(c.X - 1, c.Y, c.Z), new Vector3i(c.X, c.Y + 1, c.Z),
            new Vector3i(c.X, c.Y - 1, c.Z), new Vector3i(c.X, c.Y, c.Z + 1), new Vector3i(c.X, c.Y, c.Z - 1),
        }.Count(n => !cells.Contains(n)));

    private static int SkinTriangles(List<KeyValuePair<Vector3i, string>> blocks)
        => HullSilhouette.Build(blocks.Select(b => b.Key.X).ToArray(), blocks.Select(b => b.Key.Y).ToArray(), blocks.Select(b => b.Key.Z).ToArray(),
            blocks.Select(_ => (ushort)3).ToArray(), null, RockViewRules.SkinStep).Mesh.VertexCount / 2; // four corners, two triangles

    [Fact]
    public void TheMap_CallsOnlyTheFieldsOwnAsteroidAField()
    {
        Assert.Equal("Asteroid", BodyKindWord.Of(new NetBody { Kind = "AsteroidField" }));
        Assert.Equal("AsteroidField", BodyKindWord.Of(new NetBody { Kind = "AsteroidField", InAsteroidField = true }));
        Assert.Equal("Moon", BodyKindWord.Of(new NetBody { Kind = "Moon" }));
        Assert.Equal(string.Empty, BodyKindWord.Of(null));
        Assert.Contains("BodyKindWord.Of(nb)", Script("SpaceMap.cs"));
        Assert.Contains("BodyKindWord.Of(b)", Script("CraftingTechShipUI.Map.cs"));
        Assert.Contains("BodyKindWord.Of(body)", Script("CraftingTechShipUI.Map.cs"));
    }

    [Fact]
    public void TheGame_KeepsRocks_AndBothMenusHaveTheOption()
    {
        Assert.Contains("KeepsRocks = true", Script("GameBootstrap.cs"));
        Assert.Contains("() => opt.AsteroidFields, v => opt.AsteroidFields = v", Script("UiWorldOptions.cs"));
        string options = Script("WorldCreationOptions.cs");
        Assert.Contains("AsteroidFields = other.AsteroidFields;", options);
        Assert.Contains("if (AsteroidFields != 3) Arg(\"asteroid-fields\", Freq[AsteroidFields]);", options);
        string live = Script("CraftingTechShipUI.Character.cs");
        Assert.Contains("string.IsNullOrEmpty(rules?.AsteroidFields)", live);
        Assert.Contains("SendSetWorldRules(asteroidFields: v)", live);

        foreach (string locale in new[] { "en", "de" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(
                File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "data", "locales", locale + ".json")))!;
            Assert.All(new[] { "ui.map.kind_asteroid", "ui.map.kind_asteroidfield", "ui.worldopt.asteroid_fields", "ui.worldopt.asteroid_fields.hint" },
                k => Assert.NotEmpty(texts[k]));
        }
    }
}
