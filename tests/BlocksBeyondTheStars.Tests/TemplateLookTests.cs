// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>#4820: the look of one template as a list of cells (<see cref="TemplateLook"/>): what the editor shows and what a submission
/// is held against must be what the world lays.</summary>
public sealed class TemplateLookTests
{
    private static readonly GameContent Content = TestContent.Shared;
    private static readonly List<StructureTemplate> Modules = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    private readonly ITestOutputHelper _output;

    public TemplateLookTests(ITestOutputHelper output) => _output = output;

    private static IEnumerable<(StructureTemplate T, TemplateLookUse Use)> Shipped()
        => Content.StationTemplates.Select(t => (t, TemplateLook.UseOf(t, station: true, Content)))
            .Concat(Content.SettlementTemplates.Concat(Content.Landmarks).Concat(Content.CivilizationTemplates).Select(t => (t, TemplateLook.UseOf(t, station: false, Content))))
            .Where(s => s.Item2 != TemplateLookUse.None);

    private static List<TemplateLookCell> LookOf(StructureTemplate t, TemplateLookUse use)
        => TemplateLook.Cells(t, use, ModuleMaterials.ForSettlement(t.Tier, "stone", t.IsAlienStyle, Content), "stone", Content);

    [Fact]
    public void EveryKindOfTemplate_HasALook_AndReadingItChangesNoTemplate()
    {
        foreach (var kind in Shipped().GroupBy(s => s.Use))
        {
            int step = Math.Max(1, kind.Count() / 8);
            var sample = kind.Where((_, n) => n % step == 0).ToList();
            var before = sample.Select(s => string.Join("|", s.T.Cells.Select(c => $"{c.X},{c.Y},{c.Z},{c.Id},{c.Tint},{c.Shape}"))).ToList();
            var counts = sample.Select(s => LookOf(s.T, s.Use).Count).ToList();
            _output.WriteLine($"{kind.Key}: {kind.Count()} templates, look cells {string.Join(" ", sample.Select((s, n) => $"{s.T.Key}={counts[n]}"))}");
            // The whole settlements are built of logs, which take no form.
            Assert.True(kind.Key == TemplateLookUse.Settlement || counts.Exists(n => n > 0), $"{kind.Key}: no template gets a look");
            Assert.Equal(before, sample.Select(s => string.Join("|", s.T.Cells.Select(c => $"{c.X},{c.Y},{c.Z},{c.Id},{c.Tint},{c.Shape}"))).ToList());
        }

        Assert.Equal(6, Shipped().Select(s => s.Use).Distinct().Count());
    }

    [Fact]
    public void CellsOfAHandList_AreInTheLook()
    {
        int lists = 0;
        foreach (var (t, use) in Shipped().Where(s => Content.GetStructureTrim(s.T.Key) is { Cells.Count: > 0 }))
        {
            var look = LookOf(t, use).ToDictionary(c => (c.X, c.Y, c.Z));
            var listed = Content.GetStructureTrim(t.Key)!.Cells;
            int laid = listed.Count(c => look.TryGetValue((c.X, c.Y, c.Z), out var l) && l.Shape == c.PackedShape());
            Assert.True(laid == listed.Count, $"{t.Key}: {laid} of {listed.Count} listed cells");
            lists++;
        }

        Assert.True(lists >= 6, $"{lists} lists");
    }

    /// <summary>A module alone in the editor and the same module on its lot: the planned village lays its houses with the same rules.</summary>
    [Fact]
    public void ModuleAlone_WearsWhatItWearsOnItsLot()
    {
        int same = 0, all = 0, lots = 0;
        foreach (int seed in Enumerable.Range(1, 14))
        {
            var plan = SettlementPlanner.Plan(new SettlementPlanRequest
            {
                Tier = "village",
                Seed = seed,
                Kit = Content.KitByKey("village_grown_1")!,
                Pool = Modules,
                Revision = SettlementPlan.RevisionFor(WorldDescription.RefinedStructuresGeneration),
            });
            var village = SettlementPlanBaker.Bake(plan, "village", false, seed, "stone", Content, Modules, look: true);
            foreach (var lot in plan.Lots.Where(l => l.Module.Length > 0 && l.Turns == 0 && !l.Mirrored))
            {
                var module = SettlementPlanner.ModuleByKey(Modules, lot.Module)!;
                var look = LookOf(module, TemplateLook.UseOf(module, station: false, Content)).Where(c => c.Shape != 0).ToList();
                same += look.Count(c => village.InBounds(lot.X + c.X, lot.Y + c.Y, lot.Z + c.Z) && village.GetShape(lot.X + c.X, lot.Y + c.Y, lot.Z + c.Z) == c.Shape);
                all += look.Count;
                lots++;
            }
        }

        _output.WriteLine($"{same} of {all} look cells of {lots} modules stand on their lots too");
        Assert.True(lots >= 5 && all > 100 && same * 100 >= all * 85, $"{same} of {all} on {lots} lots");
    }
}
