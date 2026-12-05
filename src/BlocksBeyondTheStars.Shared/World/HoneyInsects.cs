// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
namespace BlocksBeyondTheStars.Shared.World;

/// <summary>What a world's honey gatherer looks like (#4271).</summary>
public enum HoneyInsectForm
{
    /// <summary>A winged bee — the micro-fauna kind <c>bee</c>.</summary>
    Bee = 0,

    /// <summary>A wingless ball of energy — the micro-fauna kind <c>honeyorb</c>.</summary>
    Orb = 1,

    /// <summary>An especially large bee — the micro-fauna kind <c>giantbee</c>.</summary>
    GiantBee = 2,
}

/// <summary>The honey insect of one world (#4271): its form, its colour and whether its honey is poisonous.</summary>
public readonly struct HoneyInsect
{
    public HoneyInsect(HoneyInsectForm form, int palette, bool toxic)
    {
        Form = form;
        Palette = palette;
        Toxic = toxic;
    }

    public HoneyInsectForm Form { get; }

    /// <summary>Index into <see cref="HoneyInsects.Palettes"/>.</summary>
    public int Palette { get; }

    /// <summary>True when a hive of this world gives <c>toxic_honey</c> instead of <c>honey</c>.</summary>
    public bool Toxic { get; }

    /// <summary>The body colour (0xRRGGBB).</summary>
    public int BodyRgb => HoneyInsects.Palettes[Palette].Body;

    /// <summary>The second colour — a bee's stripes, an orb's core (0xRRGGBB).</summary>
    public int AccentRgb => HoneyInsects.Palettes[Palette].Accent;

    /// <summary>The micro-fauna kind the client draws for this insect.</summary>
    public string KindKey => HoneyInsects.KindKeyOf(Form);
}

/// <summary>
/// One honey insect per world (#4271): a winged bee, a wingless energy orb or a giant bee, in one of a few colours, with
/// honey that is good to eat or poisonous. Form, colour and poison are three independent picks from the world's seed and
/// the body's id, so a green giant bee with sweet honey and a violet orb with poisonous honey are both possible.
/// <para>
/// The server asks <see cref="For"/> what a harvested hive gives (<c>honey</c> or <c>toxic_honey</c>); the client asks the
/// same function what to draw in the meadows and round a hive — no message carries the answer. Earth keeps Earth's bee.
/// </para>
/// <para>
/// <b>Bit-frozen once shipped</b>, like <see cref="StableHashing"/>: a hive that gave honey must not turn poisonous after
/// an update. Never change a salt, a share or the order of <see cref="Palettes"/>; append palettes only together with a
/// new terrain-generation gate. <c>HoneyInsectsTests</c> pins known answers.
/// </para>
/// Pure functions, netstandard2.1, no allocations.
/// </summary>
public static class HoneyInsects
{
    /// <summary>The planet type that keeps the classic yellow bee with honey that is good to eat.</summary>
    public const string EarthPlanetKey = "sol_earth";

    /// <summary>The share of worlds whose honey is poisonous — the share of poisonous plant species (30 %).</summary>
    public const double ToxicShare = 0.3;

    /// <summary>The share of worlds with a winged bee; the rest is split evenly between the orb and the giant bee.</summary>
    public const double BeeShare = 0.4;

    private const ulong FormSalt = 0x484E59464F524DUL;   // "HNYFORM"
    private const ulong ColourSalt = 0x484E59434F4C52UL; // "HNYCOLR"
    private const ulong ToxicSalt = 0x484E59544F5843UL;  // "HNYTOXC"

    /// <summary>The colours a honey insect may have: body and accent (0xRRGGBB). Index 0 is the classic bee.</summary>
    public static readonly (int Body, int Accent)[] Palettes =
    {
        (0xF2C541, 0x3A2A14), // honey yellow, dark stripes
        (0x6FCF5A, 0x1F4D2B), // leaf green
        (0x4FB6F0, 0x163A6B), // sky blue
        (0xB07CF2, 0x3B1F6B), // violet
        (0xF2874B, 0x5A2412), // ember orange
        (0xE9F1F5, 0x5C7C8F), // frost white
    };

    /// <summary>The honey insect of the body <paramref name="locationId"/> in the world <paramref name="worldSeed"/>.
    /// <paramref name="planetKey"/> is the body's planet type; Earth always has the classic bee.</summary>
    public static HoneyInsect For(long worldSeed, string? locationId, string? planetKey = null)
    {
        if (planetKey == EarthPlanetKey)
        {
            return new HoneyInsect(HoneyInsectForm.Bee, 0, toxic: false);
        }

        double formRoll = StableHashing.Unit(Word(worldSeed, locationId, FormSalt));
        HoneyInsectForm form = formRoll < BeeShare
            ? HoneyInsectForm.Bee
            : formRoll < BeeShare + ((1.0 - BeeShare) / 2.0) ? HoneyInsectForm.Orb : HoneyInsectForm.GiantBee;
        int palette = StableHashing.Index(Word(worldSeed, locationId, ColourSalt), Palettes.Length);
        bool toxic = StableHashing.Unit(Word(worldSeed, locationId, ToxicSalt)) < ToxicShare;
        return new HoneyInsect(form, palette, toxic);
    }

    /// <summary>The item a full hive gives on this world: <paramref name="honeyItem"/> or its poisonous twin.</summary>
    public static string HoneyItemFor(HoneyInsect insect, string honeyItem = "honey", string toxicItem = "toxic_honey")
        => insect.Toxic ? toxicItem : honeyItem;

    /// <summary>The micro-fauna kind that shows a form.</summary>
    public static string KindKeyOf(HoneyInsectForm form) => form switch
    {
        HoneyInsectForm.Orb => "honeyorb",
        HoneyInsectForm.GiantBee => "giantbee",
        _ => "bee",
    };

    private static ulong Word(long worldSeed, string? locationId, ulong salt)
        => StableHashing.Mix64(StableHashing.Mixed(locationId ?? string.Empty, worldSeed) ^ salt);
}
