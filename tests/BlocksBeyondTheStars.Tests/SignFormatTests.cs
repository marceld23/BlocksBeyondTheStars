// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4249: the shape rules of a sign — where it is, which way it looks, and how its text is cleaned and broken
/// into the board's lines (the same code on the server and in the client).</summary>
public sealed class SignFormatTests
{
    [Theory]
    [InlineData(0, true, true)]
    [InlineData(1, false, false)] // the ceiling of a block
    [InlineData(2, true, false)]
    [InlineData(5, true, false)]
    [InlineData(6, false, false)]
    public void SignsGoOnWalls_AndOnTop_NeverUnderABlock(int face, bool signFace, bool standing)
    {
        Assert.Equal(signFace, SignFormat.IsSignFace(face));
        Assert.Equal(standing, SignFormat.IsStanding(face));
    }

    [Fact]
    public void TheSignsCell_IsInFrontOfItsWall_OrAboveItsBlock()
    {
        var block = new Vector3i(10, 20, 30);
        Assert.Equal(new Vector3i(10, 21, 30), SignFormat.Front(block, SignFormat.TopFace));
        Assert.Equal(new Vector3i(9, 20, 30), SignFormat.Front(block, 3));
        Assert.Equal(new Vector3i(10, 20, 31), SignFormat.Front(block, 4));
    }

    [Fact]
    public void AHungSign_LooksAwayFromItsWall_AStandingOneAlongItsDirection()
    {
        Assert.Equal(3, SignFormat.Facing(3, dir: 5));
        Assert.Equal(5, SignFormat.Facing(SignFormat.TopFace, dir: 5));
    }

    [Theory]
    [InlineData(3f, 1f, 2)]
    [InlineData(-3f, 1f, 3)]
    [InlineData(1f, 3f, 4)]
    [InlineData(1f, -3f, 5)]
    [InlineData(2f, 2f, 2)] // a tie goes to the X axis
    public void AStandingSign_FacesThePlayer_AlongTheLongerAxis(float dx, float dz, int dir)
        => Assert.Equal(dir, SignFormat.DirToward(dx, dz));

    [Theory]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData("  Hello \n\t World  ", "Hello World")]
    [InlineData("a\u0000b", "a b")]
    public void TheText_IsOneCleanLine(string? raw, string clean) => Assert.Equal(clean, SignFormat.Normalize(raw));

    [Fact]
    public void TheText_IsCutAtSixty_NeverInTheMiddleOfAnEmoji()
    {
        Assert.Equal(SignFormat.MaxChars, SignFormat.Normalize(new string('x', 200)).Length);

        string emoji = new string('x', SignFormat.MaxChars - 1) + "\U0001F680"; // the rocket's two halves straddle the cut
        string cut = SignFormat.Normalize(emoji);
        Assert.Equal(SignFormat.MaxChars - 1, cut.Length);
        Assert.False(char.IsHighSurrogate(cut[^1]));
    }

    [Fact]
    public void ShortWords_StackIntoASignLikeBlock_ALongTextStillFitsFourLines()
    {
        Assert.Empty(SignFormat.Wrap("  "));
        Assert.Equal(new[] { "Shop" }, SignFormat.Wrap("Shop"));
        Assert.Equal(new[] { "Welcome to", "my base!" }, SignFormat.Wrap("Welcome to my base!"));

        var lines = SignFormat.Wrap("Please close the airlock door behind you, the cat gets out again");
        Assert.InRange(lines.Count, 1, SignFormat.MaxLines);
        Assert.Equal(SignFormat.Normalize("Please close the airlock door behind you, the cat gets out again"), string.Join(" ", lines));
    }

    [Fact]
    public void AWordLongerThanTheLine_IsCut_NotLost()
    {
        var lines = SignFormat.Wrap(new string('w', 45));
        Assert.True(lines.Count <= SignFormat.MaxLines);
        Assert.Equal(45, lines.Sum(l => l.Length));
    }
}
