// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>#4767: the trim of a wreck's ship, laid over the finished wreck. The hull, its decay and its markers come out of
/// the generator exactly as without a trim; only the look changes, so the repair still asks for the same blocks.</summary>
public static partial class WreckGenerator
{
    /// <summary>The key a planet wreck's record carries when it was built with its ship's trim. A record without it is a
    /// wreck from before the trims and is rebuilt plain.</summary>
    public const string TrimPin = "trim";

    /// <summary>
    /// Lays <paramref name="trim"/> over a wreck: the form wherever a cell of the hull still stands (a scorched one too), the
    /// dye where the cell still has its own block, and both on the repaired look. An alien hull of crystal takes the forms and
    /// no dye. A small part hangs on only while the hull cell under it stands and it is above the ground; it is never a hole
    /// to repair, and a lamp among them has gone with the power. Returns how many parts the wreck has.
    /// </summary>
    private static int LayTrim(VoxelGrid grid, WreckLayoutHull hull, ShipTrim? trim, GameContent content, bool alien, int groundRow)
    {
        int parts = 0;
        if (trim is null)
        {
            return parts;
        }

        Vector3i Local(Vector3i c) => new(c.X - hull.Offset.X, c.Y - hull.Offset.Y, c.Z - hull.Offset.Z);
        HullLook Plain(Vector3i cell)
        {
            var p = Local(cell);
            int i = hull.In(p.X, p.Y, p.Z) ? hull.Index(p.X, p.Y, p.Z) : -1;
            if (i < 0 || hull.Intact[i] == 0)
            {
                return default;
            }

            var (tint, glow) = hull.Mods.TryGetValue(i, out var m) ? m : (0, 0);
            return new HullLook(hull.Intact[i], tint, glow, hull.Shapes.TryGetValue(i, out int shape) ? shape : 0);
        }

        ushort wall = content.GetBlock("iron_wall")?.NumericId.Value ?? 0;
        foreach (var change in ShipTrims.Resolve(trim, content, Plain))
        {
            var p = Local(change.Cell);
            if (!hull.In(p.X, p.Y, p.Z))
            {
                continue;
            }

            int i = hull.Index(p.X, p.Y, p.Z);
            if (change.Part)
            {
                if (change.Trimmed.Block == wall && p.Y > groundRow && grid.Blocks[i] == 0 && StandsOnHull(grid, Local(change.Support)))
                {
                    grid.Set(p.X, p.Y, p.Z, HullBlock(hull, wall, alien, content), alien ? 0 : change.Trimmed.Tint, 0, change.Trimmed.Shape);
                    parts++;
                }

                continue;
            }

            TrimCell(grid, hull, i, change, alien);
        }

        return parts;
    }

    private static void TrimCell(VoxelGrid grid, WreckLayoutHull hull, int i, ShipTrimChange change, bool alien)
    {
        if (change.Trimmed.Shape != change.Plain.Shape)
        {
            bool ownForm = !grid.Shapes.TryGetValue(i, out int now) || now == change.Plain.Shape;
            hull.Shapes[i] = change.Trimmed.Shape;
            if (grid.Blocks[i] != 0 && ownForm)
            {
                grid.Shapes[i] = change.Trimmed.Shape;
            }
        }

        if (!alien && (change.Trimmed.Tint, change.Trimmed.Glow) != (change.Plain.Tint, change.Plain.Glow))
        {
            hull.Mods[i] = (change.Trimmed.Tint, change.Trimmed.Glow);
            if (grid.Blocks[i] == hull.Intact[i])
            {
                grid.Mods[i] = (change.Trimmed.Tint, change.Trimmed.Glow);
            }
        }
    }

    /// <summary>#4891: marks the engine blocks that kept their cube, and the repaired look of those the decay took.</summary>
    private static void MarkEngines(VoxelGrid grid, WreckLayoutHull hull, ushort nozzle)
    {
        int mark = StandingShipEngines.MarkFor();
        for (int i = 0; nozzle != 0 && i < hull.Intact.Length; i++)
        {
            if (hull.Intact[i] != nozzle || hull.Shapes.ContainsKey(i))
            {
                continue;
            }

            hull.Shapes[i] = mark;
            if (grid.Blocks[i] == nozzle && !grid.Shapes.ContainsKey(i))
            {
                grid.Shapes[i] = mark;
            }
        }
    }

    /// <summary>Whether the cell that holds a part (<see cref="ShipTrimChange.Support"/>) still stands.</summary>
    private static bool StandsOnHull(VoxelGrid grid, Vector3i support) => grid.Solid(support.X, support.Y, support.Z);

    private static ushort HullBlock(WreckLayoutHull hull, ushort wall, bool alien, GameContent content)
        => alien && content.GetBlock("crystal") is { } crystal && System.Array.IndexOf(hull.Intact, crystal.NumericId.Value) >= 0
            ? crystal.NumericId.Value
            : wall;
}
