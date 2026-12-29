// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Tests;

/// <summary>The parts of a city one by one, as its generators set them: a module on its lot, a district without its neighbours.</summary>
internal static class CityScenes
{
    private const int Margin = 4;

    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>The colours of a metropolis of Earth.</summary>
    public static readonly Dictionary<string, string> Paris = new()
    {
        ["wall"] = "concrete#F0E2C0",
        ["accent"] = "glass#A9C2E0",
        ["roof"] = "metal_panel#4C6684",
        ["floor"] = "steel_floor",
        ["path"] = "concrete#CFC6B0",
    };

    public static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    /// <summary>The districts of the G.D.S. city and of Earth's metropolises; the buried ones are ruins.</summary>
    public static IEnumerable<StructureTemplate> Districts => Pool.Where(t => t.Tier == StructureRoles.MetropolisTier && !t.Key.StartsWith("gds_ruin", StringComparison.Ordinal));

    /// <summary>One module on its lot beside a street, as a planned city bakes it.</summary>
    public static SettlementStructure Lot(string key, string surface, long seed, bool look, bool mirrored = false, int turn = 0)
    {
        var m = Pool.First(t => t.Key == key);
        int turns = (SettlementPlanBuilder.TurnsBetween(SettlementPlanBuilder.FrontDoor(m).Side, 0) + turn) & 3;
        var (w, l) = (turns & 1) == 1 ? (m.Length, m.Width) : (m.Width, m.Length);
        var plan = new SettlementPlan(w + (2 * Margin), l + (3 * Margin))
        {
            Revision = SettlementPlan.RefinedRevision,
            Colour = 0xC8553D,
            Dressing = StructureKit.DressingDefault,
            PlazaX = 1,
            PlazaZ = 1,
        };
        for (int x = 0; x < plan.Width; x++)
            for (int z = 0; z < plan.Length; z++)
            {
                bool lot = x >= Margin && x < Margin + w && z > Margin && z <= Margin + l;
                plan.Set(x, z, lot ? SettlementPlan.LotColumn : z < Margin ? SettlementPlan.Lane : SettlementPlan.Yard, 0);
            }

        plan.Lots.Add(new PlanLot { Module = key, Function = m.Function, X = Margin, Z = Margin + 1, Turns = turns, W = w, L = l, Mirrored = mirrored });
        while (SettlementPlanner.IsAlien(seed) != m.IsAlienStyle)
        {
            seed++;
        }

        return SettlementPlanBaker.Bake(plan, "city", ruined: false, seed, surface, Content, Pool, look: look);
    }

    public static SettlementStructure District(string key, long seed, bool look)
    {
        var m = Pool.First(t => t.Key == key);
        string letter = m.Function switch
        {
            StructureRoles.CityMarket => "M",
            StructureRoles.CityHall => "H",
            StructureRoles.CityGarden => "G",
            StructureRoles.CityTower => "T",
            StructureRoles.CityPlaza => "P",
            StructureRoles.CityQuay => "Q",
            _ => "R",
        };
        var layout = new CityLayoutSpec(1, m.Width, 4, m.Height + 2, new[] { letter });
        var materials = key.StartsWith("earth", StringComparison.Ordinal) ? ModuleMaterials.FromPalette(Content, Paris) : null;
        return CityGenerator.Generate(seed, Content, Array.Empty<CityGenerator.OpenZone>(), composition: new List<string> { key }, layout: layout,
            kitModules: Pool, terrainGeneration: 63, materials: materials, look: look);
    }
}
