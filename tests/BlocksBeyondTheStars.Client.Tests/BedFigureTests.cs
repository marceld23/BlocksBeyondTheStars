// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4733: a lying figure fits its bed — the head in front of the headboard and out of the wall, the soles inside the
/// footboard, a child no smaller than it has to be — and has its full size back when it gets up.</summary>
[Trait("Suite", "ClientCore")]
public sealed class BedFigureTests
{
    private const float HeadboardFront = 0.9f, FootboardBack = -0.98f; // a two-cell bed from its middle (BlockShapeGeometry)

    private static (float Crown, float Soles, float Size) Lying(float size, bool child)
    {
        var (drawn, soles) = BedFigure.Fit(size, ChildFigure.Top(child));
        return (soles + (ChildFigure.Top(child) * drawn), soles, drawn);
    }

    [Theory]
    [InlineData(1f, false)]
    [InlineData(0.92f, false)] // the smallest settler
    [InlineData(1.08f, false)] // the tallest one
    [InlineData(0.6f, true)]
    [InlineData(0.72f, true)]
    public void TheFigure_LiesBetweenTheBoards(float size, bool child)
    {
        var (crown, soles, drawn) = Lying(size, child);
        Assert.InRange(crown, 0.7f, HeadboardFront + 0.001f); // on the pillow, not through the board
        Assert.InRange(soles, FootboardBack, 0f);
        Assert.InRange(drawn, 0.5f, size);

        // On a one-cell bed the place lies further back: there the crown ends at the edge of the cell, where the wall begins.
        Assert.InRange(crown - BedPlace.ShortBedShift, 0.3f, 0.501f);
    }

    [Fact]
    public void AGrownUp_LiesALittleLower_AndIsATenthSmaller()
    {
        var (_, soles, drawn) = Lying(1f, child: false);
        Assert.InRange(drawn, 0.88f, 0.91f);
        Assert.InRange((-BedFigure.SolesBehind * drawn) - soles, 0.14f, 0.17f);
    }

    [Fact]
    public void AChild_KeepsItsSize_AndASmallOneItsPlace()
    {
        var small = Lying(0.6f, child: true);
        Assert.Equal(0.6f, small.Size);
        Assert.Equal(-0.54f, small.Soles, 3); // it fitted already
        var big = Lying(0.7f, child: true);
        Assert.Equal(0.7f, big.Size);
        Assert.Equal(HeadboardFront, big.Crown, 3); // only moved down as far as needed
    }

    [Fact]
    public void GettingUp_GivesTheFullSizeBack_Once()
    {
        var bed = new BedFigure();
        float top = ChildFigure.Top(child: false), size = 1.05f;
        Assert.Null(bed.Lie(true));
        Assert.True(bed.Lying);
        for (int frame = 0; frame < 5; frame++)
        {
            size = bed.InBed(size, top).Size; // laid out every frame with the size it is drawn with
        }

        Assert.Equal(BedFigure.Fit(1.05f, top).Size, size);
        Assert.Equal(1.05f, bed.Lie(false));
        Assert.False(bed.Lying);
        Assert.Null(bed.Lie(false));

        // A beaten figure on the ground lies too, without a bed: nothing to give back.
        bed.Lie(true);
        Assert.Null(bed.Lie(false));
    }

    [Fact]
    public void EveryFigure_IsLaidOutInOnePlace_AndStandsUpInItsOwnSize()
    {
        string scripts = Path.Combine(ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts");
        string avatar = File.ReadAllText(Path.Combine(scripts, "PlayerAvatar.cs"));
        Assert.Contains("_bed.InBed(transform.localScale.y, ChildFigure.Top(child))", avatar);
        Assert.Matches(@"if \(_bed\.Lie\(lying\) is \{ \} size\)\s+\{\s+transform\.localScale = Vector3\.one \* size;", avatar);
        Assert.Contains("LayInBed(at, n.Yaw);", File.ReadAllText(Path.Combine(scripts, "NpcView.Train.cs"))); // a berth is a bed too
        Assert.Contains("n.Avatar.SetLying(nd.Pose == 2);", File.ReadAllText(Path.Combine(scripts, "NpcView.cs")));
        Assert.Contains("r.Avatar.SetLying(lying);", File.ReadAllText(Path.Combine(scripts, "RemotePlayers.Feel.cs")));
        Assert.Contains("Avatar.SetLying(false);", File.ReadAllText(Path.Combine(scripts, "PlayerController.Rest.cs")));
    }
}
