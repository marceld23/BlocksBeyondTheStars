// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4140/#4141: the poster contract the server and the client share — what a well-formed picture is, where a poster's
/// cells lie on each of the four wall faces, and how the server pages a frame's list below the message cap.
/// </summary>
public sealed class PosterFormatTests
{
    internal static string Palette() => string.Concat(Enumerable.Repeat("a1b2c3", PosterFormat.PaletteColours));

    internal static string Pixels(int w, int h, char symbol = '7') => new(symbol, PosterFormat.PixelCount(w, h));

    private static int OppositeFace(int face) => face switch { 2 => 3, 3 => 2, 4 => 5, _ => 4 };

    [Fact]
    public void EveryOfferedSize_IsValid_WithItsExactPixelCount()
    {
        foreach (var (w, h) in PosterFormat.Sizes)
        {
            Assert.True(PosterFormat.IsValidSize(w, h));
            Assert.True(w * h <= PosterFormat.MaxCells);
            Assert.True(PosterFormat.IsValid(w, h, Palette(), Pixels(w, h)), $"{w}×{h}");
            Assert.False(PosterFormat.IsValid(w, h, Palette(), Pixels(w, h) + "0"), $"{w}×{h} one pixel too many");
            Assert.False(PosterFormat.IsValid(w, h, Palette(), Pixels(w, h).Substring(1)), $"{w}×{h} one pixel short");
        }

        Assert.False(PosterFormat.IsValidSize(3, 3));
        Assert.False(PosterFormat.IsValidSize(0, 1));
    }

    [Fact]
    public void ABrokenPaletteOrSymbol_IsRefused()
    {
        Assert.False(PosterFormat.IsValid(1, 1, null, Pixels(1, 1)));
        Assert.False(PosterFormat.IsValid(1, 1, Palette().Substring(6), Pixels(1, 1)));
        Assert.False(PosterFormat.IsValid(1, 1, "zz" + Palette().Substring(2), Pixels(1, 1)));
        Assert.False(PosterFormat.IsValid(1, 1, Palette(), null));
        Assert.False(PosterFormat.IsValid(1, 1, Palette(), "w" + Pixels(1, 1).Substring(1))); // past the 32-symbol alphabet
        Assert.True(PosterFormat.IsValid(1, 1, Palette().ToUpperInvariant(), Pixels(1, 1, 'V')));
    }

    [Fact]
    public void OnlyTheFourSideFaces_AreWalls()
    {
        Assert.Equal(new[] { 2, 3, 4, 5 }, Enumerable.Range(-1, 9).Where(PosterFormat.IsWallFace));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void OnEveryFace_FrontIsBackingPlusNormal_AndLocateInvertsBacking(int face)
    {
        var anchor = new Vector3i(10, 20, -30);
        var n = PosterGeometry.Normal(face);
        var r = PosterGeometry.Right(face);
        Assert.Equal(1, Math.Abs(n.X) + Math.Abs(n.Z));
        Assert.Equal(0, n.Y);
        Assert.Equal(0, (n.X * r.X) + (n.Z * r.Z)); // right runs along the wall
        Assert.Equal(1, Math.Abs(r.X) + Math.Abs(r.Z));
        Assert.Equal(Vector3i.Zero - n, PosterGeometry.Normal(OppositeFace(face))); // the wall's two sides look apart
        Assert.Equal(Vector3i.Zero - r, PosterGeometry.Right(OppositeFace(face)));  // and their pictures run apart: both read left to right

        for (int j = 0; j < 3; j++)
        {
            for (int i = 0; i < 3; i++)
            {
                var backing = PosterGeometry.Backing(anchor, face, i, j);
                Assert.Equal(backing + n, PosterGeometry.Front(anchor, face, i, j));
                Assert.Equal(anchor, PosterGeometry.AnchorFor(backing, face, i, j));
                Assert.True(PosterGeometry.TryLocate(anchor, face, 3, 3, backing, out int li, out int lj));
                Assert.Equal((i, j), (li, lj));
            }
        }

        Assert.False(PosterGeometry.TryLocate(anchor, face, 2, 2, anchor + n, out _, out _)); // a front cell is no backing
        Assert.False(PosterGeometry.TryLocate(anchor, face, 2, 2, PosterGeometry.Backing(anchor, face, 2, 0), out _, out _));
    }

    [Fact]
    public void APosterList_IsPaged_EachPageWellBelowHalfTheJsonCap()
    {
        var posters = Enumerable.Range(1, SvGameServer.MaxPostersPerWorld)
            .Select(id => new NetPoster { Id = id, Face = 2, W = 3, H = 2, Palette = Palette(), Pixels = Pixels(3, 2), Owner = "Painter" })
            .ToList();
        var pages = SvGameServer.BuildPosterPages(string.Empty, posters);

        Assert.True(pages.Count > 1);
        Assert.True(pages[0].Reset);
        Assert.True(pages[^1].Final);
        Assert.Single(pages, p => p.Reset);
        Assert.Single(pages, p => p.Final);
        Assert.Equal(posters.Select(p => p.Id), pages.SelectMany(p => p.Posters).Select(p => p.Id));
        foreach (var page in pages)
        {
            int bytes = NetCodec.EncodeJson(page).Length;
            Assert.True(bytes <= NetCodec.MaxJsonPayloadBytes / 2, $"a page of {page.Posters.Length} posters is {bytes} bytes");
        }
    }

    [Fact]
    public void AFrameWithoutPosters_StillGetsOneEmptyFinalPage()
    {
        var page = Assert.Single(SvGameServer.BuildPosterPages("ship:Pilot", new List<NetPoster>()));
        Assert.True(page.Reset && page.Final);
        Assert.Equal("ship:Pilot", page.Frame);
        Assert.Empty(page.Posters);
    }
}
