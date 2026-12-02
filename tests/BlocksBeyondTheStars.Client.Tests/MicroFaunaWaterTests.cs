// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Linq;
using Xunit;

namespace BlocksBeyondTheStars.Client.Tests;

/// <summary>
/// The micro-fauna's column probes (<see cref="FaunaColumns"/>) and its rules for the water (<see cref="MicroFaunaWater"/>).
/// #2581: crawlers took the top of the gas giant's gas sea — and of every pond, lava lake and oil pool — for ground; the
/// probe gives crawlers and hoppers a real floor only, while fliers keep the liquid surface as their reference.
/// #4149: every water held the same five kinds; the roster now follows the habitat, the zone of the cell (surface, open
/// water, bed), pond or sea, and the light.
/// </summary>
public sealed class MicroFaunaWaterTests
{
    private const int Top = 20;
    private const int Bottom = -5;

    private const FaunaCell A = FaunaCell.Air;
    private const FaunaCell L = FaunaCell.Liquid;
    private const FaunaCell G = FaunaCell.Ground;
    private const FaunaCell W = FaunaCell.Water;

    /// <summary>A column for the probes, listed bottom-up from y = 0; everything outside it is air.</summary>
    private readonly struct Column : IFaunaColumn
    {
        private readonly FaunaCell[] _cells;

        public Column(params FaunaCell[] cellsBottomUp)
        {
            _cells = cellsBottomUp;
        }

        public FaunaCell CellAt(int y) => y >= 0 && y < _cells.Length ? _cells[y] : FaunaCell.Air;
    }

    private static int Floor(Column column) => FaunaColumns.TopY(column, Top, Bottom, liquidIsFloor: false);

    private static int Surface(Column column) => FaunaColumns.TopY(column, Top, Bottom, liquidIsFloor: true);

    private static Column Sea(int ground, int water)
        => new(Enumerable.Repeat(G, ground).Concat(Enumerable.Repeat(W, water)).ToArray());

    private static HashSet<string> Kinds(MicroHabitat habitat, WaterZone zone, bool sea = false, bool dark = false, bool night = false)
    {
        var into = new List<int>();
        MicroFaunaWater.Kinds(habitat, zone, sea, dark, night, into);
        return into.Select(i => MicroFaunaKinds.All[i].Key).ToHashSet(StringComparer.Ordinal);
    }

    // ---------------------------------------------------------------- the surface probe (#2581)

    [Fact]
    public void GroundTop_IsTheFloor_ForCrawlersAndFliersAlike()
    {
        var column = new Column(G, G, G); // terrain up to y = 2
        Assert.Equal(2, Floor(column));
        Assert.Equal(2, Surface(column));
    }

    [Theory]
    [InlineData(FaunaCell.Liquid)]
    [InlineData(FaunaCell.Water)]
    public void ALiquidTop_IsNoFloor_ButStillTheFliersSurface(FaunaCell liquid)
    {
        var column = new Column(G, G, liquid, liquid); // a pond: ground to y = 1, liquid to y = 3
        Assert.Equal(int.MinValue, Floor(column));     // a crawler must not stand on the liquid's surface
        Assert.Equal(3, Surface(column));              // a butterfly over a pond keeps the water surface as its reference
    }

    [Fact]
    public void GroundBelowALiquidSurface_IsNotFoundForCrawlers()
    {
        // Ground at y = 0, a cave (air) at y = 1..2, its roof at y = 3, a lake on top (y = 4..5). Searching on past the
        // lake would seat a beetle in the cave under it (or on the sea bed). The probe stops at the liquid surface.
        var column = new Column(G, A, A, G, W, W);
        Assert.Equal(int.MinValue, Floor(column));
        Assert.Equal(5, Surface(column));
    }

    [Fact]
    public void ADeckOverTheGasSea_IsAFloor()
    {
        // The gas giant: the gas sea up to y = 3, open air at y = 4..5, a landing deck at y = 6.
        var column = new Column(L, L, L, L, A, A, G);
        Assert.Equal(6, Floor(column)); // decks and islands are real ground for the frost mite
        Assert.Equal(6, Surface(column));
    }

    [Fact]
    public void AirEverywhere_HasNoSurface_AndTheWindowIsInclusive()
    {
        Assert.Equal(int.MinValue, Floor(new Column(A, A, A)));
        Assert.Equal(int.MinValue, Surface(new Column(A, A, A)));
        var column = new Column(G, G, G); // top at y = 2
        Assert.Equal(int.MinValue, FaunaColumns.TopY(column, 10, 3, liquidIsFloor: true));
        Assert.Equal(2, FaunaColumns.TopY(column, 10, 2, liquidIsFloor: true));
    }

    // ---------------------------------------------------------------- the bed walker's floor (#4149)

    [Fact]
    public void ABedWalker_StandsOnTheGroundUnderWater_AndOnTheBeach()
    {
        Assert.Equal(1, FaunaColumns.BedY(Sea(ground: 2, water: 6), aroundY: 1)); // the sea bed
        Assert.Equal(2, FaunaColumns.BedY(new Column(G, G, G), aroundY: 2));      // the beach
        Assert.Equal(2, FaunaColumns.BedY(new Column(G, G, G), aroundY: 1));      // one step up
        Assert.Equal(0, FaunaColumns.BedY(new Column(G, W, W, W), aroundY: 2));   // two steps down
    }

    [Fact]
    public void ABedWalker_DoesNotWalkOffACliff_NorUnderLava_NorInsideTheGround()
    {
        Assert.Equal(int.MinValue, FaunaColumns.BedY(new Column(G, W, W, W, W, W, W), aroundY: 5)); // the bed is 5 below: a drop-off
        Assert.Equal(int.MinValue, FaunaColumns.BedY(new Column(G, G, L, L), aroundY: 1));          // lava, oil, gas: nothing walks under it
        Assert.Equal(int.MinValue, FaunaColumns.BedY(new Column(G, G, G, G, G, G, G), aroundY: 3)); // solid rock all round
        Assert.Equal(int.MinValue, FaunaColumns.BedY(new Column(A, A, A), aroundY: 1));
    }

    // ---------------------------------------------------------------- the zones (#4149)

    [Fact]
    public void AWaterCell_IsSurface_Open_OrBed()
    {
        var sea = Sea(ground: 2, water: 6); // ground y 0..1, water y 2..7
        Assert.Equal(WaterZone.Surface, FaunaColumns.ProbeWater(sea, 7).Zone);
        Assert.Equal(WaterZone.Open, FaunaColumns.ProbeWater(sea, 5).Zone);
        Assert.Equal(WaterZone.Bed, FaunaColumns.ProbeWater(sea, 2).Zone);

        var spot = FaunaColumns.ProbeWater(sea, 4);
        Assert.Equal(7, spot.SurfaceY);
        Assert.Equal(1, spot.BedY);
        Assert.True(spot.Sea);
        Assert.False(spot.Dark);

        // A puddle one cell deep is all surface: the strider's place, not the crab's.
        var puddle = FaunaColumns.ProbeWater(Sea(ground: 2, water: 1), 2);
        Assert.Equal(WaterZone.Surface, puddle.Zone);
        Assert.False(puddle.Sea);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(9, true)]
    public void FiveCellsOfWater_MakeASea(int depth, bool sea)
    {
        var column = Sea(ground: 1, water: depth);
        Assert.Equal(sea, FaunaColumns.ProbeWater(column, 1).Sea);
        Assert.Equal(sea, FaunaColumns.ProbeWater(column, depth).Sea); // the same body from its top cell
    }

    [Fact]
    public void TheDeep_AndWaterUnderARoof_AreDark()
    {
        var deep = Sea(ground: 1, water: 30); // water y 1..30
        Assert.False(FaunaColumns.ProbeWater(deep, 30 - FaunaColumns.DarkDepth + 1).Dark);
        Assert.True(FaunaColumns.ProbeWater(deep, 30 - FaunaColumns.DarkDepth).Dark);
        Assert.True(FaunaColumns.ProbeWater(deep, 3).Dark);                             // past the probe's reach: deep
        Assert.Equal(int.MinValue, FaunaColumns.ProbeWater(deep, 20).BedY);             // no bed in reach

        var caveLake = new Column(G, W, W, G);                                           // a roof right over the water
        Assert.True(FaunaColumns.ProbeWater(caveLake, 2).Dark);
        Assert.Equal(WaterZone.Open, FaunaColumns.ProbeWater(caveLake, 2).Zone);         // no air above: not the strider's surface
        var underIce = new Column(G, W, W, W, G, A);
        Assert.True(FaunaColumns.ProbeWater(underIce, 2).Dark);
        var oilOnTop = new Column(G, W, W, L);
        Assert.True(FaunaColumns.ProbeWater(oilOnTop, 2).Dark);
    }

    // ---------------------------------------------------------------- the water rosters (#4149)

    [Fact]
    public void EveryWaterRoster_HoldsAquaticKindsOnly_AndIsEmptyOnlyWhereNothingLives()
    {
        foreach (var habitat in Enum.GetValues<MicroHabitat>())
        {
            bool empty = MicroFaunaWater.Richness(habitat) <= 0f;
            foreach (var zone in Enum.GetValues<WaterZone>())
                foreach (bool sea in new[] { false, true })
                    foreach (bool dark in new[] { false, true })
                        foreach (bool night in new[] { false, true })
                        {
                            var into = new List<int>();
                            MicroFaunaWater.Kinds(habitat, zone, sea, dark, night, into);
                            Assert.True(empty == (into.Count == 0), $"{habitat} {zone} sea={sea} dark={dark} night={night}");
                            Assert.All(into, i => Assert.True(MicroFaunaKinds.All[i].Aquatic, $"{habitat} {zone}: {MicroFaunaKinds.All[i].Key}"));
                            foreach (int i in into)
                            {
                                var kind = MicroFaunaKinds.All[i];
                                // The strider needs the surface, a bed walker the bed.
                                Assert.True(kind.Motion != CritterMotion.Skate || zone == WaterZone.Surface, $"{habitat} {zone}: {kind.Key}");
                                Assert.True(kind.Motion != CritterMotion.BedCrawl || zone == WaterZone.Bed, $"{habitat} {zone}: {kind.Key}");
                            }
                        }
        }

        Assert.Equal(0f, MicroFaunaWater.Richness(MicroHabitat.None)); // a lifeless world's water is empty
        Assert.Equal(0f, MicroFaunaWater.Richness(MicroHabitat.Gas));
        Assert.True(MicroFaunaWater.Richness(MicroHabitat.Shore) > MicroFaunaWater.Richness(MicroHabitat.Cold));
    }

    [Fact]
    public void WarmSeas_ColdSeas_AndSwamps_HoldDifferentLife()
    {
        var reef = Kinds(MicroHabitat.Shore, WaterZone.Open, sea: true);
        Assert.Contains("reeffish", reef);
        Assert.Contains("seahorse", reef);
        Assert.Contains("ray", reef);
        Assert.DoesNotContain("krill", reef);
        Assert.DoesNotContain("tadpole", reef);

        var polar = Kinds(MicroHabitat.Cold, WaterZone.Open, sea: true);
        Assert.Contains("krill", polar);
        Assert.DoesNotContain("reeffish", polar);
        Assert.DoesNotContain("tadpole", polar);
        Assert.DoesNotContain("strider", Kinds(MicroHabitat.Cold, WaterZone.Surface));

        var marsh = Kinds(MicroHabitat.Swamp, WaterZone.Open);
        Assert.Contains("tadpole", marsh);
        Assert.Contains("eel", marsh);

        // A pond is not a sea: no rays and jellyfish in a temperate pond.
        var pond = Kinds(MicroHabitat.Temperate, WaterZone.Open, sea: false);
        Assert.DoesNotContain("ray", pond);
        Assert.DoesNotContain("jellyfish", pond);
        Assert.Contains("ray", Kinds(MicroHabitat.Temperate, WaterZone.Open, sea: true));
    }

    [Fact]
    public void TheZones_HaveTheirOwnKinds()
    {
        Assert.Contains("strider", Kinds(MicroHabitat.Temperate, WaterZone.Surface));
        Assert.DoesNotContain("strider", Kinds(MicroHabitat.Temperate, WaterZone.Open));
        var bed = Kinds(MicroHabitat.Shore, WaterZone.Bed, sea: true);
        Assert.Contains("crab", bed);
        Assert.Contains("starfish", bed);
        Assert.Contains("shrimp", bed);
        Assert.DoesNotContain("crab", Kinds(MicroHabitat.Shore, WaterZone.Open, sea: true));
    }

    [Fact]
    public void TheGlowingKinds_ComeByNight_InTheDark_AndOnExoticWorldsAtAnyHour()
    {
        var day = Kinds(MicroHabitat.Shore, WaterZone.Open, sea: true);
        Assert.DoesNotContain("glowplankton", day);
        Assert.DoesNotContain("glowjelly", day);
        Assert.DoesNotContain("lanternfish", day);

        var night = Kinds(MicroHabitat.Shore, WaterZone.Open, sea: true, night: true);
        Assert.Contains("glowplankton", night);
        Assert.Contains("glowjelly", night);
        Assert.DoesNotContain("lanternfish", night); // it needs the dark, not the night

        var deep = Kinds(MicroHabitat.Shore, WaterZone.Open, sea: true, dark: true);
        Assert.Contains("lanternfish", deep);
        Assert.Contains("glowjelly", deep);
        Assert.Contains("lanternfish", Kinds(MicroHabitat.Temperate, WaterZone.Open, sea: false, dark: true)); // a cave lake

        var exoticDay = Kinds(MicroHabitat.Crystal, WaterZone.Open);
        Assert.Contains("glowjelly", exoticDay);
        Assert.Contains("glowplankton", exoticDay);

        // The surface cell glitters with plankton by night, but the jellies and the lantern fish stay below it.
        var surfaceNight = Kinds(MicroHabitat.Shore, WaterZone.Surface, sea: true, dark: true, night: true);
        Assert.Contains("glowplankton", surfaceNight);
        Assert.DoesNotContain("glowjelly", surfaceNight);
        Assert.DoesNotContain("lanternfish", surfaceNight);
    }

    [Fact]
    public void AFleeingFish_CanStillBeScanned()
    {
        // PlayerController.Scanner reaches 5 blocks for a critter; the school parts closer than that.
        Assert.True(MicroFaunaWater.FleeRadius < 5f);
        Assert.True(MicroFaunaWater.FleeSpeed > 1f);
        Assert.InRange(MicroFaunaWater.HostedShare, 0.5, 1.0);
    }
}
