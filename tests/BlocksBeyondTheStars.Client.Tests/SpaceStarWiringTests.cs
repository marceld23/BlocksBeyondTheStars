// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4725: the star as a ball with a limit, kept wired in the Unity scripts and shaders, which PR CI never compiles.</summary>
public sealed class SpaceStarWiringTests
{
    private static string Read(params string[] path)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars" }.Concat(path).ToArray())).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>Laid out with the bodies, before they are spawned at their places, and held like one of them.</summary>
    [Fact]
    public void TheStar_GetsItsPlaceWithTheBodies_AndIsKeptOutOf()
    {
        string scene = Read("Scripts", "SpaceView.Scene.cs");
        int settle = scene.IndexOf("StarPlace.Settle(_starLocal.x, _starLocal.z,", StringComparison.Ordinal);
        int stand = scene.IndexOf("_star.Stand(_starLocal, place);", StringComparison.Ordinal);
        int limit = scene.IndexOf("_keepOut.Add((_starLocal, _star.Place.Limit));", StringComparison.Ordinal);
        Assert.True(settle > 0 && stand > settle && limit > stand);
        Assert.Contains("RoomBesideStations(_starLocal));", scene);
        Assert.True(scene.IndexOf("_star = new SpaceStar(", StringComparison.Ordinal) < scene.IndexOf("            BuildSystemBodies();", StringComparison.Ordinal));
        Assert.Contains("_star = null;", Read("Scripts", "SpaceView.cs"));
    }

    [Theory]
    [InlineData("SpaceView.Flight.cs", "BrakeAtStar(_ship.transform.localPosition, FlightStep(rot, fwd, strafe), MoveSpeed * _shipSpeedMul * BoostFactor);")]
    [InlineData("SpaceView.Flight.cs", "_star.Reachable(at, apTarget)")]
    [InlineData("SpaceView.Flight.cs", "_star.Course(at, apTarget)")]
    [InlineData("SpaceView.Eva.cs", "BrakeAtStar(_evaPos, dir * (EvaSpeed * Time.deltaTime), EvaSpeed);")]
    [InlineData("SpaceView.Sun.cs", "(body.Radius + KeepOutMargin + LandBand)")]
    [InlineData("SpaceView.Hud.cs", "float a = _star.FlareStrength * (")]
    [InlineData("SpaceView.cs", "FollowStar();")]
    public void HelmSuitAndHud_KnowTheStar(string script, string rule) => Assert.Contains(rule, Read("Scripts", script));

    /// <summary>The camera first, then the star that turns to it.</summary>
    [Fact]
    public void TheStar_IsDrawnAfterTheCameraHasItsPlace()
        => Assert.Contains("PlaceCamera();\n            _star?.Draw(Camera, _hasStar, PilotPosition);", Read("Scripts", "SpaceView.cs"));

    /// <summary>Bodies are sorted by depth against the ball, and the glow comes before all of them: it lies over no planet.</summary>
    [Fact]
    public void TheShaders_LeavePlanetsBeforeTheStarFree()
    {
        string ball = Read("Shaders", "StarBall.shader"), glow = Read("Shaders", "StarCorona.shader");
        Assert.Equal(2, Regex.Count(ball, "\"Queue\" = \"Background\\+12\""));
        Assert.Equal(2, Regex.Count(ball, "ZWrite On"));
        Assert.Equal(2, Regex.Count(glow, "\"Queue\" = \"Background\\+11\""));
        Assert.Equal(2, Regex.Count(glow, "ZWrite Off"));
        Assert.DoesNotContain("SunGlow", Read("Scripts", "StarBall.cs")); // its shader belongs to the sky, stations and films too
        string build = Read("Editor", "BuildScript.cs");
        Assert.Contains("\"BlocksBeyondTheStars/StarBall\"", build);
        Assert.Contains("\"BlocksBeyondTheStars/StarCorona\"", build);
    }

    /// <summary>The picture's glow goes as fast as the ball's comes: SunGlow.shader multiplies by the alpha too. And the ball starts as
    /// the picture of the same preset: on the lower ones that is a soft glow without an edge.</summary>
    [Fact]
    public void TheHandOver_DoesNotShow()
    {
        string star = Read("Scripts", "SpaceStar.cs"), surface = Read("Shaders", "StarSurface.hlsl");
        Assert.Contains("Color c = ShaderColor.Srgb(star) * seen;\n            c.a = 1f;", star);
        Assert.Contains("(fine ? 1f : Mathf.Lerp(PlainGlowFar, 1f, sight.Gas))", Read("Scripts", "StarBall.cs"));
        Assert.Contains("#else\n    float up = mu * mu;", surface);
    }

    /// <summary>An eruption falls off from its place whatever the noise says, or it would light white dots on the other side.</summary>
    [Fact]
    public void AnEruption_StaysAtItsPlace()
        => Assert.Contains("exp(-46.0 * dot(off, off) * max(1.0 + 1.6 * large.x + 1.2 * cells, 0.35))", Read("Shaders", "StarSurface.hlsl"));

    /// <summary>A big hull's far skin has the plain light of the star in its colours.</summary>
    [Fact]
    public void TheStrongerLightNearTheStar_IsNotForABigHull()
    {
        Assert.Contains("StarLight.Beside(near != null);", Read("Scripts", "SpaceView.HullLod.cs"));
        Assert.Contains("1f + (NearGain * Near * _alone)", Read("Scripts", "SpaceView.Sun.cs"));
    }

    /// <summary>The noise, the arcs and the streamers are for desktops from Medium up; WebGL 2 has the short surface under every name.</summary>
    [Fact]
    public void WeakDevicesAndCalmSettings_GetLess()
    {
        foreach (string shader in new[] { "StarBall.shader", "StarCorona.shader" })
        {
            Assert.Contains("#if defined(SHADER_API_GLES3)\n            #undef BBTS_STAR_FINE\n            #endif", Read("Shaders", shader));
        }

        Assert.Contains("HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", Read("Scripts", "SpaceStar.cs"));
        Assert.Contains("!FxKit.Rich", Read("Scripts", "SpaceStar.cs")); // no wisps
        string ball = Read("Scripts", "StarBall.cs");
        Assert.Contains("bool calm = FxKit.ReducedEffects || FxKit.ReduceFlashes;", ball);
        Assert.Contains("PlaceBursts(calm ? 0 :", ball);
        Assert.Contains("FxKit.ReducedEffects ? CalmPace : 1f", ball);
    }
}
