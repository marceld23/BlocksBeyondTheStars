// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The painted snow cap (#4348/#4349, reports 2026-12-11: "everything glares in weird colours, you cannot look at it"). On a
/// world with an orange star every snowed face ended far past white and concrete, stone and mud looked the same; the winter
/// festival laid that cap at 22 °C. These tests hold the promises of <see cref="SnowCapLook"/> and pin the shaders to it.
/// </summary>
public sealed class SnowCapLookTests
{
    private static readonly (float R, float G, float B) Concrete = (0.50f, 0.50f, 0.50f);
    private static readonly (float R, float G, float B) Stone = (0.17f, 0.17f, 0.18f);
    private static readonly (float R, float G, float B) Mud = (0.11f, 0.07f, 0.05f);

    /// <summary>The light of the reported world at noon (orange star): the sun and sky together, and the sky alone.</summary>
    private static readonly (float R, float G, float B) Sun = (2.95f, 1.75f, 0.95f);
    private static readonly (float R, float G, float B) Shade = (1.2f, 0.75f, 0.45f);

    private static float Brightest((float R, float G, float B) c) => Math.Max(c.R, Math.Max(c.G, c.B));

    private static float Snowed((float R, float G, float B) block, (float R, float G, float B) light)
        => Brightest(SnowCapLook.Lit(SnowCapLook.Albedo(block, 1f), light, 1f));

    private static string ClientFile(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Fact]
    public void FullSnow_KeepsTheMaterialsApart()
    {
        foreach (var light in new[] { Sun, Shade })
        {
            Assert.True(Snowed(Concrete, light) > Snowed(Stone, light) * 1.2f, "concrete is clearly brighter than stone under snow");
            Assert.True(Snowed(Stone, light) > Snowed(Mud, light) * 1.04f, "stone stays brighter than mud under snow");
        }
    }

    [Fact]
    public void SnowInTheSun_DoesNotGlare_AndTheShadeStaysDarker()
    {
        // The old cap: one flat colour under the whole light — more than twice past white, sun and shade both blown out.
        Assert.True(SnowCapLook.Snow.R * Sun.R > 2.5f);

        Assert.InRange(Snowed(Concrete, Sun), 0.6f, 1.1f);
        Assert.True(Snowed(Concrete, Sun) <= Concrete.R * Sun.R, "snowed concrete is no brighter than the bare concrete beside it");
        Assert.True(Snowed(Stone, Sun) < 0.9f);
        foreach (var block in new[] { Concrete, Stone, Mud })
        {
            Assert.True(Snowed(block, Shade) < Snowed(block, Sun) * 0.8f, "the shade must stay readable in the snow");
        }
    }

    [Fact]
    public void NoLight_PushesSnowPastTheMaximum()
    {
        Assert.Equal(0.5f, SnowCapLook.LimitLight(0.5f), 5);
        Assert.Equal(SnowCapLook.LightKnee, SnowCapLook.LimitLight(SnowCapLook.LightKnee), 5);
        float last = 0f;
        for (float strength = 0.1f; strength < 60f; strength *= 1.3f)
        {
            float limited = SnowCapLook.LimitLight(strength);
            Assert.True(limited > last, "a stronger light stays stronger");
            Assert.True(limited < SnowCapLook.LightMax);
            last = limited;
        }
    }

    [Fact]
    public void AColouredLight_TintsTheSnowOnlyHalf()
    {
        var white = SnowCapLook.Lit(SnowCapLook.Albedo(Concrete, 1f), (0.8f, 0.8f, 0.8f), 1f);
        var orange = SnowCapLook.Lit(SnowCapLook.Albedo(Concrete, 1f), (0.8f, 0.4f, 0.2f), 1f);
        Assert.Equal(white.R, orange.R, 3);
        Assert.Equal(white.G * 0.75f, orange.G, 2);
        Assert.Equal(white.B * 0.625f, orange.B, 2);
    }

    [Fact]
    public void WithoutSnow_NothingChanges()
    {
        Assert.Equal(Stone, SnowCapLook.Albedo(Stone, 0f));
        var lit = SnowCapLook.Lit(Stone, Sun, 0f);
        Assert.Equal(Stone.R * Sun.R, lit.R, 5);
        Assert.Equal(Stone.B * Sun.B, lit.B, 5);
    }

    [Theory]
    [InlineData(22f, 0f)]     // the reported world: no snow from the festival in warm air
    [InlineData(0.5f, 0f)]    // the thaw line
    [InlineData(0f, 0.55f)]
    [InlineData(-12f, 0.55f)]
    public void AWinterFestival_LaysSnowOnlyInFrost(float temperature, float expected)
        => Assert.Equal(expected, SnowCapLook.Target(0f, snowing: false, 0f, temperature, festivalSnow: true, seasonFrost: false), 5);

    [Fact]
    public void FestivalSnow_ThawsWhenItGetsWarm_LikeAnyOther()
    {
        Assert.Equal(0f, SnowCapLook.Target(0.55f, false, 0f, 4f, festivalSnow: true, seasonFrost: false));
        Assert.Equal(0.8f, SnowCapLook.Target(0.8f, false, 0f, -3f, festivalSnow: true, seasonFrost: false)); // deeper snow stays
    }

    [Fact]
    public void SnowfallAndTheSeasonsFrost_AreAsBefore()
    {
        Assert.Equal(0.9f, SnowCapLook.Target(0.2f, snowing: true, 0.5f, 3f, false, false), 5);
        Assert.Equal(0.6f, SnowCapLook.Target(0.6f, snowing: false, 0f, -3f, false, false)); // frost keeps what lies
        Assert.Equal(0f, SnowCapLook.Target(0.6f, snowing: false, 0f, 3f, false, false));    // a warm day thaws it
        Assert.Equal(SeasonLook.FrostAmount, SnowCapLook.Target(0f, false, 0f, 2f, false, seasonFrost: true));
    }

    [Fact]
    public void TheShader_UsesTheSameNumbers()
    {
        string common = ClientFile("Shaders", "AtmosphereCommon.hlsl");
        Assert.Equal(SnowCapLook.Cover, Define(common, "BBTS_SNOW_COVER"));
        Assert.Equal(SnowCapLook.ShadeFloor, Define(common, "BBTS_SNOW_SHADE"));
        Assert.Equal(SnowCapLook.Pale, Define(common, "BBTS_SNOW_PALE"));
        Assert.Equal(SnowCapLook.LightKnee, Define(common, "BBTS_SNOW_LIGHT_KNEE"));
        Assert.Equal(SnowCapLook.LightMax, Define(common, "BBTS_SNOW_LIGHT_MAX"));
        Assert.Contains("albedo = lerp(albedo, float3(0.90, 0.93, 0.98) * shade, cap * BBTS_SNOW_COVER);", common);
        Assert.Equal((0.90f, 0.93f, 0.98f), SnowCapLook.Snow);
        Assert.Contains("SnowCapLook.Target(_snow, snowing, strength, temp,", ClientFile("Scripts", "Sky.cs"));
    }

    /// <summary>Every shader that paints the cap must also limit the light on it, or a meadow would glare beside a calm roof.</summary>
    [Fact]
    public void EveryShaderThatPaintsTheCap_LimitsItsLight()
    {
        string folder = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Shaders");
        int found = 0;
        foreach (string path in Directory.GetFiles(folder, "*.shader"))
        {
            string shader = File.ReadAllText(path);
            if (!shader.Contains("BbtsWeatherSurface(", StringComparison.Ordinal))
            {
                continue;
            }

            found++;
            Assert.True(shader.Contains("snowCap = BbtsWeatherSurface(", StringComparison.Ordinal), Path.GetFileName(path) + " drops the snow cover");
            Assert.True(shader.Contains("BbtsSnowLight(", StringComparison.Ordinal) || shader.Contains(", snowCap)", StringComparison.Ordinal),
                Path.GetFileName(path) + " lights the snow without the limit");
        }

        Assert.True(found >= 5, $"only {found} shaders paint the snow cap");
        Assert.Contains("BbtsApplyHaze(BbtsSnowLight(col, albedo, snowCap), wp, sky)", ClientFile("Shaders", "MeadowLight.hlsl"));
    }

    private static float Define(string shader, string name)
    {
        var match = Regex.Match(shader, "#define " + name + @" (?<v>[0-9.]+)", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(2));
        Assert.True(match.Success, name + " is gone");
        return float.Parse(match.Groups["v"].Value, CultureInfo.InvariantCulture);
    }
}
