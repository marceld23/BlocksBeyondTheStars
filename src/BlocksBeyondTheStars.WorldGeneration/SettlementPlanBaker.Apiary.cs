// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The apiary of a settlement (plan revision 3, terrain generation 53, #4273): two or three full hives
/// (<c>beehive_full</c>) in a row on the yard beside a field, and the beekeeper's marker at the end of the row, where the
/// village's beekeeper (<see cref="NpcProfessions.BeekeeperJob"/>) stands by day and sells honey. A settlement without a
/// field takes the yard beside another building. Set after the rest of the dressing, only for a plan the planner gave an
/// apiary (<see cref="SettlementPlan.HasApiary"/>), only on yard cells — never on a road, a plaza, a lot, a green or in a
/// door's lane — and every draw is a hash of the seed. When no row is free, the plan simply bakes without one (and without
/// the beekeeper). The hives are blocks of the settlement's layout like its houses: protected the same way, never a
/// player's edit.
/// </summary>
internal sealed partial class PlanBake
{
    private void PlaceApiary()
    {
        if (!Lively || !_plan.HasApiary)
        {
            return;
        }

        ushort hive = B(HiveRules.FullKey);
        if (hive == 0)
        {
            return;
        }

        int count = 2 + (Hash("plan:apiary:hives") < 0.5 ? 1 : 0);
        foreach (var lot in ApiaryLots())
        {
            foreach (var (xs, zs, hashed) in ApiaryRows(lot))
            {
                if (TryApiaryRow(lot, xs, zs, hashed, count, hive))
                {
                    return;
                }
            }
        }
    }

    /// <summary>The lots an apiary may stand beside: the fields first, then any other building a person lives or works in
    /// (not a landmark, a city service, a city building or a whole template at the centre) — each group in an order a hash
    /// of the seed turns.</summary>
    private List<PlanLot> ApiaryLots()
    {
        var fields = new List<PlanLot>();
        var others = new List<PlanLot>();
        foreach (var lot in _plan.Lots)
        {
            if (lot.Module.Length == 0)
            {
                continue;
            }

            if (lot.Function == StructureRoles.Field)
            {
                fields.Add(lot);
            }
            else if (!StructureRoles.IsLandmark(lot.Function) && !StructureRoles.IsCityService(lot.Function)
                     && !StructureRoles.IsCityBuilding(lot.Function) && lot.Function != SettlementPlanBaker.CentreFunction)
            {
                others.Add(lot);
            }
        }

        var ordered = Turned(fields, "plan:apiary:field");
        ordered.AddRange(Turned(others, "plan:apiary:yard"));
        return ordered;
    }

    private List<PlanLot> Turned(List<PlanLot> lots, string key)
    {
        var turned = new List<PlanLot>(lots.Count);
        int first = lots.Count == 0 ? 0 : StableHashing.Index(key, _seed, lots.Count);
        for (int i = 0; i < lots.Count; i++)
        {
            turned.Add(lots[(first + i) % lots.Count]);
        }

        return turned;
    }

    /// <summary>The yard rows beside a lot an apiary may take: the row behind it (away from its road), then the rows along
    /// its two sides, each read from the back toward the front. Only the back row starts at a hashed cell.</summary>
    private static IEnumerable<(int[] Xs, int[] Zs, bool Hashed)> ApiaryRows(PlanLot lot)
    {
        var (bx, bz) = BackRow(lot);
        yield return (bx, bz, true);
        int front = FrontOf(lot);
        if (front < 2)
        {
            // The front faces −Z or +Z: the sides are the columns west and east of the lot, run from the back.
            foreach (int x in new[] { lot.X - 1, lot.X + lot.W })
            {
                var xs = new int[lot.L];
                var zs = new int[lot.L];
                for (int i = 0; i < lot.L; i++)
                {
                    xs[i] = x;
                    zs[i] = front == 0 ? lot.Z + lot.L - 1 - i : lot.Z + i;
                }

                yield return (xs, zs, false);
            }
        }
        else
        {
            foreach (int z in new[] { lot.Z - 1, lot.Z + lot.L })
            {
                var xs = new int[lot.W];
                var zs = new int[lot.W];
                for (int i = 0; i < lot.W; i++)
                {
                    xs[i] = front == 2 ? lot.X + lot.W - 1 - i : lot.X + i;
                    zs[i] = z;
                }

                yield return (xs, zs, false);
            }
        }
    }

    /// <summary>Sets the hives on <paramref name="count"/> neighbouring cells of a row and the beekeeper's marker on the
    /// next one, at the first start (hashed or from the row's beginning) where all of them are free; false when none is.</summary>
    private bool TryApiaryRow(PlanLot lot, int[] xs, int[] zs, bool hashed, int count, ushort hive)
    {
        int starts = xs.Length - count; // count hives + the keeper's cell
        if (starts <= 0)
        {
            return false;
        }

        int first = hashed ? StableHashing.Index($"plan:apiary:{lot.X}:{lot.Z}", _seed, starts) : 0;
        int y = lot.Y + 1;
        for (int k = 0; k < starts; k++)
        {
            int start = (first + k) % starts;
            if (!ApiaryCellsFree(xs, zs, start, count + 1, lot.Y))
            {
                continue;
            }

            for (int i = 0; i < count; i++)
            {
                Set(xs[start + i], y, zs[start + i], hive);
                _standCells.Add((xs[start + i] * _l) + zs[start + i]);
            }

            int kx = xs[start + count], kz = zs[start + count];
            _markers.Add(new SettlementMarker(NpcProfessions.BeekeeperJob, new Vector3i(kx, y, kz)));
            _standCells.Add((kx * _l) + kz); // the beekeeper's place stays free
            return true;
        }

        return false;
    }

    /// <summary>Whether <paramref name="n"/> cells of a row from <paramref name="start"/> are free yard on the floor row
    /// <paramref name="floor"/>: claimed as yard, level with the lot, two cells of head room, not in a door's lane and not
    /// a place somebody stands.</summary>
    private bool ApiaryCellsFree(int[] xs, int[] zs, int start, int n, int floor)
    {
        int y = floor + 1;
        if (y + 2 >= _h)
        {
            return false;
        }

        for (int i = start; i < start + n; i++)
        {
            int x = xs[i], z = zs[i];
            if (!_plan.InBox(x, z) || _plan.KindAt(x, z) != SettlementPlan.Yard || _plan.HeightAt(x, z) != floor
                || Get(x, y, z) != 0 || Get(x, y + 1, z) != 0 || InLane(x, z) || _standCells.Contains((x * _l) + z))
            {
                return false;
            }
        }

        return true;
    }
}
