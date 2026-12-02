// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4143 — the client's poster mirror (<see cref="ClientPosters"/>): paged lists (a Reset page forgets the frame, later
/// pages add), single additions and removals, the lookup by backing cell and face across the world's seam, and the
/// per-frame clears a world change and a departing ship need.
/// </summary>
public sealed class ClientPostersTests
{
    private const int Circumference = 6000;

    private static NetPoster Poster(int id, int x, int y, int z, int face = 4, int w = 1, int h = 1)
        => new NetPoster { Id = id, X = x, Y = y, Z = z, Face = face, W = w, H = h, Owner = "Ada" };

    [Fact]
    public void APagedList_IsShownAsItArrives_AndAResetPageStartsTheFrameOver()
    {
        var store = new ClientPosters();
        var changed = new List<string>();
        store.Changed += changed.Add;

        store.Apply(new PosterList { Reset = true, Posters = new[] { Poster(1, 0, 0, 0), Poster(2, 5, 0, 0) } });
        Assert.Equal(2, store.In(ClientPosters.WorldFrame).Count);
        store.Apply(new PosterList { Posters = new[] { Poster(3, 9, 0, 0) }, Final = true });
        Assert.Equal(3, store.In(string.Empty).Count);

        store.Apply(new PosterList { Reset = true, Final = true, Posters = new[] { Poster(7, 1, 1, 1) } });
        Assert.Equal(new[] { 7 }, store.In(string.Empty).Select(p => p.Id));
        Assert.Equal(new[] { "", "", "" }, changed);

        store.Apply(new PosterList { Reset = true, Final = true }); // a world without posters
        Assert.Empty(store.In(string.Empty));
    }

    [Fact]
    public void AddedAndRemoved_ChangeOneFrame_AndARemovalHandsThePosterBack()
    {
        var store = new ClientPosters();
        var changed = new List<string>();
        store.Changed += changed.Add;

        store.Apply(new PosterAdded { Frame = "ship:ada", Poster = Poster(4, 1, 2, 3) });
        store.Apply(new PosterAdded { Poster = Poster(4, 10, 20, 30) }); // the same id in another frame is another poster
        Assert.True(store.TryGet("ship:ada", 4, out var shipPoster));
        Assert.Equal(1, shipPoster.X);
        Assert.Equal(2, store.Count);

        var removed = store.Apply(new PosterRemoved { Frame = "ship:ada", Id = 4 });
        Assert.Same(shipPoster, removed);
        Assert.False(store.TryGet("ship:ada", 4, out _));
        Assert.True(store.TryGet(string.Empty, 4, out _));

        Assert.Null(store.Apply(new PosterRemoved { Frame = "ship:ada", Id = 4 })); // already gone: no change
        Assert.Equal(new[] { "ship:ada", "", "ship:ada" }, changed);
    }

    [Fact]
    public void TheLookup_FindsEveryFaceOfAPoster_OnTheRightSideOnly()
    {
        var store = new ClientPosters();
        // Face +Z, 3 × 2, anchor (10, 5, 7): "right" is −X, so it covers x 10, 9, 8 and y 5, 6.
        store.Apply(new PosterAdded { Poster = Poster(1, 10, 5, 7, face: 4, w: 3, h: 2) });

        Assert.True(store.TryFindAt(string.Empty, new Vector3i(8, 6, 7), 4, Circumference, out var found));
        Assert.Equal(1, found.Id);
        Assert.True(store.TryFindAt(string.Empty, new Vector3i(10, 5, 7), 4, Circumference, out _));
        Assert.False(store.TryFindAt(string.Empty, new Vector3i(11, 5, 7), 4, Circumference, out _)); // beside it
        Assert.False(store.TryFindAt(string.Empty, new Vector3i(9, 7, 7), 4, Circumference, out _));  // above it
        Assert.False(store.TryFindAt(string.Empty, new Vector3i(9, 5, 7), 5, Circumference, out _));  // the back of the wall
        Assert.False(store.TryFindAt("ship:ada", new Vector3i(9, 5, 7), 4, 0, out _));                // another frame
    }

    [Fact]
    public void AcrossTheSeam_TheSceneCellMatchesTheServersCanonicalOne()
    {
        var store = new ClientPosters();
        // Canonical X = circumference − 1; a player who walked west over X = 0 sees that block at scene X = −1.
        store.Apply(new PosterAdded { Poster = Poster(1, Circumference - 1, 5, 7, face: 4, w: 2) });

        Assert.True(store.TryFindAt(string.Empty, new Vector3i(-1, 5, 7), 4, Circumference, out _));
        Assert.True(store.TryFindAt(string.Empty, new Vector3i(-2, 5, 7), 4, Circumference, out _));
        Assert.False(store.TryFindAt(string.Empty, new Vector3i(-1, 5, 7), 4, 0, out _)); // a ship's grid does not wrap
    }

    [Fact]
    public void TheClears_ForgetTheirFramesOnly()
    {
        var store = new ClientPosters();
        store.Apply(new PosterAdded { Poster = Poster(1, 0, 0, 0) });
        store.Apply(new PosterAdded { Frame = "ship:ada", Poster = Poster(1, 0, 0, 0) });
        store.Apply(new PosterAdded { Frame = "ship:bob", Poster = Poster(1, 0, 0, 0) });
        var changed = new List<string>();
        store.Changed += changed.Add;

        store.ClearWorld();
        Assert.Empty(store.In(string.Empty));
        Assert.Single(store.In("ship:ada"));

        store.ClearFrame("ship:ada");
        Assert.Empty(store.In("ship:ada"));
        Assert.Single(store.In("ship:bob"));
        store.ClearFrame("ship:nobody"); // nothing there: no change

        store.Clear();
        Assert.Equal(0, store.Count);
        Assert.Empty(store.Frames);
        Assert.Equal(new[] { "", "ship:ada", "ship:bob" }, changed);
    }
}
