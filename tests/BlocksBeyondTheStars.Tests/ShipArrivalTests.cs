// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;
using SvGameServer = BlocksBeyondTheStars.GameServer.GameServer;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4782 — where a ship puts its pilot (<see cref="ShipArrival"/>): every ship that has worked so far keeps its place to
/// the cell, and a hull with neither a medbay nor a free middle gets a place where one can stand.
/// </summary>
public sealed class ShipArrivalTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly BlockId Wall = Content.GetBlock("iron_wall")!.NumericId;

    public static TheoryData<string> ClosedShips()
    {
        var data = new TheoryData<string>();
        foreach (string key in Content.Ships.Values.Where(s => !s.OpenCockpit).Select(s => s.Key))
        {
            data.Add(key);
        }

        return data;
    }

    /// <summary>The rule as it stood before #4782: beside the medbay, on top of it, else the middle of the box.</summary>
    private static Vector3i PlaceBefore(SpaceStructure s)
    {
        bool Free(Vector3i feet) => s.Get(feet).IsAir && s.Get(new Vector3i(feet.X, feet.Y + 1, feet.Z)).IsAir;
        if (s.MedbayCell is { } mb)
        {
            foreach (var d in new[] { new Vector3i(1, 0, 0), new Vector3i(-1, 0, 0), new Vector3i(0, 0, 1), new Vector3i(0, 0, -1) })
            {
                var feet = new Vector3i(mb.X + d.X, mb.Y, mb.Z + d.Z);
                if (Free(feet) && !s.Get(new Vector3i(feet.X, feet.Y - 1, feet.Z)).IsAir)
                {
                    return feet;
                }
            }

            var top = new Vector3i(mb.X, mb.Y + 1, mb.Z);
            if (Free(top))
            {
                return top;
            }
        }

        return new Vector3i(s.Width / 2, 1, s.Length / 2);
    }

    [Theory]
    [MemberData(nameof(ClosedShips))]
    public void EveryShipWithACabin_KeepsItsArrivalPlace_ToTheCell(string key)
    {
        using var w = new IncidentTestWorld("arrive_" + key);
        var pilot = w.OnFoot("Ada");
        Assert.Equal(key == "starter", Content.GetShipLayout(Content.GetShip(key)!.Layout) is null);

        var asNpc = w.Server.BuildNpcShipStructureForTest(key);
        Assert.Equal(PlaceBefore(asNpc), ShipArrival.CellOf(asNpc, Content));

        pilot.Ships[pilot.ActiveShipId].ShipType = key;
        var own = w.Server.BuildShipStructureForTest(pilot.State.PlayerId);
        Assert.Equal(PlaceBefore(own), ShipArrival.CellOf(own, Content));
    }

    [Fact]
    public void TheStarDart_ArrivesInTheFreeCellBetweenSeatAndHelm()
    {
        using var w = new IncidentTestWorld("arrive_dart");
        var hull = w.Server.BuildNpcShipStructureForTest(StarDart.Key);
        Assert.Null(hull.MedbayCell);
        var middle = PlaceBefore(hull);
        Assert.False(hull.Get(middle).IsAir); // the reason for #4782: the middle of this hull is solid

        var layout = Content.GetShipLayout(Content.GetShip(StarDart.Key)!.Layout)!;
        var helm = OpenCockpitRules.HelmOf(layout)!;
        var seat = OpenCockpitRules.SeatOf(layout)!;
        var place = ShipArrival.CellOf(hull, Content);
        Assert.Equal(new Vector3i(helm.X, helm.Y, helm.Z - 1), place);
        Assert.Equal(new Vector3i(seat.X, seat.Y, seat.Z + 1), place);
        Assert.True(hull.Get(place).IsAir && hull.Get(new Vector3i(place.X, place.Y + 1, place.Z)).IsAir);
        Assert.False(hull.Get(new Vector3i(place.X, place.Y - 1, place.Z)).IsAir);
    }

    private static SpaceStructure Box(int w, int h, int l, bool solidMiddle)
    {
        var s = new SpaceStructure { Id = "test", Width = w, Height = h, Length = l };
        for (int x = 0; x < w; x++)
            for (int z = 0; z < l; z++)
            {
                s.Cells[new Vector3i(x, 0, z)] = Wall;
                if (solidMiddle && z >= 1 && z < l - 2)
                {
                    s.Cells[new Vector3i(x, 1, z)] = Wall;
                    s.Cells[new Vector3i(x, 2, z)] = Wall;
                }
            }

        return s;
    }

    [Fact]
    public void AFreeMiddle_StaysThePlace_AndAFullOne_GivesWay_FirstToTheHelm_ThenToAnyDeck()
    {
        Assert.Equal(new Vector3i(1, 1, 3), ShipArrival.CellOf(Box(3, 3, 7, solidMiddle: false), Content));

        var withHelm = Box(3, 3, 7, solidMiddle: true);
        withHelm.StationCells.Add(("cockpit", new Vector3i(1, 1, 5)));
        withHelm.Cells[new Vector3i(1, 1, 5)] = Wall;
        withHelm.Cells[new Vector3i(2, 0, 5)] = BlockId.Air; // no floor on that side
        Assert.Equal(new Vector3i(0, 1, 5), ShipArrival.CellOf(withHelm, Content));

        var noHelm = Box(3, 3, 7, solidMiddle: true);
        Assert.Equal(new Vector3i(1, 1, 5), ShipArrival.CellOf(noHelm, Content)); // the nearest free deck cell

        var block = Box(3, 0, 1, solidMiddle: false);
        block.Cells.Clear();
        Assert.Equal(new Vector3i(1, 1, 0), ShipArrival.CellOf(block, Content)); // no place at all: the middle, as before
    }

    [Fact]
    public void ThePilotOfAWreck_StandsWhereThePilotOfTheShipDid()
    {
        // A crash carves two of every five hull cells. The kept cells hold for every shipped ship, not only the new one.
        using var w = new IncidentTestWorld("arrive_wreck");
        foreach (string key in Content.Ships.Keys)
        {
            var hull = w.Server.BuildNpcShipStructureForTest(key);
            var before = ShipArrival.CellOf(hull, Content);
            var kept = ShipArrival.CellsToKeep(hull, Content);
            var spared = new HashSet<Vector3i>(hull.StationCells.Select(c => c.Cell));
            foreach (var cell in hull.Cells.Keys.Where(c => !kept.Contains(c) && !spared.Contains(c) && c != hull.MedbayCell).ToList())
            {
                hull.Cells.Remove(cell); // the worst case: everything a crash may take is gone
            }

            Assert.Equal(before, ShipArrival.CellOf(hull, Content));
        }
    }
}
