// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// #4271: the honey insects of the micro-fauna (<see cref="MicroFaunaHoney"/>) — the world's honey insect takes the bee's
/// places on the rosters without moving anything else, and a few of them circle the beehives near the player, inside the
/// micro-fauna's cap.
/// </summary>
public sealed class MicroFaunaHoneyTests
{
    private static readonly int Bee = MicroFaunaKinds.Index("bee");
    private static readonly int Orb = MicroFaunaKinds.Index("honeyorb");
    private static readonly int GiantBee = MicroFaunaKinds.Index("giantbee");

    private static readonly string?[] Seasons = { null, PlanetSeasons.Spring, PlanetSeasons.Summer, PlanetSeasons.Autumn };

    private static List<int> Roster(MicroHabitat habitat, bool night, bool wet, bool freezing, string? season, int honey)
    {
        var into = new List<int>();
        MicroFaunaRules.SurfaceKinds(habitat, night, wet, freezing, season, into, honey);
        return into;
    }

    [Fact]
    public void TheTwoHoneyKinds_AreDayFliers_TheOrbAGlowingBody_TheGiantBeeABigSlowBee()
    {
        var bee = MicroFaunaKinds.All[Bee];
        var orb = MicroFaunaKinds.All[Orb];
        var giant = MicroFaunaKinds.All[GiantBee];
        Assert.All(new[] { orb, giant }, k =>
        {
            Assert.Equal(CritterMotion.Fly, k.Motion);
            Assert.Equal(CritterTime.Day, k.Time);
        });

        Assert.Equal(CritterBuild.Orb, orb.Build);
        Assert.True(orb.Glow);
        Assert.Equal(CritterBuild.Buzzer, giant.Build);
        Assert.True(giant.Size > bee.Size * 1.5f);
        Assert.True(giant.Speed < bee.Speed);
        Assert.Equal(new[] { 57, 58 }, new[] { orb.Tile, giant.Tile });
    }

    [Fact]
    public void TheHoneyKinds_StandOnNoRosterOfTheirOwn()
    {
        foreach (var habitat in Enum.GetValues<MicroHabitat>())
            foreach (bool night in new[] { false, true })
                foreach (string? season in Seasons)
                {
                    var roster = Roster(habitat, night, wet: false, freezing: false, season, honey: -1);
                    Assert.DoesNotContain(Orb, roster);
                    Assert.DoesNotContain(GiantBee, roster);
                }
    }

    [Fact]
    public void TheWorldsHoneyInsect_TakesTheBeesPlaces_AndNothingElseMoves()
    {
        foreach (var habitat in Enum.GetValues<MicroHabitat>())
            foreach (bool night in new[] { false, true })
                foreach (bool wet in new[] { false, true })
                    foreach (bool freezing in new[] { false, true })
                        foreach (string? season in Seasons)
                        {
                            var classic = Roster(habitat, night, wet, freezing, season, honey: -1);
                            // A world whose rule says "bee" keeps its roster down to the order of the list.
                            Assert.Equal(classic, Roster(habitat, night, wet, freezing, season, Bee));
                            foreach (int honey in new[] { Orb, GiantBee })
                            {
                                var swapped = Roster(habitat, night, wet, freezing, season, honey);
                                Assert.Equal(classic.Select(i => i == Bee ? honey : i), swapped);
                                Assert.DoesNotContain(Bee, swapped);
                            }
                        }

        Assert.Equal(4, Roster(MicroHabitat.Floral, false, false, false, null, Orb).Count(i => i == Orb)); // the bee's weight
    }

    [Fact]
    public void AWorld_AlwaysShowsTheSameHoneyInsect_AndWorldsDiffer()
    {
        var kinds = new HashSet<int>();
        for (int body = 0; body < 200; body++)
        {
            string location = "system-7/body-" + body;
            int kind = MicroFaunaHoney.KindIndex(HoneyInsects.For(424242L, location, "meadowlands"));
            Assert.Equal(kind, MicroFaunaHoney.KindIndex(HoneyInsects.For(424242L, location, "meadowlands")));
            Assert.True(MicroFaunaHoney.IsHoneyKind(kind));
            kinds.Add(kind);
        }

        Assert.Equal(new[] { Bee, Orb, GiantBee }.Order(), kinds.Order());
        Assert.Equal(Bee, MicroFaunaHoney.KindIndex(HoneyInsects.For(424242L, "sol/earth", HoneyInsects.EarthPlanetKey)));
    }

    [Fact]
    public void AHoneyInsect_IsHostedWhereTheBeeWouldBe()
    {
        Assert.Equal(Bee, MicroFaunaHoney.HostingKind(Orb));
        Assert.Equal(Bee, MicroFaunaHoney.HostingKind(GiantBee));
        Assert.Equal(Bee, MicroFaunaHoney.HostingKind(Bee));
        int butterfly = MicroFaunaKinds.Index("butterfly");
        Assert.Equal(butterfly, MicroFaunaHoney.HostingKind(butterfly));
        Assert.False(MicroFaunaHoney.IsHoneyKind(butterfly));
        Assert.False(MicroFaunaHoney.IsHoneyKind(-1));
    }

    [Fact]
    public void TheHiveInsects_StayInByNight_InTheRain_AndInFrost()
    {
        Assert.True(MicroFaunaHoney.InsectsOut(night: false, wet: false, freezing: false));
        Assert.False(MicroFaunaHoney.InsectsOut(night: true, wet: false, freezing: false));
        Assert.False(MicroFaunaHoney.InsectsOut(night: false, wet: true, freezing: false));
        Assert.False(MicroFaunaHoney.InsectsOut(night: false, wet: false, freezing: true));
    }

    [Fact]
    public void EachHiveInReach_GetsItsInsects_NearestFirst_UpToTheCap()
    {
        static HiveSpot Hive(int x, float distance, bool full) => new(new Vector3i(x, 64, 0), distance * distance, full);

        var counts = new List<int>();
        var two = new[] { Hive(1, 5f, full: true), Hive(2, 10f, full: false) };
        Assert.Equal(5, MicroFaunaHoney.Plan(two, reducedEffects: false, counts));
        Assert.Equal(new[] { 3, 2 }, counts);

        // Out of reach: none.
        Assert.Equal(0, MicroFaunaHoney.Plan(new[] { Hive(1, MicroFaunaHoney.HiveRadius + 0.5f, true) }, false, counts));
        Assert.Equal(new[] { 0 }, counts);

        // A bee farm: the nearest hives get theirs, the cap holds, the last one in may get fewer.
        var farm = Enumerable.Range(0, 10).Select(i => Hive(i, 20f - i, full: true)).ToArray();
        Assert.Equal(MicroFaunaHoney.MaxInsects, MicroFaunaHoney.Plan(farm, reducedEffects: false, counts));
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 3, 3, 3, 3 }, counts);
        Assert.Equal(MicroFaunaHoney.MaxInsectsReduced, MicroFaunaHoney.Plan(farm, reducedEffects: true, counts));
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 3, 3 }, counts);

        var mixed = new[] { Hive(0, 3f, false), Hive(1, 4f, false), Hive(2, 5f, false), Hive(3, 6f, true) };
        Assert.Equal(6, MicroFaunaHoney.Plan(mixed, reducedEffects: true, counts));
        Assert.Equal(new[] { 2, 2, 2, 0 }, counts);
        var row = new[] { Hive(0, 7f, true), Hive(1, 3f, false), Hive(2, 4f, false), Hive(3, 5f, false), Hive(4, 6f, false), Hive(5, 8f, true) };
        Assert.Equal(MicroFaunaHoney.MaxInsects, MicroFaunaHoney.Plan(row, reducedEffects: false, counts));
        Assert.Equal(new[] { 3, 2, 2, 2, 2, 1 }, counts); // 2 + 2 + 2 + 2 + 3, and the farthest gets the one left

        Assert.Equal(0, MicroFaunaHoney.Plan(Array.Empty<HiveSpot>(), false, counts));
        Assert.Empty(counts);
    }

    [Fact]
    public void TheHiveInsects_ComeOutOfTheMicroFaunasCap()
    {
        Assert.Equal(138, MicroFaunaHoney.RegularTarget(target: 150, cap: 150, hiveInsects: 12));
        Assert.Equal(64, MicroFaunaHoney.RegularTarget(target: 64, cap: 150, hiveInsects: 12));
        Assert.Equal(69, MicroFaunaHoney.RegularTarget(target: 75, cap: 75, hiveInsects: 6));
        Assert.Equal(0, MicroFaunaHoney.RegularTarget(target: 10, cap: 5, hiveInsects: 12));
        Assert.True(MicroFaunaHoney.MaxInsectsReduced < MicroFaunaHoney.MaxInsects);
    }
}
