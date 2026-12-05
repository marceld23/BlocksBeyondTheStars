// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using BlocksBeyondTheStars.Shared.World;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The honey insect of a world (#4271, <see cref="HoneyInsects"/>): form, colour and poison are three independent picks
/// from the world's seed and the body's id, Earth keeps Earth's bee, and the answers are bit-frozen once shipped — a hive
/// that gave honey must never turn poisonous after an update.
/// </summary>
public sealed class HoneyInsectsTests
{
    private const int Bodies = 6000;

    /// <summary>Known answers. A failure here means a salt, a share or the palette order moved — every shipped world's
    /// honey insect would change (and a hive's honey could turn poisonous). Never "fix" the expected values.</summary>
    [Theory]
    [InlineData(1L, "rocky", "Bee/3/sweet")]
    [InlineData(42L, "ice", "Orb/1/sweet")]
    [InlineData(4242L, "sys1_p2", "GiantBee/3/sweet")]
    [InlineData(-7L, "desert", "Bee/4/sweet")]
    [InlineData(123456789L, "gamer_hills", "Bee/3/toxic")]
    [InlineData(987654321L, "sys42_p0_m1", "Orb/2/toxic")]
    public void KnownWorlds_KeepTheirHoneyInsect(long seed, string locationId, string expected)
    {
        var insect = HoneyInsects.For(seed, locationId, "rocky");

        Assert.Equal(expected, $"{insect.Form}/{insect.Palette}/{(insect.Toxic ? "toxic" : "sweet")}");
    }

    [Fact]
    public void Earth_HasTheClassicYellowBee_WithHoneyThatIsGoodToEat()
    {
        for (long seed = -50; seed <= 50; seed++)
        {
            var insect = HoneyInsects.For(seed, "sol_earth_" + seed, HoneyInsects.EarthPlanetKey);

            Assert.Equal(HoneyInsectForm.Bee, insect.Form);
            Assert.Equal(0, insect.Palette);
            Assert.False(insect.Toxic);
            Assert.Equal("bee", insect.KindKey);
            Assert.Equal("honey", HoneyInsects.HoneyItemFor(insect));
        }
    }

    [Fact]
    public void OverManyBodies_TheFormsTheColoursAndThePoison_ComeOutInTheirShares()
    {
        var all = Enumerable.Range(0, Bodies).Select(i => HoneyInsects.For(4242L, "body_" + i)).ToList();

        Assert.InRange(Share(all.Count(x => x.Form == HoneyInsectForm.Bee)), 0.37, 0.43);
        Assert.InRange(Share(all.Count(x => x.Form == HoneyInsectForm.Orb)), 0.27, 0.33);
        Assert.InRange(Share(all.Count(x => x.Form == HoneyInsectForm.GiantBee)), 0.27, 0.33);
        for (int p = 0; p < HoneyInsects.Palettes.Length; p++)
        {
            Assert.InRange(Share(all.Count(x => x.Palette == p)), (1.0 / HoneyInsects.Palettes.Length) - 0.025, (1.0 / HoneyInsects.Palettes.Length) + 0.025);
        }

        Assert.InRange(Share(all.Count(x => x.Toxic)), HoneyInsects.ToxicShare - 0.03, HoneyInsects.ToxicShare + 0.03);
    }

    [Fact]
    public void FormColourAndPoison_AreIndependentPicks()
    {
        var all = Enumerable.Range(0, Bodies).Select(i => HoneyInsects.For(99L, "body_" + i)).ToList();

        foreach (var form in new[] { HoneyInsectForm.Bee, HoneyInsectForm.Orb, HoneyInsectForm.GiantBee })
        {
            var ofForm = all.Where(x => x.Form == form).ToList();
            // No form is always (or never) poisonous: each carries about the overall share.
            Assert.InRange(ofForm.Count(x => x.Toxic) / (double)ofForm.Count, HoneyInsects.ToxicShare - 0.06, HoneyInsects.ToxicShare + 0.06);
            for (int p = 0; p < HoneyInsects.Palettes.Length; p++)
            {
                // Every colour comes in every form, near evenly.
                Assert.InRange(ofForm.Count(x => x.Palette == p) / (double)ofForm.Count, 0.11, 0.23);
            }
        }

        for (int p = 0; p < HoneyInsects.Palettes.Length; p++)
        {
            var ofColour = all.Where(x => x.Palette == p).ToList();
            Assert.InRange(ofColour.Count(x => x.Toxic) / (double)ofColour.Count, HoneyInsects.ToxicShare - 0.07, HoneyInsects.ToxicShare + 0.07);
        }
    }

    [Fact]
    public void ThePoisonousTwin_IsToxicHoney_AndTheKindsNameTheThreeForms()
    {
        Assert.Equal("toxic_honey", HoneyInsects.HoneyItemFor(new HoneyInsect(HoneyInsectForm.Orb, 3, toxic: true)));
        Assert.Equal("honey", HoneyInsects.HoneyItemFor(new HoneyInsect(HoneyInsectForm.GiantBee, 3, toxic: false)));
        Assert.Equal("bee", HoneyInsects.KindKeyOf(HoneyInsectForm.Bee));
        Assert.Equal("honeyorb", HoneyInsects.KindKeyOf(HoneyInsectForm.Orb));
        Assert.Equal("giantbee", HoneyInsects.KindKeyOf(HoneyInsectForm.GiantBee));
    }

    [Fact]
    public void TheSameWorld_AlwaysGetsTheSameInsect_AndTheBodyIdMatters()
    {
        var a = HoneyInsects.For(7L, "rocky_a");
        var b = HoneyInsects.For(7L, "rocky_a");
        Assert.Equal((a.Form, a.Palette, a.Toxic), (b.Form, b.Palette, b.Toxic));

        // Over many bodies of one seed, several different insects appear (the body id is part of the pick).
        int distinct = Enumerable.Range(0, 50).Select(i => HoneyInsects.For(7L, "b" + i)).Select(x => (x.Form, x.Palette, x.Toxic)).Distinct().Count();
        Assert.True(distinct > 10, $"only {distinct} different honey insects over 50 bodies");
    }

    private static double Share(int count) => count / (double)Bodies;
}
