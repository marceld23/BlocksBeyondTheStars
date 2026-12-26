// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The family houses (terrain generation 63, #4681): every settlement that has houses gets some with children's beds in them.
/// A family house is an ordinary house module with a <see cref="SettlementPlanBaker.ChildMarker"/> beside a bed of its own.
/// The rule is no draw: when the settlement stands on paper, some of its ordinary houses are swapped for their family twin —
/// a module of the same style, footprint and front door — until <see cref="Wanted"/> is met. So no lot moves, no building
/// becomes rarer. Which houses the families live in is a hash of the seed; where a school stands, they are the houses nearest to
/// it, so that the children can walk there in the morning (#4682).
/// </summary>
internal static class FamilyHouses
{
    /// <summary>A house whose middle lies at most this far (blocks) from the middle of the school's lot is near it: from every
    /// bed in it the way to the classroom is shorter than <c>SchoolDaySystem.SchoolReach</c>.</summary>
    internal const double NearSchool = 40.0;

    /// <summary>How many family houses and children's beds a settlement gets: one family in a hamlet; in a village, a town and
    /// a city as many beds as children live there at most (GameServer.ChildCap), in a city in two houses at least; six beds
    /// where a school stands.</summary>
    internal static (int Houses, int Beds) Wanted(string tier, bool school)
    {
        int houses = tier == "city" ? 2 : 1;
        return (houses, school ? 6 : tier switch { "hamlet" => 1, "village" => 2, _ => 3 });
    }

    /// <summary>The children's beds of a module (its child markers).</summary>
    internal static int ChildBeds(StructureTemplate? module)
    {
        int n = 0;
        if (module != null)
        {
            foreach (var c in module.Cells)
            {
                n += c.Kind == "marker" && c.Id == SettlementPlanBaker.ChildMarker ? 1 : 0;
            }
        }

        return n;
    }

    /// <summary>
    /// The family twin of a house: a house of the pool with children's beds, of the same style and inhabitants, the same
    /// footprint and front door, with a mirror image if the house has one. Of several the one closest in height (so a street
    /// keeps its skyline), then the first by key. Null when there is none.
    /// </summary>
    internal static StructureTemplate? TwinOf(IReadOnlyList<StructureTemplate> pool, StructureTemplate house, int maxHeight = int.MaxValue)
    {
        StructureTemplate? best = null;
        var door = SettlementPlanBuilder.FrontDoor(house);
        foreach (var m in pool)
        {
            if (m.PinOnly || m.FunctionOrRole != StructureRoles.House || m.IsAlienStyle != house.IsAlienStyle
                || StructureRoles.IsTownStyleTier(m.Tier) != StructureRoles.IsTownStyleTier(house.Tier)
                || m.Width != house.Width || m.Length != house.Length || m.Height > maxHeight || ChildBeds(m) == 0
                || SettlementPlanBuilder.FrontDoor(m) != door
                || (TemplateTransform.CanMirror(house) && !TemplateTransform.CanMirror(m)))
            {
                continue;
            }

            int off = System.Math.Abs(m.Height - house.Height), bestOff = best is null ? int.MaxValue : System.Math.Abs(best.Height - house.Height);
            if (off < bestOff || (off == bestOff && string.CompareOrdinal(m.Key, best!.Key) < 0))
            {
                best = m;
            }
        }

        return best;
    }

    /// <summary>
    /// Swaps house modules for their family twins until the settlement has the families it wants.
    /// <paramref name="modules"/> are the settlement's module keys ("" = none), one per lot or plot; only entries that name an
    /// ordinary house are touched, and no twin is higher than <paramref name="maxHeight"/>. The order the houses are taken in is a hash of the seed and the place in the list —
    /// but with a school among the modules and the <paramref name="middles"/> of the lots (parallel to them) the nearest to the
    /// school come first, and only the beds within <see cref="NearSchool"/> of it count while there is a house left there.
    /// </summary>
    internal static void Settle(IList<string> modules, IReadOnlyList<StructureTemplate> pool, string tier, long seed, int maxHeight = int.MaxValue,
        IReadOnlyList<(double X, double Z)>? middles = null)
    {
        int schoolAt = SchoolAmong(modules, pool);
        double Way(int i) => schoolAt < 0 || middles is null ? 0.0
            : System.Math.Sqrt(((middles[i].X - middles[schoolAt].X) * (middles[i].X - middles[schoolAt].X)) + ((middles[i].Z - middles[schoolAt].Z) * (middles[i].Z - middles[schoolAt].Z)));

        int houses = 0, beds = 0, bedsNear = 0;
        var ordinary = new List<(double Way, double Roll, int Index, StructureTemplate Twin)>();
        for (int i = 0; i < modules.Count; i++)
        {
            if (modules[i].Length == 0 || SettlementPlanner.ModuleByKey(pool, modules[i]) is not { } m)
            {
                continue;
            }

            int had = ChildBeds(m);
            houses += had > 0 ? 1 : 0;
            beds += had;
            bedsNear += Way(i) <= NearSchool ? had : 0;
            if (had == 0 && m.FunctionOrRole == StructureRoles.House && TwinOf(pool, m, maxHeight) is { } twin)
            {
                ordinary.Add((Way(i), StableHashing.Unit("plan:family:" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), seed), i, twin));
            }
        }

        ordinary.Sort((a, b) => (a.Way, a.Roll, a.Index).CompareTo((b.Way, b.Roll, b.Index)));
        var (wantHouses, wantBeds) = Wanted(tier, schoolAt >= 0);
        foreach (var (way, _, index, twin) in ordinary)
        {
            if (houses >= wantHouses && (way <= NearSchool ? bedsNear : beds) >= wantBeds)
            {
                break;
            }

            modules[index] = twin.Key;
            houses++;
            beds += ChildBeds(twin);
            bedsNear += way <= NearSchool ? ChildBeds(twin) : 0;
        }
    }

    /// <summary>The place of the school in the list, or -1.</summary>
    private static int SchoolAmong(IList<string> modules, IReadOnlyList<StructureTemplate> pool)
    {
        for (int i = 0; i < modules.Count; i++)
        {
            if (modules[i].Length > 0 && SettlementPlanner.ModuleByKey(pool, modules[i])?.FunctionOrRole == StructureRoles.School)
            {
                return i;
            }
        }

        return -1;
    }
}
