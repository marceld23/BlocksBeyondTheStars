// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The Guardian speeder's authored look (#4504, <see cref="VehicleVoxels.GuardianSpeederCells"/>): the speeder's 27-cell
/// chassis in near-black metal, the escort wing's blue on the two bow headlights and the tail light, a gunmetal laser mount
/// between the headlights — and <see cref="VehicleVoxels.Cells"/> routes the kind there, so the view and the held miniature
/// draw the same thing.
/// </summary>
public sealed class GuardianSpeederLookTests
{
    private static readonly BlockId Iron = new(11), LightBlue = new(33);

    private static BlockId? Known(string key) => key switch
    {
        "iron_block" => Iron,
        "light_blue" => LightBlue,
        _ => null,
    };

    [Fact]
    public void TheLook_IsTheSpeedersChassis_InBlack_WithBlueLightsAndAGunMount()
    {
        var cells = VehicleVoxels.GuardianSpeederCells(Known, out var dyes);

        Assert.Equal(27, cells.Count);
        Assert.Equal(cells.Keys.OrderBy(k => (k.X, k.Y, k.Z)), VehicleVoxels.SpeederCells(k => k == "iron_wall" ? Iron : null).Keys.OrderBy(k => (k.X, k.Y, k.Z)));
        Assert.Equal(cells.Count, dyes.Count);

        foreach (var at in new[] { new Vector3i(0, 1, 4), new Vector3i(2, 1, 4), new Vector3i(1, 1, 0) })
        {
            Assert.Equal(LightBlue, cells[at]);
            Assert.Equal((0, VehicleVoxels.GuardianBlue), dyes[at]); // headlights + tail light glow blue
        }

        Assert.Equal(Iron, cells[new Vector3i(1, 1, 4)]);
        Assert.Equal((VehicleVoxels.GuardianMountTint, 0), dyes[new Vector3i(1, 1, 4)]); // the laser mount
        Assert.Equal(23, dyes.Values.Count(d => d == (VehicleVoxels.GuardianHullTint, 0))); // everything else near-black
        Assert.Equal(0x3D8CFF, VehicleVoxels.GuardianBlue);
    }

    [Fact]
    public void Cells_RoutesTheKind_AndOnlyItHasAnOwnLook()
    {
        Assert.Equal(
            VehicleVoxels.GuardianSpeederCells(Known, out _).OrderBy(c => (c.Key.X, c.Key.Y, c.Key.Z)),
            VehicleVoxels.Cells(VehicleVoxels.GuardianSpeederKind, Known).OrderBy(c => (c.Key.X, c.Key.Y, c.Key.Z)));
        Assert.True(VehicleVoxels.HasOwnLook("guardian_speeder"));
        Assert.False(VehicleVoxels.HasOwnLook("speeder"));
        Assert.False(VehicleVoxels.HasOwnLook("boat"));
        Assert.False(VehicleVoxels.HasOwnLook(null));
    }

    [Fact]
    public void WithoutAHullBlock_ThereIsNothingToDraw_AndWithoutALight_TheHullStandsIn()
    {
        Assert.Empty(VehicleVoxels.GuardianSpeederCells(_ => null, out var none));
        Assert.Empty(none);

        var dark = VehicleVoxels.GuardianSpeederCells(k => k == "iron_block" ? Iron : null, out _);
        Assert.Equal(27, dark.Count);
        Assert.All(dark.Values, id => Assert.Equal(Iron, id));
    }
}
