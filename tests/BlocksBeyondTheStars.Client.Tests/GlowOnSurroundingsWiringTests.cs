// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for how glowing things light what stands around them (docs/developer/LOOK.md §6, §15, §21, §22): melt on its
/// canyon, crystals, lamps at night and in a cabin, and crowns that take the light as one body. All of it is for the desktop on
/// Medium and High, and each part goes with its measurement switch.
/// </summary>
public sealed class GlowOnSurroundingsWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Theory]
    [InlineData("fine && !MeltLightOff ? 1f : 0f,")]
    [InlineData("fine && !BrightGlowsOff ? 1f : 0f,")]
    [InlineData("fine && !LookProbe.CrownsOff ? 1f : 0f));")]
    [InlineData("bool fine = FineLight;")]
    public void EachPart_HasItsTierAndItsSwitch(string line)
        => Assert.Contains(line, Read("Scripts", "GameLook.Light.cs"));

    /// <summary>Every new term is a product with its switch or stands behind it, so the other tiers draw what they drew before.</summary>
    [Theory]
    [InlineData("return _Sc_LookEdge.y * saturate(_Sc_LookMelt.a * 1.5)")]                           // the lake's light
    [InlineData("hue = lerp(hue, BbtsMeltHue, _Sc_LookEdge.y);")]                                    // the baked light's hue on dark rock
    [InlineData("float canyon = meltRock * _Sc_LookEdge.y * saturate(_Sc_LookMelt.a * 1.5);")]
    [InlineData("if (_Sc_LookEdge.z > 0.5 && openNight > 0.0)")]                                     // the pools at night
    [InlineData("if (cabin * _Sc_LookEdge.z > 0.0)")]                                                // the pools in a cabin
    [InlineData("if (_Sc_LookEdge.z > 0.5 && gloss > 0.12)")]                                        // the sheen
    [InlineData("detail *= lerp(1.0, BbtsCrownCalm(dist), _Sc_LookEdge.w);")]
    [InlineData("if (closedCrown && _Sc_LookEdge.w > 0.0)")]
    public void TheShader_AsksForThem(string line)
        => Assert.Contains(line, Read("Shaders", "BlockAtlas.shader"));

    /// <summary>The height of the glow in a canyon counts from the lake itself: the mean of all lights lies far above it.</summary>
    [Fact]
    public void ALakesLight_CountsFromTheLake()
        => Assert.Contains("float high = wp.y - _Sc_LookMelt2.x;", Read("Shaders", "BlockAtlas.shader"));

    /// <summary>A lake far above or beside a cave lights nothing in it: its light needs the open sky or melt's own light on the face.</summary>
    [Fact]
    public void ALakesLight_StaysOutOfCaves()
        => Assert.Contains("lakeHere = BbtsLakeLight(i.wp, max(smoothstep(0.05, 0.40, sky), onMelt));", Read("Shaders", "BlockAtlas.shader"));

    /// <summary>The cut of a crystal goes by the mesh's own cell: by the place in the world it would crawl over a ship that moves.</summary>
    [Fact]
    public void ACrystalsCut_TravelsWithItsMesh()
        => Assert.Contains("BbtsOwnCell(i.wp, gN)", Read("Shaders", "BlockAtlas.shader"));

    /// <summary>The baked light has one direction per face. A floor's sheen must not follow it, or every plate shows its edge.</summary>
    [Fact]
    public void TheSheenOfAFloor_HasNoDirectionPerPlate()
        => Assert.Contains("float3 toLamp = normalize(lerp(blL, gN, lerp(0.5, 1.0, level)));", Read("Shaders", "BlockAtlas.shader"));
}
