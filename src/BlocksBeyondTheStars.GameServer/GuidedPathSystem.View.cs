// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;

namespace BlocksBeyondTheStars.GameServer;

internal sealed partial class GuidedPathMemory
{
    /// <summary>The view of the last look, and how many blueprints the player knew then.</summary>
    public GuidedView? View { get; set; }

    public int ViewBlueprints { get; set; }
}

/// <summary>What leads to a guided player's targets (#4871), for VEGA's hints and the next goal.</summary>
internal sealed partial class GuidedPathSystem
{
    /// <summary>Built again only when the running steps' targets, the section or the known blueprints changed: it is asked every
    /// second.</summary>
    public GuidedView? ViewOf(PlayerSession s)
    {
        var path = s.Story.Path;
        if (!GuidedFor(s))
        {
            path.View = null;
            return null;
        }

        var running = _host.RunningTargetsOf(s);
        string section = SectionOf(s);
        int known = s.State.UnlockedBlueprints.Count; // blueprints are never taken away
        if (path.View is { } view && path.ViewBlueprints == known && view.Section == section
            && view.Running == running.Count && view.Targets.Take(view.Running).SequenceEqual(running))
        {
            return view;
        }

        path.ViewBlueprints = known;
        return path.View = BuildView(s, section, running);
    }

    private GuidedView BuildView(PlayerSession s, string section, IReadOnlyList<GuidedTarget> running)
    {
        var targets = new List<GuidedTarget>(running);
        foreach (string gear in Path.Sections.Find(x => x.Id == section)?.Gear ?? new List<string>())
        {
            string target = _content.PathPlanner.TargetOf(gear) ?? PathTargets.Research(gear);
            if (!targets.Exists(t => t.Target == target))
            {
                targets.Add(new GuidedTarget(target, gear, 1));
            }
        }

        var blueprints = new Dictionary<string, int>(StringComparer.Ordinal);
        var recipes = new Dictionary<string, int>(StringComparer.Ordinal);
        var materials = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var target in targets)
        {
            if (RecipeOf(target) is { } own)
            {
                recipes.TryAdd(own.Key, recipes.Count);
            }

            foreach (var way in WaysTo(s, target))
            {
                if (PathTargets.Parse(way.Target) is (PathTargetKind.Research, var blueprint))
                {
                    blueprints.TryAdd(blueprint, blueprints.Count);
                }

                var plan = PlanOf(way);
                foreach (var part in plan.Parts.Where(p => p.Kind != PathPartKind.Target))
                {
                    recipes.TryAdd(part.Key, recipes.Count);
                    materials.TryAdd(part.Item, target.Target);
                }

                foreach (var material in plan.Materials)
                {
                    materials.TryAdd(material.Item, target.Target);
                }
            }
        }

        return new GuidedView
        {
            Section = section,
            Running = running.Count,
            Targets = targets,
            Blueprints = blueprints,
            Recipes = recipes,
            Materials = materials,
        };
    }

    /// <summary>What has to be done for a target, in order: the blueprints the player lacks, the gear it is made from (the first
    /// tank for the second), then the target itself. <paramref name="have"/> null = as if the player had nothing.</summary>
    internal IReadOnlyList<GuidedTarget> WaysTo(PlayerSession s, GuidedTarget target, Func<ItemAmount, int>? have = null)
    {
        var ways = new List<GuidedTarget>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var gear in PlanOf(target, have).Parts.Where(p => p.Kind == PathPartKind.Gear && p.Missing > 0))
        {
            string? blueprint = _content.GetRecipe(gear.Key)?.RequiredBlueprint;
            AddResearch(blueprint);
            ways.Add(new GuidedTarget(PathTargets.Item(gear.Item), blueprint, gear.Missing));
        }

        AddResearch(target.Blueprint ?? BlueprintOf(target.Target));
        if (!ways.Exists(w => w.Target == target.Target))
        {
            ways.Add(target);
        }

        return ways;

        void AddResearch(string? key)
        {
            if (string.IsNullOrEmpty(key) || s.State.UnlockedBlueprints.Contains(key) || !seen.Add(key) || _content.GetBlueprint(key) is not { } bp)
            {
                return;
            }

            bp.Prerequisites.ForEach(AddResearch);
            ways.Add(new GuidedTarget(PathTargets.Research(key), key, 1));
        }
    }

    /// <summary>The plan of a target. A target counts the runs of a recipe, the planner counts pieces.</summary>
    internal GuidedPlan PlanOf(GuidedTarget target, Func<ItemAmount, int>? have = null)
    {
        int pieces = Math.Max(1, target.Count);
        if (PathTargets.Parse(target.Target) is (PathTargetKind.Craft, var key) && _content.GetRecipe(key) is { Outputs.Count: > 0 } recipe)
        {
            pieces *= Math.Max(1, (recipe.Outputs.Find(o => o.Item == key) ?? recipe.Outputs[0]).Count);
        }

        return _content.PathPlanner.ForTarget(target.Target, pieces, have);
    }

    /// <summary>The recipe that makes the target itself; null for a module, a ship, a blueprint or something that is found.</summary>
    internal RecipeDefinition? RecipeOf(GuidedTarget target) => PathTargets.Parse(target.Target) switch
    {
        (PathTargetKind.Craft, var key) => _content.GetRecipe(key),
        (PathTargetKind.Item, var key) => _content.PathPlanner.RecipeFor(key),
        _ => null,
    };

    private string? BlueprintOf(string target) => PathTargets.Parse(target) switch
    {
        (PathTargetKind.Module, var key) => _content.GetShipModule(key)?.RequiredBlueprint,
        (PathTargetKind.Ship, var key) => _content.GetShip(key)?.RequiredBlueprint,
        (PathTargetKind.Research, var key) => key,
        _ => RecipeOf(new GuidedTarget(target, null, 1))?.RequiredBlueprint,
    };
}
