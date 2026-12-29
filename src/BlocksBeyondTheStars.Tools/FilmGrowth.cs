// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.Tools;

/// <summary>What grows in the film's landscape, and what is left hanging in the air when a tree beside the town is cut.</summary>
internal static class FilmGrowth
{
    /// <summary>Leaves, trunks, fruit and small plants. Not by "solid": the data calls a flower solid and water not.</summary>
    public static bool Is(BlockDefinition? block) => block is { Category: "flora" } || Trunk(block);

    /// <summary>A part of a tree: no flower and no lily.</summary>
    public static bool Tree(BlockDefinition? block) => Trunk(block) || (block is { Category: "flora" } && !block.Key.StartsWith("flora_", StringComparison.Ordinal));

    private static bool Trunk(BlockDefinition? block) => block is not null && block.Key.Contains("_log", StringComparison.Ordinal);

    /// <summary>The growth that holds together with a cell, inside a box.</summary>
    /// <param name="from">A cell of it.</param>
    /// <param name="low">The box's lowest corner.</param>
    /// <param name="high">Its highest one.</param>
    /// <param name="part">Whether a cell belongs to it.</param>
    public static HashSet<Vector3i> Group(Vector3i from, Vector3i low, Vector3i high, Func<Vector3i, bool> part)
    {
        var group = new HashSet<Vector3i> { from };
        var open = new Queue<Vector3i>(group);
        while (open.TryDequeue(out var at))
        {
            foreach (var next in Around(at))
            {
                if (Inside(next, low, high) && !group.Contains(next) && part(next))
                {
                    group.Add(next);
                    open.Enqueue(next);
                }
            }
        }

        return group;
    }

    /// <summary>The growth in a box that touches no ground, no water and no wall. What reaches the side of the box counts as held.</summary>
    public static List<Vector3i> Loose(Vector3i low, Vector3i high, Func<Vector3i, BlockDefinition?> block)
    {
        var loose = new List<Vector3i>();
        var seen = new HashSet<Vector3i>();
        for (int x = low.X; x <= high.X; x++)
        {
            for (int y = low.Y; y <= high.Y; y++)
            {
                for (int z = low.Z; z <= high.Z; z++)
                {
                    var at = new Vector3i(x, y, z);
                    if (seen.Contains(at) || !Is(block(at)))
                    {
                        continue;
                    }

                    var group = Group(at, low, high, c => Is(block(c)));
                    seen.UnionWith(group);
                    if (!group.Any(c => Around(c).Any(n => !Inside(n, low, high) || (block(n) is { } b && b.Key != "air" && !Is(b)))))
                    {
                        loose.AddRange(group);
                    }
                }
            }
        }

        return loose;
    }

    private static bool Inside(Vector3i at, Vector3i low, Vector3i high)
        => at.X >= low.X && at.Y >= low.Y && at.Z >= low.Z && at.X <= high.X && at.Y <= high.Y && at.Z <= high.Z;

    private static IEnumerable<Vector3i> Around(Vector3i at)
    {
        for (int i = 0; i < 27; i++)
        {
            if (i != 13)
            {
                yield return new Vector3i(at.X + (i % 3) - 1, at.Y + (i / 3 % 3) - 1, at.Z + (i / 9) - 1);
            }
        }
    }
}
