// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using BlocksBeyondTheStars.Client;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>The great body of a planet's sky (<see cref="GreatBodyRules"/>): which one, how wide, how it goes over the sky, and that it
/// never stands before the sun.</summary>
public sealed class GreatBodyRulesTests
{
    private const double Deg = Math.PI / 180.0;

    private static GreatBodyRules.Candidate Body(string id, float prominence, bool moon = false, bool rock = false)
        => new(id, moon, rock, prominence);

    [Fact]
    public void Pick_TakesTheMostProminentWorld_AndAMoonBesideIt()
    {
        var pick = GreatBodyRules.Pick(new[] { Body("a", 5f), Body("rock", 90f, rock: true), Body("b", 40f), Body("m", 9f, moon: true), Body("c", 30f) });
        Assert.Equal((2, 3), pick);
        Assert.Equal((1, 0), GreatBodyRules.Pick(new[] { Body("a", 5f), Body("b", 40f, moon: true) }));
    }

    [Fact]
    public void Pick_InventsNothing()
    {
        Assert.Equal((-1, -1), GreatBodyRules.Pick(Array.Empty<GreatBodyRules.Candidate>()));
        Assert.Equal((1, -1), GreatBodyRules.Pick(new[] { Body("r1", 5f, rock: true), Body("r2", 6f, rock: true) }));
    }

    [Fact]
    public void Pick_DoesNotHangOnTheOrderOfTheMap()
    {
        var bodies = new[] { Body("a", 7f), Body("b", 7f), Body("c", 3f, moon: true), Body("d", 3f, moon: true) };
        var turned = bodies.Reverse().ToArray();
        var (great, companion) = GreatBodyRules.Pick(bodies);
        var (greatTurned, companionTurned) = GreatBodyRules.Pick(turned);
        Assert.Equal(bodies[great].Id, turned[greatTurned].Id);
        Assert.Equal(bodies[companion].Id, turned[companionTurned].Id);
    }

    [Fact]
    public void Widths_StayInTheirBounds_AndSpreadOverThem()
    {
        var widths = Enumerable.Range(0, 400).Select(i => GreatBodyRules.GreatWidth("world" + i, "body", rock: false, 2f)).ToArray();
        Assert.All(widths, w => Assert.InRange(w, 16f, 28f));
        Assert.True(widths.Min() < 17f && widths.Max() > 27f);
        Assert.All(Enumerable.Range(0, 200), i => Assert.InRange(GreatBodyRules.GreatWidth("w" + i, "r", rock: true, 1f), 5f, 8f));
        Assert.All(Enumerable.Range(0, 200), i => Assert.InRange(GreatBodyRules.CompanionWidth("w" + i, "m", 1f), 4f, 6f));
        Assert.Equal(33f, GreatBodyRules.GreatWidth("w", "parent", rock: false, 33f)); // a moon's own planet keeps its true size
        Assert.Equal(9f, GreatBodyRules.CompanionWidth("w", "m", 9f));
    }

    [Fact]
    public void ThePath_IsLow_AndGoesDownCompletely()
    {
        for (int i = 0; i < 400; i++)
        {
            string world = "world" + i;
            float width = GreatBodyRules.GreatWidth(world, "b", rock: false, i % 7 == 0 ? 33f : 2f);
            float peak = GreatBodyRules.Peak(world, "b", width);
            Assert.InRange(peak, 20f, 38f);
            float lowest = GreatBodyRules.Direction(-0.25f, 0f, 90f, peak).Y;
            Assert.False(GreatBodyRules.InSight(lowest, width));
            Assert.InRange(GreatBodyRules.Sweep(world, "b"), 70f, 100f);
        }
    }

    /// <summary>The bearing springs back once in a cycle. That must happen out of sight, and nowhere else may the disc jump.</summary>
    [Fact]
    public void AcrossTheWrapOfTheClock_NothingInSightJumps()
    {
        const float Width = 33f, Peak = 22f;
        for (int i = 0; i < 4000; i++)
        {
            float clock = i / 1000f;
            var a = GreatBodyRules.Direction(GreatBodyRules.Cycle(clock), 40f, 100f, Peak);
            var b = GreatBodyRules.Direction(GreatBodyRules.Cycle(clock + 0.001f), 40f, 100f, Peak);
            if (GreatBodyRules.InSight(a.Y, Width) || GreatBodyRules.InSight(b.Y, Width))
            {
                Assert.True((a - b).Length() < 0.006f, $"jump at {clock}");
            }
        }
    }

    [Fact]
    public void TheDisc_NeverMeetsTheSun()
    {
        int turned = 0;
        for (int i = 0; i < 300; i++)
        {
            string world = "world" + i;
            float width = GreatBodyRules.GreatWidth(world, "b", rock: false, 2f);
            float peak = GreatBodyRules.Peak(world, "b", width), sweep = GreatBodyRules.Sweep(world, "b");
            float bearing = i * 37 % 360, phase = i * 61 % 100 / 100f;
            float rate = new[] { 1.02f, 0.97f, 2.4f, 3.6f, -1.5f, 0.1f }[i % 6];
            float turn = GreatBodyRules.TurnFromSun(-0.1f, phase, rate, bearing, sweep, peak, width, ToSun);
            turned += turn != 0f ? 1 : 0;
            float least = 360f;
            for (float c = -0.25f; c < 0.75f; c += 0.004f)
            {
                var body = GreatBodyRules.Direction(c, bearing + turn, sweep, peak);
                var sun = ToSun(phase + ((c + 0.1f) / rate));
                if (sun.Y > 0f && GreatBodyRules.InSight(body.Y, width))
                {
                    least = Math.Min(least, (float)(Math.Acos(Math.Clamp(Vector3.Dot(body, sun), -1f, 1f)) / Deg));
                }
            }

            Assert.True(least >= (width * 0.5f) + GreatBodyRules.SunHalfWidth + 3f, $"{world}: {least:F1} degrees at a rate of {rate}, turned by {turn}");
        }

        Assert.InRange(turned, 30, 120); // where they do not meet the true bearing stays
    }

    /// <summary>Whoever arrives in the middle of a passage finds the body where the others see it.</summary>
    [Fact]
    public void TheTurn_IsTheSame_WheneverInThePassageItIsAsked()
    {
        for (int i = 0; i < 40; i++)
        {
            float bearing = i * 41 % 360, phase = i * 17 % 100 / 100f;
            float first = GreatBodyRules.TurnFromSun(-0.1f, phase, 1.03f, bearing, 85f, 30f, 24f, ToSun);
            float later = GreatBodyRules.TurnFromSun(0.3f, phase + (0.4f / 1.03f), 1.03f, bearing, 85f, 30f, 24f, ToSun);
            Assert.InRange(Math.Abs(first - later), 0f, 4.01f); // one step: the rounding of the clock
        }
    }

    /// <summary>A turn is searched for once in a passage. The rise hour stands still as long as the clocks run, whatever the place in the
    /// passage, and is another one in the next passage and after somebody has set the clock.</summary>
    [Theory]
    [InlineData(1.03f)]
    [InlineData(2.4f)]
    [InlineData(0.4f)]
    [InlineData(-1.5f)]
    public void TheRiseHour_TellsOnePassageFromTheNext(float rate)
    {
        const float Time = 0.3f;
        float first = GreatBodyRules.RiseHour(-0.25f, Time, rate);
        for (float c = -0.25f; c < 0.75f; c += 0.01f)
        {
            float hour = Time + ((c + 0.25f) / rate);
            Assert.False(GreatBodyRules.OtherPassage(GreatBodyRules.RiseHour(c, hour - (float)Math.Floor(hour), rate), first), $"at {c}");
        }

        float next = Time + (1f / rate);
        Assert.True(GreatBodyRules.OtherPassage(GreatBodyRules.RiseHour(-0.25f, next - (float)Math.Floor(next), rate), first));
        Assert.True(GreatBodyRules.OtherPassage(GreatBodyRules.RiseHour(-0.25f, Time + 0.2f, rate), first));
        Assert.False(GreatBodyRules.OtherPassage(0.999f, 0.001f)); // the hours close in a ring
    }

    /// <summary>A body that hangs in the sky for days has one turn for every hour: no hour asks for another search.</summary>
    [Fact]
    public void TheRiseHour_OfABodyThatHangs_NeverChanges()
        => Assert.All(Enumerable.Range(0, 100), i => Assert.Equal(0f, GreatBodyRules.RiseHour((i / 100f) - 0.25f, i * 37 % 100 / 100f, 0.05f)));

    [Theory]
    [InlineData("SkyBodyPhase.shader", "_Vista (\"Great body of a planet's sky: x 1 with air, 2 without, y covers the stars, z seen, w haze (0 = off)\", Vector) = (0, 0, 0, 0)")]
    [InlineData("SkyBodyPhase.shader", "if (_Vista.x > 0.0)")]
    [InlineData("SkyBodyPhase.shader", "Blend [_SrcBlend] [_DstBlend]")]
    [InlineData("SkyBodyPhase.shader", "_SrcBlend (\"Source blend\", Float) = 1")]
    [InlineData("SkyBodyPhase.shader", "_DstBlend (\"Destination blend\", Float) = 0")] // every other globe covers what is behind it
    public void TheShader_DrawsItOnlyWhereItIsAsked(string shader, string line) => Assert.Contains(line, Read("Shaders", shader));

    /// <summary>In the evening the disc draws the sky behind it itself: every term of the dome's sky has to be in it, the wide glow of the
    /// sun too, or the disc is dark in the afterglow.</summary>
    [Theory]
    [InlineData("pow(sd, 8.0) * 0.5 + pow(sd, 64.0) * 1.2", "pow(halo, 8.0) * 0.5 + pow(halo, 64.0) * 1.2")]
    [InlineData("zenith *= 1.0 - pow(saturate(dot(d, normalize(_Sc_SunDir.xyz))), 12.0);", "(1.0 - pow(halo, 12.0))")]
    [InlineData("BbtsHorizonBand(d, sky, sunCol) + BbtsSkyWarm(d, sky) + BbtsNightGlow(d)", "BbtsHorizonBand(d, sky, _Sc_Light.rgb) + BbtsSkyWarm(d, sky) + BbtsNightGlow(d)")]
    public void TheSkyBehindTheDisc_IsTheSkyOfTheDome(string dome, string behind)
    {
        Assert.Contains(dome, Read("Shaders", "Atmosphere.shader"));
        Assert.Contains(behind, Read("Shaders", "SkyBodyPhase.shader"));
    }

    /// <summary>By day the disc was lit from the eye and stood in the sky as a flat plate. On Medium and High the light comes from where the
    /// sun stands, and the shaded side takes the sky's own colour: added to it, never darker. Low, Potato and the browser keep theirs.</summary>
    [Theory]
    [InlineData("Scripts", "GreatSkyBody.cs", "bool fine = HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;")]
    [InlineData("Scripts", "GreatSkyBody.cs", "Vector3 light = fine && air ? LightFrom(sunDir, to.normalized, day) : (sunDir - (to.normalized * (0.80f * day))).normalized;")]
    [InlineData("Scripts", "GreatSkyBody.cs", "lit = Mathf.Lerp(lit, least, day);")] // the true phase at night
    [InlineData("Shaders", "SkyBodyPhase.shader", "bool shaded = _Octaves > 0.0;")]
    [InlineData("Shaders", "SkyBodyPhase.shader", "float lit = shaded ? smoothstep(-0.20, 0.70, ndl) : smoothstep(-0.25, 0.85, ndl);")]
    [InlineData("Shaders", "SkyBodyPhase.shader", "float3 hazy = shaded ? sky * ((0.06 + 0.12 * rim) * (1.0 - lit)) : float3(0.0, 0.0, 0.0);")]
    public void ByDay_TheDiscHasAShadedSide_InTheColourOfTheSky(string folder, string file, string line) => Assert.Contains(line, Read(folder, file));

    [Theory]
    [InlineData("LookProbe.cs", "case \"bigplanet\": BigPlanetOff = true; return true;")]
    [InlineData("PerfProbe.Sweep.cs", "yield return (\"bigplanet\", on => LookProbe.BigPlanetOff = !on);")]
    [InlineData("GreatSkyBody.cs", "if (!_planned || (!sphere.gameObject.activeSelf && GreatBodyRules.OtherPassage(rise, _rise)))")] // one search a passage, unseen
    [InlineData("SkyBodiesView.cs", "&& AirLook.OnGround(Game) && !LookProbe.BigPlanetOff;")] // nothing changes in a station and in space
    public void TheSwitch_AndThePlace(string script, string line) => Assert.Contains(line, Read("Scripts", script));

    /// <summary>The small discs stand one before the other, each wholly in front of the next: blended discs have no other way to cover each
    /// other. The sky holds at most 14 bodies; even if all the small ones were six degrees wide there is room for them.</summary>
    [Fact]
    public void TheSmallDiscs_StandOneBeforeTheOther()
    {
        float share = 1f;
        for (int i = 0; i < 13; i++)
        {
            const float Width = 6f;
            float next = SkyDiscRow.Before(share, Width);
            Assert.True(next < share && next > SkyDiscRow.Nearest);
            Assert.True(next <= (share * (1f - MathF.Sin(Width * 0.5f * (float)Deg))) + 1e-5f); // its rim lies before the foremost point of the one behind
            share = next;
        }

        Assert.Equal(SkyDiscRow.Nearest, SkyDiscRow.Before(SkyDiscRow.Nearest, 20f)); // never into the camera
    }

    /// <summary>Low, Potato, the browser and a sky without air keep the opaque globes, and so does everything with the switch off. The planet's
    /// own ring stays in front of all of them.</summary>
    [Theory]
    [InlineData("SkyBodiesView.cs", "=> !LookProbe.SmallMoonsOff && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium && !Game.Environment.SpaceSky;")]
    [InlineData("SkyBodiesView.cs", "if (!ground || (b.Great.IsSmall && !SmallDiscsLieInTheSky))")]
    [InlineData("SkyBodiesView.cs", "GreatSkyBody.LineUp(_bodies.ConvertAll(b => b.Great));")]
    [InlineData("GreatSkyBody.cs", "private const int MoonOrder = 20, BodyOrder = 21, RingOrder = 22;")]
    [InlineData("GreatSkyBody.cs", "internal const int BandOrder = 23;")]
    [InlineData("RingBand.cs", "mr.sortingOrder = GreatSkyBody.BandOrder;")]
    [InlineData("LookProbe.cs", "case \"smallmoons\": SmallMoonsOff = true; return true;")]
    [InlineData("PerfProbe.Sweep.cs", "yield return (\"smallmoons\", on => LookProbe.SmallMoonsOff = !on);")]
    public void TheSmallDiscs_AreForTheDesktop_FromMediumUp(string script, string line) => Assert.Contains(line, Read("Scripts", script));

    /// <summary>The direction to the sun as <c>GameLook.SunRotation</c> turns it: an arc that leans by 32 degrees.</summary>
    private static Vector3 ToSun(float time)
    {
        double a = ((time * 360.0) - 90.0) * Deg, lean = 32.0 * Deg, yaw = 160.0 * Deg;
        double x = -Math.Sin(lean) * Math.Sin(a), y = Math.Cos(lean) * Math.Sin(a), z = -Math.Cos(a);
        return new Vector3((float)((x * Math.Cos(yaw)) + (z * Math.Sin(yaw))), (float)y, (float)((-x * Math.Sin(yaw)) + (z * Math.Cos(yaw))));
    }

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));
}
