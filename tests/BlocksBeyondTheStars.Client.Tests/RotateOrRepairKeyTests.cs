// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>#4301: one press of the shared R key, one action.</summary>
public sealed class RotateOrRepairKeyTests
{
    [Fact]
    public void AtAConsoleOrAWreck_RRepairs_AndTheBlockKeepsItsOrientation()
    {
        var press = RotateOrRepairKey.Resolve(rotateDown: true, repairDown: true, holdsRotatable: true, repairApplies: true);
        Assert.False(press.Rotate);
        Assert.True(press.Repair);
    }

    [Fact]
    public void Elsewhere_WithARotatableBlock_RRotates_AndTheRepairBranchStaysSilent()
    {
        var press = RotateOrRepairKey.Resolve(rotateDown: true, repairDown: true, holdsRotatable: true, repairApplies: false);
        Assert.True(press.Rotate);
        Assert.False(press.Repair); // no "go to the console" hint either
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutARotatableBlock_TheRepairKeyBehavesAsBefore(bool repairApplies)
    {
        var press = RotateOrRepairKey.Resolve(rotateDown: true, repairDown: true, holdsRotatable: false, repairApplies);
        Assert.False(press.Rotate);
        Assert.True(press.Repair);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void KeysBoundApart_NeverTakeEachOthersPress(bool holdsRotatable, bool repairApplies)
    {
        var rotateOnly = RotateOrRepairKey.Resolve(true, false, holdsRotatable, repairApplies);
        Assert.Equal(holdsRotatable, rotateOnly.Rotate);
        Assert.False(rotateOnly.Repair);

        var repairOnly = RotateOrRepairKey.Resolve(false, true, holdsRotatable, repairApplies);
        Assert.False(repairOnly.Rotate);
        Assert.True(repairOnly.Repair);
    }

    [Fact]
    public void TheRotateHint_IsGone_WhereTheSharedKeyOnlyRepairs()
    {
        // #4312: at the console or a wreck the stock R repairs — the hint line must not say "R rotate" there.
        Assert.False(RotateOrRepairKey.ShowsRotateHint(holdsRotatable: true, repairApplies: true, sharedInput: true));
        Assert.True(RotateOrRepairKey.ShowsRotateHint(holdsRotatable: true, repairApplies: false, sharedInput: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheRotateHint_Stays_WhenRotateHasAnInputOfItsOwn(bool repairApplies)
    {
        // A pad turns on the d-pad, and a rebound key is its own key: the press still turns the block at a console.
        Assert.True(RotateOrRepairKey.ShowsRotateHint(holdsRotatable: true, repairApplies, sharedInput: false));
    }

    [Fact]
    public void TheRotateHint_ShowsExactlyWhenThePressWouldRotate()
    {
        for (int bits = 0; bits < 8; bits++)
        {
            bool holdsRotatable = (bits & 1) != 0, repairApplies = (bits & 2) != 0, sharedInput = (bits & 4) != 0;
            var press = RotateOrRepairKey.Resolve(rotateDown: true, repairDown: sharedInput, holdsRotatable, repairApplies);
            bool hint = RotateOrRepairKey.ShowsRotateHint(holdsRotatable, repairApplies, sharedInput);
            Assert.Equal(press.Rotate, hint);
            Assert.True(holdsRotatable || !hint); // never without a block that turns
        }
    }

    [Fact]
    public void EveryCombination_DoesAtMostOneThing_AndNothingWithoutAPress()
    {
        for (int bits = 0; bits < 16; bits++)
        {
            bool rotateDown = (bits & 1) != 0, repairDown = (bits & 2) != 0;
            bool holdsRotatable = (bits & 4) != 0, repairApplies = (bits & 8) != 0;
            var press = RotateOrRepairKey.Resolve(rotateDown, repairDown, holdsRotatable, repairApplies);
            Assert.False(press.Rotate && press.Repair);
            Assert.True(!press.Rotate || (rotateDown && holdsRotatable));
            Assert.True(!press.Repair || repairDown);
        }
    }
}
