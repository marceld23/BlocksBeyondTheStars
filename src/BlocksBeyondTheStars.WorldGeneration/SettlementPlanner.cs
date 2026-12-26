// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>What a planner gets to plan one settlement (#3586, #3587, #3589).</summary>
public sealed class SettlementPlanRequest
{
    /// <summary>The settlement's size tier: hamlet, village, town or city.</summary>
    public string Tier { get; set; } = "village";

    /// <summary>The instance seed — every draw of the plan comes from it.</summary>
    public long Seed { get; set; }

    /// <summary>The planned kit (its layout, forms, streets, spacing, extent and module entries).</summary>
    public StructureKit Kit { get; set; } = new();

    /// <summary>The modules the kit's entries name, resolved from every pack (the kit module pool).</summary>
    public IReadOnlyList<StructureTemplate> Pool { get; set; } = System.Array.Empty<StructureTemplate>();

    /// <summary>The ground of the site (#3589): world height of a box column (local x, z), or null for flat ground.</summary>
    public System.Func<int, int, int>? Ground { get; set; }

    /// <summary>The box side the nearest fresh water lies beyond (0 −Z, 1 +Z, 2 −X, 3 +X), −1 for none — the bank village's
    /// hint.</summary>
    public int WaterSide { get; set; } = -1;

    /// <summary>A form the caller insists on (the editor's preview), "" = drawn from the kit's forms.</summary>
    public string Form { get; set; } = string.Empty;

    /// <summary>The box side the caller insists on (a grown city's suburb, #3599); 0 = the kit's or the tier's.</summary>
    public int Extent { get; set; }

    /// <summary>The axis a street village's main road must run along — "x" or "z" (a suburb's road leaves its city's gate,
    /// #3599); "" = drawn.</summary>
    public string Axis { get; set; } = string.Empty;

    /// <summary>A main road without bends (a suburb's road is the city's gate road running on).</summary>
    public bool Straight { get; set; }

    /// <summary>The plan revision to plan with (<see cref="SettlementPlan.RevisionFor"/> of the world's terrain generation):
    /// revision 1 plans exactly what terrain generations 41 … 45 planned, revision 2 also mirrors modules and may seat a
    /// landmark or a whole template at the centre. The editor's preview plans with the current one.</summary>
    public int Revision { get; set; } = SettlementPlan.CurrentRevision;

    /// <summary>Revision 2: the whole settlement templates of this tier (hand-built villages) that may stand at the centre
    /// of the plan instead of a landmark; empty = none.</summary>
    public IReadOnlyList<StructureTemplate> Centres { get; set; } = System.Array.Empty<StructureTemplate>();

    /// <summary>Revision 2: the centre the caller insists on — the key of one of <see cref="Centres"/> ("" = drawn).</summary>
    public string Centre { get; set; } = string.Empty;

    /// <summary>Revision 3 (#4273): whether bees live where the settlement stands — the world has plant life and air one
    /// can breathe. Only then may a village or a bigger place get an apiary (<see cref="SettlementPlanner.WantsApiary"/>).
    /// False (the default) never gives one: the editor's preview, a city's suburb.</summary>
    public bool Bees { get; set; }

    /// <summary>Terrain generation 63 (#4681): whether families live here — some of the plan's houses are then swapped for
    /// family houses with children's beds (<see cref="FamilyHouses"/>); nothing else of the plan changes. False (the default)
    /// plans what every older world planned.</summary>
    public bool Families { get; set; }
}

/// <summary>
/// The settlement planners of terrain generation 41 (#3586 grown grid, #3587 road first): from a kit, a seed and the ground
/// of the site to a <see cref="SettlementPlan"/> — roads first, then the kit's buildings grown along them (central functions
/// at the plaza, farms at the edge, every door turned to its road), then the heights that follow the land (#3590). Pure
/// and deterministic: the same request always plans the same settlement; the plan is pinned, so a later change to the
/// planners never moves a settlement that stands.
/// </summary>
public static class SettlementPlanner
{
    /// <summary>The most a planned settlement's floors rise above its lowest one (#3590): NPC routes search eight blocks
    /// up and down.</summary>
    public const int MaxRise = 6;

    /// <summary>The box side of a planned settlement: the kit's <see cref="StructureKit.Extent"/>, else the tier's.</summary>
    public static int ExtentFor(StructureKit kit, string tier)
        => kit.Extent > 0 ? System.Math.Clamp(kit.Extent, 32, 128) : tier switch
        {
            "hamlet" => 40,
            "town" => 72,
            "city" => 88,
            _ => 56,
        };

    /// <summary>Whether a planned settlement's people are aliens — a hash of its seed (the plan does not store it: the
    /// planner picks the modules of that style, the baker reads the same answer).</summary>
    public static bool IsAlien(long seed) => StableHashing.Unit("settlement:inhabitants", seed) < 0.5;

    /// <summary>How often a settlement that may keep bees gets an apiary (#4273): about every second one.</summary>
    public const double ApiaryChance = 0.5;

    /// <summary>
    /// Whether a plan of <paramref name="revision"/> gets an apiary (#4273): revision 3 or later, a world where bees live
    /// (<see cref="SettlementPlanRequest.Bees"/>), a village or bigger (a hamlet is too small to keep bees) and a hash of
    /// the seed below <see cref="ApiaryChance"/>. A hash, never the planner's stream: every other draw of the plan stays
    /// what it was. Whether the baker then finds a free spot for it is the baker's business.
    /// </summary>
    public static bool WantsApiary(SettlementPlanRequest r, int revision)
        => revision >= SettlementPlan.ApiaryRevision && r.Bees && r.Tier != "hamlet"
           && StableHashing.Unit("plan:apiary", r.Seed) < ApiaryChance;

    /// <summary>Plans one settlement.</summary>
    public static SettlementPlan Plan(SettlementPlanRequest request)
    {
        var b = new SettlementPlanBuilder(request);
        b.Build();
        return b.Plan;
    }

    /// <summary>How many buildings a tier grows to (#3587): the kit's module bounds when set, else the tier's.</summary>
    internal static (int Min, int Max) LotCount(StructureKit kit, string tier)
    {
        if (kit.ModulesMin > 0 || kit.ModulesMax > 0)
        {
            var (min, max) = kit.EffectiveBounds();
            return (System.Math.Max(1, min), System.Math.Max(System.Math.Max(1, min), max));
        }

        return tier switch
        {
            "hamlet" => (3, 5),
            "town" => (11, 16),
            "city" => (16, 24),
            _ => (7, 11),
        };
    }

    /// <summary>
    /// The modules a planned settlement grows, in the order the planner places them (#3587): every required entry's minimum
    /// copies, then weighted draws up to a drawn count — only modules of the settlement's style (village or town) and
    /// inhabitants — sorted by <see cref="StructureRoles.Ring"/> (the plaza's first, the farms last), each ring in draw order.
    /// Generation 51: a kit's city services (<see cref="StructureRoles.IsCityService"/>) are no draws — exactly one module of
    /// each service the kit names comes first in the order, picked by a hash of the seed (<c>OneOfEachService</c>).
    /// Generation 52: at most one of each city building (<c>OneOfEachCityBuilding</c>).
    /// Generation 63: the school, the fire station and the scrapyard are no part of these draws (<see cref="PickExtras"/>).
    /// </summary>
    internal static List<StructureTemplate> PickModules(SettlementPlanRequest r, bool alien, System.Random rng)
    {
        bool town = StructureRoles.IsTownStyleTier(r.Tier);
        var entries = new List<(KitEntry Entry, StructureTemplate Module)>();
        var services = new List<StructureTemplate>(); // the city services: never part of the weighted draws
        foreach (var e in r.Kit.Entries)
        {
            var m = ModuleByKey(r.Pool, e.Module);
            if (m != null && m.Width > 0 && m.Length > 0 && StructureRoles.IsTownStyleTier(m.Tier) == town && m.IsAlienStyle == alien)
            {
                if (StructureRoles.IsCityService(m.FunctionOrRole))
                {
                    services.Add(m);
                }
                else if (!StructureRoles.IsTownLifeBuilding(m.FunctionOrRole))
                {
                    entries.Add((e, m));
                }
            }
        }

        var picked = new List<StructureTemplate>();
        var counts = new int[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            for (; counts[i] < entries[i].Entry.MinOrRequired; counts[i]++)
            {
                picked.Add(entries[i].Module);
            }
        }

        var (min, max) = LotCount(r.Kit, r.Tier);
        int target = System.Math.Max(picked.Count, rng.Next(min, max + 1));
        while (picked.Count < target && DrawEntry(entries, counts, rng) is int pick)
        {
            counts[pick]++;
            picked.Add(entries[pick].Module);
        }

        if (r.Revision >= SettlementPlan.LivelyRevision)
        {
            OneLandmark(r, entries.ConvertAll(e => e.Module), picked);
        }

        OneOfEachCityBuilding(picked);

        var ordered = new List<StructureTemplate>(picked.Count + StructureRoles.CityServices.Length);
        OneOfEachService(r, services, ordered);
        for (int ring = 0; ring <= 2; ring++)
        {
            ordered.AddRange(picked.FindAll(m => StructureRoles.Ring(m.FunctionOrRole) == ring));
        }

        return ordered;
    }

    /// <summary>
    /// The buildings of the town life (terrain generation 63, #4682-#4684): per function of
    /// <see cref="StructureRoles.TownLifeBuildings"/> at most ONE module of the settlement's style, on top of the drawn lot
    /// count. Here an entry's weight is its chance in per cent: one hash roll per function walks along the chances of that
    /// function's entries, so of two entries (the scrapyard with the house and the yard alone) a settlement never has both.
    /// An entry that is required (or has a minimum) needs no roll: the first one of its function is the building.
    /// Hash rolls only: the draws of all other buildings stay exactly what they were without these entries.
    /// </summary>
    internal static List<StructureTemplate> PickExtras(SettlementPlanRequest r, bool alien)
    {
        bool town = StructureRoles.IsTownStyleTier(r.Tier);
        var picked = new List<StructureTemplate>();
        foreach (string function in StructureRoles.TownLifeBuildings)
        {
            var offered = new List<(KitEntry Entry, StructureTemplate Module)>();
            foreach (var e in r.Kit.Entries)
            {
                if (ModuleByKey(r.Pool, e.Module) is { } m && m.FunctionOrRole == function && m.Width > 0 && m.Length > 0
                    && StructureRoles.IsTownStyleTier(m.Tier) == town && m.IsAlienStyle == alien)
                {
                    offered.Add((e, m));
                }
            }

            int required = offered.FindIndex(o => o.Entry.MinOrRequired > 0);
            if (required >= 0)
            {
                picked.Add(offered[required].Module);
                continue;
            }

            double roll = StableHashing.Unit("plan:extra:" + function, r.Seed) * 100.0;
            foreach (var (e, m) in offered)
            {
                roll -= System.Math.Max(1, e.Weight);
                if (roll < 0)
                {
                    picked.Add(m);
                    break;
                }
            }
        }

        return picked;
    }

    /// <summary>
    /// The city services (terrain generation 51, #4201): of every service function the kit offers modules for
    /// (<see cref="StructureRoles.CityServices"/>) the settlement gets exactly ONE — which of them, a hash of the seed. They
    /// come first in the growth order, on top of the drawn lot count: the spaceport is seated by a step of its own
    /// (SettlementPlanBuilder.Spaceport.cs), the supermarket takes its frontage while every frontage is still free. Hash
    /// draws only, and a kit without service modules (every kit before generation 51) adds nothing: its picks, their order
    /// and the stream are what they always were.
    /// </summary>
    private static void OneOfEachService(SettlementPlanRequest r, List<StructureTemplate> offered, List<StructureTemplate> into)
    {
        foreach (string function in StructureRoles.CityServices)
        {
            var candidates = offered.FindAll(m => m.FunctionOrRole == function);
            if (candidates.Count > 0)
            {
                into.Add(candidates[StableHashing.Index("plan:service:" + function, r.Seed, candidates.Count)]);
            }
        }
    }

    /// <summary>
    /// The city buildings (terrain generation 52, #4223): a plan holds at most ONE building of each city building function
    /// (<see cref="StructureRoles.CityBuildings"/>) — a later pick of a function already picked is taken out again. The
    /// kits name one module per function and style at <c>max</c> 1, and the style filter keeps the other style's twin out
    /// of the draw, so this only guards a kit someone writes with two modules of one function. No draw at all: a plan
    /// without such a function (every kit before generation 52) keeps every pick in its order.
    /// </summary>
    private static void OneOfEachCityBuilding(List<StructureTemplate> picked)
    {
        var seen = new HashSet<string>(System.StringComparer.Ordinal);
        picked.RemoveAll(m => StructureRoles.IsCityBuilding(m.FunctionOrRole) && !seen.Add(m.FunctionOrRole));
    }

    /// <summary>How often a lively settlement whose kit offers landmarks gets one.</summary>
    private const double LandmarkChance = 0.75;

    /// <summary>
    /// The lively places: a settlement has at most ONE landmark — the thing it is known by. Whatever the weighted draws
    /// picked is taken out again; then, unless the kit forbids it or a whole template stands at the settlement's heart
    /// (<see cref="SettlementPlanRequest.Centre"/>), one of the kit's landmarks is put in by a hash of the seed
    /// (<see cref="LandmarkChance"/>). Hash draws only: the stream of the other picks is untouched.
    /// </summary>
    private static void OneLandmark(SettlementPlanRequest r, List<StructureTemplate> offered, List<StructureTemplate> picked)
    {
        picked.RemoveAll(m => StructureRoles.IsLandmark(m.FunctionOrRole));
        var landmarks = offered.FindAll(m => StructureRoles.IsLandmark(m.FunctionOrRole));
        if (landmarks.Count == 0 || r.Kit.NoLandmark || r.Centre.Length > 0
            || StableHashing.Unit("plan:landmark", r.Seed) >= LandmarkChance)
        {
            return;
        }

        picked.Add(landmarks[StableHashing.Index("plan:landmark:which", r.Seed, landmarks.Count)]);
    }

    private static int? DrawEntry(List<(KitEntry Entry, StructureTemplate Module)> entries, int[] counts, System.Random rng)
    {
        int total = 0;
        for (int i = 0; i < entries.Count; i++)
        {
            if (counts[i] < System.Math.Max(entries[i].Entry.Max, entries[i].Entry.MinOrRequired))
            {
                total += System.Math.Max(1, entries[i].Entry.Weight);
            }
        }

        if (total == 0)
        {
            return null;
        }

        int roll = rng.Next(total);
        for (int i = 0; i < entries.Count; i++)
        {
            if (counts[i] >= System.Math.Max(entries[i].Entry.Max, entries[i].Entry.MinOrRequired))
            {
                continue;
            }

            roll -= System.Math.Max(1, entries[i].Entry.Weight);
            if (roll < 0)
            {
                return i;
            }
        }

        return null;
    }

    internal static StructureTemplate? ModuleByKey(IReadOnlyList<StructureTemplate> pool, string key)
    {
        foreach (var m in pool)
        {
            if (m.Key == key)
            {
                return m;
            }
        }

        return null;
    }
}
