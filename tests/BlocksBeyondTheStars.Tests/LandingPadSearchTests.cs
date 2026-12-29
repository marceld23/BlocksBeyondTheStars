// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.GameServer;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using LandingPad = BlocksBeyondTheStars.GameServer.GameServer.LandingPad;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4789: the landing pad search runs one candidate at a time. Ships, bases and saves stand where the pads are, so it must find
/// exactly the pads it always found — here against pad sets written down before the search was cut into steps.
/// </summary>
public sealed class LandingPadSearchTests
{
    private static WorldGenerator Generator(long seed, int generation, int circumference, string locationId)
    {
        var generator = new WorldGenerator(seed, TestContent.Shared);
        generator.SetContinentsEnabled(generation >= 1);
        generator.SetLavaCoreVolcanoes(generation >= 1);
        generator.SetTerrainGeneration(generation);
        generator.SetWorldMode(circumference, false, null, locationId);
        return generator;
    }

    /// <summary>"x,z,y" of every pad, then w + depth = wet, i = islet, c = classic, m = molten, b = basalt islet, d = deck.</summary>
    private static string Text(IReadOnlyList<LandingPad> pads)
    {
        for (int i = 0; i < pads.Count; i++)
        {
            Assert.Equal(i, pads[i].Index);
            Assert.Equal(8, pads[i].Radius);
            Assert.False(pads[i].BasePad || pads[i].FreeSpot);
            Assert.True(pads[i].Wet || pads[i].Depth == 0);
        }

        return string.Join(" ", pads.Select(p => $"{p.CenterX},{p.CenterZ},{p.CenterY}" + (p.Wet ? "w" + p.Depth : "") + (p.Islet ? "i" : "")
            + (p.Classic ? "c" : "") + (p.Molten ? "m" : "") + (p.LavaIslet ? "b" : "") + (p.Deck ? "d" : "")));
    }

    /// <summary>One search among several that take turns, step by step.</summary>
    private sealed class Turn
    {
        private readonly IEnumerator<float> _walk;
        private float _share;

        public Turn(long seed, string key, int generation)
        {
            (Seed, Key, Generation) = (seed, key, generation);
            _walk = NewSearch().SearchInSlices(TestContent.Shared.GetPlanet(key)!, Location, Circumference, Count, Pads).GetEnumerator();
        }

        private const int Circumference = 800;
        private const int Count = 4;

        public long Seed { get; }

        public string Key { get; }

        public int Generation { get; }

        public List<LandingPad> Pads { get; } = new();

        private string Location => "turn-" + Key;

        private LandingPadSearch NewSearch() => new(Generator(Seed, Generation, Circumference, Location));

        public bool Step()
        {
            if (!_walk.MoveNext())
            {
                Assert.Equal(1f, _share);
                Assert.Equal(Count, Pads.Count);
                return false;
            }

            Assert.InRange(_walk.Current, _share, 1f); // it never falls
            _share = _walk.Current;
            return true;
        }

        public string AtOnce() => Text(NewSearch().Search(TestContent.Shared.GetPlanet(Key)!, Location, Circumference, Count));
    }

    /// <summary>Several bodies' searches take turns, as when one pilot's body goes before another's; each finds what it finds alone.</summary>
    private static void AssertTurnsEqualAtOnce(List<Turn> searches)
    {
        var open = new List<Turn>(searches);
        while (open.Count > 0)
        {
            open.RemoveAll(s => !s.Step());
        }

        Assert.All(searches, s => Assert.Equal($"{s.Key} g{s.Generation}: {s.AtOnce()}", $"{s.Key} g{s.Generation}: {Text(s.Pads)}"));
    }

    [Fact]
    public void SliceBySlice_EqualsAtOnce()
        => AssertTurnsEqualAtOnce(new[]
        {
            "rocky", "ocean", "lava", "ashen", "karst", "desert", "ice", "glacier", "jungle", "swamp", "highland", "tablelands", "skylands",
            "sand_sea", "gas_giant", "archipelago", "icecap", "asteroid", "sol_mars", "arena_nigra",
        }.Select(key => new Turn(478970, key, WorldDescription.CurrentTerrainGeneration)).ToList());

    [Fact]
    public void SliceBySlice_EqualsAtOnce_InOldSaves()
        => AssertTurnsEqualAtOnce(new[] { 0, 1, 2, 7, 8 }
            .SelectMany(generation => new[] { "ocean", "lava", "karst", "varied" }.Select(key => new Turn(478980 + generation, key, generation))).ToList());

    /// <summary>The classic march with its islets, seabed shafts and lava pads; the ring search on a lava world of generation 2; one that
    /// moves pads far for green ground; shallow water; today's islets; the decks of a gas giant.</summary>
    [Theory]
    [InlineData(90210, "ocean", 0, 1200, "0,0,105ic 150,112,105ic 300,-54,105ic 450,215,103c 600,49,105ic 750,-118,40w63cm 873,152,103c 1050,-15,105ic")]
    [InlineData(90212, "lava", 2, 1200,
        "9,-6,56 97,207,61m 221,50,81 222,-108,77 421,126,83m 434,22,64m 579,-189,138 712,59,93 800,-83,56 882,216,57 994,13,59 1097,-153,75")]
    [InlineData(90217, "karst", 7, 1200,
        "177,-150,65 193,-148,57 270,157,53 299,-129,53 303,152,63 443,-14,54 514,-166,57 579,52,72 682,-60,51 654,218,58 719,-98,49 903,-91,60 1136,-1,80 49,-156,60")]
    [InlineData(90218, "ocean", 8, 1200, "246,186,71 120,-150,59w8 246,186,71 246,184,71 453,20,73 705,26,71 705,27,71 705,27,71 705,25,71 1080,-174,61w6")]
    [InlineData(4711, "ocean", 63, 1600,
        "81,219,125 79,217,125 266,-285,90i 550,217,104 533,-142,90i 552,219,104 551,218,103 933,-230,90i 1231,226,88 1200,-87,90i 1252,232,89 79,219,125")]
    [InlineData(4711, "gas_giant", 63, 1600, "1597,-3,50id 200,-201,50id 400,175,50id 582,-72,50id 797,-286,50id 1000,86,50id 1200,-146,50id 1400,230,50id")]
    public void EveryExitIsKept(long seed, string key, int generation, int circumference, string expected)
    {
        string locationId = $"s1-{key}-{generation}"; // part of the terrain's seed: the pads below belong to exactly this id
        var search = new LandingPadSearch(Generator(seed, generation, circumference, locationId));
        int count = expected.Split(' ').Length;
        Assert.Equal(expected, Text(search.Search(TestContent.Shared.GetPlanet(key)!, locationId, circumference, count)));
    }
}
