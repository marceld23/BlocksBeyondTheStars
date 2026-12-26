// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.FarTerrain;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Terrain generation 63 (#4672): the far terrain draws a crater lake at the very level the streamed chunks fill it to, on
/// both of its detail levels.
/// </summary>
public sealed class FarTerrainLakeTests
{
    private static readonly GameContent Content = TestContent.Shared;

    [Fact]
    public void ACraterLake_StandsAtTheServersLevel_OnBothLevels()
    {
        int lakes = 0;
        foreach (var (type, seed) in new[] { ("tablelands", 1000L), ("jungle", 1000L), ("flower_fields", 1000L), ("tundra", 1000L) })
        {
            var planet = Content.Planets[type];
            int size = WorldConstants.CircumferenceFor("sys0-p0", WorldConstants.SizeClassFor(CelestialKind.Planet, type), 0f, seed, WorldDescription.TownLifeGeneration);
            var server = new WorldGenerator(seed, Content);
            server.SetContinentsEnabled(true);
            server.SetTerrainGeneration(WorldDescription.TownLifeGeneration);
            server.SetWorldMode(size, cratered: false, landingPads: null, "sys0-p0");
            var source = FarTerrainSource.Create(Content, seed, new FarTerrainWorldInfo
            {
                LocationId = "sys0-p0",
                PlanetType = type,
                Circumference = size,
                ContinentsEnabled = true,
                TerrainGeneration = WorldDescription.TownLifeGeneration,
            });
            Assert.NotNull(source);

            int half = WorldConstants.LatitudePeriodFor(size) / 2, seen = 0;
            for (int x = 0; x < size && seen < 40; x += 12)
            {
                for (int z = -half; z < half && seen < 40; z += 12)
                {
                    if (!server.TryGetRimLake(planet, x, z, out int top, out _, out bool lava))
                    {
                        continue;
                    }

                    seen++;
                    foreach (bool detail in new[] { true, false })
                    {
                        var sample = source!.Sample(x, z, detail);
                        Assert.Equal(top + 1, sample.Top);
                        Assert.Equal(lava ? FarSurface.Lava : server.TryGetIceSurface(planet, x, z, out _) ? FarSurface.Ground : FarSurface.Water, sample.Surface);
                    }
                }
            }

            lakes += seen > 0 ? 1 : 0;
        }

        Assert.True(lakes >= 2, $"only {lakes} worlds with a crater lake");
    }
}
