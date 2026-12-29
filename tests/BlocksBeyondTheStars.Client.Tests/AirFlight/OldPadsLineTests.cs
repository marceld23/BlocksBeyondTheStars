// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4801: the line about the old pads under the pad map.</summary>
public sealed class OldPadsLineTests
{
    private static readonly PlanetType Land = new() { Key = "land" };
    private static readonly PlanetType Gas = new() { Key = "gas", SeaFluid = "gas" };
    private static readonly PlanetType Nothing = new() { Key = "core", Void = true };

    [Theory]
    [InlineData("Planet", "ui.pads.old_planet")]
    [InlineData("Moon", "ui.pads.old_moon")]
    [InlineData("AsteroidField", "ui.pads.old_asteroid")]
    public void EveryKindOfBody_HasItsOwnStory(string kind, string key)
    {
        Assert.Equal(key, OldPadsLine.KeyFor(kind, Land, cityWorld: false, communalPads: 4));
        Assert.Equal(key, OldPadsLine.KeyFor(kind, null, cityWorld: false, communalPads: 1)); // a type this client does not know
        Assert.Equal("ui.pads.old_gas", OldPadsLine.KeyFor(kind, Gas, cityWorld: false, communalPads: 4));
    }

    [Fact]
    public void WhereNothingIsOld_NothingIsTold()
    {
        Assert.Null(OldPadsLine.KeyFor("Planet", Land, cityWorld: true, communalPads: 4));
        Assert.Null(OldPadsLine.KeyFor("Planet", Land, cityWorld: false, communalPads: 0)); // the bases' pads only
        Assert.Null(OldPadsLine.KeyFor("Planet", Nothing, cityWorld: false, communalPads: 4));
    }

    /// <summary>The names the galaxy uses are the ones the line knows, and every line exists in both languages.</summary>
    [Fact]
    public void TheNames_AndTheTexts_Exist()
    {
        foreach (var kind in new[] { Shared.World.CelestialKind.Planet, Shared.World.CelestialKind.Moon, Shared.World.CelestialKind.AsteroidField })
        {
            foreach (var type in new[] { Land, Gas })
            {
                string key = OldPadsLine.KeyFor(kind.ToString(), type, cityWorld: false, communalPads: 1)!;
                foreach (string locale in new[] { "en", "de" })
                {
                    string file = File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", locale + ".json"));
                    Assert.Contains($"\"{key}\":", file);
                }
            }
        }
    }
}
