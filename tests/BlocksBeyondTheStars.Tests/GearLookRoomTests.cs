// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Networking;
using BlocksBeyondTheStars.Networking.Messages;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.State;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The room made in the gear mask (#4917): the titanium bit of a slot is the fourth bit of its style, the jetpack's and the
/// glider's bit together are the rocket hang glider, and the lit bit without a lamp means light stones. Nobody may take a
/// code twice, old masks read as they always did, and a released client draws something sensible for the new ones.
/// </summary>
public sealed class GearLookRoomTests
{
    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>The slots others can see, with their generic bit, the first style bit and the titanium bit (the back has no
    /// style).</summary>
    private static readonly (string Slot, int Bit, int Shift, int Titan, Func<int, int> Style)[] Slots =
    {
        (EquipSlots.Head, GearLook.Helmet, GearLook.HeadStyleShift, GearLook.TitanHelmet, GearLook.HeadStyle),
        (EquipSlots.Chest, GearLook.Chest, GearLook.ChestStyleShift, GearLook.TitanChest, GearLook.ChestStyle),
        (EquipSlots.Legs, GearLook.Legs, GearLook.LegsStyleShift, GearLook.TitanLegs, GearLook.LegsStyle),
        (EquipSlots.Feet, GearLook.Boots, GearLook.BootsStyleShift, GearLook.TitanBoots, GearLook.BootsStyle),
    };

    /// <summary>The keys the mask knows before their items are in the data.</summary>
    private static readonly (string Key, string Slot)[] Reserved =
    {
        ("aquaris_helmet", EquipSlots.Head), ("aquaris_chest", EquipSlots.Chest), ("aquaris_legs", EquipSlots.Legs),
        ("aquaris_boots", EquipSlots.Feet), ("grav_boots", EquipSlots.Feet), ("rocket_glider", EquipSlots.Back),
    };

    private static readonly string[] AquarisArmour = { "aquaris_helmet", "aquaris_chest", "aquaris_legs", "aquaris_boots" };

    private static Func<string, bool> Wearing(params string[] keys) => key => keys.Contains(key);

    private static int MaskOf(params string[] keys) => GearLook.Mask(Wearing(keys));

    /// <summary>How every client up to v2027.1.1 reads a style: the three bits, nothing else.</summary>
    private static int ReleasedStyle(int mask, int shift) => (mask >> shift) & 7;

    // ---------------- One code per item ----------------

    [Fact]
    public void EveryWearable_HasItsOwnCode_InItsSlot()
    {
        string[] seen = { EquipSlots.Head, EquipSlots.Chest, EquipSlots.Legs, EquipSlots.Feet, EquipSlots.Back };
        var worn = Content.Items.Values.Where(i => i.EquipSlot is not null && seen.Contains(i.EquipSlot))
            .Select(i => (i.Key, Slot: i.EquipSlot!)).Union(Reserved).ToList();
        Assert.True(worn.Count >= 38, $"only {worn.Count} wearable items");

        Assert.All(worn, w => Assert.True(GearLook.Mask(Wearing(w.Key)) != 0, $"{w.Key} ({w.Slot}) has no code in GearLook.Mask"));
        var twins = worn.GroupBy(w => (w.Slot, Mask: GearLook.Mask(Wearing(w.Key)))).Where(g => g.Count() > 1)
            .Select(g => string.Join(" = ", g.Select(w => w.Key).OrderBy(k => k, StringComparer.Ordinal))).ToList();
        Assert.Equal(new[] { "armor_chest = stealth_suit" }, twins); // the cloak looks like a plain plate on purpose
    }

    // ---------------- The fourth bit ----------------

    [Fact]
    public void EveryStyle_ComesBack_InEverySlot_BesideEveryState()
    {
        foreach (var slot in Slots)
        {
            foreach (int style in Enumerable.Range(0, 16).Where(s => s != 8))
            {
                int mask = GearLook.Piece(slot.Bit, style) | GearLook.States;
                Assert.Equal(style, slot.Style(mask));
                Assert.True(GearLook.Has(mask, slot.Bit), $"{slot.Slot} {style}: an older client draws nothing without the generic bit");
                Assert.False(GearLook.IsTitan(mask, slot.Titan), $"{slot.Slot} {style} reads as titanium");
                Assert.All(Slots.Where(o => o.Slot != slot.Slot), o => Assert.Equal(0, o.Style(mask) | (mask & o.Bit))); // no other slot is touched
                Assert.Equal(style & 7, ReleasedStyle(mask, slot.Shift));
            }
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => GearLook.Piece(GearLook.Jetpack, 1)); // the back has no style
    }

    [Theory]
    [InlineData("titan_helmet", GearLook.TitanHelmet)]
    [InlineData("titan_chest", GearLook.TitanChest)]
    [InlineData("titan_legs", GearLook.TitanLegs)]
    [InlineData("titan_boots", GearLook.TitanBoots)]
    public void Titanium_StaysTitanium_AndStyleZero(string item, int titanBit)
    {
        int mask = MaskOf(item) | GearLook.States;
        Assert.True(GearLook.IsTitan(mask, titanBit));
        Assert.Equal(0, Slots.Single(s => s.Titan == titanBit).Style(mask));

        // The same bit under any style is not titanium, and a plain piece never was.
        Assert.False(GearLook.IsTitan(MaskOf(AquarisArmour), titanBit));
        Assert.False(GearLook.IsTitan(MaskOf("helmet", "armor_chest", "armor_legs", "boots"), titanBit));
    }

    [Fact]
    public void OldMasks_ReadAsBefore()
    {
        foreach (var item in Content.Items.Values.Where(i => i.EquipSlot is not null && Reserved.All(r => r.Key != i.Key)))
        {
            int mask = MaskOf(item.Key);
            foreach (var slot in Slots)
            {
                Assert.Equal(ReleasedStyle(mask, slot.Shift), slot.Style(mask));
                Assert.Equal((mask & slot.Titan) != 0, GearLook.IsTitan(mask, slot.Titan)); // no old item has the bit beside a style
            }
        }

        // The numbers a released server sends, spelled out.
        Assert.Equal(0x0001_0001, MaskOf("guardian_helmet"));
        Assert.Equal(0x0028_0002, MaskOf("obsidian_chest"));
        Assert.Equal(0x01C0_0004, MaskOf("distru_leggings"));
        Assert.Equal(0x0800_0020, MaskOf("ressaw_boots"));
        Assert.Equal(0x4000_0020, MaskOf("titan_boots"));
        Assert.Equal(0x0000_2008, MaskOf("jetpack") | MaskOf("glider"));
    }

    // ---------------- The new codes ----------------

    [Fact]
    public void AquarisIsThirteen_AndAReleasedClientDrawsObsidian()
    {
        Assert.Equal(0x0005_0201, MaskOf("aquaris_helmet"));
        Assert.Equal(0x0028_0402, MaskOf("aquaris_chest"));
        Assert.Equal(0x0140_0804, MaskOf("aquaris_legs"));
        Assert.Equal(0x4A00_0020, MaskOf("aquaris_boots"));

        int full = MaskOf(AquarisArmour);
        Assert.Equal(0x4B6D_0E27, full);
        Assert.Equal(13, GearLook.StyleAquaris);
        Assert.All(Slots, s => Assert.Equal(GearLook.StyleAquaris, s.Style(full)));
        Assert.All(Slots, s => Assert.Equal(GearLook.StyleObsidian, ReleasedStyle(full, s.Shift)));

        // Worn beside other sets, each slot keeps its own.
        int mixed = MaskOf("aquaris_helmet", "titan_chest", "guardian_legs", "aquaris_boots");
        Assert.Equal((GearLook.StyleAquaris, 0, GearLook.StyleGuardian, GearLook.StyleAquaris),
            (GearLook.HeadStyle(mixed), GearLook.ChestStyle(mixed), GearLook.LegsStyle(mixed), GearLook.BootsStyle(mixed)));
        Assert.True(GearLook.IsTitan(mixed, GearLook.TitanChest));
    }

    [Fact]
    public void GravBootsAndTheRocketGlider_TakeCodesNobodyHad()
    {
        Assert.Equal(0x0C00_0020, MaskOf("grav_boots"));
        Assert.Equal(GearLook.StyleGrav, GearLook.BootsStyle(MaskOf("grav_boots")));
        Assert.False(GearLook.Has(MaskOf("grav_boots"), GearLook.SpringBoots));

        Assert.Equal(0x0000_2008, GearLook.RocketGlider);
        Assert.Equal(GearLook.RocketGlider, MaskOf("rocket_glider"));
        Assert.False(GearLook.Has(MaskOf("jetpack"), GearLook.RocketGlider));
        Assert.False(GearLook.Has(MaskOf("glider"), GearLook.RocketGlider));
    }

    // ---------------- Pieces and states ----------------

    [Fact]
    public void TheWornPart_DropsTheStates_AndIsNeverNegative()
    {
        int worn = MaskOf(AquarisArmour.Append("suit_lamp").Append("rocket_glider").ToArray());
        Assert.Equal(GearLook.LampLit | GearLook.CarryingOverhead | GearLook.LyingInBed, GearLook.States);
        Assert.Equal(0, worn & GearLook.States); // no gear sets a state
        foreach (int state in new[] { GearLook.LampLit, GearLook.CarryingOverhead, GearLook.LyingInBed, GearLook.States })
        {
            Assert.Equal(worn, GearLook.Worn(worn | state)); // a switched lamp or a bed changes nothing the figure wears
        }

        Assert.True(GearLook.Worn(~0) > 0);
        Assert.Equal(0, GearLook.Mask(_ => true) & GearLook.States);
    }

    [Fact]
    public void LightStones_ShineWithoutALamp_TheBeamNeedsBothBits()
    {
        Assert.True(GearLook.LightStonesLit(GearLook.LampLit));
        Assert.True(GearLook.LightStonesLit(MaskOf(AquarisArmour) | GearLook.States));
        Assert.False(GearLook.LightStonesLit(GearLook.Lamp | GearLook.LampLit));
        Assert.False(GearLook.LightStonesLit(GearLook.Lamp));
        Assert.False(GearLook.LightStonesLit(0));
    }

    // ---------------- The wire ----------------

    [Fact]
    public void APresenceInTheFullArmour_SurvivesTheWire_AndStaysUnderTheCompressionThreshold()
    {
        NetCodec.UseJsonEncoding = false;
        int mask = MaskOf(AquarisArmour.Append("suit_lamp").Append("rocket_glider").ToArray()) | GearLook.States;
        foreach (int gear in new[] { MaskOf(AquarisArmour), mask })
        {
            byte[] encoded = NetCodec.Encode(new PlayerPresence { PlayerId = "p1", Name = "Alice", X = 1f, Y = 64f, Z = 2f, Gear = gear });
            Assert.Equal(gear, Assert.IsType<PlayerPresence>(NetCodec.Decode(encoded)).Gear);
            Assert.True(encoded.Length < NetCodec.CompressionMinLengthBytes, $"{encoded.Length} bytes");
        }
    }
}
