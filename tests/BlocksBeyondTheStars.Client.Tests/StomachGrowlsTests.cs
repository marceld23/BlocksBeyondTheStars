// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4847: a hungry stomach growls instead of beeping — rarely, never the same take twice, once per hungry spell at home, one
/// soft growl per emptied bar where hunger does no harm, and never into the oxygen alarm.
/// </summary>
public sealed class StomachGrowlsTests
{
    private const float Frame = 1f / 60f;
    private const float Slack = 3 * Frame;

    private static List<(float At, BodyCue Cue)> Run(StomachGrowls stomach, float seconds, Func<float, float> food,
        StomachMode mode = StomachMode.Warns, bool atHome = false, bool airAlarm = false)
    {
        var cues = new List<(float, BodyCue)>();
        int frames = (int)Math.Round(seconds / Frame);
        for (int i = 0; i < frames; i++)
        {
            float t = i * Frame;
            var cue = stomach.Tick(Frame, new StomachInput(mode, food(t), atHome), airAlarm);
            if (!cue.IsNone)
            {
                cues.Add((t, cue));
            }
        }

        return cues;
    }

    private static List<(float At, BodyCue Cue)> Run(StomachGrowls stomach, float seconds, float food,
        StomachMode mode = StomachMode.Warns, bool atHome = false, bool airAlarm = false)
        => Run(stomach, seconds, _ => food, mode, atHome, airAlarm);

    [Fact]
    public void AFedStomach_IsQuiet_AndALowBarGrowlsAtOnce()
    {
        var stomach = new StomachGrowls(new Random(1));
        Assert.Empty(Run(stomach, 60f, StomachGrowls.HungryBelow));

        var first = Run(stomach, 5f, StomachGrowls.HungryBelow - 0.1f);
        Assert.Equal(0f, Assert.Single(first).At);
        Assert.Equal(StomachGrowls.Level, first[0].Cue.Volume, 4);
    }

    [Fact]
    public void TheSpell_EndsWhereTheBarStopsBlinking()
    {
        var stomach = new StomachGrowls(new Random(2));
        Assert.Single(Run(stomach, 1f, 9f));
        Assert.NotEmpty(Run(stomach, 60f, StomachGrowls.FedAt - 0.5f)); // still hungry after a bite
        Assert.Empty(Run(stomach, 60f, StomachGrowls.FedAt));
        Assert.Empty(Run(stomach, 60f, StomachGrowls.FedAt - 0.5f));    // coming down again: not hungry before 10
    }

    [Theory]
    [InlineData(9.99f, StomachGrowls.PauseHungry)]
    [InlineData(5f, (StomachGrowls.PauseHungry + StomachGrowls.PauseEmpty) / 2f)]
    [InlineData(0f, StomachGrowls.PauseEmpty)]
    public void ThePause_ShortensALittleAsTheBarFalls(float food, float pause)
    {
        var growls = Run(new StomachGrowls(new Random(3)), 300f, food);
        Assert.True(growls.Count > 10);
        for (int i = 1; i < growls.Count; i++)
        {
            Assert.InRange(growls[i].At - growls[i - 1].At, pause - StomachGrowls.PauseSpread - Slack, pause + StomachGrowls.PauseSpread + Slack);
        }
    }

    /// <summary>The way down at the normal rate (0.3 per second) takes 33 s; the beep sounded 14 times on it.</summary>
    [Fact]
    public void OnTheWayDown_ItGrowlsTwoOrThreeTimes()
    {
        for (int seed = 0; seed < 50; seed++)
        {
            var growls = Run(new StomachGrowls(new Random(seed)), 33f, t => 9.99f - (0.3f * t));
            Assert.InRange(growls.Count, 2, 3);
        }
    }

    [Fact]
    public void NoTake_PlaysTwiceInARow_AndAllThreeAreHeard()
    {
        var ids = Run(new StomachGrowls(new Random(4)), 1200f, 0f).Select(g => g.Cue.Id).ToList();
        for (int i = 1; i < ids.Count; i++)
        {
            Assert.NotEqual(ids[i - 1], ids[i]);
        }

        Assert.Equal(new[] { "stomach_growl", "stomach_growl_2", "stomach_growl_3" }, ids.Distinct().OrderBy(id => id, StringComparer.Ordinal));
    }

    [Fact]
    public void WhateverHappensInBetween_TwoGrowlsAreNeverClose()
    {
        // Eating over the line and falling below it again, in and out of the door, every second.
        var stomach = new StomachGrowls(new Random(5));
        var times = new List<float>();
        for (int s = 0; s < 300; s++)
        {
            times.AddRange(Run(stomach, 1f, s % 2 == 0 ? 2f : 40f, atHome: s % 3 == 0).Select(g => s + g.At));
        }

        Assert.True(times.Count > 5);
        for (int i = 1; i < times.Count; i++)
        {
            Assert.True(times[i] - times[i - 1] > StomachGrowls.PauseEmpty - StomachGrowls.PauseSpread - 0.1f, $"{times[i - 1]} → {times[i]}");
        }
    }

    [Fact]
    public void AtHome_OneGrowlPerSpell_AndComingHomeHungryAddsNone()
    {
        var stomach = new StomachGrowls(new Random(6));
        Assert.Single(Run(stomach, 120f, 5f, atHome: true));
        Assert.True(Run(stomach, 60f, 5f).Count >= 3); // out of the door it goes on
        Assert.Empty(Run(stomach, 120f, 5f, atHome: true));

        Run(stomach, 1f, 80f, atHome: true); // fed: the next spell may be heard again
        Assert.Single(Run(stomach, 120f, 5f, atHome: true));
    }

    [Theory]
    [InlineData(StomachMode.Warns)]
    [InlineData(StomachMode.Harmless)]
    public void LowOxygenGoesFirst_TheGrowlWaitsForTheAir(StomachMode mode)
    {
        var stomach = new StomachGrowls(new Random(7));
        Run(stomach, 1f, 50f, mode);
        Assert.Empty(Run(stomach, 60f, 0f, mode, airAlarm: true));
        Assert.Single(Run(stomach, 5f, 0f, mode));
    }

    [Fact]
    public void WhereHungerDoesNoHarm_OneSoftGrowlEachTimeTheBarRunsEmpty()
    {
        var stomach = new StomachGrowls(new Random(8));
        Assert.Empty(Run(stomach, 120f, t => 60f - (0.49f * t), StomachMode.Harmless)); // low, but not empty yet

        var growl = Assert.Single(Run(stomach, 600f, 0f, StomachMode.Harmless));
        Assert.Equal(StomachGrowls.SoftLevel, growl.Cue.Volume, 4);
        Assert.True(StomachGrowls.SoftLevel < StomachGrowls.Level);

        Run(stomach, 5f, 30f, StomachMode.Harmless);
        Assert.Single(Run(stomach, 600f, 0.4f, StomachMode.Harmless)); // the server may leave the client at 0.4
    }

    [Fact]
    public void JoiningAWorldWithoutHarm_WithAnEmptyBar_IsNotTheBarRunningEmpty()
        => Assert.Empty(Run(new StomachGrowls(new Random(9)), 600f, 0f, StomachMode.Harmless));

    [Fact]
    public void WithoutHunger_AndWithTheDefaultInput_NothingGrowls()
    {
        var stomach = new StomachGrowls(new Random(10));
        Assert.Empty(Run(stomach, 120f, 0f, StomachMode.Silent));
        Assert.True(stomach.Tick(Frame, default, false).IsNone);
    }

    [Fact]
    public void TheBodyLayer_CarriesTheStomach_AndAMenuIsNoReasonToGrowlAgain()
    {
        var body = new BodySounds(new Random(11));
        var hungry = new StomachInput(StomachMode.Warns, 5f, atHome: false);
        BodyInput Input(bool active = true, float oxygen = 100f) => new(Frame, active, 1f, oxygen, false, false, false, false, hungry);

        Assert.True(body.Tick(Input(active: false)).IsNone);
        Assert.Equal(StomachGrowls.Clip, body.Tick(Input()).Id!.Substring(0, StomachGrowls.Clip.Length));
        for (int menu = 0; menu < 20; menu++)
        {
            body.Tick(Input(active: false));
            Assert.True(body.Tick(Input()).IsNone);
        }

        // At the alarm line the HUD beeps for the air: the stomach stays quiet, the quick breaths go on.
        var low = new List<string?>();
        for (float t = 0f; t < 60f; t += Frame)
        {
            var cue = body.Tick(Input(oxygen: BodySounds.LowOxygen));
            if (!cue.IsNone)
            {
                low.Add(cue.Id);
            }
        }

        Assert.NotEmpty(low);
        Assert.All(low, id => Assert.Equal("breath_quick", id));
    }

    /// <summary>The Unity half, guarded as source text: the player feeds the bar and the world's rule (and silence on the other
    /// side), the HUD no longer beeps for the food row, and every other row still does.</summary>
    [Fact]
    public void ThePlayerFeedsTheStomach_AndTheFoodRowNoLongerBeeps()
    {
        string player = ClientTestPaths.PlayerControllerSources();
        Assert.Contains("new StomachInput(Game.OtherSide.ShowsNeedWarnings ? HungerView.Stomach(Game.Rules) : StomachMode.Silent,", player);
        Assert.Contains("_hardLandingFrame == frame, stomach);", player);

        string hud = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("if (i != 1 && i != 3 && !(flightAlarm && i >= 4)) warnMask |= 1 << i;", hud);
        Assert.Contains("string[] order = { \"health\", \"oxygen\", \"energy\", \"hunger\", \"hull\", \"shield\", \"exposure\" };", hud); // 3 = food
        Assert.Contains("ClientAudio.Instance?.Cue(\"vitals_warning\", 0.5f);", hud);
        Assert.Contains("ClientAudio.Instance?.Cue(\"o2_warning\"", hud);
    }

    /// <summary>The bar's blink and the growl must start and end together.</summary>
    [Fact]
    public void TheLines_AreTheHudsOwn()
    {
        Assert.Equal(10f, StomachGrowls.HungryBelow);
        Assert.Equal(15f, StomachGrowls.FedAt);
        Assert.Contains("(frac < 0.10f || (v.Warn && frac < 0.15f))", ClientTestPaths.ScriptPartsText("HudUi"));
    }

    [Fact]
    public void EveryTake_IsBundled_AndSmall()
    {
        string audio = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "Resources", "audio");
        for (int take = 1; take <= StomachGrowls.Takes; take++)
        {
            var file = new FileInfo(Path.Combine(audio, ClipTakes.Name(StomachGrowls.Clip, take) + ".mp3"));
            Assert.True(file.Exists, $"{file.Name} is not bundled");
            Assert.True(file.Length < 32 * 1024, $"{file.Name} is part of every browser download ({file.Length} bytes)");
        }
    }
}
