// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4140 — the client's fit search (<see cref="PosterPlacement"/>): the player aims at one face, the poster grows up the
/// wall from it, centred; a ceiling, a corner or something standing in front shifts it; nothing fits → null.
/// </summary>
public sealed class PosterPlacementTests
{
    /// <summary>A flat wall: every cell with z ≤ 0 is solid up to <paramref name="top"/>, everything else air.</summary>
    private static Func<Vector3i, bool> Wall(int top = 100) => c => c.Z <= 0 && c.Y <= top;

    private static Func<Vector3i, bool> Air(Func<Vector3i, bool> solid, params Vector3i[] blocked)
        => c => !solid(c) && !blocked.Contains(c);

    [Fact]
    public void TheOffsets_StartBottomCentre_ThenSpreadByDistance()
    {
        Assert.Equal(new[] { (0, 0) }, PosterPlacement.Offsets(1, 1));
        Assert.Equal(new[] { (0, 0), (1, 0) }, PosterPlacement.Offsets(2, 1)); // even width: the left of the middle pair
        Assert.Equal(new[] { (0, 0), (0, 1) }, PosterPlacement.Offsets(1, 2));
        Assert.Equal(new[] { (1, 0), (0, 0), (2, 0), (1, 1), (0, 1), (2, 1) }, PosterPlacement.Offsets(3, 2));
        Assert.Equal(new[] { (0, 0), (1, 0), (0, 1), (1, 1), (0, 2), (1, 2) }, PosterPlacement.Offsets(2, 3));
    }

    [Fact]
    public void OnAnOpenWall_ThePosterGrowsUpFromTheAimedFace_Centred()
    {
        var solid = Wall();
        var aimed = new Vector3i(5, 10, 0);
        var anchor = PosterPlacement.Fit(aimed, 4, 3, 2, solid, Air(solid)); // face +Z: "right" is −X

        Assert.Equal(new Vector3i(6, 10, 0), anchor);
        Assert.True(PosterGeometry.TryLocate(anchor!.Value, 4, 3, 2, aimed, out int i, out int j));
        Assert.Equal((1, 0), (i, j));
    }

    [Fact]
    public void UnderACeiling_ThePosterMovesDown_AndBesideAnObstacle_Sideways()
    {
        var low = Wall(top: 10);
        var aimed = new Vector3i(5, 10, 0);
        var anchor = PosterPlacement.Fit(aimed, 4, 1, 2, low, Air(low));
        Assert.Equal(new Vector3i(5, 9, 0), anchor); // the aimed face is the top row now

        // Face +Z: "right" as seen from the front is −X. A 2 × 1 poster takes the aimed face as its left column, so it
        // spreads onto x = 4; a lamp in front of x = 4 makes it take x = 6 instead (the aimed face is the right column).
        var solid = Wall();
        anchor = PosterPlacement.Fit(aimed, 4, 2, 1, solid, Air(solid));
        Assert.Equal(new Vector3i(5, 10, 0), anchor);

        var lamp = new Vector3i(4, 10, 1);
        anchor = PosterPlacement.Fit(aimed, 4, 2, 1, solid, Air(solid, lamp));
        Assert.Equal(new Vector3i(6, 10, 0), anchor);
        Assert.True(PosterPlacement.Fits(anchor!.Value, 4, 2, 1, solid, Air(solid, lamp)));
        Assert.True(PosterGeometry.TryLocate(anchor.Value, 4, 2, 1, aimed, out int i, out _));
        Assert.Equal(1, i);
    }

    [Fact]
    public void WithoutRoom_OrOnANonWallFace_OrAtAnOddSize_NothingFits()
    {
        var solid = Wall(top: 10);
        var aimed = new Vector3i(5, 10, 0);
        Func<Vector3i, bool> nothingOpen = _ => false;
        Assert.Null(PosterPlacement.Fit(aimed, 4, 1, 1, solid, nothingOpen));
        Assert.Null(PosterPlacement.Fit(aimed, 4, 2, 3, c => c == aimed, Air(solid))); // a single block is no 2 × 3 wall
        Assert.Null(PosterPlacement.Fit(aimed, 0, 1, 1, solid, Air(solid)));  // the top face
        Assert.Null(PosterPlacement.Fit(aimed, 4, 3, 3, solid, Air(solid)));  // no such size
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void OnEveryWallFace_ThePosterCoversTheAimedFace_AndLiesFlatOnTheWall(int face)
    {
        var n = PosterGeometry.Normal(face);
        // A wall whose front side looks along the normal: solid where the cell lies at or behind the plane through 0.
        Func<Vector3i, bool> solid = c => (c.X * n.X) + (c.Z * n.Z) <= 0 && c.Y <= 50;
        var aimed = new Vector3i(0, 20, 0);
        foreach (var (w, h) in PosterFormat.Sizes)
        {
            var anchor = PosterPlacement.Fit(aimed, face, w, h, solid, Air(solid));
            Assert.NotNull(anchor);
            Assert.True(PosterGeometry.TryLocate(anchor!.Value, face, w, h, aimed, out int i, out int j));
            Assert.Equal(((w - 1) / 2, 0), (i, j));
        }
    }
}
