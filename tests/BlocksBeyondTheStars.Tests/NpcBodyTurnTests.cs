// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4780: a villager's body turns late and calmly after a player who only passes by, not at all from a chair or in the middle of a
/// walk, and at once towards somebody it speaks with. #4781: the marks on the lines whose punctuation says the wrong thing.
/// </summary>
public sealed class NpcBodyTurnTests
{
    private const double Rad = Math.PI / 180;

    private static double Off(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 2 * Math.PI));

    private static double Bearing(Vector3f from, Vector3f to) => Math.Atan2(to.X - from.X, to.Z - from.Z);

    [Fact]
    public void ThePassingPlayer_IsFollowedLate_AndNotAllTheWay()
    {
        var turn = new NpcBodyTurn();
        Assert.Null(turn.Follow(0, 0f, (float)(55 * Rad))); // the head reaches that far
        Assert.Null(turn.Follow(1, 0f, (float)(90 * Rad)));
        Assert.Null(turn.Follow(1.5, 0f, (float)(90 * Rad)));
        Assert.Equal(70 * Rad, turn.Follow(1.6, 0f, (float)(90 * Rad))!.Value, 3); // 20 degrees short
        Assert.True(turn.Following);
        Assert.NotNull(turn.Follow(1.8, (float)(50 * Rad), (float)(90 * Rad))); // begun: it goes on inside the 60 degrees
        Assert.Null(turn.Follow(1.9, (float)(70 * Rad), (float)(90 * Rad)));
        Assert.False(turn.Following);

        // Somebody who runs past is gone again before the body moves.
        Assert.Null(turn.Follow(2.0, 0f, (float)(-80 * Rad)));
        Assert.Null(turn.Follow(2.4, 0f, (float)(-30 * Rad)));
        Assert.Null(turn.Follow(2.7, 0f, (float)(-80 * Rad)));
    }

    [Fact]
    public void AStandingVillager_TurnsCalmly_ThenStandsStill()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "turn_stand");
        var at = new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        int id = w.Server.SpawnVillagerForTest("Testville", at);
        w.Player.State.Position = new Vector3f(at.X + 3f, w.Feet, at.Z);
        w.TickAt(0.4, 6); // it has said hello by now, and greets once a day only

        // The player goes on behind its back, and stays there wherever it strolls to.
        int turns = 0;
        for (int round = 0; round < 80 && turns < 3; round++)
        {
            w.Player.State.Position = new Vector3f(at.X, w.Feet, at.Z - 18f);
            w.TickAt(0.4, 1.5, dt: 0.1);
            double settled = w.Server.NpcBodyForTest(id).Facing;
            w.TickAt(0.4, 0.1, dt: 0.1);
            var from = w.Server.NpcSnapshots.Single(n => n.Id == id).Pos;
            double start = w.Server.NpcBodyForTest(id).Facing, before = start, fastest = 0, late = 0;
            w.Player.State.Position = new Vector3f(from.X + (4f * (float)Math.Sin(start + Math.PI)), w.Feet, from.Z + (4f * (float)Math.Cos(start + Math.PI)));
            bool stood = true;
            for (int i = 0; i < 25; i++)
            {
                w.TickAt(0.4, 0.1, dt: 0.1);
                double now = w.Server.NpcBodyForTest(id).Facing;
                late = Off(now, start) < 0.001 ? late + 0.1 : late;
                fastest = Math.Max(fastest, Off(now, before));
                before = now;
                stood &= w.Server.NpcSnapshots.Single(n => n.Id == id).Pos.Equals(from);
            }

            if (stood && Off(settled, start) < 0.0001)
            {
                turns++;
                Assert.InRange(late, 0.45, 0.95); // first only the head moves
                Assert.InRange(Off(before, Bearing(from, w.Player.State.Position)) / Rad, 18, 22);
                Assert.InRange(fastest, 0.2, (NpcBodyTurn.FollowRate * 0.1) + 0.001);
            }
        }

        Assert.True(turns >= 2, $"it stood still for only {turns} turns");
    }

    [Fact]
    public void AStroller_LooksWhereItWalks_WithAPlayerBesideIt()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "turn_stroll");
        var at = new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        int walked = 0;
        var ids = Enumerable.Range(0, 4).Select(i => w.Server.SpawnVillagerForTest("Testville", new Vector3f(at.X + (3 * i), at.Y, at.Z), leash: 5f)).ToList();
        var last = ids.ToDictionary(i => i, i => w.Server.NpcSnapshots.Single(n => n.Id == i).Pos);
        var heading = ids.ToDictionary(i => i, _ => double.NaN);
        var straight = ids.ToDictionary(i => i, _ => 0);
        for (int tick = 0; tick < 300; tick++)
        {
            w.Player.State.Position = new Vector3f(at.X + 4f, w.Feet, at.Z + 2f);
            w.TickAt(0.4, 0.1, dt: 0.1);
            foreach (int id in ids)
            {
                var pos = w.Server.NpcSnapshots.Single(n => n.Id == id).Pos;
                double step = Math.Sqrt(Math.Pow(pos.X - last[id].X, 2) + Math.Pow(pos.Z - last[id].Z, 2));
                double goes = step > 0.03 ? Bearing(last[id], pos) : double.NaN;
                straight[id] = !double.IsNaN(goes) && !double.IsNaN(heading[id]) && Off(goes, heading[id]) < 0.1 ? straight[id] + 1 : 0;
                if (straight[id] > 6) // straight on: the body has had the time to turn along
                {
                    walked++;
                    Assert.True(Off(w.Server.NpcBodyForTest(id).Facing, goes) < 0.3, $"tick {tick}: walks {goes}, faces {w.Server.NpcBodyForTest(id).Facing}");
                }

                heading[id] = goes;
                last[id] = pos;
            }
        }

        Assert.True(walked > 30, $"only {walked} steps walked");
    }

    [Fact]
    public void SomebodyOnAChair_KeepsItsDirection_EvenWhenItSpeaks()
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "turn_chair");
        int baseId = w.FoundBase();
        var chair = w.Chair(NpcLifeWorld.Cx - 1, NpcLifeWorld.Cz + 5);
        w.Server.ScanBaseLifeForTest();
        int id = w.Server.BaseResidentsForTest(baseId).Single(r => r.Slot == 0).NpcId;
        w.TickAt(0.72, 60, until: () => w.Server.NpcRoutineForTest(id).Pose == 1);
        Assert.Equal(1, w.Server.NpcRoutineForTest(id).Pose);
        var body = w.Server.NpcBodyForTest(id);
        Assert.Equal(body.Facing, body.Seat!.Value, 3);

        foreach (var (dx, dz) in new[] { (2f, 0f), (-2f, 0f), (0f, 2f), (0f, -2f) })
        {
            w.Player.State.Position = new Vector3f(chair.X + 0.5f + dx, w.Feet, chair.Z + 0.5f + dz);
            w.TickAt(0.72, 2);
            w.Server.TalkToNpcForTest(w.Player.State.PlayerId, id);
            w.TickAt(0.72, 1);
            Assert.Equal(1, w.Server.NpcRoutineForTest(id).Pose);
            Assert.Equal(body.Facing, w.Server.NpcBodyForTest(id).Facing, 3);
        }

        w.Player.State.Position = new Vector3f(NpcLifeWorld.Cx - 20f, w.Feet, NpcLifeWorld.Cz - 20f);
        w.TickAt(0.35, 90, until: () => w.Server.NpcRoutineForTest(id).Pose == 0);
        Assert.Equal(0, w.Server.NpcRoutineForTest(id).Pose);
        Assert.Null(w.Server.NpcBodyForTest(id).Seat); // up again: free to turn
    }

    [Theory]
    [InlineData((byte)0)] // on its feet: in a talk at once and exactly
    [InlineData((byte)1)] // on a crate (a seat without a direction of its own): with everything
    public void InATalk_TheBodyTurnsAtOnce(byte pose)
    {
        using var w = new NpcLifeWorld(TestContent.Shared, "turn_talk" + pose);
        var at = new Vector3f(NpcLifeWorld.Cx + 0.5f, w.Feet, NpcLifeWorld.Cz + 0.5f);
        int id = w.Server.SpawnVillagerForTest("Testville", at);
        w.Server.ConfigureNpcForTest(id, at, pose);
        double start = w.Server.NpcBodyForTest(id).Facing;
        w.Player.State.Position = new Vector3f(at.X + (2f * (float)Math.Sin(start + 2.5)), w.Feet, at.Z + (2f * (float)Math.Cos(start + 2.5)));
        w.Server.TalkToNpcForTest(w.Player.State.PlayerId, id);
        w.TickAt(0.4, 0.7, dt: 0.1);
        Assert.Equal(pose, w.Server.NpcRoutineForTest(id).Pose);
        Assert.True(Off(w.Server.NpcBodyForTest(id).Facing, Bearing(at, w.Player.State.Position)) < 0.02);
    }

    [Fact]
    public void EveryMarkedLine_IsAKnownFace_OnALineThatExists()
    {
        var life = TestContent.Shared.VillageLife;
        var en = TestLocales.Load("en");
        var de = TestLocales.Load("de");
        Assert.InRange(life.Faces.Count, 20, 120); // only where the punctuation is wrong
        var chatter = life.Chatter.SelectMany(t => t.Lines).ToHashSet(StringComparer.Ordinal);
        foreach (var (key, face) in life.Faces)
        {
            Assert.True(LineFaces.Of(face) != LineFaces.None, $"'{key}': no face is called '{face}'");
            Assert.True(en.ContainsKey(key) && de.ContainsKey(key), $"'{key}' is no line of the game");
            Assert.True(key.StartsWith("dlg.", StringComparison.Ordinal) || chatter.Contains(key), $"'{key}' is said by nobody");
            if (key.StartsWith("dlg.", StringComparison.Ordinal))
            {
                Assert.False(Regex.IsMatch(en[key], @"^\{", RegexOptions.None, TimeSpan.FromSeconds(1)), $"'{key}' begins with a name: the server cannot find its mark");
            }
        }

        Assert.Equal(LineFaces.None, LineFaces.Of("angry"));
        Assert.Equal(LineFaces.None, LineFaces.Of(null));
    }
}
