// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4550/#4556: the client's own generators and the star map show the landscape the server builds — the start planet's
/// always-average character included.</summary>
public sealed class LandscapePreviewTests
{
    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>A world made with the option for plant life off grows no tree, so the horizon may not show one.</summary>
    [Theory]
    [InlineData(Frequency.Off, false)]
    [InlineData(Frequency.VeryRare, true)]
    public void AWorldMadeWithoutPlants_ShowsNoGreatTreeFromAfar(Frequency plants, bool shown)
    {
        using var h = new ClientServerHarness(Content, c =>
        {
            c.Seed = 11;
            c.StartPlanet = "savanna";
            c.World.FloraDensity = plants;
        });
        FarTerrainWorldInfo? far = null;
        h.Client.FarTerrainWorldInfoReceived += m => far = m;
        h.Join();
        Assert.True(h.PumpUntil(() => far != null, 30), "the far terrain's world info must arrive");
        Assert.Equal(!shown, far!.NoPlants);

        var trees = new System.Collections.Generic.List<LoneGreatTree>();
        FarTerrainSource.Create(Content, h.JoinAccepted!.WorldSeed, far)!.LoneGreatTreesIn(0, 0, 2000, trees);
        Assert.Equal(shown, trees.Count > 0);
        if (!shown)
        {
            h.Server.World.Generator.LoneGreatTreesIn(h.Server.World.Planet, 0, 0, 2000, trees);
            Assert.Empty(trees); // the chunks say the same
        }
    }

    [Fact]
    public void TheStartPlanet_LooksTheSame_OnTheMapInTheFarViewAndUnderYourFeet()
    {
        using var h = new ClientServerHarness(Content, c => { c.Seed = 11; c.StartPlanet = "desert"; });
        FarTerrainWorldInfo? far = null;
        StarMapData? map = null;
        h.Client.FarTerrainWorldInfoReceived += m => far = m;
        h.Client.StarMapReceived += m => map = m;
        h.Join();
        var join = h.JoinAccepted!;
        string here = h.Server.ActiveLocationId;
        Assert.Equal(here, join.TerrainStartBody);
        Assert.Equal(WorldDescription.CurrentTerrainGeneration, join.TerrainGeneration);
        Assert.True(h.PumpUntil(() => far != null, 30), "the far terrain's world info must arrive");
        Assert.True(far!.StartBody);

        var source = FarTerrainSource.Create(Content, join.WorldSeed, far)!;
        var planet = source.Planet;
        var server = h.Server.World.Generator;

        // The seed is picked so that the same body would not be average anywhere else: without the flag every check below fails.
        var elsewhere = LandscapeCharacter.For(planet, WorldGenerator.RosterSeedFor(join.WorldSeed, here), join.TerrainGeneration, cratered: false, startBody: false);
        Assert.NotEqual(LandscapeLevel.Average, LandscapeKinds.LevelOf(elsewhere));

        var terrain = new TerrainSettings(join.TerrainContinents, join.TerrainGeneration, join.TerrainLavaCoreVolcanoes, join.TerrainStartBody);
        Assert.True(terrain.IsStartBody(here));
        Assert.False(terrain.IsStartBody("sys99-p1"));
        Assert.False(new TerrainSettings(true, 58).IsStartBody(string.Empty));
        var bake = new PlanetMapBakeJob(new PlanetMapRequest
        {
            Content = Content,
            WorldSeed = join.WorldSeed,
            BodyId = here,
            PlanetTypeKey = planet.Key,
            Circumference = h.Server.World.Circumference,
            Width = 32,
            Height = 16,
            Continents = terrain.Continents,
            Generation = terrain.Generation,
            LavaCoreVolcanoes = terrain.LavaCoreVolcanoes,
            StartBody = terrain.IsStartBody(here),
        }).Run();

        int differing = 0;
        for (int y = 0; y < bake.Height; y++)
        {
            for (int x = 0; x < bake.Width; x++)
            {
                int wx = bake.WorldX(x), wz = bake.WorldZ(y), ground = server.SurfaceHeight(planet, wx, wz);
                Assert.Equal(ground, source.GroundHeight(wx, wz));
                differing += System.Math.Abs(ground - bake.Heights[y * bake.Width + x]) > 1 ? 1 : 0;
            }
        }

        Assert.True(differing <= 4, $"{differing} map pixels show other ground"); // a pad, a site or a pond the map does not know

        h.Client.SendRequestStarMap();
        Assert.True(h.PumpUntil(() => map != null, 30), "the star map must arrive");
        var body = map!.Systems.SelectMany(s => s.Bodies).First(b => b.Id == here);
        Assert.Equal((int)server.LandscapeOf(planet), body.Landscape);
        Assert.NotNull(LandscapeKinds.NameKeyOf((LandscapeKind)body.Landscape));
    }

    [Fact]
    public void TheMapsCacheKey_KnowsTheStartPlanet()
    {
        var other = new PlanetMapRequest { BodyId = "sys1-p1", PlanetTypeKey = "desert", Generation = 59 };
        var start = new PlanetMapRequest { BodyId = "sys1-p1", PlanetTypeKey = "desert", Generation = 59, StartBody = true };
        Assert.NotEqual(other.Key, start.Key);
    }
}
