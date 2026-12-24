// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Textures;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The slot bands of the block texture atlas and the allocator that deals slots inside a band (#1952). The one
/// hard rule: the frames of an animated texture lie in ONE atlas row, because the shader walks them by adding a
/// tile width to U — a run that wrapped into the next row would show an unrelated tile.
/// </summary>
public sealed class AtlasSlotAllocatorTests
{
    [Fact]
    public void Bands_TileTheAtlasWithoutGapsOrOverlap()
    {
        Assert.Equal(AtlasBands.BlockEnd, AtlasBands.ExtraStart);
        Assert.Equal(AtlasBands.ExtraEnd, AtlasBands.DynamicStart);
        Assert.Equal(AtlasBands.DynamicEnd, AtlasBands.DerivedStart);
        Assert.True(AtlasBands.DerivedStart < AtlasBands.Cols * AtlasBands.Rows);
    }

    [Fact]
    public void BlockBand_IsWhatContentValidationEnforces()
    {
        // Shared cannot reference the client, so the number lives twice — this keeps the two in step.
        Assert.Equal(AtlasBands.BlockEnd, GameContent.AtlasTileCapacity);
    }

    [Fact]
    public void DerivedBand_HoldsTodaysVariantsAndCapTiles()
    {
        // 8 ground + 8 flora blocks × 2 variants, plus the three log end-grain tiles (wood_log, giant_log and the pale
        // bark wood_log_b of #2851 — BlockTextureAtlas.CapTileKeys) and sandstone's sand grain top.
        Assert.True(AtlasBands.Cols * AtlasBands.Rows - AtlasBands.DerivedStart >= (16 * 2) + 3 + 1);
    }

    [Fact]
    public void SingleSlots_AreDealtInOrder()
    {
        var band = new AtlasSlotAllocator(AtlasBands.ExtraStart, AtlasBands.ExtraEnd);

        Assert.Equal(AtlasBands.ExtraStart, band.Allocate());
        Assert.Equal(AtlasBands.ExtraStart + 1, band.Allocate());
        Assert.Equal(AtlasBands.ExtraEnd - AtlasBands.ExtraStart - 2, band.Free);
    }

    [Fact]
    public void ARun_NeverCrossesARowEnd()
    {
        // A band that starts at a row start (the dynamic band itself starts mid-row since #4268, see the next test).
        const int RowStart = 20 * AtlasBands.Cols;
        var band = new AtlasSlotAllocator(RowStart, RowStart + (4 * AtlasBands.Cols));

        // Fill the first row up to its last three slots, then ask for a strip of eight.
        Assert.Equal(RowStart, band.Allocate(29));
        int strip = band.Allocate(8);

        Assert.Equal(RowStart + AtlasBands.Cols, strip); // the next row — not RowStart + 29, which would wrap
        Assert.Equal(strip / AtlasBands.Cols, (strip + 7) / AtlasBands.Cols);
        // The three slots left at the row end are still usable for a shorter run.
        Assert.Equal(RowStart + 29, band.Allocate(3));
    }

    [Fact]
    public void ARun_InABandThatStartsMidRow_StaysInOneRow()
    {
        // #4268: the dynamic band starts at slot 624, the middle of an atlas row. A strip that does not fit the rest of
        // that row must move to the next row, and the slots it left behind stay usable.
        int leftInRow = AtlasBands.Cols - (AtlasBands.DynamicStart % AtlasBands.Cols);
        Assert.InRange(leftInRow, 1, AtlasBands.Cols - 1); // the premise: the band does start mid-row
        var band = new AtlasSlotAllocator(AtlasBands.DynamicStart, AtlasBands.DynamicEnd);

        int strip = band.Allocate(leftInRow + 1);

        Assert.Equal(AtlasBands.DynamicStart + leftInRow, strip); // the next row start
        Assert.Equal(strip / AtlasBands.Cols, (strip + leftInRow) / AtlasBands.Cols);
        Assert.Equal(AtlasBands.DynamicStart, band.Allocate(leftInRow));
    }

    [Fact]
    public void ReleasedRuns_AreReused_AndClearFreesEverything()
    {
        var band = new AtlasSlotAllocator(AtlasBands.DynamicStart, AtlasBands.DynamicEnd);
        int a = band.Allocate(4);
        int b = band.Allocate(4);
        band.Release(a, 4);

        Assert.Equal(a, band.Allocate(4));
        Assert.NotEqual(a, b);

        band.Clear();
        Assert.Equal(AtlasBands.DynamicEnd - AtlasBands.DynamicStart, band.Free);
    }

    [Fact]
    public void AFullBand_AnswersMinusOne_InsteadOfLeavingTheBand()
    {
        var band = new AtlasSlotAllocator(992, 996); // four slots at the start of a row

        Assert.Equal(992, band.Allocate(4));
        Assert.Equal(-1, band.Allocate());
        Assert.Equal(-1, band.Allocate(0));
        Assert.Equal(-1, band.Allocate(AtlasBands.Cols + 1)); // longer than a row can ever be
    }

    [Fact]
    public void TheDynamicBand_FitsTheWorldTextureBudget()
    {
        // The band holds 360 slots (#2851 gave six to the derived band, #4268 gave 112 to the blocks); world textures
        // may use up to WorldTextureCodec.AnimSlotBudget of them (frames count), and every strip of eight must find a
        // row — so the band must hold at least as many eight-frame strips as the budget allows.
        var band = new AtlasSlotAllocator(AtlasBands.DynamicStart, AtlasBands.DynamicEnd);
        int strips = 0;
        while (band.Allocate(8) >= 0)
        {
            strips++;
        }

        int needed = WorldTextureCodec.AnimSlotBudget / 8;
        Assert.True(strips >= needed, $"only {strips} eight-frame strips fit the dynamic band, the budget allows {needed}");
    }

    [Fact]
    public void FaceTiles_AreDealtFromTheExtrasBand_InKeyOrder()
    {
        // #2124: the atlas paints the face tiles and the mesher maps faces onto them; both deal the slots from the same
        // key list, so the order must be a pure function of the keys (duplicates and empties collapse).
        var slots = FaceTileBand.Deal(new[] { "face_b", "face_a", "", "face_b", "face_c" }, out var overflow);

        Assert.Empty(overflow);
        Assert.Equal(AtlasBands.ExtraStart, slots["face_a"]);
        Assert.Equal(AtlasBands.ExtraStart + 1, slots["face_b"]);
        Assert.Equal(AtlasBands.ExtraStart + 2, slots["face_c"]);
        Assert.Equal(3, slots.Count);
    }

    [Fact]
    public void FaceTiles_ThatDoNotFit_AreReportedNotDropped()
    {
        var keys = Enumerable.Range(0, FaceTileBand.Capacity + 3).Select(i => $"face_{i:D4}").ToList();
        var slots = FaceTileBand.Deal(keys, out var overflow);

        Assert.Equal(FaceTileBand.Capacity, slots.Count);
        Assert.Equal(3, overflow.Count);
        Assert.All(slots.Values, s => Assert.InRange(s, AtlasBands.ExtraStart, AtlasBands.ExtraEnd - 1));
    }

    [Fact]
    public void ShippedFaceTiles_FitTheExtrasBand()
    {
        // The content a player runs must never overflow the band: an overflowing face would silently show its block's
        // own tile (the atlas logs an error, but only in the player's log).
        var content = TestContent.Shared;
        var keys = BlockFaceTextures.TextureOnlyKeys(content.Blocks.Values, key => content.GetBlock(key) != null);
        // The device forms' own tiles (devform_*, #4339 the lamp shades and brass among them) are dealt into the same band
        // at run time (LookDeviceForms names them on their devices), so they count too.
        var deviceTiles = DeviceForms.Table.Values.SelectMany(f => f.TileKeys())
            .Where(k => content.GetBlock(k) == null && !keys.Contains(k))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        // So are the tiles of the burning things and the torch's stick (#4519, #4521: LookFlames names them on the fire
        // and the torch).
        var flameTiles = FlameRules.Tiles.Where(k => content.GetBlock(k) == null && !keys.Contains(k)).ToList();
        var all = keys.Concat(deviceTiles).Concat(flameTiles).OrderBy(k => k, StringComparer.Ordinal).ToList();
        FaceTileBand.Deal(all, out var overflow);

        Assert.NotEmpty(keys);
        Assert.Contains(DeviceForms.LampShade, all);
        Assert.Contains(DeviceForms.Brass, all);
        Assert.Contains(DeviceForms.Ceramic, all); // #4340: the kitchen and bath tiles
        Assert.Contains(DeviceForms.Steel, all);
        Assert.Contains(DeviceForms.Hob, all);
        Assert.Equal(4, flameTiles.Count);
        Assert.Empty(overflow);
    }
}
