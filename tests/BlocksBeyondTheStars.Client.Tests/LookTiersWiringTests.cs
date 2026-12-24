// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// Source guards for which device gets which part of the look (ADR 0021, ADR 0024) and for what must not outlive its place:
/// the classes need Unity and cannot load here. A part that loses its gate is paid for by a browser tab or a slow laptop.
/// </summary>
public sealed class LookTiersWiringTests
{
    private const string MediumUp = "HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium";

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Theory]
    [InlineData("FarTerrainView.cs", "private static bool RichNow => " + MediumUp + ";")] // steps and trees on the far hills
    [InlineData("FarRanges.cs", "bool open = source != null && " + MediumUp)]             // the ranges behind the last land
    [InlineData("Starfield.cs", "private static bool FineSky => " + MediumUp + ";")]
    [InlineData("PlanetRings.cs", "ring.SetFloat(FineId, " + MediumUp + " ? 1f : 0f);")]
    [InlineData("NebulaField.cs", "if (!HighDetails.DesktopClass || FxKit.Preset < QualityPreset.Medium)")]
    [InlineData("EngineFlameCore.cs", "!HighDetails.DesktopClass")]
    [InlineData("ShipNavLights.cs", "!HighDetails.DesktopClass")]
    [InlineData("GlowHalos.cs", "if (!HighDetails.DesktopClass)")]
    public void TheCostlyParts_AreForTheDesktopOnly(string file, string gate)
        => Assert.Contains(gate, Read("Scripts", file));

    /// <summary>The ranges ask the world generator, so another range or another world starts a new question, and space, a
    /// station and a world without air show none.</summary>
    [Fact]
    public void TheRanges_StandOnlyWhereThereIsAirAndLand()
    {
        string ranges = Read("Scripts", "FarRanges.cs");
        Assert.Contains("!Game.SpaceViewActive && string.IsNullOrEmpty(Game.StationName) && !Game.OnFootInSpace", ranges);
        Assert.Contains("env.AtmosphereDensity > 0.05f", ranges);
        Assert.Contains("if (source != _source || range != _askedRange)", ranges);
    }

    /// <summary>With edge smoothing the plain coordinate is worked out beyond a tile's border and reads the tile beside it in the
    /// atlas: rows of dashes on far water.</summary>
    [Fact]
    public void WaterAndGlass_ReadTheirOwnTile_AtACellsBorder()
        => Assert.Contains("centroid float2 uv : TEXCOORD0;", Read("Shaders", "BlockAtlasTransparent.shader"));

    /// <summary>What a world published last must not light the next place: lava's glow and mist on a change of world, the height of
    /// the sea and the far view's range where there is none.</summary>
    [Fact]
    public void ALeftWorld_LeavesNoLightBehind()
    {
        Assert.Contains("if (_melt.Enter(Game != null ? Game.LocationId : string.Empty))", Read("Scripts", "Sky.GlowHaze.cs"));
        Assert.Contains("MeltAir.Off();", Read("Scripts", "Sky.Space.cs"));
        Assert.Contains("Shader.SetGlobalFloat(SeaLevelId, -1e9f);", Read("Scripts", "Sky.Mist.cs"));
        string far = Read("Scripts", "FarTerrainView.cs");
        Assert.Equal(3, far.Split("ForgetRange()").Length - 1); // hidden, destroyed, and the method itself
    }
}
