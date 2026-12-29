// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Persistence;
using BlocksBeyondTheStars.Shared.Configuration;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.State;
using BlocksBeyondTheStars.Shared.World;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// A train belongs to the pylons it stands on, not to its line's number (#4754, #4755): it is still there after a restart
/// whatever number and whatever end the load gives its line, it stays where it is when its line grows or shrinks, and a train
/// that really has no line waits for its owner instead of being lost. Public trains: exactly one per generated line.
/// </summary>
public sealed class RailTrainLineTests : IDisposable
{
    private const string Gone = "@srv.rail.line_gone";
    private const string Short = "@srv.rail.line_short";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bbts_railtrain_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // a file still held open: the temp folder is cleaned by the system
        }
    }

    // ---------------------------------------------------------------- a restart

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(7)]
    public void ATrain_IsStillThereAfterARestart_HoweverManyPylonsItsLineWasBuiltFrom(int pylons)
    {
        using var w = new RailWorld(_root, "count" + pylons);
        var b = w.Join("Builder");
        w.Line(b, Enumerable.Range(0, pylons).Select(i => (200 - (20 * i), 0)).ToArray()); // from east to west: every pylon a new first end
        string id = w.Train(b, 190, 0, "wagon_seats");
        var before = w.Poses(id);

        w.Restart();
        w.AssertPoses(before, id);
        Assert.Equal(new[] { "rail_cab", "wagon_seats" }, Assert.Single(w.Server.TrainsForTest()).Wagons);
        b = w.Join("Builder");
        w.Run(1);
        w.AssertPoses(before, id);
        Assert.Equal(0, w.Pack(b));
        Assert.DoesNotContain(Gone, w.Transport.Texts());
    }

    [Fact]
    public void TwoTrains_KeepTheirOwnLines_WhenTheLoadSwapsTheNumbers()
    {
        using var w = new RailWorld(_root, "swap");
        var b = w.Join("Builder");
        w.Line(b, (300, 100), (320, 100), (340, 100));
        w.Line(b, (0, 0), (20, 0), (40, 0), (60, 0), (80, 0));
        string east = w.Train(b, 330, 100, "wagon_seats"), west = w.Train(b, 30, 0, "wagon_bar");
        var (atEast, atWest) = (w.Poses(east), w.Poses(west));

        w.Restart();
        Assert.Equal(2, w.Server.TrainsForTest().Count);
        w.AssertPoses(atEast, east);
        w.AssertPoses(atWest, west);
        Assert.NotEqual(w.LineOf(east).Id, w.LineOf(west).Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALineWalkedFromItsOtherEnd_LeavesTheTrainWhereItIs_AndFacingTheSameWay(bool reversed)
    {
        // The lowest X lies in the middle of the line, so which end a build starts from depends on the order of the links.
        using var w = new RailWorld(_root, "ends" + reversed);
        var b = w.Join("Builder");
        var at = new[] { (12, 0), (3, 25), (0, 52), (3, 79), (12, 104), (24, 128) };
        w.Line(b, reversed ? at.Reverse().ToArray() : at);
        string id = w.Train(b, 3, 79, "wagon_seats");
        var before = w.Poses(id);
        w.Restart();
        w.AssertPoses(before, id);
        w.Restart(); // and once more, from the record as the load left it
        w.AssertPoses(before, id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnALoop_TheTrainIsWhereItWas_WhicheverWayTheLoadWalksIt(bool reversed)
    {
        using var w = new RailWorld(_root, "loop" + reversed);
        var b = w.Join("Builder");
        var at = new[] { (0, 0), (20, -8), (40, 0), (48, 20), (40, 40), (20, 48), (0, 40), (-8, 20) };
        at = reversed ? at.Reverse().ToArray() : at;
        w.Loop(b, at);
        string id = w.Train(b, 40, 0, "wagon_seats", "wagon_bar");
        var before = w.Poses(id);
        w.Restart();
        Assert.True(Assert.Single(w.Server.RailLinesForTest()).Closed);
        w.AssertPoses(before, id);
    }

    [Fact]
    public void AnOldRecord_WithOnlyALineNumber_FindsALineThatCanBeTheOne()
    {
        using var w = new RailWorld(_root, "old");
        var b = w.Join("Builder");
        w.Line(b, (900, 300), (907, 300)); // too short for the train's place
        w.Line(b, Enumerable.Range(0, 20).Select(i => (100 + (12 * i), 0)).ToArray());
        string id = w.Train(b, 200, 0, "wagon_seats", "wagon_sleeper");
        var before = w.Poses(id);
        foreach (string number in new[] { "4", "2", "1" }) // a number no line has, the stub's, and the right one
        {
            w.Close();
            w.EditTrains(r => string.Join(",", r.Split(',').Take(10).Select((f, i) => i == 2 ? number : f)));
            w.Open();
            var t = Assert.Single(w.Server.TrainsForTest());
            Assert.Equal(20, w.LineOf(id).Pylons.Count);
            Assert.Equal(3, t.Wagons.Count);
            w.AssertPoses(before, id);
        }
    }

    [Fact]
    public void AnOldRecord_WhoseArcIsLongerThanTheLine_PutsTheTrainAtItsEnd()
    {
        // What the old fault left behind: a train that woke up on a longer line, ran on there and was saved with that arc.
        using var w = new RailWorld(_root, "oldlong");
        var b = w.Join("Builder");
        w.Line(b, (0, 0), (20, 0), (40, 0));
        string id = w.Train(b, 20, 0, "wagon_seats");
        w.Close();
        w.EditTrains(r => string.Join(",", r.Split(',').Take(10).Select((f, i) => i == 2 ? "7" : i == 3 ? "150" : f)));
        w.Open();
        Assert.Empty(w.Server.ParkedTrainsForTest());
        Assert.True(Dist(w.Poses(id)[0].Pos, new Vector3f(40.5f, w.Poses(id)[0].Pos.Y, 0.5f)) < 1.5f, $"the cab is at {w.Poses(id)[0].Pos}");
        b = w.Join("Builder");
        w.Run(0.5);
        Assert.Equal(0, w.Pack(b));
        Assert.DoesNotContain(Gone, w.Transport.Texts());
    }

    // ---------------------------------------------------------------- no line, no owner

    [Fact]
    public void ATrainWithoutALine_WaitsForItsOwner_AndIsOnNobodysList()
    {
        using var w = new RailWorld(_root, "parked", players: 4);
        var (b, f) = (w.Join("Builder"), w.Join("Friend"));
        w.Line(b, (60, 0), (40, 0), (20, 0));
        string id = w.Train(b, 50, 0, "wagon_seats");
        w.Server.DisconnectLocalPlayerForTest("Builder");
        w.Mine(f, 20, 0);
        w.Mine(f, 40, 0);
        w.Mine(f, 60, 0);
        Assert.Empty(w.Server.RailLinesForTest());
        Assert.Equal(id, Assert.Single(w.Server.ParkedTrainsForTest()).Id);

        // Nothing that looks at the trains needs them to have a line: the wire, the bump snapshot, the tick, the panel.
        Assert.Empty(w.Server.NetTrainsForTest());
        using (var doc = JsonDocument.Parse(w.Server.BumpRailSnapshotJsonForTest("Friend")))
        {
            Assert.Empty(doc.RootElement.GetProperty("trains").EnumerateArray());
            Assert.Equal(id, Assert.Single(doc.RootElement.GetProperty("parkedTrains").EnumerateArray()).GetProperty("id").GetString());
        }

        w.Server.EnterTrainForTest("Friend", id, 1);
        w.Server.StowTrainForTest("Friend", id);
        w.Server.SetTrainForTest("Friend", id, halt: 0);
        w.Run(1);
        Assert.Single(w.Server.ParkedTrainsForTest());
        Assert.Equal(0, w.Pack(f));

        // A restart keeps it; the owner gets every wagon exactly once, and the message is true.
        w.Restart();
        Assert.Single(w.Server.ParkedTrainsForTest());
        b = w.Join("Builder");
        w.Run(0.2);
        Assert.Equal(2, w.Pack(b));
        Assert.Empty(w.Server.TrainsForTest());
        Assert.Single(w.Transport.TextsTo(b), m => m == Gone);
        w.Restart();
        b = w.Join("Builder");
        w.Run(0.2);
        Assert.Equal(2, w.Pack(b));
        Assert.Empty(w.Server.TrainsForTest());
    }

    [Fact]
    public void AnOwnerWhoJoinsElsewhere_GetsTheParkedTrain_WhenTheyLandThere()
    {
        using var w = new RailWorld(_root, "landing", players: 4);
        var (b, f) = (w.Join("Builder"), w.Join("Friend"));
        string home = b.CurrentLocationId;
        w.Line(b, (60, 0), (40, 0), (20, 0));
        w.Train(b, 50, 0, "wagon_seats");
        w.Server.Travel("Builder", w.OtherBody(home));
        Assert.NotEqual(home, b.CurrentLocationId);
        w.Server.ActivateWorldForTest(home);
        w.Mine(f, 20, 0);
        w.Mine(f, 40, 0);
        w.Mine(f, 60, 0);

        // The owner is in the game, but on another world: the train stays here.
        w.Run(0.5);
        Assert.Equal(0, w.Pack(b));
        w.Server.ActivateWorldForTest(home);
        Assert.Single(w.Server.ParkedTrainsForTest());
        w.Server.DisconnectLocalPlayerForTest("Builder");
        b = w.Join("Builder");
        Assert.NotEqual(home, b.CurrentLocationId);
        w.Run(0.5);
        Assert.Equal(0, w.Pack(b));

        w.Server.Travel("Builder", home); // the friend kept that world loaded, so nothing is loaded now
        w.Run(0.5);
        Assert.Equal(2, w.Pack(b));
        w.Server.ActivateWorldForTest(home);
        Assert.Empty(w.Server.TrainsForTest());
    }

    [Fact]
    public void AParkedTrain_NeverTakesAStrangersNewLine_ButGoesBackOntoItsOwnPylons()
    {
        using var w = new RailWorld(_root, "stranger", players: 4);
        var (b, f) = (w.Join("Builder"), w.Join("Friend"));
        w.Line(b, (60, 0), (40, 0), (20, 0));
        string id = w.Train(b, 45, 0, "wagon_seats");
        w.Server.DisconnectLocalPlayerForTest("Builder");
        w.Mine(f, 20, 0);
        var before = w.Poses(id); // moved up a little: the line ends at 40 now
        w.Mine(f, 40, 0);
        w.Line(f, (300, 300), (320, 300), (340, 300));
        w.Line(f, (500, 300), (520, 300), (540, 300));
        w.Restart();
        w.Run(0.5);
        Assert.Equal(2, w.Server.RailLinesForTest().Count);
        Assert.Equal(id, Assert.Single(w.Server.ParkedTrainsForTest()).Id);

        f = w.Join("Friend");
        w.Line(f, (40, 0)); // the pylon back in its place: the train is back where it was
        Assert.Empty(w.Server.ParkedTrainsForTest());
        w.AssertPoses(before, id);
    }

    [Fact]
    public void AParkedTrain_WhoseRecordNamesNoPylons_NeverTakesAStrangersLine_EitherSideOfARestart()
    {
        using var w = new RailWorld(_root, "nopylons", players: 4);
        var (b, f) = (w.Join("Builder"), w.Join("Friend"));
        w.Line(b, (60, 0), (40, 0));
        string id = w.Train(b, 50, 0, "wagon_seats");
        w.Server.DisconnectLocalPlayerForTest("Builder");
        w.Mine(f, 40, 0);
        w.Mine(f, 60, 0);
        w.Close();
        w.EditTrains(r => string.Join(",", r.Split(',').Take(10).Select((x, i) => i == 2 ? "7" : i == 3 ? "150" : x)));
        w.Open(); // an old record in a world without any line: parked, and nothing says which pylons were its own
        Assert.Equal(id, Assert.Single(w.Server.ParkedTrainsForTest()).Id);

        f = w.Join("Friend");
        w.Line(f, Enumerable.Range(0, 12).Select(i => (500 + (20 * i), 300)).ToArray());
        Assert.Single(w.Server.ParkedTrainsForTest());
        w.Restart();
        Assert.Single(w.Server.RailLinesForTest());
        Assert.Equal(id, Assert.Single(w.Server.ParkedTrainsForTest()).Id);
        b = w.Join("Builder");
        w.Run(0.2);
        Assert.Equal(2, w.Pack(b));
        Assert.Empty(w.Server.TrainsForTest());
    }

    // ---------------------------------------------------------------- the line changes in play

    [Fact]
    public void ATrainStays_WhenItsLineGrowsOrShrinksAtItsFirstEnd_AndItsRidersStayAboard()
    {
        using var w = new RailWorld(_root, "first");
        var b = w.Join("Builder");
        w.Line(b, (20, 0), (40, 0), (60, 0), (80, 0));
        string id = w.Train(b, 65, 0, "wagon_seats");
        int number = w.LineOf(id).Id;
        var before = w.Poses(id);
        w.Server.SetTrainForTest("Builder", id, halt: 1);
        b.State.Position = before[1].Pos;
        w.Server.EnterTrainForTest("Builder", id, 1, seat: 0);
        string frame = b.State.InTrain;
        Assert.NotEqual(string.Empty, frame);

        w.PlaceFromHere(b, 0, 0); // a new first pylon
        Assert.Equal(5, w.LineOf(id).Pylons.Count);
        Assert.NotEqual(number, w.LineOf(id).Id); // the line has another number …
        w.AssertPoses(before, id); // … and the train has not moved
        Assert.Equal(frame, b.State.InTrain);

        w.MineFromHere(b, 0, 0);
        w.MineFromHere(b, 20, 0);
        Assert.Equal(3, w.LineOf(id).Pylons.Count);
        w.AssertPoses(before, id);
        Assert.Equal(frame, b.State.InTrain);
        Assert.Contains("Builder", Assert.Single(w.Server.TrainsForTest()).Riders);
        Assert.Equal(0, w.Pack(b));
        Assert.DoesNotContain(Gone, w.Transport.Texts());
        Assert.Equal(id, Assert.Single(w.Server.NetTrainsForTest()).Id);
    }

    [Theory]
    [InlineData(60, false, 0)] // a middle pylon mined …
    [InlineData(60, true, 0)] // … or raised by another one on top of it
    [InlineData(120, false, 0)]
    [InlineData(120, true, 0)]
    [InlineData(0, false, 0)]
    [InlineData(0, true, 0)]
    [InlineData(60, false, 1)]
    [InlineData(60, true, 1)]
    public void ATrainStays_WhenThePylonRightUnderItsCabIsMinedOrRaised(int x, bool raised, int wagons)
    {
        using var w = new RailWorld(_root, $"under{x}{raised}{wagons}");
        var b = w.Join("Builder");
        w.Line(b, Enumerable.Range(0, 7).Select(i => (20 * i, 0)).ToArray());
        string id = w.Train(b, x, 0, Enumerable.Repeat("wagon_seats", wagons).ToArray());
        var before = w.Poses(id);
        Assert.True(Dist(before[0].Pos, new Vector3f(x + 0.5f, before[0].Pos.Y, 0.5f)) < 0.1f, $"the cab is at {before[0].Pos}");
        if (raised)
        {
            w.Raise(b, x, 0);
            Assert.Equal(7, w.LineOf(id).Pylons.Count);
            w.AssertPoses(before, id);
        }
        else
        {
            w.Mine(b, x, 0);
            Assert.True(Dist(before[0].Pos, w.Poses(id)[0].Pos) < 24f, $"moved up from {before[0].Pos} to {w.Poses(id)[0].Pos}"); // the next pylon
        }

        Assert.Equal(0, w.Pack(b));
        Assert.DoesNotContain(Gone, w.Transport.Texts());
    }

    [Fact]
    public void ATrainWhoseOwnPieceIsALonePylon_MovesUpToTheRestOfItsLine_WithItsRider()
    {
        using var w = new RailWorld(_root, "moveup");
        var b = w.Join("Builder");
        w.Line(b, Enumerable.Range(0, 10).Select(i => (20 * i, 0)).ToArray());
        string id = w.Train(b, 8, 0);
        b.State.Position = w.Poses(id)[0].Pos;
        w.Server.EnterTrainForTest("Builder", id, 0);
        string frame = b.State.InTrain;
        Assert.NotEqual(string.Empty, frame);
        w.MineFromHere(b, 20, 0); // the pylon at 0 is alone now, the line begins at 40
        Assert.Equal(8, w.LineOf(id).Pylons.Count);
        Assert.True(Dist(w.Poses(id)[0].Pos, new Vector3f(40.5f, w.Poses(id)[0].Pos.Y, 0.5f)) < 1.5f, $"the cab is at {w.Poses(id)[0].Pos}");
        Assert.Equal(frame, b.State.InTrain);
        w.Run(0.2);
        Assert.True(Dist(b.State.Position, w.Poses(id)[0].Pos) < 5f, $"the driver is at {b.State.Position}");
        Assert.Equal(0, w.Pack(b));
        Assert.DoesNotContain(Gone, w.Transport.Texts());
    }

    /// <summary>Pylons of one straight line mined, raised and put back in any order: the train is there as long as any piece of
    /// its line is, and it does not move while a line still runs under all of it.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void WhateverIsDoneToItsPylons_TheTrainStaysWhereItIs_OrOnWhatIsLeft(int seed)
    {
        using var w = new RailWorld(_root, "any" + seed);
        var b = w.Join("Builder");
        w.Line(b, Enumerable.Range(0, 10).Select(i => (20 * i, 0)).ToArray());
        var rng = new Random(seed);
        string id = w.Train(b, 20 * rng.Next(1, 9), 0, Enumerable.Repeat("wagon_seats", rng.Next(0, 3)).ToArray());
        for (int step = 0; step < 25; step++)
        {
            var before = w.Poses(id);
            var was = w.LineOf(id).Pylons.ToHashSet();
            int x = 20 * rng.Next(0, 10);
            string did = w.Toggle(b, x, rng.Next(3) == 0);
            var left = w.Server.RailLinesForTest().Where(l => l.TotalArc >= RailRules.WagonLength && l.Pylons.Any(was.Contains)).ToList();
            if (left.Count == 0)
            {
                Assert.Empty(w.Server.TrainsForTest());
                Assert.Contains(Gone, w.Transport.Texts());
                return;
            }

            Assert.True(w.Server.TrainsForTest().Count == 1, $"step {step}, {did}: the train is gone, a piece of its line is not");
            float lo = before.Min(p => p.Pos.X), hi = before.Max(p => p.Pos.X);
            if (left.Exists(l => l.Pylons.Min(p => p.X) + 0.5f <= lo + 0.1f && l.Pylons.Max(p => p.X) + 0.5f >= hi - 0.1f))
            {
                var now = w.Poses(id);
                Assert.True(before.Zip(now).All(p => Math.Abs(p.First.Pos.X - p.Second.Pos.X) < 1.5f), $"step {step}, {did}: moved from {before[0].Pos} to {now[0].Pos}");
            }
        }

        Assert.DoesNotContain(Gone, w.Transport.Texts());
        Assert.Equal(0, w.Pack(b));
    }

    [Fact]
    public void TheTrainList_AlwaysComesAfterTheLinesItNames()
    {
        using var w = new RailWorld(_root, "order");
        var b = w.Join("Builder");
        w.Line(b, (0, 0), (20, 0));
        w.Line(b, (200, 0), (220, 0), (240, 0));
        w.Train(b, 230, 0, "wagon_seats");
        string id = w.Train(b, 10, 0);
        b.State.Position = w.Poses(id)[0].Pos;
        w.Server.EnterTrainForTest("Builder", id, 0);

        // Once a line gets another number, once a line goes with its driver aboard (set down in the middle of the rebuild).
        foreach (var change in new Action[] { () => w.MineFromHere(b, 200, 0), () => w.MineFromHere(b, 0, 0) })
        {
            int from = w.Transport.Sent.Count;
            change();
            HashSet<int>? known = null;
            int lists = 0;
            foreach (object m in w.Transport.Sent.Skip(from).Select(x => x.Msg))
            {
                known = m is RailList lines ? lines.Lines.Select(l => l.Id).ToHashSet() : known;
                if (m is TrainList trains)
                {
                    lists++;
                    Assert.NotNull(known);
                    Assert.All(trains.Trains, t => Assert.Contains(t.LineId, known));
                }
            }

            Assert.True(lists > 0, "no train list behind the lines");
        }

        Assert.Equal(1, w.Pack(b));
        Assert.Contains(Gone, w.Transport.TextsTo(b));
    }

    [Fact]
    public void ALineCutInTwo_KeepsTheTrainOnThePartItStandsOn_AndJoinedLinesKeepBothTrains()
    {
        using var w = new RailWorld(_root, "cut");
        var b = w.Join("Builder");
        w.Line(b, (0, 0), (20, 0), (40, 0), (60, 0), (80, 0), (100, 0));
        string east = w.Train(b, 90, 0, "wagon_seats"), west = w.Train(b, 12, 0);
        var (atEast, atWest) = (w.Poses(east), w.Poses(west));

        w.Link(b, (40, 0), (60, 0)); // uncoupled
        Assert.Equal(2, w.Server.RailLinesForTest().Count);
        w.AssertPoses(atEast, east);
        w.AssertPoses(atWest, west);
        Assert.NotEqual(w.LineOf(east).Id, w.LineOf(west).Id);

        w.Link(b, (40, 0), (60, 0)); // coupled again
        Assert.Single(w.Server.RailLinesForTest());
        w.AssertPoses(atEast, east);
        w.AssertPoses(atWest, west);
        Assert.Equal(0, w.Pack(b));
        Assert.DoesNotContain(Gone, w.Transport.Texts());
    }

    [Fact]
    public void ALoopOpenedAndClosed_LeavesTheTrainWhereItIs()
    {
        using var w = new RailWorld(_root, "openloop");
        var b = w.Join("Builder");
        var at = new[] { (0, 0), (20, -8), (40, 0), (48, 20), (40, 40), (20, 48), (0, 40), (-8, 20) };
        w.Loop(b, at);
        string id = w.Train(b, 40, 40, "wagon_seats");
        var before = w.Poses(id);
        foreach (var (p, q) in new[] { (at[0], at[1]), (at[1], at[2]), (at[^1], at[0]) }) // cut at one place and closed again, then at another
        {
            w.Link(b, p, q);
            Assert.False(w.LineOf(id).Closed);
            w.AssertPoses(before, id);
            w.Link(b, p, q);
            Assert.True(w.LineOf(id).Closed);
            w.AssertPoses(before, id);
        }
    }

    [Fact]
    public void TheMessage_SaysWhatHappened_TheLineGone_OrTooShort()
    {
        using var w = new RailWorld(_root, "message");
        var b = w.Join("Builder");
        w.Line(b, (0, 0), (5, 0), (25, 0));
        w.Train(b, 15, 0);
        w.Mine(b, 25, 0); // five blocks of line are left: too short for a wagon
        Assert.Empty(w.Server.TrainsForTest());
        Assert.Equal(1, w.Pack(b));
        Assert.Contains(Short, w.Transport.TextsTo(b));
        Assert.DoesNotContain(Gone, w.Transport.TextsTo(b));

        b.State.Inventory.Remove("rail_cab", 1);
        w.Line(b, (200, 0), (220, 0));
        string id = w.Train(b, 210, 0);
        b.State.Position = w.Poses(id)[0].Pos;
        w.Server.EnterTrainForTest("Builder", id, 0);
        w.MineFromHere(b, 220, 0); // the driver breaks their own line: set down, the cab back in the pack
        Assert.Equal(1, w.Pack(b));
        Assert.Equal(string.Empty, b.State.InTrain);
        Assert.Contains(Gone, w.Transport.TextsTo(b));
        Assert.True(Dist(b.State.Position, new Vector3f(210.5f, RailWorld.Y, 0.5f)) < 8f, $"set down at {b.State.Position}");
    }

    [Fact]
    public void AFullPack_GetsTheTrainOnTheGroundAtTheOwnersFeet()
    {
        using var w = new RailWorld(_root, "full", players: 4);
        var (b, f) = (w.Join("Builder"), w.Join("Friend"));
        w.Line(b, (40, 0), (20, 0));
        w.Train(b, 30, 0, "wagon_seats");
        for (int i = 0; i < b.State.Inventory.SlotCount; i++)
        {
            b.State.Inventory.SetSlot(i, new ItemStack("stone", TestContent.Shared.MaxStackOf("stone")));
        }

        b.State.Position = new Vector3f(400.5f, RailWorld.Y, 0.5f);
        w.Mine(f, 20, 0);
        Assert.Empty(w.Server.TrainsForTest());
        var items = w.Server.DropPackets.Where(d => Math.Abs(d.Position.X - 400) < 4).SelectMany(d => d.Items).ToList();
        Assert.Contains(items, i => i.Item == "rail_cab");
        Assert.Contains(items, i => i.Item == "wagon_seats");
    }

    // ---------------------------------------------------------------- public trains

    [Fact]
    public void ADamagedSave_GetsExactlyOnePublicTrain_AndThePlayersTrainBackOnTheirOwnLine()
    {
        using var w = new RailWorld(_root, "public", city: true);
        var generated = w.Server.IntercityRailForTest()!.Value.Pylons.ToHashSet();
        string publicId = Assert.Single(w.Server.TrainsForTest()).Id;
        int west = generated.Min(p => p.X);
        var b = w.Join("Builder");
        w.Line(b, (west - 100, 0), (west - 80, 0), (west - 60, 0));
        string id = w.Train(b, west - 70, 0, "wagon_seats");
        var before = w.Poses(id);

        // The player's line comes first after the load, so the numbers swap; both trains keep their own line.
        w.Restart();
        Assert.Equal(new[] { publicId, id }.OrderBy(x => x), w.Server.TrainsForTest().Select(t => t.Id).OrderBy(x => x));
        w.AssertPoses(before, id);
        Assert.Contains(w.LineOf(publicId).Pylons[0], generated);

        // A save an older build left behind: a public train on the player's line and two on the public one, no pylons.
        w.Close();
        w.EditTrains(r =>
        {
            var all = r.Split('|').Select(t => string.Join(",", t.Split(',').Take(10))).ToList();
            string pub = all.Single(t => t.Split(',')[1].Length == 0);
            string With(int n, string line) => string.Join(",", pub.Split(',').Select((x, i) => i == 0 ? "train-x-" + n : i == 2 ? line : x));
            return string.Join("|", With(90, "1"), With(91, "2"), With(92, "2"), all.Single(t => t.Split(',')[1].Length > 0));
        });
        w.Open();
        var trains = w.Server.TrainsForTest();
        var pubTrain = Assert.Single(trains, t => RailRules.IsPublic(t.OwnerId));
        Assert.Contains(w.LineOf(pubTrain.Id).Pylons[0], generated);
        Assert.DoesNotContain(w.LineOf(Assert.Single(trains, t => t.OwnerId == "Builder").Id).Pylons[0], generated);
        w.Restart(); // the cleaned save stays clean
        Assert.Equal(2, w.Server.TrainsForTest().Count);
    }

    [Fact]
    public void ARetiredPublicLine_TakesItsTrainWithIt_AndLeavesThePlayersTrainAlone()
    {
        using var w = new RailWorld(_root, "retired", city: true);
        int west = w.Server.IntercityRailForTest()!.Value.Pylons.Min(p => p.X);
        var b = w.Join("Builder");
        w.Line(b, (west - 100, 0), (west - 80, 0), (west - 60, 0));
        string id = w.Train(b, west - 70, 0, "wagon_seats");
        var before = w.Poses(id);
        w.Server.RetireGeneratedRailLinesForTest();
        Assert.Equal(id, Assert.Single(w.Server.TrainsForTest()).Id);
        Assert.Single(w.Server.RailLinesForTest());
        w.AssertPoses(before, id);
    }

    private static float Dist(Vector3f a, Vector3f b)
    {
        float dx = a.X - b.X, dy = a.Y - b.Y, dz = a.Z - b.Z;
        return (float)Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    // ---------------------------------------------------------------- the arena

    /// <summary>A saved world with rails high in the air, which a test closes and opens again.</summary>
    private sealed class RailWorld : IDisposable
    {
        public const int Y = 200;

        private readonly string _root;
        private string _name;
        private int _seed = 5; // IntercityRailTests: two towns near each other (a short search behind it)
        private readonly bool _city;
        private readonly int _players;
        private SqliteWorldRepository _repo = null!;

        public RailWorld(string root, string name, int players = 1, bool city = false)
        {
            (_root, _name, _players, _city) = (root, name, players, city);
            Open();
            for (int seed = 1; city && Server.IntercityRailForTest() is null; seed++)
            {
                Assert.True(seed <= 10, "no seed with a public line");
                Close();
                (_seed, _name) = (seed, name + seed);
                Open();
            }
        }

        public SvGameServer Server { get; private set; } = null!;

        public RecordingTransport Transport { get; private set; } = null!;

        public void Open()
        {
            _repo = new SqliteWorldRepository(new SaveGamePaths(_root, _name));
            Transport = new RecordingTransport();
            var config = new ServerConfig
            {
                WorldName = _name,
                Seed = _city ? _seed : 1,
                StartPlanet = _city ? "meadowlands" : "salt_flats",
                AutoSaveIntervalMinutes = 9999,
                PlaceStarterShip = false,
                PlaceIntercityRail = _city,
                MaxPlayers = _players,
            };
            config.Rules.FreeSpaceFlight = true;
            if (_city)
            {
                config.IntercityRailChance = 1.0;
                config.World.TerrainGeneration = WorldDescription.GeographyGeneration;
            }

            Server = new SvGameServer(config, TestContent.Shared, Transport, _repo);
            Server.Start();
        }

        public void Close()
        {
            Server.Stop();
            _repo.Dispose();
        }

        public void Restart()
        {
            Close();
            Open();
        }

        public void Dispose() => Close();

        /// <summary>Changes the closed save's train records.</summary>
        public void EditTrains(Func<string, string> edit)
        {
            using var repo = new SqliteWorldRepository(new SaveGamePaths(_root, _name));
            repo.Initialize();
            var meta = repo.LoadMetadata()!;
            foreach (string key in meta.Trains.Keys.ToList())
            {
                meta.Trains[key] = edit(meta.Trains[key]);
            }

            repo.SaveMetadata(meta);
        }

        public PlayerSession Join(string name) => Server.AddLocalPlayer(name);

        public void Run(double seconds)
        {
            for (double t = 0; t < seconds; t += 0.1)
            {
                Server.TickForTest(0.1);
            }
        }

        private static void StandAt(PlayerSession p, float x, float y, float z)
        {
            p.State.AboardShip = false;
            p.State.Fly = true;
            p.State.Position = new Vector3f(x, y, z);
        }

        public void Line(PlayerSession p, params (int X, int Z)[] at)
        {
            foreach (var (x, z) in at)
            {
                StandAt(p, x + 0.5f, Y + 2, z + 0.5f);
                PlaceFromHere(p, x, z);
            }

            Server.TickForTest(0.1);
        }

        /// <summary>Places a pylon; a rider's own position is put back after it.</summary>
        public void PlaceFromHere(PlayerSession p, int x, int z)
        {
            var was = p.State.Position;
            p.State.Position = new Vector3f(x + 0.5f, Y + 2, z + 0.5f);
            p.State.Inventory.SetSlot(20, new ItemStack("rail_pylon", 64));
            Server.PlaceBlock(p.State.PlayerId, x, Y, z, "rail_pylon");
            p.State.Inventory.SetSlot(20, null);
            p.State.Position = was;
        }

        /// <summary>Raises a pylon by a second one on top of it: the line runs over the upper one then.</summary>
        public void Raise(PlayerSession p, int x, int z)
        {
            StandAt(p, x + 0.5f, Y + 3, z + 1.5f);
            p.State.Inventory.SetSlot(20, new ItemStack("rail_pylon", 1));
            Server.PlaceBlock(p.State.PlayerId, x, Y + 1, z, "rail_pylon");
            p.State.Inventory.SetSlot(20, null);
            Assert.False(Server.World.GetBlock(new Vector3i(x, Y + 1, z)).IsAir, $"no second pylon at {x},{z}");
        }

        /// <summary>A pylon place of the row at z 0: its (upper) pylon mined, or put there when it has none, or raised.</summary>
        public string Toggle(PlayerSession p, int x, bool raise)
        {
            bool Stands(int up) => !Server.World.GetBlock(new Vector3i(x, Y + up, 0)).IsAir;
            if (!Stands(0))
            {
                StandAt(p, x + 0.5f, Y + 2, 1.5f);
                PlaceFromHere(p, x, 0);
                return $"placed {x}";
            }

            if (raise && !Stands(1))
            {
                Raise(p, x, 0);
                return $"raised {x}";
            }

            if (!Stands(1))
            {
                Mine(p, x, 0);
                return $"mined {x}";
            }

            StandAt(p, x + 0.5f, Y + 3, 1.5f);
            p.State.Inventory.SetSlot(0, new ItemStack("guardian_drill", 1));
            p.State.SelectedHotbarSlot = 0;
            Server.MineBlock(p.State.PlayerId, x, Y + 1, 0);
            Assert.False(Stands(1), $"the upper pylon at {x} still stands");
            return $"mined the upper one at {x}";
        }

        public void Mine(PlayerSession p, int x, int z)
        {
            StandAt(p, x + 0.5f, Y + 2, z + 1.5f);
            MineFromHere(p, x, z);
        }

        /// <summary>Mines a pylon. A player who is still where they were afterwards (nobody set them down) is put back.</summary>
        public void MineFromHere(PlayerSession p, int x, int z)
        {
            var was = p.State.Position;
            var beside = new Vector3f(x + 0.5f, Y + 2, z + 1.5f);
            p.State.Position = beside;
            p.State.Inventory.SetSlot(0, new ItemStack("guardian_drill", 1));
            p.State.SelectedHotbarSlot = 0;
            Server.MineBlock(p.State.PlayerId, x, Y, z);
            Assert.True(Server.World.GetBlock(new Vector3i(x, Y, z)).IsAir, $"the pylon at {x},{z} still stands");
            p.State.Position = p.State.Position.Equals(beside) ? was : p.State.Position;
        }

        /// <summary>A loop: the bends are too sharp for the automatic link, so the linker couples what it left out.</summary>
        public void Loop(PlayerSession p, (int X, int Z)[] at)
        {
            Line(p, at);
            for (int i = 0; i < at.Length; i++)
            {
                var (a, b) = (at[i], at[(i + 1) % at.Length]);
                var cell = WorldConstants.CanonicalBlock(new Vector3i(b.X, Y, b.Z), Server.World.Circumference);
                if (!Server.RailLinksForTest(WorldConstants.CanonicalBlock(new Vector3i(a.X, Y, a.Z), Server.World.Circumference)).Contains(cell))
                {
                    Link(p, a, b);
                }
            }

            Assert.True(Assert.Single(Server.RailLinesForTest()).Closed);
        }

        /// <summary>The linker on two pylons: couples them, or uncouples them when they are linked.</summary>
        public void Link(PlayerSession p, (int X, int Z) a, (int X, int Z) b)
        {
            StandAt(p, a.X + 0.5f, Y + 2, a.Z + 0.5f);
            Assert.True(Server.RailLinkerForTest(p.State.PlayerId, new Vector3i(a.X, Y, a.Z), new Vector3i(b.X, Y, b.Z)), $"the linker refused {a}–{b}");
        }

        private void Use(PlayerSession p, string item, Vector3f at)
        {
            Server.TickForTest(1.1); // a gadget's cooldown
            p.State.Inventory.SetSlot(21, new ItemStack(item, 1));
            StandAt(p, at.X, at.Y + 1f, at.Z + 1.5f);
            Server.UseGadgetForTest(p.State.PlayerId, item, at);
            Assert.Equal(0, p.State.Inventory.CountOf(item));
        }

        /// <summary>A train that stands: by hand, nobody drives it. Returns its id.</summary>
        public string Train(PlayerSession p, int x, int z, params string[] wagons)
        {
            var had = Server.TrainsForTest().Select(t => t.Id).ToHashSet();
            Use(p, "rail_cab", new Vector3f(x + 0.5f, Y + 1.5f, z + 0.5f));
            string id = Server.TrainsForTest().Single(t => !had.Contains(t.Id)).Id;
            Server.SetTrainForTest(p.State.PlayerId, id, autopilot: 0);
            for (int i = 0; i < wagons.Length; i++)
            {
                Use(p, wagons[i], Server.WagonPoseForTest(id, i + 1)!.Value.Pos);
            }

            return id;
        }

        public (int Id, IReadOnlyList<Vector3i> Pylons, bool Closed, float TotalArc, int Stops) LineOf(string trainId)
        {
            int line = Server.TrainsForTest().Single(t => t.Id == trainId).LineId;
            return Server.RailLinesForTest().Single(l => l.Id == line);
        }

        public List<(Vector3f Pos, float Yaw)> Poses(string trainId)
            => Enumerable.Range(0, Server.TrainsForTest().Single(t => t.Id == trainId).Wagons.Count)
                .Select(i => Server.WagonPoseForTest(trainId, i)!.Value).ToList();

        /// <summary>Every wagon stands where it stood and points the way it pointed (the curve between two pylons bends a little
        /// when the pylon behind one of them comes or goes).</summary>
        public void AssertPoses(List<(Vector3f Pos, float Yaw)> expected, string trainId)
        {
            var now = Poses(trainId);
            Assert.Equal(expected.Count, now.Count);
            for (int i = 0; i < now.Count; i++)
            {
                Assert.True(Dist(expected[i].Pos, now[i].Pos) < 1.5f, $"wagon {i} moved from {expected[i].Pos} to {now[i].Pos}");
                Assert.True(Math.Cos(expected[i].Yaw - now[i].Yaw) > 0.9, $"wagon {i} turned from {expected[i].Yaw} to {now[i].Yaw}");
            }
        }

        /// <summary>The cabs and wagons in a pack.</summary>
        public int Pack(PlayerSession p) => new[] { "rail_cab", "wagon_seats", "wagon_sleeper", "wagon_bar" }.Sum(k => p.State.Inventory.CountOf(k));

        /// <summary>Another planet or moon of the same system.</summary>
        public string OtherBody(string home)
        {
            string system = Server.Galaxy.FindBody(home)!.SystemId;
            return Server.Galaxy.AllBodies().First(b => b.Id != home && b.SystemId == system
                && b.Kind is CelestialKind.Planet or CelestialKind.Moon && !string.IsNullOrEmpty(b.PlanetType)).Id;
        }
    }
}
