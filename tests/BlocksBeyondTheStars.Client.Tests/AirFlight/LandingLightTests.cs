// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4793: the light under a ship that flies low in the dark or in fog.</summary>
[Trait("Suite", "ClientCore")]
public sealed class LandingLightTests
{
    private const float Noon = 0.9f, Night = -0.6f, Clear = float.PositiveInfinity;

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));

    [Theory]
    [InlineData(20f, Noon, Clear, false)]
    [InlineData(20f, Night, Clear, true)]
    [InlineData(20f, Noon, 128f, true)]    // fog by day
    [InlineData(200f, Night, Clear, false)] // high up it would reach nothing
    [InlineData(200f, Noon, 128f, false)]
    public void ItShines_LowInTheDarkOrInFog(float height, float sun, float haze, bool on)
    {
        Assert.Equal(on, LandingLightRules.Wanted(false, height, sun, haze));
        Assert.Equal(on, LandingLightRules.Wanted(true, height, sun, haze));
    }

    /// <summary>A ship that hovers at a limit, a sun that stands at one and a haze that breathes around one switch it once.</summary>
    [Fact]
    public void ItDoesNotFlicker()
    {
        Assert.False(LandingLightRules.Wanted(false, 65f, Night, Clear));
        Assert.True(LandingLightRules.Wanted(true, 65f, Night, Clear));
        Assert.False(LandingLightRules.Wanted(false, 20f, 0.12f, Clear));
        Assert.True(LandingLightRules.Wanted(true, 20f, 0.12f, Clear));
        Assert.False(LandingLightRules.Wanted(false, 20f, Noon, 215f));
        Assert.True(LandingLightRules.Wanted(true, 20f, Noon, 215f));
        Assert.True(LandingLightRules.EaseSeconds >= 0.3f); // it comes and goes softly, for "fewer flashes" too
    }

    [Fact]
    public void OnlyTheWeathersHaze_IsFog()
    {
        Assert.Equal(128f, LandingLightRules.WeatherHaze(true, 128f, 512f));
        Assert.Equal(Clear, LandingLightRules.WeatherHaze(false, 128f, 512f)); // the haze is switched off
        Assert.Equal(Clear, LandingLightRules.WeatherHaze(true, 128f, 128f));  // land that is not ready yet
        Assert.Equal(128f, LandingLightRules.WeatherHaze(true, 128f, 0f));     // no far land at all
    }

    [Fact]
    public void FromHigherUp_ItIsStronger()
    {
        Assert.Equal(2.5f, LandingLightRules.Power(0f), 3);
        Assert.Equal(2.5f, LandingLightRules.Power(-3f), 3);
        Assert.Equal(4.5f, LandingLightRules.Power(60f), 3);
        Assert.Equal(4.5f, LandingLightRules.Power(500f), 3);
        Assert.True(LandingLightRules.DownDegrees + LandingLightRules.ConeDegrees > 90f); // the place right under the ship is in it
    }

    /// <summary>Lamp and landing light share the shaders' one own lamp.</summary>
    [Fact]
    public void TheSuitLamp_RestsInTheAir()
    {
        string gear = Script("PlayerController.Gear.cs");
        Assert.Contains("bool on = LampOn && Camera != null && !(Game is { Airborne: true });", gear);
        int publish = gear.IndexOf("private void PublishLamp()", StringComparison.Ordinal);
        int rest = gear.IndexOf("if (_lampLit && Game is { Airborne: true })", publish, StringComparison.Ordinal);
        Assert.InRange(rest, publish, gear.IndexOf("Headlamp.PublishLocal(", publish, StringComparison.Ordinal));

        string light = Script("LandingLight.cs");
        Assert.Contains("[DefaultExecutionOrder(200)]", light);
        Assert.Contains("private void OnDisable() => Dark();", light);
        Assert.Contains("gameObject.AddComponent<LandingLight>();", Script("FarSightView.cs"));
        Assert.DoesNotContain("QualityPreset", light); // every graphics level and the browser
    }
}
