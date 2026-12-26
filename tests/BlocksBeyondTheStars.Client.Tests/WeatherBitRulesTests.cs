// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The finer weather particles of Medium and High: the rules (<see cref="WeatherBitRules"/>) run here; of the drawing side
/// (<c>WeatherBits</c>, <c>WeatherBit.shader</c>) the sources are read, for who gets it and that everybody else keeps what they had.
/// </summary>
public sealed class WeatherBitRulesTests
{
    private const int Pool = 280; // WeatherFx3D.Pool

    private static readonly string[] Kinds = { "snow", "hail", "ash", "spores", "rain", "drizzle", "sleet", "acid", "meteor", "dust", "sandstorm" };

    private static string Read(string folder, string file)
        => File.ReadAllText(Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", folder, file));

    [Theory]
    [InlineData("snow", WeatherBitForm.Flake, WeatherForms.Snow)]
    [InlineData("hail", WeatherBitForm.Flake, WeatherForms.Hail)]
    [InlineData("ash", WeatherBitForm.Flake, WeatherForms.Ash)]
    [InlineData("spores", WeatherBitForm.Flake, WeatherForms.Spore)]
    [InlineData("rain", WeatherBitForm.Streak, 0)]
    [InlineData("drizzle", WeatherBitForm.Streak, 0)]
    [InlineData("sleet", WeatherBitForm.Streak, 0)]
    [InlineData("acid", WeatherBitForm.Streak, 0)]
    [InlineData("meteor", WeatherBitForm.Streak, 0)]
    [InlineData("dust", WeatherBitForm.Blown, WeatherForms.Sand)]
    [InlineData("sandstorm", WeatherBitForm.Blown, WeatherForms.Sand)]
    public void EveryKindOfWeather_WearsItsOwnForm(string kind, WeatherBitForm form, int cell)
    {
        var look = WeatherBitRules.LookFor(kind);
        Assert.Equal(form, look.Form);
        Assert.Equal(cell, look.Cell);
        Assert.InRange(look.Cell + look.Cells, 1, WeatherForms.CellCount);
    }

    [Fact]
    public void AStorm_LengthensTheRain_AndFrost_TurnsGritIntoSpindrift()
    {
        Assert.True(WeatherBitRules.LookFor("rain", storm: true).LengthTo > WeatherBitRules.LookFor("rain").LengthTo);
        Assert.Same(WeatherBitRules.LookFor("snow"), WeatherBitRules.LookFor("snow", storm: true, frozen: true));
        Assert.Equal(WeatherForms.Ice, WeatherBitRules.LookFor("dust", frozen: true).Cell);
        Assert.Same(WeatherBitRules.LookFor("rain"), WeatherBitRules.LookFor("something new")); // as WeatherFx3D.StyleFor: rain
    }

    /// <summary>What did not shine by itself before must not glow at night now.</summary>
    [Fact]
    public void OnlyAsh_Spores_AndMeteors_ShineByThemselves()
    {
        foreach (string kind in Kinds)
        {
            Assert.Equal(kind is "ash" or "spores" or "meteor" ? 1f : 0f, WeatherBitRules.LookFor(kind).OwnLight);
        }
    }

    [Fact]
    public void NoParticle_IsBig_AndNoneIsDrawnRightInFrontOfTheEye()
    {
        foreach (string kind in Kinds)
        {
            foreach (bool frozen in new[] { false, true })
            {
                var look = WeatherBitRules.LookFor(kind, storm: true, frozen);
                for (int i = 0; i < Pool; i++)
                {
                    Assert.InRange(WeatherBitRules.Size(look, i), look.SizeFrom, look.SizeTo);
                }

                Assert.InRange(look.SizeTo, 0.03f, 0.18f);
                if (look.Form == WeatherBitForm.Blown)
                {
                    Assert.Equal(0f, look.NearTo); // WindGrit.GrainFade fades it already, by its colour
                }
                else
                {
                    Assert.True(look.NearFrom >= 0.6f && look.NearTo > look.NearFrom, kind);
                }
            }
        }
    }

    /// <summary>The bars of the plain look were too broad. A streak is far slimmer; what it loses in width it gets back in length and
    /// brightness. <paramref name="thinAxis"/> is the thin axis of WeatherFx3D.StyleFor.</summary>
    [Theory]
    [InlineData("rain", 0.03f)]
    [InlineData("drizzle", 0.02f)]
    [InlineData("sleet", 0.05f)]
    [InlineData("acid", 0.04f)]
    [InlineData("meteor", 0.04f)]
    public void AStreak_IsMuchSlimmerThanTheOldBar(string kind, float thinAxis)
    {
        float bar = WindGrit.Shape(thinAxis, 1f, thinAxis, false).Size;
        foreach (bool storm in new[] { false, true })
        {
            var look = WeatherBitRules.LookFor(kind, storm);
            float mean = Enumerable.Range(0, Pool).Average(i => WeatherBitRules.Size(look, i));
            Assert.InRange(mean / bar, 0.35f, 0.70f);
            Assert.True(look.SizeTo < bar, kind);
            Assert.InRange(look.Slim, 0.01f, 0.026f); // no broad bar right before the eye either
            Assert.True(look.LengthFrom > 3f * look.SizeTo, kind);
        }
    }

    /// <summary>A drop that has just fallen past the eye still trails its tail before it: the fade asks the nearest point of the line.</summary>
    [Fact]
    public void AStreakFades_ByItsNearestPoint_NotByItsHead()
    {
        Assert.Contains("nearest - _Near.x", Read("Shaders", "WeatherBit.shader"));
    }

    /// <summary>Ash is dull grey char that comes down calmly: nothing about it may remind of a leaf.</summary>
    [Fact]
    public void Ash_IsCalmGreyChar_AndNothingElseIs()
    {
        var ash = WeatherBitRules.LookFor("ash");
        Assert.Equal(1f, ash.Char);
        Assert.InRange(ash.Rock, 0.5f, 0.6f);
        Assert.InRange(ash.Flutter, 0f, 0.15f);
        Assert.InRange(ash.Turn, 0f, 1f);
        Assert.Equal(0f, ash.Glint);
        foreach (string kind in Kinds.Where(k => k != "ash"))
        {
            Assert.Equal(0f, WeatherBitRules.LookFor(kind).Char);
        }
    }

    /// <summary>Falling water and snow never took the light of the world, so a night's rain was always seen. Blown grit does take it.</summary>
    [Fact]
    public void WaterAndSnow_KeepMostOfTheirLightAtNight_ButGritDoesNot()
    {
        foreach (string kind in Kinds)
        {
            foreach (bool frozen in new[] { false, true })
            {
                var look = WeatherBitRules.LookFor(kind, storm: true, frozen);
                Assert.InRange(look.Night, look.Form == WeatherBitForm.Blown ? 0.01f : WeatherBitRules.NightLight, look.Form == WeatherBitForm.Blown ? 0.15f : 1f);
            }
        }

        Assert.InRange(WeatherBitRules.NightLight, 0.7f, 0.95f);
        Assert.True(WeatherBitRules.Splash.Night < WeatherBitRules.NightLight);
    }

    /// <summary>The slot reaches the shader in the particle's age. The particle system counts time on it after we wrote it, so it
    /// must survive a long frame.</summary>
    [Fact]
    public void TheSlot_SurvivesTheWayThroughTheParticlesAge()
    {
        Assert.True(Pool <= WeatherBitRules.SlotSteps);
        for (int i = 0; i < WeatherBitRules.SlotSteps; i++)
        {
            float remaining = 1000f * (1f - WeatherBitRules.SlotAge(i));
            foreach (float frame in new[] { 0f, 0.016f, 0.4f })
            {
                float age = 1f - ((remaining - frame) / 1000f);
                Assert.Equal(i, (int)MathF.Floor(age * WeatherBitRules.SlotSteps));
            }
        }
    }

    /// <summary>A swaying flake lands where and when it always did: the sway takes it nowhere on average and never lifts it.</summary>
    [Theory]
    [InlineData("snow", 1.5f)]
    [InlineData("ash", 1.8f)]
    [InlineData("spores", 2.2f)]
    public void AFlake_Sways_ButGoesNowhere(string kind, float drift)
    {
        var look = WeatherBitRules.LookFor(kind);
        Assert.True(look.Sways);
        for (int slot = 0; slot < Pool; slot += 31)
        {
            double across = 0, along = 0, fall = 0;
            const int Steps = 12000;
            for (int s = 0; s < Steps; s++)
            {
                var (a, l, f) = WeatherBitRules.Sway(look, slot, s * 0.05f, drift);
                Assert.InRange(Math.Abs(a), 0f, drift * 1.001f);
                Assert.InRange(f, 0.5f, 1.5f);
                across += a;
                along += l;
                fall += f;
            }

            Assert.InRange(across / Steps, -0.03, 0.03);
            Assert.InRange(along / Steps, -0.03, 0.03);
            Assert.InRange(fall / Steps, 0.98, 1.02);
        }
    }

    [Fact]
    public void HailAndStreaks_DoNotSway()
    {
        foreach (string kind in Kinds.Except(new[] { "snow", "ash", "spores" }))
        {
            Assert.False(WeatherBitRules.LookFor(kind).Sways, kind);
        }
    }

    [Fact]
    public void BlownGrit_IsAMixture_OfGrainsLinesAndAFewWisps()
    {
        int lines = WeatherBitRules.BlownCycle - WeatherBitRules.BlownGrains - WeatherBitRules.BlownWisps;
        Assert.True(lines >= WeatherBitRules.BlownWisps && WeatherBitRules.BlownGrains > 0 && WeatherBitRules.BlownWisps > 0);
        for (int i = 0; i < Pool; i++)
        {
            Assert.InRange(WeatherBitRules.GrainAlpha(i), 0.70f, 1f);
        }
    }

    /// <summary>Low, Potato, phones and the browser keep their picture and their cost; one build can show both.</summary>
    [Fact]
    public void OnlyMediumAndHigh_OnADesktop_GetTheForms_AndThereIsASwitch()
    {
        string bits = Read("Scripts", "WeatherBits.cs");
        Assert.Contains("Wanted => !Off && HighDetails.DesktopClass && FxKit.Preset >= QualityPreset.Medium;", bits);
        Assert.Contains("if (!Wanted || !Ready())", bits);
        Assert.Contains("case \"weatherbits\": WeatherBits.Off = true;", Read("Scripts", "LookProbe.cs"));
        Assert.Contains("look.Glint * FxKit.FlashScale", bits); // Reduce flashes
    }

    /// <summary>The plain look, line by line where it could slip: dots and bars, the straight swirl, the soft puff.</summary>
    [Fact]
    public void WithoutTheForms_TheWeatherIsDrawnAsItAlwaysWas()
    {
        string fx = Read("Scripts", "WeatherFx3D.cs"), joint = Read("Scripts", "WeatherFx3D.Bits.cs"), grit = Read("Scripts", "WeatherFx3D.Grit.cs");
        Assert.Contains("_psr.sharedMaterial = flakes ? FxKit.SoftAlphaMaterial() : FxKit.StreakMaterial();", fx);
        Assert.Contains("FxKit.Emit(FxKit.Kind.Dust, surface, Vector3.up * 0.6f, 0.22f, 0.28f, c);", fx);
        Assert.Contains("part.startSize = f.Grit ? f.Size * WindGrit.GrainSize(i) : f.Size;", fx);
        Assert.Contains("float wobble = Mathf.Sin(f.T * 2.2f + i) * f.S.Drift;", joint);
        Assert.Contains("return f.Drive + f.Across * wobble + new Vector3(0f, vertical, 0f);", joint);
        Assert.Contains("Color onGrain = litByShader ? Color.white : light;", grit);
        Assert.Contains($"private const int Pool = {Pool};", fx); // no weather gets more particles for the new look
    }

    /// <summary>A puddle and the sea show the ring of a drop, a meadow hardly does.</summary>
    [Fact]
    public void TheRing_IsStrongOnWater_AndFaintOnLand()
    {
        string shader = Read("Shaders", "WeatherBit.shader");
        Assert.Contains("#define BIT_ON_LAND 0.35", shader);
        Assert.Contains("alpha *= ring > 0.5 && v.velocityYZ.x < 0.0005 ? BIT_ON_LAND : 1.0;", shader);
        Assert.Contains("new Vector3(chance, onWater ? 1f : 0f, 0f) * SplashData", Read("Scripts", "WeatherBits.cs"));
    }

    /// <summary>Every world makes its own two materials; nobody else destroys them.</summary>
    [Fact]
    public void TheMaterials_GoWithTheWeather()
    {
        string bits = Read("Scripts", "WeatherBits.cs"), joint = Read("Scripts", "WeatherFx3D.Bits.cs");
        Assert.Equal(2, bits.Split("new Material(").Length - 1);
        Assert.Contains("Object.Destroy(_dropsMaterial);", bits);
        Assert.Contains("Object.Destroy(_splashMaterial);", bits);
        Assert.Contains("_bits?.Release();", joint[joint.IndexOf("private void OnDestroy()", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void TheShader_CountsAsTheRulesDo_AndBringsNoVariants()
    {
        string shader = Read("Shaders", "WeatherBit.shader");
        Assert.Contains($"#define BIT_SLOTS {WeatherBitRules.SlotSteps}.0", shader);
        Assert.Contains("BBTS_DESKTOP_SWITCH(float, _Sc_ScreenFx);", shader);
        Assert.Contains("BBTS_DESKTOP_SWITCH(float, _Sc_SoftParticles);", shader);
        Assert.Contains("new Vector4(look.Cell, look.Cells, look.Char, look.Night)", Read("Scripts", "WeatherBits.cs"));
        Assert.Contains("new Vector4(look.LengthFrom, look.LengthTo, look.Head, look.Slim)", Read("Scripts", "WeatherBits.cs"));
        Assert.Contains("lit += max(_Cells.w - ", shader);
        Assert.Contains("min(size, _Length.w * dist)", shader);
        Assert.DoesNotContain("multi_compile", shader);
        Assert.DoesNotContain("shader_feature", shader);
        for (int form = 0; form < 4; form++)
        {
            Assert.Contains($"//   {form} {((WeatherBitForm)form).ToString().ToLowerInvariant()}", shader);
        }
    }
}
