// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4339: the furniture lamps drawn as device forms — the mount a form hangs from (floor, ceiling, back wall), the
/// unlit twins the Crystal Net swaps to, and the dye that colours the shade but not the brass.
/// </summary>
public sealed class FurnitureLampFormTests
{
    private static readonly DeviceFormSlot[] Own = { DeviceFormSlot.Own() };

    public static IEnumerable<object[]> LampKeys()
        => FurnitureLamps.LitKeys.SelectMany(k => new[] { k, k + FurnitureLamps.OffSuffix }).Select(k => new object[] { k });

    [Theory]
    [MemberData(nameof(LampKeys))]
    public void EveryLampAndItsUnlitTwin_HasAValidForm(string key)
    {
        Assert.True(DeviceForms.TryGet(key, out var form), key + " has no device form");
        Assert.Empty(DeviceForms.Problems(form));
    }

    [Fact]
    public void TheMount_DecidesWhatHoldsTheForm()
    {
        var hanging = new[] { new DeviceFormBox(2, 6, 2, 6, 8, 6, 1), new DeviceFormBox(3, 3, 3, 5, 6, 5, 1) };
        Assert.Empty(DeviceForms.Problems(new DeviceForm("x", hanging, Own, DeviceFormMount.Ceiling)));
        Assert.Contains(DeviceForms.Problems(new DeviceForm("x", hanging, Own)), p => p.Contains("floor"));

        var onTheWall = new[] { new DeviceFormBox(3, 2, 7, 5, 6, 8, 1), new DeviceFormBox(3, 3, 4, 5, 5, 7, 1) };
        Assert.Empty(DeviceForms.Problems(new DeviceForm("x", onTheWall, Own, DeviceFormMount.BackWall)));
        Assert.Contains(DeviceForms.Problems(new DeviceForm("x", onTheWall, Own, DeviceFormMount.Ceiling)), p => p.Contains("ceiling"));

        // A box apart from the held ones floats, whatever the mount.
        var loose = new[] { hanging[0], new DeviceFormBox(0, 0, 0, 1, 1, 1, 1) };
        Assert.Contains(DeviceForms.Problems(new DeviceForm("x", loose, Own, DeviceFormMount.Ceiling)), p => p.Contains("floats"));
    }

    [Fact]
    public void EachLamp_HangsFromItsOwnMount()
    {
        Assert.Equal(DeviceFormMount.Floor, DeviceForms.Table["table_lamp"].Mount);
        Assert.Equal(DeviceFormMount.Floor, DeviceForms.Table["floor_lamp"].Mount);
        Assert.Equal(DeviceFormMount.Ceiling, DeviceForms.Table["ceiling_lamp"].Mount);
        Assert.Equal(DeviceFormMount.BackWall, DeviceForms.Table["wall_lamp"].Mount);
        Assert.Equal(DeviceFormMount.BackWall, DeviceForms.Table["neon_tube"].Mount); // #4586
        Assert.Equal(DeviceFormMount.Ceiling, DeviceForms.Table["light_panel"].Mount);
        Assert.Equal(DeviceFormMount.Ceiling, DeviceForms.Table["ring_lamp"].Mount);

        // The ceiling lamp hangs from the top of its cell and leaves its floor free.
        var ceiling = DeviceForms.Table["ceiling_lamp"];
        Assert.Contains(ceiling.Boxes, b => b.Y1 == DeviceForms.Grid);
        Assert.DoesNotContain(ceiling.Boxes, b => b.Y0 == 0);
    }

    [Theory]
    [InlineData("table_lamp", DeviceForms.LampShade, DeviceForms.LampShadeOff)]
    [InlineData("floor_lamp", DeviceForms.LampShade, DeviceForms.LampShadeOff)]
    [InlineData("ceiling_lamp", DeviceForms.LampShade, DeviceForms.LampShadeOff)]
    [InlineData("wall_lamp", DeviceForms.LampShade, DeviceForms.LampShadeOff)]
    [InlineData("neon_tube", DeviceForms.LampDiffuser, DeviceForms.LampDiffuserOff)]
    [InlineData("light_panel", DeviceForms.LampDiffuser, DeviceForms.LampDiffuserOff)]
    [InlineData("ring_lamp", DeviceForms.LampDiffuser, DeviceForms.LampDiffuserOff)]
    public void TheUnlitTwin_IsTheSameForm_WithAnUnlitShade(string key, string litShade, string unlitShade)
    {
        var lit = DeviceForms.Table[key];
        var off = DeviceForms.Table[key + FurnitureLamps.OffSuffix];
        Assert.Equal(lit.Boxes, off.Boxes);
        Assert.Equal(lit.Mount, off.Mount);
        Assert.Contains(litShade, lit.TileKeys());
        Assert.DoesNotContain(litShade, off.TileKeys());
        Assert.Contains(unlitShade, off.TileKeys());
        Assert.Contains(lit.Slots, s => s.Glow);
        Assert.DoesNotContain(off.Slots, s => s.Glow);
    }

    [Theory]
    [MemberData(nameof(LampKeys))]
    public void ADyedLamp_ColoursItsShade_ButNotItsFitting(string key)
    {
        var form = DeviceForms.Table[key];
        var fitting = form.Slots.Single(s => s.Top.Key is DeviceForms.Brass or DeviceForms.Steel);
        var shade = form.Slots.Single(s => s.Top.Key is not (DeviceForms.Brass or DeviceForms.Steel));
        Assert.True(fitting.Undyed);
        Assert.False(shade.Undyed);

        Assert.Equal(0f, DeviceForms.SlotTintMode(fitting, DeviceForms.DyeTintMode));
        Assert.Equal(DeviceForms.DyeTintMode, DeviceForms.SlotTintMode(shade, DeviceForms.DyeTintMode));
        Assert.Equal(0f, DeviceForms.SlotTintMode(fitting, 0f));   // an undyed lamp: nothing to drop
        Assert.Equal(2f, DeviceForms.SlotTintMode(fitting, 2f));   // another mode (a painted cell) is not the dye's to drop
        Assert.Equal(DeviceForms.DyeTintMode, DeviceForms.SlotTintMode(null, DeviceForms.DyeTintMode));
    }

    [Fact]
    public void TheDevicesBeforeTheLamps_KeepTheirDyeOnEveryFace()
    {
        foreach (var form in DeviceForms.Table.Values.Where(f => !FurnitureLamps.IsKey(f.Key)))
        {
            Assert.All(form.Slots, s => Assert.False(s.Undyed, form.Key));
        }
    }

    /// <summary>The wall lamp placed against a wall: the server stores the clicked face as its front
    /// (<see cref="CubeFacing.FrontForPlacement(string?, int, float, int)"/>), and the form turned to that front puts its
    /// wall plate on the opposite face — against the wall that was clicked.</summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void TheWallLamp_RestsItsPlateOnTheClickedWall(int clickedFace)
    {
        int front = CubeFacing.FrontForPlacement(CubeFacing.Wall, -1, 0f, clickedFace);
        Assert.Equal(clickedFace, front);
        var quads = DeviceFormFaces.Build(DeviceForms.Table["wall_lamp"], DeviceFormFaces.YawForFront(front));
        int wall = CubeFacing.Opposite(front);
        Assert.Contains(quads, q => q.Boundary && q.Dir == wall);
        Assert.DoesNotContain(quads, q => q.Boundary && q.Dir == front);
    }
}
