// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>A reason for a heart of growth forms to stand where it stands (terrain generation 62).</summary>
public enum GrowthPlace
{
    /// <summary>Nothing special near: the middle of the plant group.</summary>
    Open = 0,

    /// <summary>Bare rock underfoot.</summary>
    Rock,

    /// <summary>The foot of a wall or a step of two blocks and more.</summary>
    Wall,

    /// <summary>The bank of a sea, a lake or a river.</summary>
    Shore,

    /// <summary>The edge of lava.</summary>
    Lava,

    /// <summary>The foot of a tree.</summary>
    Tree,
}

/// <summary>
/// What grows in big bundles, where and how much (terrain generation 62, <c>data/growth.json</c>, docs/developer/WORLD_GENERATION.md
/// "Generation 62"). A plant group of the flora groups (generation 48) may get a heart: a few bundles of one growth form
/// (<see cref="World.GrowthForms"/>) in its middle, with some of a second form at the rim. The two vines belong to no group: one
/// hangs in curtains before walls, the other under tree crowns. The table is part of the world a save was created with: once a
/// release has shipped it, a change moves the plants of existing worlds and needs a new generation.
/// </summary>
public sealed class GrowthTable
{
    /// <summary>The share of the plant groups that get a heart, for a world that names no share of its own.</summary>
    public double Hearts { get; set; }

    /// <summary>The share of a group's small plants that always stay, whatever the bundles cost — the low rim of the heart.</summary>
    public double SmallPlantsKept { get; set; }

    public List<GrowthFormRow> Forms { get; set; } = new();

    public List<GrowthWorld> Worlds { get; set; } = new();
}

/// <summary>How the hearts of one growth form look and where they like to stand. Of a vine only the block and the numbers count:
/// how many columns wide a curtain is, how many strands a crown bears.</summary>
public sealed class GrowthFormRow
{
    /// <summary>The block key of the form.</summary>
    public string Block { get; set; } = string.Empty;

    /// <summary>The fewest and the most bundles of the form in one heart, one curtain, one crown.</summary>
    public int Min { get; set; } = 1;

    public int Max { get; set; } = 1;

    /// <summary>The form at the rim of the heart (empty = none) and how many bundles of it.</summary>
    public string Rim { get; set; } = string.Empty;

    public int RimMin { get; set; }

    public int RimMax { get; set; }

    /// <summary>How many blocks the heart may leave the middle of its group to lean on something: 0, 3 or 6.</summary>
    public int Search { get; set; }

    /// <summary>How much the form likes each <see cref="GrowthPlace"/> (by name, in lower case); the best place near wins. A
    /// place that is not named, or 0, is never taken — a form without <c>open</c> stands nowhere but at its places.</summary>
    public Dictionary<string, double> Places { get; set; } = new();
}

/// <summary>What one planet type grows.</summary>
public sealed class GrowthWorld
{
    /// <summary>The planet type's key.</summary>
    public string Planet { get; set; } = string.Empty;

    /// <summary>The share of the plant groups that get a heart here (null = <see cref="GrowthTable.Hearts"/>).</summary>
    public double? Hearts { get; set; }

    /// <summary>How much of each form (block key) grows here. Crystal groups, ball plants and thick tufts share the hearts
    /// (<see cref="World.GrowthForms.DrawsHearts"/>): the share of the hearts, together at most 1; a heart whose form finds no
    /// ground is not planted, so bare rock grows crystal groups only. The other three take a share of their own places: the finger
    /// coral of the hearts that lie at the sea's edge or beside lava, the ledge vine of the stretches of wall, the blossom vine of
    /// the trees of its kinds.</summary>
    public Dictionary<string, double> Forms { get; set; } = new();

    /// <summary>The share of the plant groups on the sea floor that are finger coral.</summary>
    public double Seabed { get; set; }

    /// <summary>How much plant fibre every heart gives up on average for the vines of its world, on top of what its own bundles
    /// give: they hang where no small plant stands that could make room for them.</summary>
    public double VineFibre { get; set; }

    /// <summary>How many berries every heart gives up on average, for the blossom vines.</summary>
    public double VineBerries { get; set; }

    /// <summary>The share of the loose crystal columns (the set dressing's <c>crystal-shard</c>) that stay standing: the others
    /// make room for what the crystal groups give, so a hectare holds about as much crystal as before.</summary>
    public double CrystalColumns { get; set; } = 1.0;

    /// <summary>Whether a growth form stands on this type.</summary>
    public bool Grows(string blockKey) => Forms.TryGetValue(blockKey, out double share) && share > 0.0;
}
