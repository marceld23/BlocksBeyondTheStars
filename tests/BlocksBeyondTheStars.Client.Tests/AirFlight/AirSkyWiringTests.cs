// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: the sky above a flying ship, its sight and its light, read in the scripts as text.</summary>
[Trait("Suite", "ClientCore")]
public sealed class AirSkyWiringTests
{
    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>One number moves the colour, the depth overhead, the glow, the stars and the nebula. A second rule for one of them would
    /// leave stars before a blue sky.</summary>
    [Theory]
    [InlineData("Sky.cs", "sky = Color.Lerp(sky, SpaceBlack, AirSkyRules.Horizon(AirToSpace));")]
    [InlineData("Sky.Look.cs", "Color overhead = Color.Lerp(zenith, Color.black, AirSkyRules.Overhead(AirToSpace));")]
    [InlineData("Sky.Look.cs", "Game.Views.FarSight is { } sight ? sight.Space01 : 0f;")]
    [InlineData("AtmosphereDome.cs", "spaceSky ? 0f : AirSkyRules.Air(Game.Views.FarSight is { } sight ? sight.Space01 : 0f);")]
    [InlineData("Starfield.cs", "Mathf.Max(TargetBrightness(), Game.Views.FarSight is { } sight ? sight.Space01 : 0f);")]
    [InlineData("NebulaField.cs", "Game.Views.FarSight is { } sight ? sight.Space01 : 0f);")]
    [InlineData("FarRanges.cs", "AirSkyRules.Air(Game.Views.FarSight is { } sight ? sight.Space01 : 0f);")]
    public void TheWholeSky_GoesByOneNumber(string script, string line) => Assert.Contains(line, Read("Scripts", script));

    /// <summary>The colour darkens before anything takes it: the clear colour, the haze and the mirrored sky follow.</summary>
    [Fact]
    public void TheSkyIsDark_BeforeItIsPublished()
    {
        string sky = Read("Scripts", "Sky.cs"), look = Read("Scripts", "Sky.Look.cs");
        Assert.InRange(sky.IndexOf("AirSkyRules.Horizon(", StringComparison.Ordinal), 0, sky.IndexOf("Shader.SetGlobalColor(SkyId, ShaderColor.Srgb(sky));", StringComparison.Ordinal));
        Assert.InRange(look.IndexOf("AirSkyRules.ZenithStrength(gradient,", StringComparison.Ordinal), 0, look.IndexOf("Shader.SetGlobalVector(SkyZenithId, new Vector4(", StringComparison.Ordinal));
    }

    /// <summary>A flight is no walk in space: the questions of the space walk stay out of it.</summary>
    [Fact]
    public void TheFlight_IsNoSpaceWalk()
    {
        Assert.DoesNotContain("OnFootInSpace", Read("Scripts", "FarSightView.cs"));
        Assert.DoesNotContain("OnFootInSpace", Read("Scripts", "LandingLight.cs"));
    }

    [Fact]
    public void TheHaze_EndsWithTheLand_AndNeverShutsAPilotIn()
    {
        string mist = Read("Scripts", "Sky.Mist.cs");
        Assert.Contains("weatherIntensity, seenDay, tod);\n            far = PilotSight(far);", mist);
        Assert.Contains("aloft <= 0f ? far :", mist); // on foot the number itself
        Assert.Contains("AirSight.HazeEnd(far, FarSight > 0 ? FarSight : float.MaxValue, airborne: true)", mist);
        Assert.DoesNotContain("FarView.ActiveRange", mist);
        Assert.Contains("private int FarSight => Game != null ? Game.HazeSightNow : 0;", mist);
        Assert.Contains("? s.HazeSight : FarView != null ? FarView.ActiveRange : 0;", Read("Scripts", "GameBootstrap.Air.cs"));
    }

    /// <summary>With the haze switched off the end of the finished land would be a line before the ship.</summary>
    [Fact]
    public void WithTheHazeOff_TheEndOfTheLandStillMelts()
        => Assert.Contains("else if (_Sc_FarBend.y > 0.0)", Read("Shaders", "FarTerrain.shader")); // from the air only
}
