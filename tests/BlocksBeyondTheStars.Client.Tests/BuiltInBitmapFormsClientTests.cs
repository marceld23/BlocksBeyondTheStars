// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Client;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4336: the built-in bitmap furniture forms on the client's player-form path — each one is drawn per colour slot (its
/// dark legs and plinths stay dark) within the box budget, and the save's form book never takes one of their indices.
/// </summary>
public sealed class BuiltInBitmapFormsClientTests
{
    [Fact]
    public void EveryForm_IsDrawnPerColourSlot_WithinTheBoxBudget()
    {
        foreach (var form in BuiltInBitmapForms.All)
        {
            Assert.True(ShapeColourSlots.FitsBudget(form.Voxels), $"{form.Shape}: the per-slot merge is over budget");
            var boxes = ShapeColourSlots.VisibleBoxes(form.Voxels, true);
            Assert.NotEmpty(boxes);
            Assert.True(boxes.Count <= CustomShape.MaxBoxes, $"{form.Shape}: {boxes.Count} boxes");
        }
    }

    [Fact]
    public void TheFormBook_NeverTakesABuiltInBitmapIndex()
    {
        var book = new CustomShapeBook();
        foreach (var form in BuiltInBitmapForms.All)
        {
            Assert.False(book.Register(form.Index, form.Voxels, "Mine", "someone"));
        }

        int[] ids = { (int)BlockShape.Armchair, (int)BlockShape.Stool };
        string[] voxels = { BuiltInBitmapForms.All[0].Voxels, BuiltInBitmapForms.All[3].Voxels };
        Assert.Equal(0, book.Merge(ids, voxels, null, null));
        Assert.Equal(0, book.Count);
    }
}
