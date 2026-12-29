// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Text.Json;
using BlocksBeyondTheStars.Client.AirFlight;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4798: what the cockpit of a landed ship asks, and the dark moment of the cut that follows "fly yourself".</summary>
public sealed class StartQuestionTests
{
    [Fact]
    public void WhereOneCanFly_ThereAreThreeWays()
    {
        var question = StartQuestion.Of(canFlyOver: true, bodyAllowsFlight: true);
        Assert.Equal(new[] { StartChoice.Orbit, StartChoice.Self, StartChoice.Map }, question.Buttons);
        Assert.Equal("ui.launch.title3", question.TitleKey);
    }

    /// <summary>An older server, a rule that forbids it, a body without a sky.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Elsewhere_ThereAreTheTwoOfBefore(bool canFlyOver, bool bodyAllowsFlight)
    {
        var question = StartQuestion.Of(canFlyOver, bodyAllowsFlight);
        Assert.Equal(new[] { StartChoice.Orbit, StartChoice.Map }, question.Buttons);
        Assert.Equal("ui.launch.title", question.TitleKey);
        Assert.NotSame(question, StartQuestion.Of(true, true));
        Assert.Same(question, StartQuestion.Of(false, false)); // the overlay is only built again for another question
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    public void EveryButton_HasItsText(string language)
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(ClientTestPaths.DataDir(), "locales", language + ".json")))!;
        foreach (var question in new[] { StartQuestion.Of(true, true), StartQuestion.Of(false, false) })
        {
            Assert.NotEmpty(texts[question.TitleKey]);
            var labels = question.Buttons.Select(b => texts[StartQuestion.TextKey(b)]).ToList();
            Assert.Equal(labels.Count, labels.Distinct().Count());
        }

        Assert.Contains("{key:Interact}", texts[StartQuestion.TextKey(StartChoice.Orbit)]); // the key the other buttons have not
    }

    [Theory]
    [InlineData(false, 0.075f)]
    [InlineData(true, 0.2f)]
    public void ADarkMoment_Closes_Waits_AndOpens(bool calm, float half)
    {
        var dark = new DarkMoment();
        dark.Close(calm);
        Run(dark, half * 0.5f);
        Assert.InRange(dark.Alpha, 0.4f, 0.6f);
        Run(dark, half);
        Assert.True(dark.Shut);
        Run(dark, 0.2f);
        Assert.True(dark.Shut); // the answer is not there yet
        dark.Open();
        Run(dark, half * 1.1f);
        Assert.Equal(0f, dark.Alpha);
    }

    [Fact]
    public void WithoutAnyAnswer_ItDoesNotStayDark()
    {
        var dark = new DarkMoment();
        dark.Close(calm: false);
        Run(dark, 1f);
        Assert.Equal(0f, dark.Alpha);
    }

    /// <summary>A late answer still hides the jump of the camera, but with "fewer flashes" nothing goes black at once.</summary>
    [Fact]
    public void ALateCut_IsDarkAtOnce_UnlessTheEyesAreSpared()
    {
        var dark = new DarkMoment();
        dark.Cut(calm: false);
        Assert.True(dark.Shut);
        Run(dark, 0.1f);
        Assert.Equal(0f, dark.Alpha);
        dark.Cut(calm: true);
        Assert.Equal(0f, dark.Alpha);
    }

    /// <summary>The frame that builds the ship is a long one: the darkness is still there after it.</summary>
    [Fact]
    public void OneLongFrame_DoesNotUseTheDarknessUp()
    {
        var dark = new DarkMoment();
        dark.Cut(calm: false);
        dark.Tick(0.8f);
        Assert.InRange(dark.Alpha, 0.2f, 0.9f);
    }

    private static void Run(DarkMoment dark, float seconds)
    {
        for (int i = 0; i < (int)MathF.Round(seconds * 200f); i++)
        {
            dark.Tick(0.005f);
        }
    }
}
