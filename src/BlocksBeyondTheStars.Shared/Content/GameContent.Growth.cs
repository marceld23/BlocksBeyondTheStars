// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using System.Linq;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.Shared.Content;

/// <summary>The growth forms' table, <c>data/growth.json</c> (terrain generation 62; partial of <see cref="GameContent"/>).</summary>
public sealed partial class GameContent
{
    /// <summary>What grows in big bundles, where and how much — an empty table (nothing does) when the file is absent.</summary>
    public GrowthTable Growth { get; private set; } = new();

    /// <summary>Installs the table and hands every planet type its row (<see cref="PlanetType.Growth"/>); called by the content
    /// loader. Null lists of a hand-edited file become empty ones; everything else is checked by <see cref="Validate"/>.</summary>
    public void SetGrowth(GrowthTable? table)
    {
        var t = table ?? new GrowthTable();
        t.Forms ??= new List<GrowthFormRow>();
        t.Worlds ??= new List<GrowthWorld>();
        t.Forms.RemoveAll(f => f is null);
        t.Worlds.RemoveAll(w => w is null);
        foreach (var form in t.Forms)
        {
            form.Block ??= string.Empty;
            form.Rim ??= string.Empty;
            form.Places ??= new Dictionary<string, double>();
        }

        foreach (var planet in _planets.Values)
        {
            planet.Growth = null;
        }

        foreach (var world in t.Worlds)
        {
            world.Forms ??= new Dictionary<string, double>();
            if (_planets.TryGetValue(world.Planet ?? string.Empty, out var planet))
            {
                planet.Growth = world;
            }
        }

        Growth = t;
    }

    /// <summary>The table names real growth forms, real places and real planet types, each once, with sane shares.</summary>
    private void ValidateGrowth(List<string> problems)
    {
        static bool Share(double value) => value >= 0.0 && value <= 1.0;

        if (!Share(Growth.Hearts) || !Share(Growth.SmallPlantsKept))
        {
            problems.Add("Growth: hearts and smallPlantsKept are shares (0..1).");
        }

        foreach (var form in Growth.Forms)
        {
            ValidateGrowthForm(problems, form);
        }

        var planets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var world in Growth.Worlds)
        {
            string ctx = $"Growth on '{world.Planet}'";
            if (!_planets.ContainsKey(world.Planet ?? string.Empty) || !planets.Add(world.Planet!))
            {
                problems.Add($"{ctx}: no such planet type, or it is named twice.");
            }

            foreach (string key in world.Forms.Keys.Where(key => Growth.Forms.All(f => f.Block != key)))
            {
                problems.Add($"{ctx} names '{key}', which is no form of the table.");
            }

            if (world.Forms.Values.Any(share => !Share(share)) || !Share(world.Hearts ?? 0.0) || !Share(world.CrystalColumns) || !Share(world.Seabed)
                || world.Forms.Where(f => GrowthForms.DrawsHearts(f.Key)).Sum(f => f.Value) > 1.0 + 1e-9)
            {
                problems.Add($"{ctx}: a share is outside 0..1, or the forms that share the hearts add up to more than 1.");
            }

            if (world.VineFibre is < 0.0 or > 12.0 || world.VineBerries is < 0.0 or > 12.0)
            {
                problems.Add($"{ctx}: vineFibre and vineBerries are what one heart gives up (0..12).");
            }
        }
    }

    private void ValidateGrowthForm(List<string> problems, GrowthFormRow form)
    {
        string ctx = $"Growth form '{form.Block}'";
        if (!GrowthForms.IsGrowthForm(form.Block) || !_blocks.ContainsKey(form.Block) || Growth.Forms.Count(f => f.Block == form.Block) > 1)
        {
            problems.Add($"{ctx} is no growth form of this content, or it stands twice.");
        }

        if (form.Rim.Length > 0 && (Growth.Forms.All(f => f.Block != form.Rim) || !GrowthForms.DrawsHearts(form.Rim)))
        {
            problems.Add($"{ctx} has the rim '{form.Rim}', which is no form of the table that stands in hearts.");
        }

        if (form.Min < 1 || form.Max < form.Min || form.RimMin < 0 || form.RimMax < form.RimMin || form.Max + form.RimMax > GrowthForms.MaxBundles)
        {
            problems.Add($"{ctx}: 1 <= min <= max, 0 <= rimMin <= rimMax, and at most {GrowthForms.MaxBundles} bundles together.");
        }

        if (form.Search is not (0 or 3 or 6))
        {
            problems.Add($"{ctx}: search is 0, 3 or 6 blocks, not {form.Search}.");
        }

        foreach (var place in form.Places)
        {
            if (!TryGrowthPlace(place.Key, out _) || place.Value < 0.0)
            {
                problems.Add($"{ctx}: '{place.Key}' is no place, or its liking is negative.");
            }
        }
    }

    /// <summary>Reads a place name of the table (lower case, never a number).</summary>
    public static bool TryGrowthPlace(string name, out GrowthPlace place)
        => Enum.TryParse(name, ignoreCase: true, out place) && string.Equals(place.ToString(), name, StringComparison.OrdinalIgnoreCase);
}
