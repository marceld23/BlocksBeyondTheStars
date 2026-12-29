// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4727: where a marker stands on the landing map — round both seams of the world — and that a fragment's signal never
/// lies under a pad.</summary>
[Trait("Suite", "ClientCore")]
public sealed class LandMapSpotsTests
{
    private const int Circ = 4096; // its latitude period is 2048
    private const float W = 680f, H = 340f;
    private const float Size = LandMapSpots.SignalSize;
    private static readonly (float X, float Y)[] NoPads = Array.Empty<(float, float)>();

    /// <summary>The middle of a signal at a world column.</summary>
    private static (float X, float Y) Middle(double x, double z)
    {
        var (cx, cy) = LandMapSpots.SignalCorner(x, z, Circ, W, H, NoPads);
        return (cx + (Size / 2f), cy + (Size / 2f));
    }

    [Theory]
    [InlineData(2048, 0, 340f, 170f)]     // the middle of the strip
    [InlineData(1024, 512, 170f, 85f)]    // north is up
    [InlineData(3072, -512, 510f, 255f)]
    [InlineData(-1024, 512, 510f, 85f)]   // west of longitude 0 = the right half
    [InlineData(5120, 512, 170f, 85f)]    // once round
    [InlineData(1024, 1536, 170f, 255f)]  // over the pole seam: a small moon's fragment can lie past its latitude band
    public void AWorldColumn_StandsAtItsPlace_RoundBothSeams(double x, double z, float middleX, float middleY)
    {
        var (mx, my) = Middle(x, z);
        Assert.Equal(middleX, mx, 0.01f);
        Assert.Equal(middleY, my, 0.01f);
    }

    [Fact]
    public void AtTheEdge_TheWholeMarkerStaysOnTheMap_OnItsOwnSide()
    {
        Assert.Equal((0f, (H - Size) / 2f), LandMapSpots.SignalCorner(3, 0, Circ, W, H, NoPads));
        Assert.Equal((W - Size, (H - Size) / 2f), LandMapSpots.SignalCorner(-3, 0, Circ, W, H, NoPads));
        Assert.Equal((W - Size, (H - Size) / 2f), LandMapSpots.SignalCorner(Circ - 3, 0, Circ, W, H, NoPads));
        Assert.Equal((0f, 0f), LandMapSpots.Corner(100, 100, 0, W, H, Size)); // no size known yet
    }

    [Fact]
    public void ASignalAPadWouldHide_StandsAtThePadsEdge_AndTheOthersStayWhereTheyAre()
    {
        var home = new NetLandingPad { Index = 0, X = 0, Z = 0 };
        var second = new NetLandingPad { Index = 1, X = 330, Z = 0 }; // 55 px on: a signal does not fit between the two
        var pads = LandMapSpots.PadCorners(new[] { home, second }, Circ, W, H);
        Assert.Equal(2, pads.Count);

        for (int x = -480; x <= 480; x += 20)
        {
            for (int z = -480; z <= 480; z += 20)
            {
                var free = LandMapSpots.SignalCorner(x, z, Circ, W, H, NoPads);
                var at = LandMapSpots.SignalCorner(x, z, Circ, W, H, pads);
                Assert.True(at.X >= 0f && at.X <= W - Size && at.Y >= 0f && at.Y <= H - Size, $"{x},{z} at {at}");
                Assert.True(Clear(at, pads), $"{x},{z} at {at}");
                if (Clear(free, pads))
                {
                    Assert.Equal(free, at);
                }
                else
                {
                    Assert.True(Math.Abs(at.X - free.X) + Math.Abs(at.Y - free.Y) <= LandMapSpots.PadSize + 8f, $"{x},{z}: {free} -> {at}");
                }
            }
        }
    }

    [Fact]
    public void ABaseCountsAsOnePad_AndAStripFullOfPads_KeepsTheTruePlace()
    {
        var pads = LandMapSpots.PadCorners(new[]
        {
            new NetLandingPad { Base = true, Index = -1, BaseX = 1024, BaseZ = 0, X = 1030, Z = 4 },
            new NetLandingPad { Base = true, Index = -1, BaseX = 1024, BaseZ = 0, X = 1040, Z = 9 },
        }, Circ, W, H);
        Assert.Equal(LandMapSpots.Corner(1024, 0, Circ, W, H, LandMapSpots.PadSize), Assert.Single(pads));
        Assert.Empty(LandMapSpots.PadCorners(null, Circ, W, H));

        var full = new[] { (0f, 0f), (30f, 0f), (0f, 30f), (30f, 30f) };
        Assert.Equal(LandMapSpots.SignalCorner(600, 100, Circ, 70f, 70f, NoPads), LandMapSpots.SignalCorner(600, 100, Circ, 70f, 70f, full));
    }

    [Fact]
    public void TheSignals_AreReadPerBody()
    {
        var book = new LandingPadLists();
        book.Apply(new LandingPadList { BodyId = "moon", Signals = new[] { new NetPoi { Type = "fragment_signal", X = 5f, Z = 6f } } });
        book.Apply(new LandingPadList { BodyId = "home" });
        Assert.Equal(5f, Assert.Single(book.SignalsFor("moon")).X);
        Assert.Empty(book.SignalsFor("home"));
        Assert.Empty(book.SignalsFor("elsewhere"));
        Assert.Empty(book.SignalsFor(null));

        int version = book.Version;
        book.ForgetSignals("moon"); // the chooser asks again: a fragment read meanwhile must not flash up
        book.ForgetSignals("elsewhere");
        Assert.Empty(book.SignalsFor("moon"));
        Assert.NotNull(book.PadsFor("moon"));
        Assert.Equal(version, book.Version);
    }

    [Fact]
    public void TheLandingMap_DrawsTheSignalsUnderThePads_WithThePlanetMapsLook_AndFollowsTheAnswer()
    {
        string map = ClientTestPaths.ScriptPartsText("LandingPadChooser");
        int signals = map.IndexOf("LandMapSignals.Attach(", StringComparison.Ordinal);
        Assert.True(signals > 0 && signals < map.IndexOf("AddPadMarker(panel, p,", StringComparison.Ordinal));
        Assert.True(signals < map.IndexOf("DrawBaseMarkers(panel.transform, pads", StringComparison.Ordinal));

        int forget = map.IndexOf("ForgetSignals(_choosePadBody)", StringComparison.Ordinal);
        Assert.True(forget > 0 && forget < map.IndexOf("SendRequestLandingPads(_choosePadBody)", forget, StringComparison.Ordinal));

        string layer = ClientTestPaths.ScriptPartsText("LandMapSignals");
        Assert.Contains("WorldMap.PoiLook(", layer);
        Assert.Contains("_game.LandingPadBook.Version != _seenVersion", layer); // the world-entry list comes without signals
        Assert.DoesNotContain("AddButton", layer);
    }

    private static bool Clear((float X, float Y) at, IEnumerable<(float X, float Y)> pads)
        => pads.All(p => at.X >= p.X + LandMapSpots.PadSize || p.X >= at.X + Size || at.Y >= p.Y + LandMapSpots.PadSize || p.Y >= at.Y + Size);
}
