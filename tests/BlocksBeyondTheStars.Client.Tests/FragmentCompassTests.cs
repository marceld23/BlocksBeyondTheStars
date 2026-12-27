// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Localization;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4723: the compass caption of a fragment's signal. Beside a buried fragment it says how far below it lies; it holds the
/// shared row against VEGA's goal while the fragment is the nearer one or its height shows.
/// </summary>
public sealed class FragmentCompassTests
{
    /// <summary>The caption's box and its smallest size (<c>HudUi.Compass.cs</c>, <c>UiText.Fit</c>).</summary>
    private const float CaptionWidth = 120f;
    private const int SmallestSize = 10;

    /// <summary>What TextMeshPro adds per character in bold, in em: the font's bold spacing 7 and the 1.5 of <c>UiText.Add</c>.</summary>
    private const float BoldSpacing = 0.085f;

    [Theory]
    [InlineData(3f, -16f, 3, -16)]    // in a vault below
    [InlineData(20f, 12.4f, 20, 12)]  // up in a building, at the edge of the range
    [InlineData(20.5f, -16f, 20, 0)]  // still too far for the height
    [InlineData(900f, -30f, 900, 0)]
    [InlineData(2f, -4f, 2, 0)]       // the same floor
    [InlineData(2f, 4f, 2, 0)]
    [InlineData(2f, -4.6f, 2, -5)]
    [InlineData(3f, 0f, 3, 0)]        // an older server sends no height
    public void TheHeight_IsReadBesideTheFragment_WhenItLiesClearlyAboveOrBelow(float flat, float rise, int metres, int height)
        => Assert.Equal((metres, height), FragmentCompass.Reading(flat, rise));

    [Theory]
    [InlineData(true, 300f, 0f, false, false, 0f, true)]
    [InlineData(true, 300f, 0f, false, true, 400f, true)]    // nearer than VEGA's goal
    [InlineData(true, 300f, -16f, false, true, 85f, false)]  // the goal is nearer
    [InlineData(true, 3f, -16f, false, true, 2f, true)]      // the goal is nearer, but the fragment lies below
    [InlineData(true, 3f, -2f, false, true, 2f, false)]
    [InlineData(true, 3f, -16f, true, false, 0f, false)]     // the Guardian core keeps the row
    [InlineData(false, 0f, -40f, false, true, 85f, false)]
    [InlineData(false, 0f, 0f, false, false, 0f, false)]
    public void TheSharedRow_GoesToTheNearerOfFragmentAndGoal_OrToTheHeight(
        bool fragment, float distance, float rise, bool core, bool goal, float goalDistance, bool takes)
        => Assert.Equal(takes, FragmentCompass.TakesRow(fragment, distance, rise, core, goal, goalDistance));

    [Fact]
    public void TheCaption_NamesDistanceAndHeight()
    {
        static string De(string key) => key == FragmentCompass.CaptionKey ? "Signal {0} m" : key;
        Assert.Equal("Signal 120 m", FragmentCompass.Caption((120, 0), De));
        Assert.Equal("Signal 3 m ▼ 16", FragmentCompass.Caption((3, -16), De));
        Assert.Equal("Signal 12 m ▲ 9", FragmentCompass.Caption((12, 9), De));
        Assert.Equal(string.Empty, FragmentCompass.Caption(FragmentCompass.Hidden, De));
        Assert.Equal("Signal 3 ▼ 16", FragmentCompass.Caption((3, -16), _ => "Signal")); // a translation without its slot
    }

    [Fact]
    public void TheLongestCaption_FitsUnderTheDial_InEveryLanguage()
    {
        foreach (var locale in Enum.GetValues<GameLocale>())
        {
            string text = FragmentCompass.Caption((20, -120), TestContent.Shared.CreateLocalizer(locale).Get);
            float width = UiTextMeasure.Width(text, SmallestSize) + (text.Length * BoldSpacing * SmallestSize);
            Assert.True(width <= CaptionWidth, $"{locale}: '{text}' is {width:0} px wide");
        }
    }

    [Fact]
    public void TheCompass_ReadsTheHeight_AndLeavesTheRowToTheRule()
    {
        string compass = ClientTestPaths.ScriptPartsText("HudUi");
        Assert.Contains("UiText.Fit(_compassFragDist);", compass);
        Assert.Contains("pois[i].HasY ? pois[i].Y : Game.PlayerPosition.y", compass);
        Assert.Contains("FragmentCompass.TakesRow(haveFrag, fragDist, fragRise, haveCore, haveStory, storyDist)", compass);
        Assert.Contains("float fragRise = fragPos.y - Game.PlayerPosition.y;", compass);
        Assert.Contains("FragmentCompass.Reading(fragDist, fragRise)", compass);
    }
}
