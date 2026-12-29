// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;
using Xunit;
using Xunit.Abstractions;

namespace BlocksBeyondTheStars.Tests;

/// <summary>
/// #4806: the rules on every shipped settlement module, with the proofs, and what the largest building costs. The profile here is a
/// house with everything a street may show, not the one the game uses: the rules must hold whatever a family of buildings switches on.
/// </summary>
public sealed class StructureLookModuleTests
{
    private static readonly GameContent Content = TestContent.Shared;

    private static readonly LookProfile House = new()
    {
        RoofEdges = true,
        ThinRims = true,
        PlainRimShare = 0.35,
        FillSteps = true,
        HollowRoofs = true,
        HouseRuns = true,
        Awnings = true,
        Battlements = true,
        Sills = true,
        Bands = true,
        Canopies = true,
        MaxCells = 100_000,
        MaxAdded = 100_000,
    };

    private readonly ITestOutputHelper _output;

    public StructureLookModuleTests(ITestOutputHelper output) => _output = output;

    private static LookView Plain(StructureTemplate t, string surface)
    {
        var materials = t.Tier == StructureRoles.MetropolisTier ? ModuleMaterials.ForCity(Content)
            : ModuleMaterials.ForSettlement(t.Tier, surface, t.IsAlienStyle, Content);
        return LookView.Of(SettlementGenerator.FromTemplate(t, Content, materials, new TemplateStamp { TerrainGeneration = 0, Surface = surface }));
    }

    [Theory]
    [InlineData("grass")]
    [InlineData("ice")]
    public void EveryModule_PassesTheProofs(string surface)
    {
        var watch = Stopwatch.StartNew();
        var plan = new Stopwatch();
        var wrong = new List<string>();
        int modules = 0, cells = 0;
        foreach (var t in Content.SettlementTemplates.Where(t => t.IsModule))
        {
            var before = Plain(t, surface);
            var after = before with { Grid = VoxelGrid.CopyOf(before.Grid.W, before.Grid.H, before.Grid.L, before.Grid.Blocks, before.Grid.Mods, before.Grid.Shapes) };
            plan.Start();
            cells += StructureLook.Apply(after.Grid, after.Markers, Content, House, after.Ground, seed: 3);
            plan.Stop();
            wrong.AddRange(StructureLookProof.All(before, after, House).Concat(StructureLookProof.TurnsAndMirrors(before, House, 3)).Select(w => $"{t.Key}: {w}"));
            modules++;
        }

        _output.WriteLine($"{modules} modules on {surface}: {cells} cells, planned in {plan.ElapsedMilliseconds} ms, with all proofs {watch.ElapsedMilliseconds} ms");
        _output.WriteLine(string.Join("\n", wrong));
        Assert.True(wrong.Count == 0, $"{wrong.Count} findings, first: " + string.Join("\n", wrong.Take(40)));
    }

    /// <summary>The largest landmark in cells of its box: planning goes over what stands, not over the box.</summary>
    [Fact]
    public void LargestLandmark_IsPlannedQuickly()
    {
        var giants = Content.Landmarks.OrderByDescending(t => (long)t.Width * t.Height * t.Length).Take(3).ToList();
        foreach (var t in giants)
        {
            var layout = LandmarkGenerator.Build(t, 5, 0, Content, "grass", null, LandmarkGenerator.RuinRevision);
            var v = LookView.Of(layout.Structure, LookGround.Row(layout.GroundRow));
            StructureLook.Plan(v.Grid, v.Markers, Content, House, v.Ground, 3); // warm
            var watch = Stopwatch.StartNew();
            var plan = StructureLook.Plan(v.Grid, v.Markers, Content, House, v.Ground, 3);
            long ms = watch.ElapsedMilliseconds;
            _output.WriteLine($"{t.Key}: box {v.Grid.Blocks.Length}, blocks {v.Grid.Blocks.Count(b => b != 0)}, look {plan.Cells.Count}, {ms} ms");
            Assert.InRange(ms, 0, 5000); // a guard against walking the box per cell; the measured time is in the output
        }
    }
}
