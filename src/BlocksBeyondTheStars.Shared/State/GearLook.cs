// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using BlocksBeyondTheStars.Shared.Sounders;

namespace BlocksBeyondTheStars.Shared.State;

/// <summary>
/// What the worn gear looks like on an avatar, as a bitmask (the <c>Gear</c> field of the presence). One mask for both
/// sides: the server sends it for every other player, the client builds the same mask for its own body, so a piece
/// draws the same on you and on everybody else. The low bits are the kinds every avatar draws (any helmet, any chest
/// plate, …) and keep their meaning for older clients; the tier-2 pieces add a bit of their own on top (#2294–#2297),
/// so a newer client can draw the titanium look while an older one still draws a plain helmet.
/// </summary>
public static class GearLook
{
    /// <summary>Any helmet (the plain one or the titanium helmet).</summary>
    public const int Helmet = 1;

    /// <summary>Any chest piece: armour plating, the stealth suit or the titanium chest plate.</summary>
    public const int Chest = 2;

    /// <summary>Any leg plates (plain or titanium).</summary>
    public const int Legs = 4;

    /// <summary>The jetpack on the back.</summary>
    public const int Jetpack = 8;

    /// <summary>The suit lamp.</summary>
    public const int Lamp = 16;

    /// <summary>Any boots (plain or spring boots).</summary>
    public const int Boots = 32;

    /// <summary>An oxygen tank.</summary>
    public const int Tank = 64;

    /// <summary>The climbing gloves (#2192).</summary>
    public const int ClimbingGloves = 128;

    /// <summary>The climbing claws (#2192).</summary>
    public const int ClimbingClaws = 256;

    /// <summary>The titanium helmet (#2294) — set together with <see cref="Helmet"/>.</summary>
    public const int TitanHelmet = 512;

    /// <summary>The titanium chest plate (#2294) — set together with <see cref="Chest"/>.</summary>
    public const int TitanChest = 1024;

    /// <summary>The titanium leg plates (#2294) — set together with <see cref="Legs"/>.</summary>
    public const int TitanLegs = 2048;

    /// <summary>The spring boots (#2295) — set together with <see cref="Boots"/>.</summary>
    public const int SpringBoots = 4096;

    /// <summary>The glider on the back (#2296) — it takes the jetpack's place, so together with <see cref="Jetpack"/> it means a
    /// third thing, the <see cref="RocketGlider"/>.</summary>
    public const int Glider = 8192;

    /// <summary>The suit battery (#2297).</summary>
    public const int SuitBattery = 16384;

    /// <summary>#3234: the suit lamp is switched on (set together with <see cref="Lamp"/>) — only the server's presence
    /// sets it, from the lamp state the client reports; other clients light their world with the beam and make the lamp
    /// glow. Without <see cref="Lamp"/> it means light stones (<see cref="LightStonesLit"/>). A bit of the
    /// mask rather than a field of its own: a presence must stay under the compression threshold.
    /// <see cref="Mask"/> never sets it (it is a state of the lamp, not a piece of gear).</summary>
    public const int LampLit = 32768;

    // #3290–#3292: which SET the piece in a slot belongs to — three bits per slot on top of the generic Helmet / Chest /
    // Legs bit (which stays set, so an older client still draws a plain piece there). 0 = the classic look (the plain
    // plates and the titanium ones, told apart by their own bits above), 1 = the guardian set, 2 = the robber disguise,
    // 3 = the flower set, 4 = the Ressaw diving suit (#3337, the first set with boots of its own — the boots got the
    // fourth slot, bits 25–27, on top of the generic Boots bit), 5 = the Sounders' obsidian set (#3354), 6 = its chest
    // with the light disc glowing, 7 = the DISTRU protective suit (#4446) — the last value three bits hold. A mask that uses
    // them is above 0xFFFF and costs a wearer two bytes more on the wire; the presence gains no field (a minimal presence
    // must stay under the compression threshold). Bit 28 is the obsidian chest's disc socket (<see cref="SocketDisc"/>).
    //
    // #4917: the FOURTH bit of a slot's style is its titanium bit (TitanHelmet, TitanChest, TitanLegs, TitanBoots). With the
    // three bits at 0 it means what it always meant, the titanium piece (style 0); with any other value the style is that
    // value plus 8. So every slot holds 9–15 on top of 1–7, in the same int. A client from before reads the three bits only
    // and draws the set of the value minus 8, or the titanium piece where the slot has no such set. Every piece is written by Piece and read by HeadStyle / ChestStyle / LegsStyle /
    // BootsStyle; whether a piece is the titanium one is asked with IsTitan, never with the titanium bit alone.
    //
    //   style  head        chest              legs        boots         a client from before #4917 draws
    //   0      plain       plain, stealth     plain       plain,spring  the same
    //   0 + T  titanium    titanium           titanium    titanium      the same
    //   1      guardian    guardian           guardian    guardian      the same
    //   2      robber      robber             FREE        FREE          the plain piece where free
    //   3      flower      flower             FREE        FREE          the plain piece where free
    //   4      Ressaw      Ressaw             Ressaw      Ressaw        the same
    //   5      obsidian    obsidian           obsidian    obsidian      the same
    //   6      FREE        obsidian, glowing  FREE        grav boots    the plain piece (but the chest)
    //   7      DISTRU      DISTRU             DISTRU      DISTRU        the same
    //   8      never written: its three bits are 0, so it IS titanium
    //   9–12   FREE        FREE               FREE        FREE          the look of 1–4, else titanium
    //   13     Aquaris     Aquaris            Aquaris     Aquaris       obsidian
    //   14,15  FREE        FREE               FREE        FREE          the look of 6 and 7, else titanium
    //
    // Combinations of other bits that have a meaning of their own: Jetpack + Glider = the rocket hang glider
    // (RocketGlider), LampLit without Lamp = light stones that shine (LightStonesLit). Still unused: SpringBoots with a boots
    // style or with TitanBoots, SocketDisc without an obsidian chest. There is no room for another back item or another
    // yes/no state: that needs a new layout of these 32 bits and a new protocol version. GearLookRoomTests holds this table.

    /// <summary>The first bit of the head piece's style (bits 16–18).</summary>
    public const int HeadStyleShift = 16;

    /// <summary>The first bit of the chest piece's style (bits 19–21).</summary>
    public const int ChestStyleShift = 19;

    /// <summary>The first bit of the leg piece's style (bits 22–24).</summary>
    public const int LegsStyleShift = 22;

    /// <summary>#3337: the first bit of the boots' style (bits 25–27).</summary>
    public const int BootsStyleShift = 25;

    /// <summary>The three low bits of one slot's style, before the shift (#4917: the fourth is the slot's titanium bit).</summary>
    public const int StyleBits = 7;

    /// <summary>The classic look (plain or titanium plates).</summary>
    public const int StyleClassic = 0;

    /// <summary>#3290: the guardian set — dark plates with small blue lights (red until #4502).</summary>
    public const int StyleGuardian = 1;

    /// <summary>#3291: the robber disguise — the mask with its breathing filters, the black jacket.</summary>
    public const int StyleRobber = 2;

    /// <summary>#3292: the flower set — the blossom wreath, the flower bracelets.</summary>
    public const int StyleFlower = 3;

    /// <summary>#3337: the Ressaw diving suit — milky white with the purple and red G.D.S. trim, the round visor helmet.</summary>
    public const int StyleRessaw = 4;

    /// <summary>#3354: the Sounders' obsidian armour — dark glassy plates with violet seams, in all three slots.</summary>
    public const int StyleObsidian = 5;

    /// <summary>#3354: the obsidian chest with the light disc in its socket — the disc glows and the wearer gives off a soft
    /// light (chest slot only; the head and legs stay <see cref="StyleObsidian"/>).</summary>
    public const int StyleObsidianGlow = 6;

    /// <summary>#4446: the DISTRU protective suit — closed yellow suit, a hood with a black breathing mask, two tubes at the
    /// cheeks and a glass eye strip, a black backpack with a hose, black boots; in all four slots. The last value the three
    /// low bits hold; the sets after it use the fourth one (#4917). An older client that does not know it draws the plain
    /// piece of the slot (its generic bit stays set).</summary>
    public const int StyleDistru = 7;

    /// <summary>#4917: the grav boots (boots slot only; in the chest slot the same value is <see cref="StyleObsidianGlow"/>).
    /// A client that does not know it draws plain boots.</summary>
    public const int StyleGrav = 6;

    /// <summary>#4917: the Aquaris stone armour, in all four slots. Its three low bits are <see cref="StyleObsidian"/>, so a
    /// client from before the fourth bit draws the obsidian set: dark stone-like plates in all four slots as well.</summary>
    public const int StyleAquaris = 13;

    /// <summary>#4917: what the titanium bit adds to a slot's style when the three low bits are not 0.</summary>
    private const int HighStyle = StyleBits + 1;

    /// <summary>#4917: the rocket hang glider on the back — the jetpack's and the glider's bit together, which no other gear
    /// sets (both sit in the one back slot). Ask for it before <see cref="Glider"/> and <see cref="Jetpack"/>; a client that
    /// does not know it draws the glider.</summary>
    public const int RocketGlider = Jetpack | Glider;

    /// <summary>#3354: a Song Disc sits in the obsidian chest's socket (set only together with the obsidian chest) — the one
    /// bit the Sounders pack adds to the mask (bit 28, above the boots' style); which disc it is only matters for the light
    /// disc, which picks <see cref="StyleObsidianGlow"/>.</summary>
    public const int SocketDisc = 1 << 28;

    /// <summary>#3766: the player holds a block over the head with both hands (the block is the presence's held item).
    /// Like <see cref="LampLit"/> a state, not a piece of gear — only the server's presence sets it, <see cref="Mask"/>
    /// never does — and a bit of this mask because a presence may not grow a field.</summary>
    public const int CarryingOverhead = 1 << 29;

    /// <summary>#3862: the titanium boots — set together with <see cref="Boots"/>, like the other titanium pieces carry a bit
    /// of their own (the titanium look is the classic style plus that bit). Bit 30, the last one below the sign. Like its three
    /// siblings it is the fourth style bit when the slot has a style (#4917): ask with <see cref="IsTitan"/>.</summary>
    public const int TitanBoots = 1 << 30;

    /// <summary>#4573: the player lies in a bed — the presence's position is then the middle of the bed and its yaw the
    /// heading from the foot to the head. Like <see cref="LampLit"/> and <see cref="CarryingOverhead"/> a state only the
    /// server's presence sets. It is the sign bit, the mask's last one: a mask that carries it is negative, so test it with
    /// <see cref="Has"/>, never with "greater than 0". An older client ignores it and draws the player standing there.</summary>
    public const int LyingInBed = 1 << 31;

    /// <summary>#4917: the bits that say what the player does, not what they wear. Only the server's presence sets them.</summary>
    public const int States = LampLit | CarryingOverhead | LyingInBed;

    /// <summary>#4917: the worn part of a presence's <paramref name="mask"/>, without <see cref="States"/> — what a figure is
    /// dressed in, so it is not built anew each time a friend switches the lamp. Never negative.</summary>
    public static int Worn(int mask) => mask & ~States;

    /// <summary>#4917: light stones shine round this player — <see cref="LampLit"/> without <see cref="Lamp"/>. The suit
    /// lamp's beam needs both bits.</summary>
    public static bool LightStonesLit(int mask) => (mask & (LampLit | Lamp)) == LampLit;

    /// <summary>#4928: writes what shines on the player (<see cref="SuitEquipment.ShineOf"/>) into a mask of worn gear. While the
    /// stones shine, a worn lamp with a beam leaves the mask: both bits together would mean its beam.</summary>
    public static int WithShine(int worn, LampShine shine) => shine switch
    {
        LampShine.Beam => worn | LampLit,
        LampShine.Stones => (worn & ~Lamp) | LampLit,
        _ => worn,
    };

    /// <summary>The style of the head piece in <paramref name="mask"/> (0 = classic), 0–7 and 9–15.</summary>
    public static int HeadStyle(int mask) => StyleOf(mask, HeadStyleShift, TitanHelmet);

    /// <summary>The style of the chest piece in <paramref name="mask"/> (0 = classic), 0–7 and 9–15.</summary>
    public static int ChestStyle(int mask) => StyleOf(mask, ChestStyleShift, TitanChest);

    /// <summary>The style of the leg pieces in <paramref name="mask"/> (0 = classic), 0–7 and 9–15.</summary>
    public static int LegsStyle(int mask) => StyleOf(mask, LegsStyleShift, TitanLegs);

    /// <summary>#3337: the style of the boots in <paramref name="mask"/> (0 = classic: the plain or the spring boots), 0–7 and
    /// 9–15.</summary>
    public static int BootsStyle(int mask) => StyleOf(mask, BootsStyleShift, TitanBoots);

    /// <summary>#4917: whether the piece of a slot is the titanium one: its bit (<see cref="TitanHelmet"/>,
    /// <see cref="TitanChest"/>, <see cref="TitanLegs"/> or <see cref="TitanBoots"/>) is set and the slot has no style. With a
    /// style the same bit is the style's fourth one, so never ask for the bit alone.</summary>
    public static bool IsTitan(int mask, int titanBit)
        => Has(mask, titanBit) && ((mask >> SlotOf(titanBit).Shift) & StyleBits) == 0;

    /// <summary>The three low bits of <paramref name="style"/> in the slot that starts at <paramref name="shift"/>. A whole
    /// piece, its fourth bit included, is written by <see cref="Piece"/>.</summary>
    public static int Style(int shift, int style) => (style & StyleBits) << shift;

    /// <summary>#4917: the one writer of a set's piece: the generic bit of the slot (<paramref name="slotBit"/>:
    /// <see cref="Helmet"/>, <see cref="Chest"/>, <see cref="Legs"/> or <see cref="Boots"/>), the three low bits of
    /// <paramref name="style"/>, and the slot's titanium bit as its fourth.</summary>
    public static int Piece(int slotBit, int style)
    {
        var (shift, titanBit) = SlotOf(slotBit);
        return slotBit | Style(shift, style) | Bit((style & HighStyle) != 0, titanBit);
    }

    /// <summary>Where a slot keeps its style: the first of the three bits, and the titanium bit. Takes the slot's generic bit
    /// or its titanium bit.</summary>
    private static (int Shift, int TitanBit) SlotOf(int bit) => bit switch
    {
        Helmet or TitanHelmet => (HeadStyleShift, TitanHelmet),
        Chest or TitanChest => (ChestStyleShift, TitanChest),
        Legs or TitanLegs => (LegsStyleShift, TitanLegs),
        Boots or TitanBoots => (BootsStyleShift, TitanBoots),
        _ => throw new ArgumentOutOfRangeException(nameof(bit), bit, "not the bit of a slot with a style"),
    };

    private static int StyleOf(int mask, int shift, int titanBit)
    {
        int low = (mask >> shift) & StyleBits;
        return low != 0 && (mask & titanBit) != 0 ? low + HighStyle : low;
    }

    /// <summary>The mask of the gear <paramref name="worn"/> says is worn (by base key — a piece the bio lab changed is
    /// still the same piece).</summary>
    public static int Mask(Func<string, bool> worn)
    {
        int g = 0;
        g |= Bit(worn("helmet"), Helmet);
        g |= Bit(worn("titan_helmet"), Helmet | TitanHelmet);
        g |= Bit(worn("armor_chest") || worn("stealth_suit"), Chest);
        g |= Bit(worn("titan_chest"), Chest | TitanChest);
        g |= Bit(worn("armor_legs"), Legs);
        g |= Bit(worn("titan_legs"), Legs | TitanLegs);
        g |= SetPieces(worn);
        g |= Bit(worn("jetpack"), Jetpack);
        g |= Bit(worn("glider"), Glider);
        g |= Bit(worn("rocket_glider"), RocketGlider); // #4917
        g |= Bit(worn("suit_lamp") || worn("ressaw_lamp"), Lamp); // #3339: every lamp the lamp key switches (SuitEquipment.IsLamp)
        g |= Bit(worn("boots"), Boots);
        g |= Bit(worn("spring_boots"), Boots | SpringBoots);
        g |= Bit(worn("titan_boots"), Boots | TitanBoots);
        g |= Bit(worn("oxygen_tank_1") || worn("oxygen_tank_2") || worn("oxygen_tank_3"), Tank);
        g |= Bit(worn("climbing_gloves"), ClimbingGloves);
        g |= Bit(worn("climbing_claws"), ClimbingClaws);
        g |= Bit(worn("suit_battery"), SuitBattery);
        return g;
    }

    /// <summary>#3290–#3292, #3337, #3862, #4446, #4917: the pieces of the guardian, robber and flower sets, of the Ressaw diving
    /// suit, of the DISTRU protective suit, of the Aquaris armour and the grav boots — the slot's generic bit plus its style.</summary>
    private static int SetPieces(Func<string, bool> worn)
    {
        int g = 0;
        g |= Bit(worn("guardian_helmet"), Helmet | Style(HeadStyleShift, StyleGuardian));
        g |= Bit(worn("robber_mask"), Helmet | Style(HeadStyleShift, StyleRobber));
        g |= Bit(worn("flower_wreath"), Helmet | Style(HeadStyleShift, StyleFlower));
        g |= Bit(worn("ressaw_helmet"), Helmet | Style(HeadStyleShift, StyleRessaw));
        g |= Bit(worn("guardian_chest"), Chest | Style(ChestStyleShift, StyleGuardian));
        g |= Bit(worn("robber_jacket"), Chest | Style(ChestStyleShift, StyleRobber));
        g |= Bit(worn("flower_bracelets"), Chest | Style(ChestStyleShift, StyleFlower));
        g |= Bit(worn("ressaw_suit"), Chest | Style(ChestStyleShift, StyleRessaw));
        g |= Bit(worn("guardian_legs"), Legs | Style(LegsStyleShift, StyleGuardian));
        g |= Bit(worn("ressaw_leggings"), Legs | Style(LegsStyleShift, StyleRessaw));
        g |= Bit(worn("ressaw_boots"), Boots | Style(BootsStyleShift, StyleRessaw));
        g |= Bit(worn("guardian_boots"), Boots | Style(BootsStyleShift, StyleGuardian)); // #3862
        g |= Bit(worn("distru_helmet"), Helmet | Style(HeadStyleShift, StyleDistru)); // #4446
        g |= Bit(worn("distru_suit"), Chest | Style(ChestStyleShift, StyleDistru));
        g |= Bit(worn("distru_leggings"), Legs | Style(LegsStyleShift, StyleDistru));
        g |= Bit(worn("distru_boots"), Boots | Style(BootsStyleShift, StyleDistru));
        g |= Bit(worn("aquaris_helmet"), Piece(Helmet, StyleAquaris)); // #4917
        g |= Bit(worn("aquaris_chest"), Piece(Chest, StyleAquaris));
        g |= Bit(worn("aquaris_legs"), Piece(Legs, StyleAquaris));
        g |= Bit(worn("aquaris_boots"), Piece(Boots, StyleAquaris));
        g |= Bit(worn("grav_boots"), Piece(Boots, StyleGrav));
        g |= ObsidianPieces(worn);
        return g;
    }

    /// <summary>#3354: the obsidian set — style 4 in its slots, the chest style 5 while the light disc sits in the socket, and
    /// <see cref="SocketDisc"/> while any disc does (a disc in the socket without the chest shows nothing: the socket is the
    /// chest's).</summary>
    private static int ObsidianPieces(Func<string, bool> worn)
    {
        int g = Bit(worn(SoundersIds.ObsidianHelmet), Helmet | Style(HeadStyleShift, StyleObsidian));
        g |= Bit(worn(SoundersIds.ObsidianLegs), Legs | Style(LegsStyleShift, StyleObsidian));
        g |= Bit(worn(SoundersIds.ObsidianBoots), Boots | Style(BootsStyleShift, StyleObsidian)); // #3862
        if (!worn(SoundersIds.ObsidianChest))
        {
            return g;
        }

        bool glow = worn(SoundersIds.DiscLight);
        g |= Chest | Style(ChestStyleShift, glow ? StyleObsidianGlow : StyleObsidian);
        foreach (string disc in SongDiscs.All)
        {
            if (worn(disc))
            {
                g |= SocketDisc;
                break;
            }
        }

        return g;
    }

    /// <summary>Whether <paramref name="mask"/> carries every bit of <paramref name="bit"/>.</summary>
    public static bool Has(int mask, int bit) => (mask & bit) == bit;

    private static int Bit(bool on, int bits) => on ? bits : 0;
}
