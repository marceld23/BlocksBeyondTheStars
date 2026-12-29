// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.RegularExpressions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4792: everything that stands far away sinks with the land. The scripts and shaders are read as text.</summary>
[Trait("Suite", "ClientCore")]
public sealed class FarBendWiringTests
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(2);

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file)).Replace("\r\n", "\n", StringComparison.Ordinal);

    private static void InOrder(string text, params string[] parts)
    {
        int at = -1;
        foreach (string part in parts)
        {
            int next = text.IndexOf(part, at + 1, StringComparison.Ordinal);
            Assert.True(next > at, $"'{part}' is missing or stands too early");
            at = next;
        }
    }

    /// <summary>A pass that did not bend would leave the flat land in the depth picture.</summary>
    [Theory]
    [InlineData("FarTerrain.shader", 3)]
    [InlineData("CloudSea.shader", 1)]
    public void EveryPass_Bends(string shader, int passes)
    {
        string text = Read("Shaders", shader);
        Assert.Contains("#include \"FarBend.hlsl\"", text);
        Assert.Equal(passes, Regex.Count(text, @"TransformWorldToHClip\(BbtsBend\((o\.)?wp\)\)", RegexOptions.None, RegexTimeout));
        Assert.Equal(passes, Regex.Count(text, @"TransformWorldToHClip\(", RegexOptions.None, RegexTimeout));
    }

    /// <summary>The numbers are real on every graphics level and in the browser: behind a desktop switch the land would stay flat there.</summary>
    [Fact]
    public void TheBend_StandsBehindNoSwitch()
    {
        string hlsl = Read("Shaders", "FarBend.hlsl");
        Assert.Contains("\nfloat4 _Sc_FarBend;", hlsl);
        Assert.DoesNotContain("_SWITCH(", hlsl);
    }

    /// <summary>The foot of the sky sinks to the horizon; the sun and the light around it stay where they are.</summary>
    [Fact]
    public void TheSky_SinksWithTheHorizon_AndTheSunDoesNot()
    {
        string sky = Read("Shaders", "Atmosphere.shader");
        InOrder(sky, "half3 Scatter(float3 d)", "float sd = saturate(dot(d, sun));", "d = BbtsSkyDip(d);", "return glow + BbtsHorizonBand(d, sky, sunCol)");
        InOrder(sky, "half4 SkyDome(float3 d)", "float3 low = BbtsSkyDip(d);", "BbtsZenithRise(low.y)", "dot(d, normalize(_Sc_SunDir.xyz))", "BbtsSkyCool(low, _Sc_Sky.rgb)");
        Assert.Contains("return ThinGlow(BbtsSkyDip(d));", sky);

        InOrder(Read("Shaders", "SkyBodyPhase.shader"), "float3 SkyBehind(float3 d)", "float halo = saturate(dot(d,", "d = BbtsSkyDip(d);", "BbtsZenithRise(d.y)");
    }

    [Theory]
    [InlineData("VolcanoSmokeView.cs", "FarSightView.Bent(c.Base)")]
    [InlineData("PlaceFarView.cs", "FarSightView.Bent(light.At)")]
    [InlineData("PlaceFarView.cs", "FarSightView.Bent(c.At)")]
    [InlineData("FarRanges.cs", "Camera.transform.position.y + FarSightView.DropAtDistance(_askedRange)")]
    [InlineData("FarRanges.cs", "FarSightView.Bend.DipSlope")]
    [InlineData("LandmarkSilhouetteView.cs", "size + (Vector3.up * FarBend.MaxDrop)")] // not culled while its sunken picture is in view
    public void WhatStandsOnTheLand_SinksWithIt(string script, string line) => Assert.Contains(line, Read("Scripts", script));

    /// <summary>Three ends that are one on foot. The bend and the flight go by the finished land; the far shader cuts where the map under it
    /// ends, or the map would never show; the haze closes behind the horizon.</summary>
    [Fact]
    public void TheMapUnderTheLand_IsNotCutOff()
    {
        Assert.Contains("new Vector4(p.x, ring, p.z, Game.FarLandEndNow)", Read("Scripts", "FarTerrainView.cs"));
        string sight = Read("Scripts", "FarSightView.cs");
        Assert.Contains("underlaid ? Mathf.Max(ActiveRange, _want) : _want", sight);
        Assert.Equal(4, Regex.Count(sight, @"=> _over \? .*: (ActiveRange|1f);", RegexOptions.None, RegexTimeout)); // on foot each is the far view's own range
        Assert.Contains("FinishedRadius => Game.FarSightNow;", Read("Scripts", "AtmosphereEntry.cs"));
    }

    [Fact]
    public void OnFoot_TheShadersGetZero()
    {
        string sight = Read("Scripts", "FarSightView.cs");
        InOrder(sight, "private void Flatten()", "Bend = default;", "Shader.SetGlobalVector(BendId, Vector4.zero);");
        InOrder(sight, "if (Game.SpaceViewActive || _epoch != Game.WorldEpoch)", "Flatten();", "if (Game.SpaceViewActive || (!_over && !airborne))", "return;", "Begin();", "FollowGround(airborne);");
        InOrder(sight, "private void OnDisable()", "Flatten();");
    }
}
