// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// The spaceport's step (terrain generation 51, #4190). A city's spaceport is by far its biggest lot — an apron of
/// 59 × 40 — so it cannot wait for a free frontage like a house: it is seated right after the road skeleton, in a corner
/// of the box, before anything else grows.
/// <list type="bullet">
/// <item><b>Where.</b> One of the four corners, its long side along either edge (eight ways). A way that would bury the
/// plaza, a green or a main road is out; of the others the one that cuts the fewest lanes wins, a hash of the seed
/// between equals. In a bank village the corners on the water side are out (the road runs there).</item>
/// <item><b>The corner is the spaceport's.</b> Every road column in the corner region (the apron and the strip between it
/// and the box's edges) is taken back: a lane that ran there now ends at the apron.</item>
/// <item><b>The apron road.</b> One lane column along the apron's two inner sides. A street whose only way round led
/// through the corner would be cut off with its houses; every cut street ends at this lane instead, so each lot keeps
/// its way to the plaza.</item>
/// <item><b>The gate.</b> The middle of the apron's inner long side. A lane two columns wide runs from it toward the
/// plaza's row or column and on along it until it meets a road that is not the spaceport's own — so the spaceport is
/// always joined to the network, and the apron takes the height of that lane's first column, level over all of its
/// 59 × 40.</item>
/// </list>
/// Only hash draws: the builder's stream is untouched. A plan without a spaceport module (every kit before generation
/// 51, every tier below the city) never enters this step. See docs/developer/CITY_SERVICES.md §2.
/// </summary>
internal sealed partial class SettlementPlanBuilder
{
    /// <summary>The columns between the apron and the box's edges.</summary>
    private const int SpaceportMargin = 2;

    /// <summary>The gate lane's width.</summary>
    private const int GateLaneWidth = 2;

    /// <summary>Takes the spaceport module out of the growth order (it is seated by <see cref="PlaceSpaceport"/>).</summary>
    private static StructureTemplate? TakeSpaceport(List<StructureTemplate> modules)
    {
        int at = modules.FindIndex(m => m.FunctionOrRole == StructureRoles.Spaceport);
        if (at < 0)
        {
            return null;
        }

        var module = modules[at];
        modules.RemoveAt(at);
        return module;
    }

    /// <summary>Seats the spaceport: picks its corner, clears the corner of roads, claims the apron, lays the gate lane. False
    /// when no corner takes the apron (the city then has none).</summary>
    private bool PlaceSpaceport(StructureTemplate module)
    {
        int best = BestSpaceportWay(module, mainRoadsStay: true);
        if (best < 0)
        {
            best = BestSpaceportWay(module, mainRoadsStay: false); // every corner holds a main road: the apron ends one
        }

        if (best < 0)
        {
            return false; // a box too small for the apron: the city simply has none
        }

        var (shape, ox, oz, front) = SpaceportSeat(module, best);
        var (cx0, cz0, cx1, cz1) = CornerRegion(shape, ox, oz);
        for (int x = cx0; x <= cx1; x++)
        {
            for (int z = cz0; z <= cz1; z++)
            {
                byte kind = Plan.KindAt(x, z);
                if (kind != SettlementPlan.Unclaimed)
                {
                    Plan.SetKind(x, z, SettlementPlan.Unclaimed);
                    _level[(x * _e) + z] = false;
                }
            }
        }

        for (int x = ox; x < ox + shape.W; x++)
        {
            for (int z = oz; z < oz + shape.L; z++)
            {
                Plan.SetKind(x, z, SettlementPlan.LotColumn);
            }
        }

        var own = new HashSet<(int, int)>(); // the spaceport's own road columns: no road the gate lane "met"
        ApronRoad(shape, ox, oz, own);
        var gate = GateLane(ox + shape.DoorX, oz + shape.DoorZ, front, own);
        AddLot(ox, oz, shape, module.Key, StructureRoles.Spaceport, mirrored: false);
        _frontage.Add(gate);
        return true;
    }

    /// <summary>
    /// The apron road: one lane column along the apron's two inner sides — the inner edge of the corner region. Every road
    /// the corner cut ends at this lane, so nothing behind the spaceport loses its way to the plaza, and houses can grow
    /// along it. It stops one column short of the box's edge (a road on the edge would read as a road leaving the box).
    /// </summary>
    private void ApronRoad(Shape shape, int ox, int oz, HashSet<(int, int)> own)
    {
        bool highX = ox > SpaceportMargin, highZ = oz > SpaceportMargin;
        int xi = highX ? ox - 1 : ox + shape.W, zi = highZ ? oz - 1 : oz + shape.L; // the inner column and the inner row
        for (int x = highX ? xi : 1; x <= (highX ? _e - 2 : xi); x++)
        {
            LayOwn(x, zi, own);
        }

        for (int z = highZ ? zi : 1; z <= (highZ ? _e - 2 : zi); z++)
        {
            LayOwn(xi, z, own);
        }
    }

    /// <summary>Paints one column as a lane where the land is still free, and notes it in <paramref name="own"/>.</summary>
    private void LayOwn(int x, int z, HashSet<(int, int)> own)
    {
        if (In(x, z) && Plan.KindAt(x, z) == SettlementPlan.Unclaimed)
        {
            Plan.SetKind(x, z, SettlementPlan.Lane);
            own.Add((x, z));
        }
    }

    /// <summary>
    /// One of the eight ways the apron can lie: <paramref name="way"/> bit 0 = at the box's high x, bit 1 = at its high z,
    /// bit 2 = the long side along z. The gate looks at the settlement: out of the inner long side.
    /// </summary>
    private (Shape Shape, int Ox, int Oz, int Front) SpaceportSeat(StructureTemplate module, int way)
    {
        bool highX = (way & 1) != 0, highZ = (way & 2) != 0, alongZ = (way & 4) != 0;
        int front = alongZ ? (highX ? 2 : 3) : (highZ ? 0 : 1); // the wall the gate is in: 0 −Z, 1 +Z, 2 −X, 3 +X
        var shape = ShapeOf(module, front);
        int ox = highX ? _e - SpaceportMargin - shape.W : SpaceportMargin;
        int oz = highZ ? _e - SpaceportMargin - shape.L : SpaceportMargin;
        return (shape, ox, oz, front);
    }

    /// <summary>The corner the apron owns: from the box's two edges to one column past the apron's inner sides.</summary>
    private (int X0, int Z0, int X1, int Z1) CornerRegion(Shape shape, int ox, int oz)
    {
        bool highX = ox > SpaceportMargin, highZ = oz > SpaceportMargin;
        int x0 = highX ? ox - 1 : 0, x1 = highX ? _e - 1 : ox + shape.W;
        int z0 = highZ ? oz - 1 : 0, z1 = highZ ? _e - 1 : oz + shape.L;
        return (x0, z0, x1, z1);
    }

    /// <summary>The cheapest of the eight ways, or −1 when every one is out.</summary>
    private int BestSpaceportWay(StructureTemplate module, bool mainRoadsStay)
    {
        int best = -1;
        double bestScore = double.MaxValue;
        for (int way = 0; way < 8; way++)
        {
            double score = SpaceportScore(module, way, mainRoadsStay);
            if (score < bestScore)
            {
                bestScore = score;
                best = way;
            }
        }

        return best;
    }

    /// <summary>How much a way costs — lower is better, <see cref="double.MaxValue"/> for a way that is out: the apron does
    /// not fit the box, lies on the bank village's water side, or would bury the plaza, a green or (while
    /// <paramref name="mainRoadsStay"/>) a main road.</summary>
    private double SpaceportScore(StructureTemplate module, int way, bool mainRoadsStay)
    {
        var (shape, ox, oz, _) = SpaceportSeat(module, way);
        if (ox < SpaceportMargin || oz < SpaceportMargin || shape.W + (2 * SpaceportMargin) > _e || shape.L + (2 * SpaceportMargin) > _e)
        {
            return double.MaxValue;
        }

        if (Plan.Form == "bank" && _r.WaterSide >= 0 && OnSide(_r.WaterSide, (way & 1) != 0, (way & 2) != 0))
        {
            return double.MaxValue;
        }

        var (x0, z0, x1, z1) = CornerRegion(shape, ox, oz);
        int cut = 0;
        for (int x = x0; x <= x1; x++)
        {
            for (int z = z0; z <= z1; z++)
            {
                byte kind = Plan.KindAt(x, z);
                if (kind is SettlementPlan.Plaza or SettlementPlan.Green || (kind == SettlementPlan.MainRoad && mainRoadsStay))
                {
                    return double.MaxValue;
                }

                if (kind is SettlementPlan.Lane or SettlementPlan.MainRoad)
                {
                    cut++;
                }
            }
        }

        return cut + StableHashing.Unit($"plan:spaceport:{way}", _r.Seed); // the fewest cut road columns, a hash between equals
    }

    /// <summary>Whether a corner lies on a box side (0 −Z, 1 +Z, 2 −X, 3 +X).</summary>
    private static bool OnSide(int side, bool highX, bool highZ) => side switch
    {
        0 => !highZ,
        1 => highZ,
        2 => !highX,
        _ => highX,
    };

    /// <summary>
    /// The gate lane: from the column just outside the gate straight away from the apron to the plaza's row (or column),
    /// then along it toward the plaza — until a road is met. Returns the lane's first column (the apron's frontage).
    /// </summary>
    private (int X, int Z) GateLane(int doorX, int doorZ, int front, HashSet<(int, int)> own)
    {
        var (dx, dz) = Direction(front);
        int sx = dz != 0 ? 1 : 0, sz = dx != 0 ? 1 : 0; // the side the second column goes to
        int x = doorX + dx, z = doorZ + dz;
        var first = (x, z);
        bool turned = false;
        for (int step = 0; step < 2 * _e && In(x, z); step++)
        {
            // A road of the settlement — not the apron road, and not this lane's own second column after the turn.
            bool met = SettlementPlan.IsRoad(Plan.KindAt(x, z)) && !own.Contains((x, z));
            PaintGate(x, z, sx, sz, own);
            if (met)
            {
                break;
            }

            if (!turned && (dz != 0 ? z == _pz : x == _px))
            {
                // The plaza's row is reached without a road in the way: on along it, toward the plaza.
                turned = true;
                (dx, dz) = dz != 0 ? (System.Math.Sign(_px - x), 0) : (0, System.Math.Sign(_pz - z));
                (sx, sz) = (dz != 0 ? 1 : 0, dx != 0 ? 1 : 0);
                if (dx == 0 && dz == 0)
                {
                    break; // the gate looks straight at the plaza: nothing further to walk
                }
            }

            x += dx;
            z += dz;
        }

        return first;
    }

    /// <summary>Paints one step of the gate lane, <see cref="GateLaneWidth"/> wide, where the land is still free, and notes
    /// the columns it painted in <paramref name="own"/>.</summary>
    private void PaintGate(int x, int z, int sx, int sz, HashSet<(int, int)> own)
    {
        for (int k = 0; k < GateLaneWidth; k++)
        {
            LayOwn(x + (sx * k), z + (sz * k), own);
        }
    }
}
