// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.Primitives;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// The wreck signs of terrain generation 56 (#4444 failing lamps, #4445 alien slime): a world of generation 55 or older builds
/// its wrecks exactly as before (the old pins live in <see cref="GiantShipGeneratorTests"/> and the structure goldens), a newer
/// one turns about every sixth dying lamp into its failing twin and lays slime on the floors of about every second human giant
/// wreck and of every alien one — and nothing else changes. The blocks drop what they should, and three slime make two polymer.
/// </summary>
public sealed class WreckSignsTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly GiantShipTestHulls.Hull Hull = GiantShipTestHulls.Build(120, 24, 32);

    private static readonly StructureTemplate Human = GiantShipTestHulls.Template(Hull);

    private static readonly StructureTemplate Alien = GiantShipTestHulls.Template(Hull, "test_squid", style: GiantShipRules.StyleAlien);

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    private static string KeyOf(ushort id) => id == 0 ? string.Empty : Content.BlockById(new BlockId(id))!.Key;

    private static bool IsFailing(ushort id) => id != 0 && FailingLamps.IsFailingKey(KeyOf(id));

    private static readonly ushort Slime = Id(WreckSigns.SlimeBlock);

    private static LandmarkLayout Planet(StructureTemplate t, long seed, bool signs)
        => GiantShipGenerator.BuildPlanet(t, seed, 1, Content, "grass", atmosphere: true, wreckSigns: signs);

    private static GiantSpaceLayout Space(StructureTemplate t, long seed, bool signs)
        => GiantShipGenerator.BuildSpace(t, seed, Content, wreckSigns: signs);

    private static IEnumerable<(int X, int Y, int Z)> Cells(int w, int h, int l)
    {
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                for (int z = 0; z < l; z++)
                {
                    yield return (x, y, z);
                }
            }
        }
    }

    [Fact]
    public void TheSigns_HangOnGeneration56()
    {
        Assert.False(WreckSigns.Applies(55));
        Assert.True(WreckSigns.Applies(56));
        Assert.True(WreckSigns.Applies(WorldDescription.CurrentTerrainGeneration));
        Assert.Equal(0.0, WreckSigns.FailingShareFor(false));
        Assert.Equal(1.0 / 6.0, WreckSigns.FailingShareFor(true));
    }

    [Fact]
    public void AWreckOfAnOlderWorld_HasNoFailingLampAndNoSlime()
    {
        foreach (long seed in new long[] { 1, 2, 3 })
        {
            foreach (var t in new[] { Human, Alien })
            {
                var planet = Planet(t, seed, signs: false).Structure;
                var space = Space(t, seed, signs: false);
                foreach (var (x, y, z) in Cells(planet.Width, planet.Height, planet.Length))
                {
                    ushort b = planet.Get(x, y, z);
                    Assert.False(IsFailing(b) || b == Slime, $"{t.Key}/{seed}: planet ({x},{y},{z}) holds {KeyOf(b)}");
                }

                foreach (var (x, y, z) in Cells(space.Width, space.Height, space.Length))
                {
                    ushort b = space.Get(x, y, z);
                    Assert.False(IsFailing(b) || b == Slime, $"{t.Key}/{seed}: space ({x},{y},{z}) holds {KeyOf(b)}");
                }
            }
        }

        foreach (var (design, layout) in LayoutShips())
        {
            var w = WreckGenerator.GenerateFromLayout(design, layout, 4, Content);
            foreach (var (x, y, z) in Cells(w.Width, w.Height, w.Length))
            {
                Assert.False(IsFailing(w.Get(x, y, z)), $"{design.Key}: ({x},{y},{z}) fails in an old world");
            }
        }
    }

    /// <summary>The signs change only what they should: a cell differs from the old wreck only where a dead lamp fails instead
    /// (its own failing twin) or where slime lies on air — every other cell, shape and marker is the old wreck's.</summary>
    [Fact]
    public void TheSigns_ChangeOnlyDeadLampsAndAirCells()
    {
        foreach (long seed in new long[] { 1, 5, 20261218 })
        {
            foreach (var t in new[] { Human, Alien })
            {
                var oldSpace = Space(t, seed, signs: false);
                var newSpace = Space(t, seed, signs: true);
                Assert.Equal(oldSpace.Markers.Select(m => (m.Type, m.LocalPos)), newSpace.Markers.Select(m => (m.Type, m.LocalPos)));
                Assert.Equal(oldSpace.Entrance, newSpace.Entrance);
                foreach (var (x, y, z) in Cells(oldSpace.Width, oldSpace.Height, oldSpace.Length))
                {
                    AssertSignOrSame(oldSpace.Get(x, y, z), newSpace.Get(x, y, z), oldSpace.GetShape(x, y, z),
                        newSpace.GetShape(x, y, z), $"{t.Key}/{seed}/space ({x},{y},{z})");
                }

                var oldPlanet = Planet(t, seed, signs: false).Structure;
                var newPlanet = Planet(t, seed, signs: true).Structure;
                Assert.Equal(oldPlanet.Markers.Select(m => (m.Type, m.LocalPos)), newPlanet.Markers.Select(m => (m.Type, m.LocalPos)));
                foreach (var (x, y, z) in Cells(oldPlanet.Width, oldPlanet.Height, oldPlanet.Length))
                {
                    AssertSignOrSame(oldPlanet.Get(x, y, z), newPlanet.Get(x, y, z), oldPlanet.GetShape(x, y, z),
                        newPlanet.GetShape(x, y, z), $"{t.Key}/{seed}/planet ({x},{y},{z})");
                }
            }
        }
    }

    private static void AssertSignOrSame(ushort before, ushort now, int shapeBefore, int shapeNow, string at)
    {
        if (before == now)
        {
            Assert.Equal(shapeBefore, shapeNow);
            return;
        }

        if (now == Slime)
        {
            Assert.True(before == 0, $"{at}: slime over {KeyOf(before)}");
            Assert.Equal(ShapeCode.Pack(BlockShape.Sheet, 0, ShapeCode.UpPlusY), shapeNow);
            return;
        }

        string old = KeyOf(before);
        Assert.True(CrystalNetRules.IsLightOffKey(old) && KeyOf(now) == FailingLamps.FailingKeyOf(CrystalNetRules.LightOnKey(old)),
            $"{at}: {old} became {KeyOf(now)}");
    }

    [Fact]
    public void AboutEverySixthDyingLamp_Fails_InTheGiantWrecks()
    {
        int failing = 0, dead = 0;
        foreach (long seed in new long[] { 1, 2, 3, 4, 5, 6 })
        {
            var space = Space(Human, seed, signs: true);
            Count(space.Width, space.Height, space.Length, space.Get, ref failing, ref dead);
            var planet = Planet(Human, seed, signs: true).Structure;
            Count(planet.Width, planet.Height, planet.Length, planet.Get, ref failing, ref dead);
        }

        Assert.True(dead >= 300, $"only {dead} dead lamps in the sample");
        double share = failing / (double)dead;
        Assert.InRange(share, 0.11, 0.23);
    }

    [Fact]
    public void AboutEverySixthDyingLamp_Fails_InTheSmallWrecks()
    {
        int failing = 0, dead = 0;
        foreach (var (design, layout) in LayoutShips())
        {
            foreach (long seed in new long[] { 1, 2, 3, 4, 5, 6, 7, 8 })
            {
                var w = WreckGenerator.GenerateFromLayout(design, layout, seed, Content, wreckSigns: true);
                Count(w.Width, w.Height, w.Length, w.Get, ref failing, ref dead);
            }
        }

        Assert.True(dead >= 60, $"only {dead} dead lamps in the sample");
        Assert.InRange(failing / (double)dead, 0.08, 0.26);
    }

    /// <summary>Counts the failing lamps and every dead lamp (failing or "_off") of a wreck.</summary>
    private static void Count(int w, int h, int l, Func<int, int, int, ushort> get, ref int failing, ref int dead)
    {
        foreach (var (x, y, z) in Cells(w, h, l))
        {
            string key = KeyOf(get(x, y, z));
            if (FailingLamps.IsFailingKey(key))
            {
                failing++;
                dead++;
            }
            else if (CrystalNetRules.IsLightOffKey(key) && FailingLamps.LitKeys.Contains(CrystalNetRules.LightOnKey(key)))
            {
                dead++;
            }
        }
    }

    /// <summary>The emergency light of the ship decay reaches a failing lamp as it reaches a dead one: one beside a closed
    /// walkable room burns again, fully lit — the decay never leaves a relit lamp failing and never makes a lamp fail.</summary>
    [Fact]
    public void AnEmergencyLamp_IsNeverAFailingOne()
    {
        // The shipped human ships: the synthetic test hull has no closed walkable room its emergency light could reach.
        ushort red = Id("light_red"), warm = Id("strip_light_warm");
        int relit = 0;
        foreach (var t in Content.GiantShips.Where(s => !GiantShipGenerator.IsAlien(s)).OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            foreach (long seed in new long[] { 1, 2 })
            {
                var space = Space(t, seed, signs: true);
                var layout = DerelictGenerator.GenerateShip(space, seed, Content, alien: false).Layout;
                Assert.Equal((space.Width, space.Height, space.Length), (layout.Width, layout.Height, layout.Length));
                foreach (var (x, y, z) in Cells(layout.Width, layout.Height, layout.Length))
                {
                    ushort before = space.Get(x, y, z), now = layout.Get(x, y, z);
                    if (IsFailing(now))
                    {
                        Assert.Equal(before, now); // the decay keeps a failing lamp or ends it, never makes one
                    }

                    relit += IsFailing(before) && (now == red || now == warm) ? 1 : 0;
                }
            }

            if (relit > 0)
            {
                break;
            }
        }

        Assert.True(relit > 0, "no failing lamp burns again as an emergency light");
    }

    [Fact]
    public void Slime_LiesOnAboutEverySecondHumanWreck_AndOnEveryAlienOne_AndMoreOnTheAlien()
    {
        int humanWithSlime = 0, humanCells = 0, alienCells = 0;
        const int Seeds = 24;
        for (long seed = 1; seed <= Seeds; seed++)
        {
            int human = SlimeCells(Space(Human, seed, signs: true));
            int alien = SlimeCells(Space(Alien, seed, signs: true));
            humanWithSlime += human > 0 ? 1 : 0;
            humanCells += human;
            alienCells += alien;
            Assert.True(alien >= 40, $"seed {seed}: the alien wreck carries only {alien} cells of slime");
            Assert.True(human == 0 || human <= WreckSigns.HumanSlimeMin + WreckSigns.HumanSlimeSpread, $"seed {seed}: {human} cells");
            Assert.True(alien <= WreckSigns.AlienSlimeMin + WreckSigns.AlienSlimeSpread, $"seed {seed}: {alien} cells");
        }

        Assert.InRange(humanWithSlime, 6, 18);
        Assert.True(alienCells > 2 * humanCells, $"alien {alienCells} vs human {humanCells}");
    }

    private static int SlimeCells(GiantSpaceLayout s)
        => Cells(s.Width, s.Height, s.Length).Count(c => s.Get(c.X, c.Y, c.Z) == Slime);

    /// <summary>Every patch cell lies on a plain floor (no door, hatch, ladder, stair, bed, container, console or lamp), has free
    /// air above it, a block beside it, and keeps a cell's distance from every marker (chests, sounds, the doorways, the
    /// entrance) — on a planet and in space.</summary>
    [Fact]
    public void Slime_LiesOnlyOnPlainFloorsBesideAWall_AwayFromTheMarkers()
    {
        string[] forbidden = { "door", "hatch", "ladder", "stair", "bed", "crate", "chest", "console", "light", "lamp", "slime" };
        int seen = 0;
        foreach (long seed in new long[] { 1, 2, 3 })
        {
            var space = Space(Alien, seed, signs: true);
            var near = space.Markers.Select(m => m.LocalPos).Append(space.Entrance).ToList();
            seen += CheckSlime(space.Width, space.Height, space.Length, space.Get, near, forbidden, $"space/{seed}");
            var planet = Planet(Alien, seed, signs: true).Structure;
            seen += CheckSlime(planet.Width, planet.Height, planet.Length, planet.Get,
                planet.Markers.Select(m => m.LocalPos).ToList(), forbidden, $"planet/{seed}");
        }

        Assert.True(seen > 100, $"only {seen} cells of slime checked");
    }

    private static int CheckSlime(int w, int h, int l, Func<int, int, int, ushort> get, List<Vector3i> markers, string[] forbidden,
        string at)
    {
        int seen = 0;
        foreach (var (x, y, z) in Cells(w, h, l))
        {
            if (get(x, y, z) != Slime)
            {
                continue;
            }

            seen++;
            string floor = KeyOf(get(x, y - 1, z));
            Assert.True(floor.Length > 0 && !forbidden.Any(p => floor.Contains(p, StringComparison.Ordinal)), $"{at} ({x},{y},{z}): on '{floor}'");
            Assert.True(y + 1 >= h || get(x, y + 1, z) == 0 || !Content.BlockById(new BlockId(get(x, y + 1, z)))!.Solid,
                $"{at} ({x},{y},{z}): no head room");
            Assert.All(markers, m => Assert.False(Math.Abs(m.X - x) <= 1 && Math.Abs(m.Z - z) <= 1 && y - m.Y is >= -1 and <= 2,
                $"{at} ({x},{y},{z}): beside the marker at {m}"));
        }

        return seen;
    }

    [Fact]
    public void TheSigns_AreDeterministic_AndMatchThePins()
    {
        var cases = new List<(string, ulong)>();
        foreach (long seed in new long[] { 1, 20261218 })
        {
            foreach (var t in new[] { Human, Alien })
            {
                ulong planet = StructureGoldens.Landmark(Content, Planet(t, seed, signs: true));
                Assert.Equal(planet, StructureGoldens.Landmark(Content, Planet(t, seed, signs: true)));
                ulong space = SpaceHash(Space(t, seed, signs: true));
                Assert.Equal(space, SpaceHash(Space(t, seed, signs: true)));
                cases.Add(($"{t.Key}:planet:{seed}", planet));
                cases.Add(($"{t.Key}:space:{seed}", space));
            }
        }

        var (design, layout) = LayoutShips().First();
        var small = WreckGenerator.GenerateFromLayout(design, layout, 7, Content, wreckSigns: true);
        Assert.Equal(StructureGoldens.Wreck(Content, small),
            StructureGoldens.Wreck(Content, WreckGenerator.GenerateFromLayout(design, layout, 7, Content, wreckSigns: true)));
        cases.Add(($"small:{design.Key}:7", StructureGoldens.Wreck(Content, small)));

        StructureGoldens.AssertPinned("wreck signs (generation 56)", Pins, cases);
    }

    private static ulong SpaceHash(GiantSpaceLayout s)
    {
        var h = new StructureGoldenHash(Content);
        h.Add(s.Key).Add(s.IntactCells).Add(s.Entrance);
        h.Grid(s.Width, s.Height, s.Length, s.Get, s.GetModifier, s.GetShape);
        h.Add(s.Markers.Count);
        foreach (var m in s.Markers)
        {
            h.Add(m.Type).Add(m.LocalPos).Add(m.Data);
        }

        return h.Value;
    }

    /// <summary>The generation-56 pins (#4444, #4445). A change that moves one moves every wreck of a generation-56 world that
    /// stands — it needs its own generation gate, never an edit here.</summary>
    private static readonly Dictionary<string, string> Pins = new()
    {
        ["test_hulk:planet:1"] = "971012a03d7ad086",
        ["test_hulk:space:1"] = "9d5c69092c1c9512",
        ["test_squid:planet:1"] = "e21fde9c13690cd7",
        ["test_squid:space:1"] = "30983f1b80736834",
        ["test_hulk:planet:20261218"] = "675def41fd3fdc66",
        ["test_hulk:space:20261218"] = "11803ac8534a13fe",
        ["test_squid:planet:20261218"] = "2f06898a73c27640",
        ["test_squid:space:20261218"] = "d2d4b0a9b26c91b6",
        ["small:corvette:7"] = "525fbb9ccb30df16",
    };

    [Fact]
    public void TheFailingLamps_AreDeadLampsThatDropTheLamp_AndGiveADimSteadyLight()
    {
        Assert.Equal(5, Content.Blocks.Values.Count(b => FailingLamps.IsFailingKey(b.Key)));
        foreach (string lit in FailingLamps.LitKeys)
        {
            var failing = Content.GetBlock(FailingLamps.FailingKeyOf(lit))!;
            var off = Content.GetBlock(CrystalNetRules.LightOffKey(lit))!;
            Assert.Equal(lit, FailingLamps.LitKeyOf(failing.Key));
            Assert.Equal("building", failing.Category);
            Assert.Equal(off.Hardness, failing.Hardness);
            Assert.Equal(off.RequiredTool, failing.RequiredTool);
            Assert.Equal(off.MinToolTier, failing.MinToolTier);
            var drop = Assert.Single(failing.Drops);
            Assert.Equal(lit, drop.Item);
            Assert.Equal(1, drop.Count);
            Assert.Null(Content.GetItem(failing.Key)); // no item of its own: mining it gives the lamp
            Assert.Equal(lit, Content.GetItem(lit)!.PlacesBlock);

            int light = BlockLight.NaturalColorOf(failing), full = BlockLight.NaturalColorOf(Content.GetBlock(lit));
            Assert.NotEqual(0, light);
            Assert.Equal(BlockLight.DefaultRadius, BlockLight.RadiusOf(failing)); // a fixture, not a natural emitter
            for (int shift = 0; shift <= 16; shift += 8)
            {
                Assert.True(((light >> shift) & 0xFF) <= (((full >> shift) & 0xFF) / 2) + 1, $"{failing.Key}: not dim");
            }

            Assert.Equal(CrystalDeviceKind.None, CrystalNetRules.KindOf(failing)); // nothing switches it
        }
    }

    [Fact]
    public void Slime_IsTakenByHand_DropsItself_AndThreeMakeTwoPolymer()
    {
        var block = Content.GetBlock(WreckSigns.SlimeBlock)!;
        Assert.Equal(ToolKind.None, block.RequiredTool);
        var drop = Assert.Single(block.Drops);
        Assert.Equal(WreckSigns.SlimeBlock, drop.Item);
        Assert.Equal(1, drop.Count);
        Assert.NotEqual(0, BlockLight.NaturalColorOf(block)); // a faint glow
        Assert.True(BlockLight.RadiusOf(block) < BlockLight.DefaultRadius);

        var item = Content.GetItem(WreckSigns.SlimeBlock)!;
        Assert.Null(item.PlacesBlock);
        Assert.Equal("gel", item.LabCarrier);

        // The plain use needs no research; the cell culture of the bionics branch (#4534) takes slime too.
        var recipe = Content.Recipes.Values.Single(r => r.Outputs.Any(o => o.Item == "polymer") && r.Inputs.Any(i => i.Item == WreckSigns.SlimeBlock));
        Assert.Equal((WreckSigns.SlimeBlock, 3), (Assert.Single(recipe.Inputs).Item, recipe.Inputs[0].Count));
        Assert.Equal(("polymer", 2), (Assert.Single(recipe.Outputs).Item, recipe.Outputs[0].Count));
        Assert.Null(recipe.RequiredBlueprint);
    }

    private static IEnumerable<(ShipDefinition Design, ShipLayout Layout)> LayoutShips()
        => Content.Ships.Values.Where(s => !s.OpenCockpit && Content.GetShipLayout(s.Layout) is not null).OrderBy(s => s.Key, StringComparer.Ordinal)
            .Select(s => (s, Content.GetShipLayout(s.Layout)!));
}
