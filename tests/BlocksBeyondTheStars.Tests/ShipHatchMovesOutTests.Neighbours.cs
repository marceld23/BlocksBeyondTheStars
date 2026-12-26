// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>What stands beside a doorway outside — an engine, a fin, a deck's side wall, wings — does not move the door.</summary>
public sealed partial class ShipHatchMovesOutTests
{
    private static void Column(Dictionary<Vector3i, string?> cells, int x, int z, string? block)
    {
        for (int y = 1; y <= 3; y++) { cells[new Vector3i(x, y, z)] = block; }
    }

    /// <summary>The scout with a room behind it (z = -1 … -4) and an opening three wide in its outer wall at z = -5; the
    /// old stern is gone, or stands in other blocks.</summary>
    private static void OpenRoom(Dictionary<Vector3i, string?> cells, string? stern)
    {
        RoomWithItsOwnDoor(cells, 5);
        for (int x = 1; x <= 3; x++) { Column(cells, x, -5, null); }
        Column(cells, 0, 0, stern);
        Column(cells, 4, 0, stern);
    }

    [Theory]
    [InlineData(null, true)] // the stern gone, an inner wall with a doorway further in
    [InlineData("steel_floor", false)]
    public void AnEngineBesideTheDoorOutside_LeavesItWhereItIs(string? stern, bool innerWall)
    {
        var (server, pilot) = Loaded("scout", c =>
        {
            OpenRoom(c, stern);
            if (innerWall)
            {
                Column(c, 0, -3, "iron_wall");
                Column(c, 4, -3, "iron_wall");
            }
        });
        AssertHatch(server, 1, 3, -5);
        Stand(server, pilot, 2, -4);
        foreach (int x in new[] { 0, 4 })
        {
            for (int y = 1; y <= 2; y++)
            {
                Assert.Empty(Answers(pilot, () => Build(server, x, y, -6, "engine_nozzle")));
                AssertHatch(server, 1, 3, -5);
            }
        }

        AssertTight(server, cabin: true, hall: true);
        (server, _) = Restarted(server);
        AssertHatch(server, 1, 3, -5);
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void ADeckWithOneSideWallAndAPost_LeavesTheDoorInTheOuterWall()
    {
        var (server, _) = Loaded("scout", c =>
        {
            OpenRoom(c, null);
            for (int x = 0; x <= 4; x++)
            {
                for (int z = -7; z <= -6; z++)
                {
                    c[new Vector3i(x, 0, z)] = "iron_wall";
                    c[new Vector3i(x, 4, z)] = "iron_wall";
                }
            }

            Column(c, 0, -6, "iron_wall");
            Column(c, 0, -7, "iron_wall");
            Column(c, 4, -7, "iron_wall");
        });
        AssertHatch(server, 1, 3, -5);
        AssertTight(server, cabin: true, hall: true);
    }

    [Fact]
    public void CratesBesideADoorwayInARebuiltStern_LeaveTheDoorThere()
    {
        // The room behind is open at the back and has a hole in its roof, so the stern's door keeps the cabin's air.
        var (server, pilot) = Loaded("scout", c =>
        {
            OpenRoom(c, "steel_floor");
            Column(c, 0, -5, null);
            Column(c, 4, -5, null);
            Column(c, 1, 0, "steel_floor");
            Column(c, 3, 0, "steel_floor");
            c[new Vector3i(2, 4, -3)] = null;
        });
        AssertHatch(server, 2, 2, 0);
        Stand(server, pilot, 2, -3);
        for (int y = 1; y <= 2; y++)
        {
            Assert.Empty(Answers(pilot, () => Build(server, 1, y, -1, "wood_crate")));
            AssertHatch(server, 2, 2, 0);
        }

        AssertTight(server, cabin: true, hall: false);
        (server, _) = Restarted(server);
        AssertHatch(server, 2, 2, 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void WingsOnBothSidesOfTheHall_AreNoOuterWall_WhenTheRoofHasAHole(int length)
    {
        var (server, pilot) = Loaded(Drone, c =>
        {
            Hall(c, 3, 0, 2, 4, 0, 2);
            foreach (int x in new[] { -3, -2, 4, 5 })
            {
                for (int z = -1 - length; z <= -2; z++) { Column(c, x, z, "iron_wall"); }
            }
        });
        AssertHatch(server, 0, 2, -8);
        Stand(server, pilot, 1, -3);
        Mine(server, 1, 4, -4);
        AssertHatch(server, 0, 2, -8);
        AssertTight(server, cabin: false, hall: false);
    }
}
