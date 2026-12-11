// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Posters;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4337/#4338 on the client: the channel drawers (<see cref="ScreenChannelArt"/>) are pure and deterministic, move with
/// the frame counter, and show the "no signal" card for missing data; the poster mirror keeps screens and item frames and
/// finds them where the aim looks; the resolver puts them between a sign and a poster.
/// </summary>
public sealed class ScreenFurnishingClientTests
{
    private const int W = 96, H = 54;

    private static byte[] Draw(string? channel, int bucket, ScreenChannelInput? input = null)
    {
        var rgba = new byte[W * H * 4];
        ScreenChannelArt.Draw(channel, bucket, input, rgba, W, H);
        return rgba;
    }

    private static ScreenChannelInput Rain() => new()
    {
        HasWeather = true,
        WeatherFamily = "wet",
        Precipitation = "rain",
        WindSpeed = 6f,
        WindDirection = 1.2f,
        Season = "autumn",
        Temperature = 9f,
        TimeOfDay = 0.4f,
    };

    // ---------------------------------------------------------------- the drawers

    [Theory]
    [InlineData(1, 1, 96, 96)]
    [InlineData(2, 1, 96, 48)]
    [InlineData(1, 2, 48, 96)]
    [InlineData(3, 2, 96, 64)]
    [InlineData(0, 0, 96, 96)] // nonsense is read as 1 × 1
    public void ThePictureSize_HasTheLongSideAt96(int cellsW, int cellsH, int w, int h)
        => Assert.Equal((w, h), ScreenChannelArt.PixelSize(cellsW, cellsH));

    [Theory]
    [InlineData(ScreenChannels.Fireplace)]
    [InlineData(ScreenChannels.Aquarium)]
    [InlineData(ScreenChannels.Clock)]
    [InlineData("no_such_channel")]
    public void EveryDrawer_IsDeterministic_AndOpaque(string channel)
    {
        var a = Draw(channel, 7, Rain());
        var b = Draw(channel, 7, Rain());
        Assert.Equal(a, b);
        for (int i = 3; i < a.Length; i += 4)
        {
            Assert.Equal(255, a[i]);
        }
    }

    [Theory]
    [InlineData(ScreenChannels.Fireplace)]
    [InlineData(ScreenChannels.Aquarium)]
    [InlineData(ScreenChannels.Weather)]
    [InlineData("no_such_channel")]
    public void AMovingChannel_DiffersFromFrameToFrame(string channel)
    {
        Assert.True(ScreenChannelArt.IsAnimated(channel));
        Assert.NotEqual(Draw(channel, 3, Rain()), Draw(channel, 4, Rain()));
    }

    [Fact]
    public void TheClock_StandsStill_AndFollowsTheTimeOfDay()
    {
        Assert.False(ScreenChannelArt.IsAnimated(ScreenChannels.Clock));
        var morning = new ScreenChannelInput { TimeOfDay = 0.3f };
        Assert.Equal(Draw(ScreenChannels.Clock, 1, morning), Draw(ScreenChannels.Clock, 2, morning));
        Assert.NotEqual(Draw(ScreenChannels.Clock, 1, morning), Draw(ScreenChannels.Clock, 1, new ScreenChannelInput { TimeOfDay = 0.8f }));
    }

    [Theory]
    [InlineData(ScreenChannels.Clock)]
    [InlineData(ScreenChannels.Weather)]
    [InlineData(ScreenChannels.SystemMap)]
    public void AChannelWithoutItsData_ShowsTheNoSignalCard(string channel)
    {
        var noSignal = Draw("no_such_channel", 5);
        Assert.Equal(noSignal, Draw(channel, 5, new ScreenChannelInput()));
        Assert.Equal(noSignal, Draw(channel, 5, null));
    }

    [Fact]
    public void TheWeatherWithData_IsNotTheNoSignalCard()
        => Assert.NotEqual(Draw("no_such_channel", 5), Draw(ScreenChannels.Weather, 5, Rain()));

    [Fact]
    public void ABufferTooSmall_IsLeftAlone()
    {
        var rgba = new byte[16];
        ScreenChannelArt.Draw(ScreenChannels.Fireplace, 1, null, rgba, W, H);
        Assert.All(rgba, b => Assert.Equal(0, b));
    }

    // ---------------------------------------------------------------- the poster mirror

    private static NetPoster Entry(int id, int kind, int x, int y, int z, int face, string text = "", int style = 1, int w = 1, int h = 1)
        => new() { Id = id, Kind = kind, X = x, Y = y, Z = z, Face = face, W = w, H = h, Text = text, Style = style, Owner = "Ada" };

    [Fact]
    public void TheMirror_KeepsScreensAndItemFrames_AsTheyCame()
    {
        var store = new ClientPosters();
        store.Apply(new PosterList
        {
            Reset = true,
            Final = true,
            Posters = new[]
            {
                Entry(1, PosterKinds.Screen, 0, 5, 0, 4, ScreenChannels.Aquarium, ScreenStyles.Holo, 2, 1),
                Entry(2, PosterKinds.ItemFrame, 4, 5, 0, 4, "iron_ingot", ItemFrameStyles.Wall),
            },
        });

        Assert.True(store.TryGet(string.Empty, 1, out var screen));
        Assert.Equal((PosterKinds.Screen, ScreenChannels.Aquarium, ScreenStyles.Holo, 2), (screen.Kind, screen.Text, screen.Style, screen.W));
        Assert.True(store.TryGet(string.Empty, 2, out var frame));
        Assert.Equal((PosterKinds.ItemFrame, "iron_ingot"), (frame.Kind, frame.Text));
    }

    [Fact]
    public void TheCellLookup_FindsSignsFramesAndStandingScreens_NotWallScreens()
    {
        var store = new ClientPosters();
        store.Apply(new PosterAdded { Poster = Entry(1, PosterKinds.ItemFrame, 0, 5, 0, 4, "iron_ingot") }); // front (0, 5, 1)
        store.Apply(new PosterAdded { Poster = Entry(2, PosterKinds.ItemFrame, 3, 4, 3, SignFormat.TopFace, string.Empty, ItemFrameStyles.Pedestal) });
        store.Apply(new PosterAdded { Poster = Entry(3, PosterKinds.Screen, 6, 4, 6, SignFormat.TopFace, ScreenChannels.Clock, ScreenStyles.Holo) });
        store.Apply(new PosterAdded { Poster = Entry(4, PosterKinds.Screen, 9, 5, 0, 4, ScreenChannels.Clock, ScreenStyles.Flat) });
        Assert.Equal(3, store.CellTakerCount);

        Assert.True(store.TryFindInCell(string.Empty, new Vector3i(0, 5, 1), 0, out var a));
        Assert.Equal(1, a.Id);
        Assert.True(store.TryFindInCell(string.Empty, new Vector3i(3, 5, 3), 0, out var b));
        Assert.Equal(2, b.Id);
        Assert.True(store.TryFindInCell(string.Empty, new Vector3i(6, 5, 6), 0, out var c));
        Assert.Equal(3, c.Id);
        Assert.False(store.TryFindInCell(string.Empty, new Vector3i(9, 5, 1), 0, out _)); // a wall screen lies flat
    }

    [Fact]
    public void TheWallLookup_FindsPicturesAndWallScreens_NotFrames()
    {
        var store = new ClientPosters();
        // Face +Z, 2 × 1, anchor (10, 5, 7): "right" is −X, so it covers x 10 and 9.
        store.Apply(new PosterAdded { Poster = Entry(1, PosterKinds.Screen, 10, 5, 7, 4, ScreenChannels.Fireplace, ScreenStyles.Flat, 2, 1) });
        store.Apply(new PosterAdded { Poster = Entry(2, PosterKinds.ItemFrame, 20, 5, 7, 4, "iron_ingot") });
        store.Apply(new PosterAdded { Poster = Entry(3, PosterKinds.Picture, 30, 5, 7, 4) });

        Assert.True(store.TryFindOnWall(string.Empty, new Vector3i(9, 5, 7), 4, 0, out var screen));
        Assert.Equal(1, screen.Id);
        Assert.True(store.TryFindOnWall(string.Empty, new Vector3i(30, 5, 7), 4, 0, out var picture));
        Assert.Equal(3, picture.Id);
        Assert.False(store.TryFindOnWall(string.Empty, new Vector3i(20, 5, 7), 4, 0, out _));
        Assert.False(store.TryFindAt(string.Empty, new Vector3i(9, 5, 7), 4, 0, out _)); // the picture lookup stays pictures only
    }

    [Theory]
    [InlineData("Ada", false, true)]
    [InlineData("ada", false, true)] // names compare like the server's
    [InlineData("Bo", false, false)]
    [InlineData("Bo", true, true)] // an admin may
    [InlineData(null, false, false)]
    public void MayChange_IsTheOwnerOrAnAdmin(string? player, bool admin, bool ok)
        => Assert.Equal(ok, ClientPosters.MayChange(Entry(1, PosterKinds.ItemFrame, 0, 0, 0, 4), player, admin));

    [Fact]
    public void MayChange_WithoutAnEntry_IsNo() => Assert.False(ClientPosters.MayChange(null, "Ada", true));

    // ---------------------------------------------------------------- the interact pick

    [Fact]
    public void ScreensAndFrames_StandBetweenASignAndAPoster()
    {
        var f = new InteractFacts { AimedPoster = true, AimedItemFrame = true, AimedScreen = true, TalkNear = true };
        Assert.Equal(InteractKind.AimedScreen, InteractResolver.Resolve(f));
        f.AimedSign = true;
        Assert.Equal(InteractKind.AimedSign, InteractResolver.Resolve(f));
        f.AimedSign = false;
        f.AimedScreen = false;
        Assert.Equal(InteractKind.AimedItemFrame, InteractResolver.Resolve(f));
        f.AimedItemFrame = false;
        Assert.Equal(InteractKind.TakeDownPoster, InteractResolver.Resolve(f));

        Assert.True(InteractResolver.IsAimed(InteractKind.AimedScreen));
        Assert.True(InteractResolver.IsAimed(InteractKind.AimedItemFrame));
        Assert.False(InteractResolver.IsPerson(InteractKind.AimedScreen));

        f.AimedScreen = true;
        f.Clear();
        Assert.Equal(InteractKind.None, InteractResolver.Resolve(f));
    }
}
