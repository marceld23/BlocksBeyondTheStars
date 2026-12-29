// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Globalization;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4748: a tap on a hotbar slot picks it, and the touch buttons around the bar (◄, ►, ACT, …) leave the slots free — on every
/// screen shape and UI scale, on foot and on a spacewalk, with and without the melody bar.
/// </summary>
public sealed class HotbarTouchTests
{
    private static readonly (float W, float H)[] Screens =
    {
        (1920f, 1080f), (2400f, 1080f), (2340f, 1080f), (2048f, 1536f), (2560f, 1600f), (1280f, 720f), (2732f, 2048f), (3200f, 1440f), (1366f, 768f),
    };

    private static readonly TouchControl[] Around = { TouchControl.Prev, TouchControl.Next, TouchControl.ContextActions, TouchControl.SlotActions };

    public static TheoryData<float, float> AllScreens()
    {
        var data = new TheoryData<float, float>();
        foreach (var (w, h) in Screens)
        {
            data.Add(w, h);
        }

        return data;
    }

    private static IEnumerable<float> Scales()
    {
        for (int percent = 80; percent <= 160; percent += 5)
        {
            yield return percent / 100f;
        }
    }

    [Theory]
    [MemberData(nameof(AllScreens))]
    public void ATapOnACell_IsThatSlot(float w, float h)
    {
        foreach (float scale in Scales())
        {
            for (int slot = 0; slot < HotbarLayout.Slots; slot++)
            {
                var cell = HotbarLayout.Cell(slot);
                foreach (var (dx, dy) in new[] { (0.5f, 0.5f), (0.02f, 0.02f), (0.98f, 0.98f) })
                {
                    var (x, y) = Pixel(cell.X + (cell.W * dx), cell.Y + (cell.H * dy), w, h, scale);
                    Assert.Equal(slot, HotbarLayout.SlotAt(x, y, w, h, scale));
                }
            }
        }
    }

    [Fact]
    public void BetweenTwoCells_TheNearerOne_BesideTheBar_None()
    {
        var third = HotbarLayout.Cell(2);
        Assert.Equal(2, At(third.Right + 3f, third.Y + 10f));
        Assert.Equal(3, At(third.Right + 5f, third.Y + 10f));
        Assert.Equal(0, At(HotbarLayout.Backplate.X + 1f, third.Y + 10f));
        Assert.Equal(8, At(HotbarLayout.Backplate.Right - 1f, third.Y + 10f));
        Assert.Equal(-1, At(HotbarLayout.Backplate.X - 2f, third.Y + 10f));
        Assert.Equal(-1, At(HotbarLayout.Backplate.Right + 2f, third.Y + 10f));
        Assert.Equal(-1, At(third.X + 10f, HotbarLayout.Backplate.Y - 2f));
        Assert.Equal(-1, At(third.X + 10f, HotbarLayout.Backplate.Bottom + 2f));
        Assert.Equal(-1, HotbarLayout.SlotAt(10f, 10f, 0f, 0f, 1f));

        static int At(float hudX, float hudY)
        {
            var (x, y) = Pixel(hudX, hudY, 1920f, 1080f, 1f);
            return HotbarLayout.SlotAt(x, y, 1920f, 1080f, 1f);
        }
    }

    [Fact]
    public void ATap_IsReadForOneFrame()
    {
        var tap = new HotbarTap();
        tap.Step();
        Assert.Equal(-1, tap.Slot);
        tap.Tap(4);
        Assert.Equal(-1, tap.Slot); // not in the middle of a frame
        tap.Step();
        Assert.Equal(4, tap.Slot);
        Assert.Equal(4, tap.Slot);
        tap.Step();
        Assert.Equal(-1, tap.Slot);
    }

    [Fact]
    public void TheOldPlaces_LayOnTheSlots()
    {
        var row = HotbarLayout.Row.Scaled(1.25f);
        Assert.True(TouchLayout.RectOnCanvas(TouchLayout.Of(TouchControl.Prev), 1920f, 1080f).Overlaps(row));
        Assert.True(TouchLayout.RectOnCanvas(TouchLayout.Of(TouchControl.Next), 1920f, 1080f).Overlaps(row));
    }

    [Theory]
    [MemberData(nameof(AllScreens))]
    public void TheButtons_LeaveTheSlotsFree_AndCoverNothingElse(float w, float h)
    {
        var (cw, ch) = TouchLayout.ExpandCanvas(w, h, TouchLayout.RefW, TouchLayout.RefH);
        foreach (float scale in Scales())
        {
            foreach (var cluster in new[] { TouchCluster.OnFoot, TouchCluster.Flight })
            {
                foreach (var bar in new[] { TouchBarState.Hotbar, TouchBarState.MelodyBar })
                {
                    if (cluster == TouchCluster.Flight && bar == TouchBarState.MelodyBar)
                    {
                        continue; // the melody bar never shows in space
                    }

                    AssertFree(TouchBarButtons.Place(cluster, cw, ch, scale, bar), cluster, bar, cw, ch, scale);
                }
            }
        }
    }

    private static void AssertFree(Dictionary<TouchControl, HudRect> spots, TouchCluster cluster, TouchBarState bar, float cw, float ch, float scale)
    {
        float perHud = 1f / TouchLayout.HudPerTouch(scale);
        foreach (var control in Around)
        {
            var spot = spots[control];
            var home = TouchLayout.RectOnCanvas(TouchLayout.Of(control), cw, ch);
            string where = string.Create(CultureInfo.InvariantCulture, $"{control} {spot} (canvas {cw:0}×{ch:0}, UI scale {scale:0.00}, {cluster}, {bar})");
            Assert.True(spot.InsideCanvas(cw, ch, 0f), where + " is on the screen");
            bool arrow = control is TouchControl.Prev or TouchControl.Next;
            for (int slot = 0; slot < HotbarLayout.Slots; slot++)
            {
                var cell = HotbarLayout.Cell(slot).Scaled(perHud);
                float rim = arrow ? 0f : TouchBarButtons.Rim;
                var core = new HudRect(cell.X + rim, cell.Y + rim, cell.W - (2f * rim), cell.H - (2f * rim));
                Assert.False(spot.Overlaps(core), $"{where} covers slot {slot + 1}");
            }

            Assert.False(bar == TouchBarState.MelodyBar && spot.Overlaps(HotbarLayout.MelodyBar.Scaled(perHud)), where + " covers the melody bar");
            foreach (var other in TouchLayout.All)
            {
                bool shown = other.Control != TouchControl.VegaNext && other.Control != control
                    && (other.Cluster == TouchCluster.Shared || other.Cluster == cluster);
                var rect = spots.TryGetValue(other.Control, out var moved) ? moved : TouchLayout.RectOnCanvas(other, cw, ch);
                bool before = home.Overlaps(TouchLayout.RectOnCanvas(other, cw, ch)); // the table's own overlaps stay the table's
                Assert.False(shown && !(before && spot == home) && spot.Overlaps(rect), $"{where} covers {other.Control} {rect}");
            }
        }
    }

    [Fact]
    public void At16x9_TheArrowsRiseJustOverTheBar_ActAndTheDotsStay()
    {
        var spots = TouchBarButtons.Place(TouchCluster.OnFoot, 1920f, 1080f, 1f, TouchBarState.Hotbar);
        AssertRect(new HudRect(555f, 842f, 90f, 90f), spots[TouchControl.Prev]); // straight up by 63
        AssertRect(new HudRect(1212f, 842f, 90f, 90f), spots[TouchControl.Next]); // … and left of ATTACK
        AssertRect(new HudRect(435f, 905f, 90f, 90f), spots[TouchControl.ContextActions]);
        AssertRect(new HudRect(1395f, 905f, 90f, 90f), spots[TouchControl.SlotActions]);
    }

    [Fact]
    public void WithoutAHotbar_AtTheHelm_TheButtonsKeepTheirPlaces()
    {
        foreach (var (w, h) in Screens)
        {
            var (cw, ch) = TouchLayout.ExpandCanvas(w, h, TouchLayout.RefW, TouchLayout.RefH);
            foreach (var cluster in new[] { TouchCluster.Flight, TouchCluster.Speeder, TouchCluster.Air })
            {
                foreach (var (control, spot) in TouchBarButtons.Place(cluster, cw, ch, 1f, TouchBarState.None))
                {
                    Assert.Equal(TouchLayout.RectOnCanvas(TouchLayout.Of(control), cw, ch), spot);
                }
            }
        }
    }

    [Fact]
    public void TheReservation_KnowsTheMovedButtons()
    {
        var touch = TouchReservation.ForScreen(TouchCluster.OnFoot, 1920f, 1080f, 1f);
        var next = TouchBarButtons.Place(TouchCluster.OnFoot, 1920f, 1080f, 1f, TouchBarState.Hotbar)[TouchControl.Next].Scaled(0.8f);
        Assert.Contains(next, touch.Controls);
        Assert.False(touch.Hits(new HudRect(HotbarLayout.Cell(8).X + 10f, HotbarLayout.RowY, 50f, 72f)));
    }

    [Theory]
    [MemberData(nameof(AllScreens))]
    public void ThePickupFeed_StaysClearOfTheButtons(float w, float h)
    {
        foreach (float scale in Scales())
        {
            foreach (var cluster in new[] { TouchCluster.OnFoot, TouchCluster.Flight })
            {
                var touch = TouchReservation.ForScreen(cluster, w, h, scale, TouchBarState.Hotbar);
                var gear = touch.LiftClear(new HudRect(524f, 670f, 222f, 64f), 8f);
                var taken = new List<HudRect>(touch.Controls) { gear, new HudRect(680f, 690f, 176f, 24f), default };
                foreach (float words in new[] { 40f, 90f, 300f })
                {
                    float right = PickupFeedLayout.Right(touch), y = PickupFeedLayout.Bottom;
                    Assert.InRange(right, 400f, PickupFeedLayout.HomeRight);
                    for (int row = 0; row < PickupFeedLayout.MaxRows; row++)
                    {
                        float below = y;
                        y = PickupFeedLayout.RowY(right, words, below, taken);
                        Assert.True(y <= below - PickupFeedLayout.RowH, "the rows do not lie on each other");
                        var shown = PickupFeedLayout.Shown(right, words, y);
                        Assert.All(taken, r => Assert.False(r.Overlaps(shown),
                            string.Create(CultureInfo.InvariantCulture, $"row {row} {shown} lies on {r} ({w}×{h}, UI scale {scale:0.00}, {cluster})")));
                    }
                }
            }
        }
    }

    [Fact]
    public void ThePickupFeed_At16x9_StandsLeftOfTheArrow_AndRightOverTheBar()
    {
        var foot = TouchReservation.ForScreen(TouchCluster.OnFoot, 1920f, 1080f, 1f);
        var spacewalk = TouchReservation.ForScreen(TouchCluster.Flight, 1920f, 1080f, 1f, TouchBarState.Hotbar);
        Assert.Equal(961.6f, PickupFeedLayout.Right(foot), 1);      // ► starts at 969.6
        Assert.Equal(1012f, PickupFeedLayout.Right(spacewalk), 1);  // ► keeps its column there: from 1020
        foreach (var touch in new[] { foot, spacewalk })
        {
            float y = PickupFeedLayout.Bottom;
            for (int row = 1; row <= PickupFeedLayout.MaxRows; row++)
            {
                y = PickupFeedLayout.RowY(PickupFeedLayout.Right(touch), 90f, y, touch.Controls);
                Assert.Equal(738f - (row * 26f), y, 2);
            }
        }
    }

    [Fact]
    public void ThePickupFeed_WithoutTouch_IsAsBefore()
    {
        Assert.Equal(1136f, PickupFeedLayout.Right(TouchReservation.None));
        Assert.Equal(738f, PickupFeedLayout.Bottom);
        var name = new[] { new HudRect(668f, 690f, 200f, 24f) };
        Assert.Equal(712f, PickupFeedLayout.RowY(1136f, 300f, 738f, name)); // the first row passes under the name
        Assert.Equal(664f, PickupFeedLayout.RowY(1136f, 300f, 712f, name)); // a long second one stands above it
        Assert.Equal(686f, PickupFeedLayout.RowY(1136f, 90f, 712f, name));  // a short one beside it
        string feed = Script("HudUi.PickupFeed.cs");
        Assert.Contains("_pickupTaken.AddRange(touch.Controls);", feed);
        Assert.Contains("PickupFeedLayout.RowY(right, row.Label.preferredWidth, y, _pickupTaken)", feed);
    }

    [Fact]
    public void Tap_ReachesTheGame_OnFootAndOnASpacewalk()
    {
        string touch = Script("TouchControlsUi.cs");
        int drag = touch.IndexOf("if (_upEndedDrag ||", StringComparison.Ordinal);
        int tap = touch.IndexOf("if (e.pointerId >= 0 && TapHotbar(e.position))", StringComparison.Ordinal); // a finger, never the mouse
        Assert.True(drag > 0 && tap > drag, "a drag that starts on the bar turns the view and picks nothing");
        Assert.Contains("Hud.HotbarSlotAt(screenPos)", touch);
        Assert.Contains("SlotTap.Step();", touch);
        Assert.Contains("Live ? Ui.SlotTap.Slot : -1", Script("Input", "TouchInputSource.cs"));
        Assert.Contains("return s >= 0 ? s : TouchHotbarSlotDown();", Script("InputMap.cs"));      // on foot, with the number keys
        Assert.Contains("int tapped = InputMap.TouchHotbarSlotDown();", Script("SpaceView.Eva.cs")); // on a spacewalk
        string hotbar = Script("HudUi.Hotbar.cs");
        Assert.Contains("_hotbarRoot.activeInHierarchy && !MelodyBarShown", hotbar);
        Assert.Contains("HotbarLayout.RowX", hotbar); // drawn from the numbers the tap is measured with
        Assert.Contains("HotbarLayout.MelodyY", Script("HudUi.MelodyBar.cs"));
        string layout = Script("TouchControlsUi.Layout.cs");
        foreach (var control in Around)
        {
            Assert.Contains($"spots[TouchControl.{control}]", layout);
        }
    }

    /// <summary>The screen pixel (y up) of a point in HUD units.</summary>
    private static (float X, float Y) Pixel(float hudX, float hudY, float w, float h, float scale)
    {
        float k = Math.Min(w / (TouchLayout.HudRefW / scale), h / (TouchLayout.HudRefH / scale));
        return (hudX * k, h - (hudY * k));
    }

    private static string Script(params string[] path)
        => File.ReadAllText(Path.Combine(new[] { ClientTestPaths.RepoRoot(), "client", "Assets", "BlocksBeyondTheStars", "Scripts" }.Concat(path).ToArray()));

    private static void AssertRect(HudRect expected, HudRect actual)
    {
        Assert.Equal(expected.X, actual.X, 2);
        Assert.Equal(expected.Y, actual.Y, 2);
        Assert.Equal(expected.W, actual.W, 2);
        Assert.Equal(expected.H, actual.H, 2);
    }
}
