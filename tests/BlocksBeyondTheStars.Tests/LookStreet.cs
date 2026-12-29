// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.Tests;

/// <summary>One module on its lot beside a street, as a planned settlement of its tier bakes it.</summary>
internal static class LookStreet
{
    private const int Margin = 4;
    private const int Colour = 0xC8553D;

    private static readonly GameContent Content = TestContent.Shared;

    /// <summary>The modules a settlement of a tier below the metropolis is built of.</summary>
    public static readonly List<StructureTemplate> Pool = Content.SettlementTemplates.Where(t => t.IsModule).ToList();

    /// <summary>The first seed from <paramref name="from"/> on whose settlement has these inhabitants and builds its walls of the given one
    /// of the three materials (0 = the ground's own block, 1 = planks, 2 = stone).</summary>
    public static long Seed(bool alien, int wall, long from = 1)
    {
        while (SettlementPlanner.IsAlien(from) != alien || Shared.World.StableHashing.Index("settlement:wall", from, 3) != wall)
        {
            from++;
        }

        return from;
    }

    /// <summary>The houses side by side, <paramref name="gap"/> free columns between them, doors to the street.</summary>
    public static SettlementStructure Bake(string tier, string surface, long seed, bool look, bool mirrored, int turn, int gap, params string[] modules)
    {
        var houses = modules.Select(k => Pool.First(t => t.Key == k)).ToList();
        int Turns(StructureTemplate m) => (SettlementPlanBuilder.TurnsBetween(SettlementPlanBuilder.FrontDoor(m).Side, 0) + turn) & 3;
        (int W, int L) Size(StructureTemplate m) => (Turns(m) & 1) == 1 ? (m.Length, m.Width) : (m.Width, m.Length);
        int width = houses.Sum(m => Size(m).W + gap) - gap + (2 * Margin), length = houses.Max(m => Size(m).L) + (3 * Margin);
        var plan = new SettlementPlan(width, length)
        {
            Revision = SettlementPlan.RefinedRevision,
            Colour = Colour,
            Dressing = StructureKit.DressingDefault,
            PlazaX = 1,
            PlazaZ = 1,
        };
        for (int x = 0; x < width; x++)
            for (int z = 0; z < length; z++)
            {
                plan.Set(x, z, z < Margin ? SettlementPlan.Lane : SettlementPlan.Yard, 0);
            }

        int at = Margin;
        foreach (var m in houses)
        {
            var (w, l) = Size(m);
            plan.Lots.Add(new PlanLot { Module = m.Key, Function = m.Function, X = at, Z = Margin + 1, Turns = Turns(m), W = w, L = l, Mirrored = mirrored });
            for (int x = at; x < at + w; x++)
                for (int z = Margin + 1; z < Margin + 1 + l; z++)
                {
                    plan.Set(x, z, SettlementPlan.LotColumn, 0);
                }

            at += w + gap;
        }

        return SettlementPlanBaker.Bake(plan, tier, ruined: false, seed, surface, Content, Pool, look: look);
    }
}
