// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4811: the refined look of space stations — cut hull edges, smooth domes, slim masts, round dishes, pipes and vents on
/// the roofs — on every kit, every whole template and the code-built ones: rooms, windows, wings and the dock stay as they were.</summary>
public sealed class StationLookTests
{
    private const int Before = WorldDescription.RefinedStructuresGeneration - 1;
    private const int Refined = WorldDescription.RefinedStructuresGeneration;

    private static readonly GameContent Content = TestContent.Shared;
    private static readonly string[] Tiers = { "small", "medium", "large", "huge", "colossal" };

    private readonly ITestOutputHelper _output;

    public StationLookTests(ITestOutputHelper output) => _output = output;

    private static StructureTemplate? Module(string key) => Content.TemplateByKey(StructureKit.KindStation, key);

    private static ushort Id(string key) => Content.GetBlock(key)!.NumericId.Value;

    private static List<(Vector3i Min, Vector3i Max)> Boxes(StationComposition composition)
        => composition.Modules.Select(m =>
        {
            var t = TemplateTransform.RotateY(Module(m.Key)!, m.Turns);
            return (new Vector3i(m.X, m.Y, m.Z), new Vector3i(m.X + t.Width - 1, m.Y + t.Height - 1, m.Z + t.Length - 1));
        }).ToList();

    public static TheoryData<string> TierNames()
    {
        var data = new TheoryData<string>();
        foreach (string tier in Tiers)
        {
            data.Add(tier);
        }

        return data;
    }

    /// <summary>Every kit of a size with five seeds; a kit with purposes takes its purpose and a colour, a classic one also each
    /// purpose in turn.</summary>
    private static IEnumerable<(string Name, StructureKit Kit, long Seed, string Purpose, int Colour)> Kits(string tier)
    {
        foreach (var kit in Content.StructureKits.Where(k => k.Kind == StructureKit.KindStation && k.Tier == tier))
        {
            var purposes = kit.Purposes.Count > 0 ? kit.Purposes : new List<string> { StationPurposes.None }.Concat(StationPurposes.All).ToList();
            for (long seed = 1; seed <= 5; seed++)
            {
                string purpose = purposes[(int)(seed - 1) % purposes.Count];
                yield return ($"{kit.Key}/{purpose}/{seed}", kit, seed, purpose, purpose.Length > 0 ? StationPurposes.ColourFor(seed) : 0);
            }
        }
    }

    [Theory]
    [MemberData(nameof(TierNames))]
    public void EveryKit_KeepsItsRoomsWindowsAndDock_AndItsReplayIsTheSame(string tier)
    {
        var wrong = new List<string>();
        foreach (var (name, kit, seed, purpose, colour) in Kits(tier))
        {
            var plain = StationKitComposer.Compose(kit, Module, seed, Content, out _, out string? failure, purpose, colour, Before);
            Assert.True(plain is not null, $"{name}: {failure}");
            var refined = StationKitComposer.Compose(kit, Module, seed, Content, out var composition, out _, purpose, colour, Refined)!;
            wrong.AddRange(Check(name, plain!, refined, Boxes(composition)));

            foreach (var (generation, first) in new[] { (Before, plain!), (Refined, refined) })
            {
                var again = StationKitComposer.Replay(composition, Module, Content, kit.Tier, out failure, generation);
                Assert.True(again is not null, $"{name}: {failure}");
                wrong.AddRange(StructureLookProof.Same(LookView.Of(first), LookView.Of(again!)).Select(w => $"{name} replayed at {generation}: {w}"));
            }
        }

        Assert.True(wrong.Count == 0, Sorted(wrong));
    }

    [Theory]
    [MemberData(nameof(TierNames))]
    public void EveryCodeBuiltStation_KeepsItsRoomsWindowsAndDock(string tier)
    {
        var wrong = new List<string>();
        for (long seed = 1; seed <= 8; seed++)
        {
            var plain = StationGenerator.Generate(tier, seed, Content, Before);
            var size = new Vector3i(plain.RoomW - 1, plain.RoomH - 1, plain.RoomL - 1);
            wrong.AddRange(Check($"{tier}/{seed}", plain, StationGenerator.Generate(tier, seed, Content, Refined), plain.Modules.Select(m => (m.Origin, m.Origin + size)).ToList()));
        }

        Assert.True(wrong.Count == 0, Sorted(wrong));
    }

    [Fact]
    public void EveryWholeTemplate_KeepsItsRoomsWindowsAndDock()
    {
        var templates = Content.StationTemplates.Where(t => !t.IsModule && !t.IsSource).ToList();
        Assert.True(templates.Count >= 4);
        var wrong = templates.SelectMany(t => Check(t.Key, StationGenerator.FromTemplate(t, Content, terrainGeneration: Before),
            StationGenerator.FromTemplate(t, Content, terrainGeneration: Refined), null)).ToList();
        Assert.True(wrong.Count == 0, Sorted(wrong));
    }

    /// <summary>The findings by kind: how often each, and two examples.</summary>
    private static string Sorted(List<string> wrong)
        => string.Join("\n", wrong.GroupBy(w => Regex.Replace(w[(w.IndexOf(':', StringComparison.Ordinal) + 1)..], @"-?[0-9]+(?:\.[0-9]+)?", "#", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1)))
            .Select(g => $"{g.Count()} x {string.Join(" | ", g.Take(2))}"));

    /// <summary>All proofs of the look, and what only a station has: windows, wings, the mouth and the flown hull. <paramref name="rooms"/>:
    /// the boxes of its modules, null = the whole box is one.</summary>
    private static IEnumerable<string> Check(string name, StationStructure plain, StationStructure refined, List<(Vector3i Min, Vector3i Max)>? rooms)
    {
        var (before, after) = (LookView.Of(plain), LookView.Of(refined));
        var wrong = StructureLookProof.All(before, after, LookProfiles.Station, minimum: 40);
        wrong.AddRange(WindowsStay(plain, refined, rooms));
        var (dock, now) = (StationHull.FindDock(plain, Content), StationHull.FindDock(refined, Content));
        if ((dock.X, dock.Y, dock.Z, dock.OutX, dock.OutZ, dock.IsMouth) != (now.X, now.Y, now.Z, now.OutX, now.OutZ, now.IsMouth))
        {
            wrong.Add($"the dock moved from ({dock.X}, {dock.Y}, {dock.Z}) to ({now.X}, {now.Y}, {now.Z})");
        }

        int cells = StationHull.VisibleCells(plain, Content).Count, flown = StationHull.VisibleCells(refined, Content).Count;
        if (flown > Math.Max(cells * 1.05, cells + 40)) // a cut dome counts as see-through, so the roof in its hollow is flown too
        {
            wrong.Add($"the flown hull grows from {cells} to {flown} cells");
        }

        return wrong.Select(w => $"{name}: {w}");
    }

    /// <summary>No pane of a room's window and no energy field changes or gets something put before it, and nothing new stands in the way
    /// a ship takes to a mouth. The panes of a dome may take a form: they lie outside every room.</summary>
    private static IEnumerable<string> WindowsStay(StationStructure plain, StationStructure refined, List<(Vector3i Min, Vector3i Max)>? rooms)
    {
        ushort glass = Id("glass"), field = Id("force_field");
        bool InRoom(int x, int y, int z) => rooms is null || rooms.Exists(r => x >= r.Min.X && x <= r.Max.X && y >= r.Min.Y && y <= r.Max.Y && z >= r.Min.Z && z <= r.Max.Z);
        for (int x = 0; x < plain.Width; x++)
            for (int y = 0; y < plain.Height; y++)
                for (int z = 0; z < plain.Length; z++)
                {
                    ushort block = plain.Get(x, y, z);
                    if (block != glass && block != field)
                    {
                        continue;
                    }

                    if (refined.GetShape(x, y, z) != plain.GetShape(x, y, z) && (block == field || InRoom(x, y, z)))
                    {
                        yield return $"the pane at ({x}, {y}, {z}) changed its form";
                    }

                    foreach (var side in HullEdgeForms.Sides)
                    {
                        var p = new Vector3i(x, y, z) + side;
                        for (int far = 1; plain.InBounds(p.X, p.Y, p.Z) && plain.Get(p.X, p.Y, p.Z) == 0 && far <= (block == field ? 128 : 1); far++, p += side)
                        {
                            if (refined.Get(p.X, p.Y, p.Z) != 0)
                            {
                                yield return $"({p.X}, {p.Y}, {p.Z}) now hides the pane at ({x}, {y}, {z})";
                            }
                        }
                    }
                }
    }

    [Fact]
    public void APieceOutside_TakesTheFormOfWhatItIs()
    {
        ushort carbon = Id("carbon"), iron = Id("iron_wall");
        var kit = Content.StructureKits.First(k => k.Kind == StructureKit.KindStation && k.Tier == "large" && k.Purposes.Contains(StationPurposes.Research));
        var s = StationKitComposer.Compose(kit, Module, 3, Content, out var composition, out _, StationPurposes.Research, 0x3D7EBF, Refined)!;
        Assert.True(composition.PurposeParts > 0);
        var forms = Cells(s).GroupBy(c => (c.Block, (BlockShape)ShapeCode.ShapeOf(c.Shape))).ToDictionary(g => g.Key, g => g.Count());
        Assert.True(forms.GetValueOrDefault((carbon, BlockShape.Post)) >= 3, "the masts and the dish's post are slim");
        Assert.True(forms.GetValueOrDefault((Id("glass"), BlockShape.Ramp)) + forms.GetValueOrDefault((iron, BlockShape.Ramp)) > 20);
        Assert.True(forms.GetValueOrDefault((iron, BlockShape.HullVent)) > 0, "a vent on a roof");

        // The wings keep their thin edge.
        Assert.DoesNotContain(forms.Keys, k => k.Block == carbon && k.Item2 is not (BlockShape.Cube or BlockShape.Post));
    }

    [Fact]
    public void AStationWithoutAColour_HasADarkBelly_OneWithAColourKeepsIt()
    {
        var kit = Content.StructureKits.First(k => k.Kind == StructureKit.KindStation && k.Tier == "small" && k.Purposes.Count == 0);
        int Dyed(string purpose, int colour, int generation, int dye)
            => StationKitComposer.Compose(kit, Module, 2, Content, out _, out _, purpose, colour, generation)!.ToGrid().Mods.Values.Count(m => m.Tint == dye);

        Assert.Equal(0, Dyed(StationPurposes.None, 0, Before, StationTrim.BellyDye));
        Assert.True(Dyed(StationPurposes.None, 0, Refined, StationTrim.BellyDye) > 20);
        const int Blue = 0x3D7EBF;
        int band = Dyed(StationPurposes.Trade, Blue, Before, Blue);
        Assert.True(band > 20);
        Assert.Equal(band, Dyed(StationPurposes.Trade, Blue, Refined, Blue));
    }

    [Fact]
    public void TheWrecks_StayPlain()
    {
        for (long seed = 1; seed <= 3; seed++)
        {
            var one = BetaStationGenerator.Generate(seed, Content);
            Assert.DoesNotContain(Cells(one), c => (BlockShape)ShapeCode.ShapeOf(c.Shape) is BlockShape.CornerRamp or BlockShape.HullVent or BlockShape.PipeRun);
        }
    }

    private static IEnumerable<(Vector3i At, ushort Block, int Shape)> Cells(StationStructure s)
    {
        for (int x = 0; x < s.Width; x++)
            for (int y = 0; y < s.Height; y++)
                for (int z = 0; z < s.Length; z++)
                {
                    if (s.Get(x, y, z) != 0)
                    {
                        yield return (new Vector3i(x, y, z), s.Get(x, y, z), s.GetShape(x, y, z));
                    }
                }
    }

    /// <summary>Writes how much look every station carries, the poorest first: a list to read, with a floor under it.</summary>
    [Fact]
    public void EveryStation_CarriesEnoughOfTheLook()
    {
        var rows = new List<(string Kind, string Name, int Look, int Added, int Outer, int Drop)>();
        void Add(string kind, string name, StationStructure plain, StationStructure refined)
        {
            var (before, after) = (LookView.Of(plain), LookView.Of(refined));
            var changed = StructureLookProof.Changed(before, after);
            int planned = StructureLook.Plan(before.Grid, before.Markers, Content, Unlimited, LookGround.Free, 1).Cells.Count;
            rows.Add((kind, name, changed.Count, changed.Count(i => before.Grid.Blocks[i] == 0), StructureLookProof.OuterCells(before), planned));
        }

        foreach (var (name, kit, seed, purpose, colour) in Tiers.SelectMany(Kits).Where(k => k.Seed <= 2))
        {
            Add("kit " + kit.Tier, name, StationKitComposer.Compose(kit, Module, seed, Content, out _, out _, purpose, colour, Before)!,
                StationKitComposer.Compose(kit, Module, seed, Content, out _, out _, purpose, colour, Refined)!);
        }

        foreach (string tier in Tiers)
        {
            Add("code", "code " + tier, StationGenerator.Generate(tier, 1, Content, Before), StationGenerator.Generate(tier, 1, Content, Refined));
        }

        foreach (var t in Content.StationTemplates.Where(t => !t.IsModule && !t.IsSource))
        {
            Add("template", t.Key, StationGenerator.FromTemplate(t, Content, terrainGeneration: Before), StationGenerator.FromTemplate(t, Content, terrainGeneration: Refined));
        }

        foreach (var kind in rows.GroupBy(r => r.Kind))
        {
            var sorted = kind.OrderBy(r => r.Look).ToList();
            _output.WriteLine($"{kind.Key}: {sorted.Count} stations, cells {sorted[0].Look} / {sorted[sorted.Count / 2].Look} / {sorted[^1].Look}, added at most {sorted.Max(r => r.Added)}, unlimited edges at most {sorted.Max(r => r.Drop)}");
        }

        foreach (var r in rows.OrderBy(r => r.Look / (double)r.Outer).Take(10))
        {
            _output.WriteLine($"poor: {r.Name}: {r.Look} of {r.Outer} outer cells, {r.Added} added");
        }

        Assert.All(rows, r => Assert.True(r.Look >= r.Outer * 0.08, $"{r.Name}: {r.Look} cells of the look on {r.Outer} outer cells"));
    }

    private static readonly LookProfile Unlimited = new()
    {
        RoofEdges = true,
        UnderSides = true,
        UprightEdges = true,
        MarkerRing = 0,
        EntranceRing = 0,
        ExtraBlocks = LookProfiles.Station.ExtraBlocks,
        NeverBlocks = LookProfiles.Station.NeverBlocks,
        MaxCells = int.MaxValue,
        MaxPerChunk = int.MaxValue,
    };
}
