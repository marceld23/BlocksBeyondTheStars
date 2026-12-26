// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The day's sky over many worlds, worked out from the colours the server rolls (LOOK.md §1): each keeps its own hue from the horizon
/// to overhead, bright and never brown. Two rules that each looked right on the few worlds of the test pictures had once turned
/// nearly every sky of the galaxy into the same blue, and no test saw it, for none looked at a colour.
/// </summary>
public sealed class OwnSkyTests
{
    /// <summary>What the rules for a blue sky give overhead (linear); only its hue counts here.</summary>
    private static readonly MistRgb Blue = new(0.12f, 0.28f, 0.62f);

    private static readonly MistRgb YellowStar = MistRgb.FromPacked(0xFFF1CE), OrangeStar = MistRgb.FromPacked(0xFFBC6E),
        RedStar = MistRgb.FromPacked(0xFF7444), BlueStar = MistRgb.FromPacked(0x9BB2FF);

    /// <summary>The rolled sky colours of every world type with a day sky, twelve worlds of each, no two at the same place: types share
    /// their sky colours, and the same place would roll the same few again for each.</summary>
    private static List<MistRgb> RolledSkies()
    {
        var skies = new List<MistRgb>();
        foreach (var planet in TestContent.Shared.Planets.Values.Where(p => !p.SpaceSky && !p.Void && p.SkyColor <= 0))
        {
            for (int i = 0; i < 12; i++)
            {
                int n = skies.Count;
                skies.Add(MistRgb.FromPacked(AtmosphereTints.SkyRgb(1001 + (17 * n), $"sys{n % 36}-p{1 + (n % 6)}", planet, WorldDescription.CurrentTerrainGeneration)));
            }
        }

        return skies;
    }

    private static (MistRgb Horizon, MistRgb Overhead) Shown(MistRgb sky, MistRgb star, float plain)
    {
        MistRgb horizon = OwnSky.Clear(OwnSky.UnderStar(sky, star, plain));
        return (horizon, OwnSky.Overhead(horizon, Blue));
    }

    /// <summary>The hue of a linear colour, in degrees: the order of its channels and their distance in sRGB.</summary>
    private static float HueOf(MistRgb linear)
    {
        static float Srgb(float c) => c <= 0.0031308f ? c * 12.92f : (1.055f * MathF.Pow(c, 1f / 2.4f)) - 0.055f;
        return OwnSky.ToHsv(new MistRgb(Srgb(linear.R), Srgb(linear.G), Srgb(linear.B))).Hue;
    }

    private static float Apart(float a, float b)
    {
        float d = Math.Abs(a - b) % 360f;
        return d > 180f ? 360f - d : d;
    }

    private static bool IsBlue(float hue) => hue is >= 195f and < 245f;

    private static bool HasHue(MistRgb sky) => OwnSky.ToHsv(sky).Sat >= 0.10f;

    [Fact]
    public void AWorldThatIsNotBlue_IsNotBlueOverhead()
    {
        var others = RolledSkies().Where(s => HasHue(s) && !IsBlue(OwnSky.ToHsv(s).Hue)).ToList();
        int different = others.Select(s => (s.R, s.G, s.B)).Distinct().Count();
        Assert.True(different > 300, $"only {different} skies of another colour");

        int blue = others.Count(s => IsBlue(HueOf(Shown(s, YellowStar, 1f).Overhead)));
        Assert.True(blue < others.Count * 0.12f, $"{blue} of {others.Count} skies that are not blue are blue overhead"); // the turquoise ones beside it
    }

    [Fact]
    public void TheHueOverhead_IsOfTheHorizonsFamily()
    {
        foreach (MistRgb sky in RolledSkies().Where(HasHue))
        {
            float own = OwnSky.ToHsv(sky).Hue;
            if (own is > 155f and < 250f)
            {
                continue; // blue and its neighbours take the rules for a blue sky
            }

            float over = HueOf(Shown(sky, YellowStar, 1f).Overhead);
            Assert.True(Apart(own, over) < 38f, $"hue {own:F0} at the horizon became {over:F0} overhead");
        }
    }

    [Fact]
    public void ABlueWorld_KeepsTheRulesForABlueSky()
    {
        foreach (int rgb in new[] { 0x8CBFF2, 0x7FA8E8, 0x9FC8F0 })
        {
            MistRgb over = Shown(MistRgb.FromPacked(rgb), YellowStar, 1f).Overhead;
            Assert.Equal((Blue.R, Blue.G, Blue.B), (over.R, over.G, over.B));
        }
    }

    /// <summary>A sky that sinks far below its horizon turns a yellow into olive and an orange into brown.</summary>
    [Fact]
    public void NoSky_IsDarkOverhead()
    {
        foreach (MistRgb sky in RolledSkies().Where(HasHue))
        {
            (MistRgb horizon, MistRgb overhead) = Shown(sky, YellowStar, 1f);
            if (OwnSky.BlueShare(horizon) > 0f)
            {
                continue;
            }

            float share = OwnSky.Luminance(overhead) / OwnSky.Luminance(OwnSky.Linear(horizon));
            Assert.InRange(share, 0.40f, 0.70f);
            if (OwnSky.ToHsv(horizon).Hue is > 20f and < 70f)
            {
                Assert.True(share > 0.59f, $"a yellow sky at {share:F2} of its horizon is mud");
            }
        }
    }

    /// <summary>A strongly coloured star shows in the sky, an ordinary one hardly does. A red one turns it further than an orange one.</summary>
    [Fact]
    public void AStrongStar_ColoursTheSky_AndAnOrdinaryOneDoesNot()
    {
        static float Turned(int sky, MistRgb star, float plain)
            => Apart(OwnSky.ToHsv(MistRgb.FromPacked(sky)).Hue, OwnSky.ToHsv(OwnSky.UnderStar(MistRgb.FromPacked(sky), star, plain)).Hue);

        foreach (int sky in new[] { 0x8CBFF2, 0xE8D89A, 0x8FD0B0, 0xC8A8E0 })
        {
            Assert.InRange(Turned(sky, YellowStar, 1f), 0f, 8f);
        }

        Assert.InRange(Turned(0x8CBFF2, OrangeStar, 0f), 30f, 80f);
        Assert.InRange(Turned(0x8CBFF2, RedStar, 0f), Turned(0x8CBFF2, OrangeStar, 0f) + 5f, 90f);
        Assert.InRange(Turned(0xE8D89A, BlueStar, 0f), 30f, 80f);
    }

    /// <summary>Opposite colours mixed give grey: a turquoise sky under an orange star was beige and a yellow one under a blue star
    /// khaki. Every sky with a hue stays a clear one under every star.</summary>
    [Fact]
    public void NoSky_TurnsGreyUnderAStrongStar()
    {
        foreach (MistRgb star in new[] { OrangeStar, RedStar, BlueStar })
        {
            foreach (MistRgb sky in RolledSkies().Where(HasHue))
            {
                float sat = OwnSky.ToHsv(Shown(sky, star, 0f).Horizon).Sat;
                Assert.True(sat > 0.16f, $"hue {OwnSky.ToHsv(sky).Hue:F0} kept a saturation of {sat:F2}");
            }
        }
    }

    /// <summary>Straight across the colour wheel between blue and orange lies green, which no sunset shows.</summary>
    [Theory]
    [InlineData(0x8CBFF2)]
    [InlineData(0xBDE4F5)]
    [InlineData(0x7FA8E8)]
    public void ABlueSky_UnderAWarmStar_IsNeverGreen(int rgb)
    {
        foreach (MistRgb star in new[] { OrangeStar, RedStar })
        {
            float hue = HueOf(Shown(MistRgb.FromPacked(rgb), star, 0f).Overhead);
            Assert.False(hue is > 60f and < 180f, $"hue {hue:F0} overhead");
        }
    }

    /// <summary>The weather and the hour move a sky's colour a little at a time, and the colour overhead may not jump with it.</summary>
    [Theory]
    [InlineData(0.04f)]
    [InlineData(0.12f)]
    [InlineData(0.30f)]
    public void TheColourOverhead_NeverJumps(float sat)
    {
        foreach ((MistRgb star, float plain) in new[] { (YellowStar, 1f), (OrangeStar, 0f), (RedStar, 0f), (BlueStar, 0f) })
        {
            MistRgb before = Shown(Around(0f, sat), star, plain).Overhead;
            for (int i = 1; i <= 720; i++)
            {
                MistRgb over = Shown(Around(i * 0.5f, sat), star, plain).Overhead;
                float step = Step(before, over);
                Assert.True(step < 0.03f, $"a step of {step:F3} at hue {i * 0.5f:F1}");
                before = over;
            }
        }
    }

    /// <summary>Two greys next to each other look the same under every star, whichever way their last digit leans.</summary>
    [Fact]
    public void NeighbouringGreys_StayNeighbours()
    {
        foreach (MistRgb star in new[] { OrangeStar, RedStar, BlueStar })
        {
            MistRgb grey = Shown(MistRgb.FromPacked(0xD4D4D4), star, 0f).Overhead;
            foreach (int near in new[] { 0xD4D4D5, 0xD5D4D4, 0xD4D5D4 })
            {
                Assert.InRange(Step(grey, Shown(MistRgb.FromPacked(near), star, 0f).Overhead), 0f, 0.03f);
            }
        }
    }

    private static float Step(MistRgb a, MistRgb b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

    private static MistRgb Around(float hue, float sat)
    {
        float Channel(float shift) => 0.9f * (1f - (sat * (1f - Math.Clamp(Math.Abs((((hue / 60f) + shift) % 6f) - 3f) - 1f, 0f, 1f))));
        return new MistRgb(Channel(0f), Channel(4f), Channel(2f));
    }

    /// <summary>The client's sky takes its colours from these rules, on every preset, and the rule for overhead has the last word.</summary>
    [Fact]
    public void TheSky_TakesItsColourFromTheseRules()
    {
        string look = Script("Sky.Look.cs"), sky = Script("Sky.cs");
        Assert.Contains("ToColor(OwnSky.Clear(ToRgb(sky)))", look);
        Assert.Contains("Overcast(ToColor(OwnSky.UnderStar(ToRgb(skyBase), ToRgb(sunHue), PlainStar(sunColor))))", sky); // the star before the weather
        Assert.Contains("sky = LuminousSky(sky, seenDay, weatherIntensity, blue, high);", sky);
        Assert.Contains("cleanBase = LuminousSky(cleanBase, seenDay, weatherIntensity, blue, high);", sky);
        Assert.Contains("lookZenithBase = LuminousSky(lookZenithBase, seenDay, weatherIntensity, 1f, 0f);", sky); // the shade keeps its hue

        int published = look.IndexOf("Shader.SetGlobalVector(SkyZenithId", StringComparison.Ordinal);
        int last = look.LastIndexOf("zenith = ", published, StringComparison.Ordinal);
        Assert.StartsWith("zenith = Color.Lerp(zenith, ToColor(OwnSky.Overhead(ToRgb(cleanBase), ToRgb(zenith))), byDay * high);", look[last..], StringComparison.Ordinal);
        Assert.InRange(look.IndexOf("SkyBlue(shade, evening)", StringComparison.Ordinal), 0, last); // a rule for blue skies never comes after it
        Assert.Contains("float day = air && !AirOff ? Ramp(EveningEnds, DayBegins, sunHeight) : 0f;", Script("AirLook.cs")); // no weather in it …
        Assert.Contains("HighSun = painted ? 0f : day;", Script("AirLook.cs")); // … and not the finer light's share, which Low has not
    }

    private static string Script(string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts", file));
}
