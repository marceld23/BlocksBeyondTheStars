// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client.AirFlight;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests.AirFlight;

/// <summary>#4797: which landing pads the pilot sees, which one is chosen and which one is meant without a choice.</summary>
[Trait("Suite", "ClientCore")]
public sealed class PadSightTests
{
    private const int World = 6000;

    private static NetLandingPad Old(int index, int x, int z, bool taken = false, bool mine = false, bool lava = false)
        => new() { Index = index, X = x, Z = z, Occupied = taken, Mine = mine, Lava = lava };

    private static NetLandingPad Home(int x, int z, bool taken = false, bool locked = false, byte relation = NetBase.RelationOwn, bool city = false)
        => new()
        {
            Index = -1,
            Base = true,
            CellX = x,
            CellY = 30,
            CellZ = z,
            BaseX = 1000,
            BaseY = 30,
            BaseZ = 0,
            BaseName = "Home",
            Relation = relation,
            Occupied = taken,
            Locked = locked,
            City = city,
        };

    private static PadSight At(float x, float z, float radius, params NetLandingPad[] pads)
    {
        var sight = new PadSight();
        sight.Update(pads, x, z, radius, World);
        return sight;
    }

    [Fact]
    public void EveryStateOfAPad_HasALookOfItsOwn()
    {
        Assert.Equal(PadLook.Free, PadSight.LookOf(Old(0, 0, 0)));
        Assert.Equal(PadLook.Taken, PadSight.LookOf(Old(0, 0, 0, taken: true)));
        Assert.Equal(PadLook.Taken, PadSight.LookOf(new NetLandingPad { BuiltOver = true }));
        Assert.Equal(PadLook.Locked, PadSight.LookOf(Old(0, 0, 0, lava: true)));
        Assert.Equal(PadLook.Locked, PadSight.LookOf(Home(0, 0, locked: true, relation: NetBase.RelationOther)));
        Assert.Equal(PadLook.Own, PadSight.LookOf(Old(0, 0, 0, mine: true)));
        Assert.Equal(PadLook.Own, PadSight.LookOf(Home(0, 0)));
        Assert.Equal(PadLook.Free, PadSight.LookOf(Home(0, 0, relation: NetBase.RelationAlly)));
        Assert.Equal(PadLook.Free, PadSight.LookOf(Home(0, 0, city: true)));
    }

    [Fact]
    public void OnlyPadsOnFinishedLand_AndTheNearestOneAShipMayUse()
    {
        var sight = At(0f, 0f, 400f, Old(0, 300, 0), Old(1, 100, 0, taken: true), Old(2, 200, 0), Old(3, 500, 0));
        Assert.Equal(new[] { 1, 2, 0 }, sight.Marks.Select(m => m.Pad.Index));
        Assert.Equal(2, sight.Nearest!.Pad.Index);
        Assert.True(sight.Nearest.Nearest);
        Assert.Null(sight.Selected);

        Assert.Empty(At(0f, 0f, 5000f, Old(0, 1300, 0)).Marks); // never farther than the most
    }

    [Fact]
    public void ManyPads_GiveEightMarks_AndTheOnesThatCountAreAmongThem()
    {
        var pads = Enumerable.Range(0, 20).Select(i => Old(i, 50 + (i * 10), 0, taken: i < 15)).ToArray();
        var sight = At(0f, 0f, 1000f, pads);
        Assert.Equal(PadSight.MostMarks, sight.Marks.Count);
        Assert.Contains(sight.Nearest, sight.Marks);
        Assert.Equal(15, sight.Nearest!.Pad.Index);

        sight.Select(LandingPadRef.Old(19));
        Assert.Equal(PadSight.MostMarks, sight.Marks.Count);
        Assert.Contains(sight.Marks, m => m.Selected && m.Pad.Index == 19);
        Assert.Contains(sight.Marks, m => m.Nearest);
    }

    [Fact]
    public void TheWay_IsTheShortOne_OverBothSeams()
    {
        int half = WorldConstants.LatitudePeriodFor(World) / 2;
        var sight = At(World - 10f, half - 10f, 500f, Old(0, 10, -half + 10));
        Assert.InRange(sight.Marks[0].DX, 20f, 21f);
        Assert.InRange(sight.Marks[0].DZ, 20f, 21f);

        // Three laps on, the same picture.
        Assert.InRange(At((4 * World) - 10f, half - 10f, 500f, Old(0, 10, -half + 10)).Marks[0].DX, 20f, 21f);
    }

    [Fact]
    public void TheKey_OffersThePadAhead_ThenTheNearOnes_ThenNone()
    {
        var sight = At(0f, 0f, 1000f, Old(0, 100, 0), Old(1, 0, 400), Old(2, -200, 0), Old(3, 50, 0, taken: true));
        var offered = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            sight.SelectNext(0f); // looking along +Z
            offered.Add(sight.Selected?.Pad.Index ?? -1);
        }

        Assert.Equal(new[] { 1, 0, 2, -1 }, offered);
        sight.SelectNext(-90f);
        Assert.Equal(2, sight.Selected!.Pad.Index);
    }

    [Fact]
    public void AChoice_StaysWhenThePadIsLeftBehind_AndEndsWithThePad()
    {
        var pads = new[] { Old(0, 100, 0), Old(1, 200, 0) };
        var sight = At(0f, 0f, 1000f, pads);
        sight.Select(LandingPadRef.Old(1));
        sight.Update(null, 0f, 0f, 1000f, World); // the list is on its way
        sight.Update(pads, 2500f, 0f, 1000f, World);
        Assert.Equal(1, sight.Selected!.Pad.Index);
        Assert.Same(sight.Selected, Assert.Single(sight.Marks));

        sight.Update(new[] { pads[0] }, 0f, 0f, 1000f, World);
        Assert.Null(sight.Selected);
        sight.Update(pads, 0f, 0f, 1000f, World);
        Assert.Null(sight.Selected);
    }

    [Fact]
    public void AFarBase_IsOneMark_WithAPadThatCanBeUsed()
    {
        var pads = new[] { Home(1010, 10, taken: true), Home(1020, 10), Home(1030, 10, taken: true) };
        var far = At(500f, 0f, 1000f, pads);
        var mark = Assert.Single(far.Marks);
        Assert.True(mark.WholeBase);
        Assert.Equal(1020, mark.Pad.CellX);
        Assert.Same(mark, far.Nearest);

        // One of them was chosen in the list: the mark of the base is the choice.
        far.Select(LandingPadRef.Base(1030, 30, 10));
        far.Update(pads, 500f, 0f, 1000f, World);
        Assert.Equal(1030, far.Selected!.Pad.CellX);
        Assert.False(far.Selected.Landable);

        var near = At(900f, 0f, 1000f, pads);
        Assert.Equal(3, near.Marks.Count);
        Assert.DoesNotContain(near.Marks, m => m.WholeBase);
    }
}
