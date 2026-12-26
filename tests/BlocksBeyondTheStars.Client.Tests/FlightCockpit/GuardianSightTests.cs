// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Client.FlightCockpit;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.FlightCockpit;

/// <summary>The first-person flight view of a Guardian ship: which ships have it and what its display shows (#4676).</summary>
public sealed class GuardianSightTests
{
    private static readonly GameContent Content = TestContent.Shared;

    [Fact]
    public void EveryShipOfTheGuardianFaction_SeesThroughItsAi_AndNoOther()
    {
        var guardian = Content.Ships.Values.Where(s => s.Faction == ShipDefinition.FactionGuardian).Select(s => s.Key).ToList();
        Assert.Contains("guardian_drone", guardian);
        foreach (var ship in Content.Ships.Values)
        {
            Assert.Equal(guardian.Contains(ship.Key), GuardianSight.IsGuardianShip(Content, ship.Key));
        }

        Assert.False(GuardianSight.IsGuardianShip(Content, "my_own_ship"));
        Assert.False(GuardianSight.IsGuardianShip(Content, null));
        Assert.False(GuardianSight.IsGuardianShip(null, "guardian_drone"));
    }

    [Fact]
    public void ShipsStationsWrecksAndRocks_GetBrackets_TheRestDoesNot()
    {
        foreach (string kind in new[] { "Drone", "Ufo", "Cruiser", "BanditShip", "HunterShuttle", "SpaceStation", "Wreck", "Asteroid" })
        {
            Assert.True(GuardianSight.Marks(kind), kind);
        }

        foreach (string? kind in new[] { "ResourceDrop", "Wormhole", "Anomaly", "Debris", string.Empty, null })
        {
            Assert.False(GuardianSight.Marks(kind), kind);
        }
    }

    [Fact]
    public void TheNearestEight_InOrder()
    {
        var targets = new GuardianSightTargets();
        float[] distances = { 50f, 3f, 900f, 12f, 7f, 7f, 400f, 1f, 80f, 60f, 2000f, 5f, float.NaN, -1f };
        for (int i = 0; i < distances.Length; i++)
        {
            targets.Offer(i, distances[i]);
        }

        Assert.Equal(GuardianSight.MaxBrackets, targets.Count);
        var expected = distances.Where(d => d >= 0f).OrderBy(d => d).Take(8).ToArray();
        Assert.Equal(expected, Enumerable.Range(0, targets.Count).Select(i => distances[targets[i]]).ToArray());
        targets.Clear();
        Assert.Equal(0, targets.Count);
    }

    [Fact]
    public void TheLabel_SaysHowFar_AndHowMuchHullIsLeft()
    {
        Assert.Equal("1 200 km · 45%", GuardianSight.Label(120f, 45f, 100f, "{0} km"));
        Assert.Equal("1 200 km", GuardianSight.Label(120.3f, 0f, 0f, "{0} km")); // a station has no hull to shoot at
    }

    [Fact]
    public void TheNumbers_FillTheirRows_AndMoveUpByOneRowAStep()
    {
        var now = new char[GuardianNumbers.Length(12)];
        var next = new char[now.Length];
        Assert.Equal(now.Length, GuardianNumbers.Fill(now, 12, 40, 1));
        Assert.Equal(next.Length, GuardianNumbers.Fill(next, 12, 41, 1));
        var rows = new string(now).Split('\n');
        Assert.Equal(12, rows.Length);
        Assert.All(rows, r => Assert.Equal(GuardianNumbers.Columns, r.Length));
        Assert.Equal(rows.Skip(1), new string(next).Split('\n').Take(11));
        var other = new char[now.Length];
        GuardianNumbers.Fill(other, 12, 40, 2);
        Assert.NotEqual(new string(now), new string(other));
        Assert.Equal(0, GuardianNumbers.Length(0));
        Assert.True(GuardianSight.NumbersPerSecond <= 5f);
    }

    public static IEnumerable<object[]> Canvases() => new[]
    {
        new object[] { 1536f, 864f }, new object[] { 2016f, 864f }, new object[] { 1536f, 1152f }, new object[] { 1536f, 2560f },
    };

    [Theory]
    [MemberData(nameof(Canvases))]
    public void TheNumberColumns_KeepClearOfEveryHudElement(float w, float h)
    {
        var taken = new List<HudRect>
        {
            new HudRect(10f, 0f, 250f, 330f), // vitals, cargo line
            new HudRect(16f, h - 318f, 440f, 318f), // VEGA
            new HudRect(1126f, 0f, 400f, 300f), // radar, objectives
            new HudRect(0f, h - 40f, w, 40f), // the key hint
        };
        foreach (bool right in new[] { false, true })
        {
            var column = GuardianSightLayout.Column(w, h, right, taken);
            Assert.True(column.H >= GuardianSightLayout.MinH, $"no room on the {(right ? "right" : "left")} of {w} x {h}");
            Assert.True(column.InsideCanvas(w, h, 4f));
            Assert.DoesNotContain(taken, r => r.Overlaps(column));
            Assert.True(GuardianSightLayout.Rows(column) * GuardianSightLayout.RowH <= column.H + 0.01f);
        }
    }

    [Fact]
    public void WithoutRoom_ThereIsNoColumn()
    {
        var taken = new List<HudRect> { new HudRect(0f, 0f, 300f, 400f), new HudRect(0f, 470f, 300f, 400f) };
        Assert.Equal(default, GuardianSightLayout.Column(1536f, 864f, right: false, taken));
        Assert.NotEqual(default, GuardianSightLayout.Column(1536f, 864f, right: true, taken));
    }
}
