// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;

namespace BlocksBeyondTheStars.Shared.Definitions;

/// <summary>
/// The Guardian train's wagons (#4506): a grid <see cref="GuardianTrainRules.GridWidth"/> cells wide (walls at x 0 and 4,
/// three cells inside), as high and long as a passenger wagon (<see cref="RailWagonLayout.Height"/> ×
/// <see cref="RailWagonLayout.Length"/>). Dark obsidian walls, thin glass windows, red lamps in the roof; the head has a
/// closed front with red eyes, a cannon wagon a turret on the roof (y 5..6). Broken forms swap the glow for dark lamps and
/// scrap. Existing blocks only — the dark look is the block choice plus the client's tint.
/// </summary>
public static class GuardianWagonLayout
{
    private const int W = GuardianTrainRules.GridWidth, H = RailWagonLayout.Height, L = RailWagonLayout.Length;

    /// <summary>The cells of a Guardian wagon item (broken forms included).</summary>
    public static IReadOnlyList<RailWagonLayout.Cell> Cells(string? wagonItem)
    {
        bool broken = GuardianTrainRules.IsBroken(wagonItem);
        string lamp = broken ? "light_red_off" : "light_red";
        var cells = new Dictionary<(int, int, int), RailWagonLayout.Cell>();
        void Set(int x, int y, int z, string block, int shape = 0) => cells[(x, y, z)] = new RailWagonLayout.Cell(x, y, z, block, shape);

        for (int x = 0; x < W; x++)
        {
            for (int z = 0; z < L; z++)
            {
                Set(x, 0, z, x == 0 || x == W - 1 ? "obsidian" : "steel_floor");
                Set(x, H - 1, z, "metal_panel");
            }
        }

        Set(W / 2, H - 1, 1, lamp);
        Set(W / 2, H - 1, L - 2, lamp);
        for (int z = 0; z < L; z++)
        {
            bool door = z == RailWagonLayout.DoorZ0 || z == RailWagonLayout.DoorZ1;
            foreach (int x in new[] { 0, W - 1 })
            {
                if (door)
                {
                    Set(x, 3, z, "obsidian"); // the lintel
                    continue;
                }

                Set(x, 1, z, "obsidian");
                Set(x, 2, z, RailWagonLayout.WindowBlock, RailWagonLayout.SideWindow(x));
                Set(x, 3, z, broken ? "scrap_metal" : "obsidian");
            }
        }

        if (GuardianTrainRules.IsHead(wagonItem))
        {
            DressHead(Set, broken, lamp);
        }
        else if (GuardianTrainRules.IsCannonWagon(wagonItem))
        {
            DressTurret(Set, broken, lamp);
        }

        var list = new List<RailWagonLayout.Cell>(cells.Values);
        list.Sort((a, b) => a.X != b.X ? a.X.CompareTo(b.X) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.Z.CompareTo(b.Z));
        return list;
    }

    /// <summary>The head's closed front: a dark wall with a narrow windscreen and two red eyes above it, the console behind.</summary>
    private static void DressHead(System.Action<int, int, int, string, int> set, bool broken, string lamp)
    {
        for (int x = 0; x < W; x++)
        {
            bool middle = x > 0 && x < W - 1;
            set(x, 1, L - 1, "obsidian", 0);
            set(x, 2, L - 1, middle ? (broken ? "scrap_metal" : RailWagonLayout.WindowBlock) : "obsidian",
                middle && !broken ? RailWagonLayout.Windscreen : 0);
            set(x, 3, L - 1, "steel_wall", 0);
        }

        set(1, 3, L - 1, lamp, 0); // the eyes
        set(W - 2, 3, L - 1, lamp, 0);
        set(W / 2, 1, L - 2, "steel_wall", 0); // the console
        set(W / 2, H, L - 1, "steel_wall", 0); // a crest on the roof's front
    }

    /// <summary>A cannon wagon's roof turret over the door cells: a block of steel with a red muzzle — scrap when shot down.</summary>
    private static void DressTurret(System.Action<int, int, int, string, int> set, bool broken, string lamp)
    {
        for (int x = 1; x < W - 1; x++)
        {
            for (int z = RailWagonLayout.DoorZ0; z <= RailWagonLayout.DoorZ1; z++)
            {
                set(x, H, z, broken ? "scrap_metal" : "steel_wall", 0);
            }
        }

        if (!broken)
        {
            set(W / 2, H + 1, RailWagonLayout.DoorZ0, "steel_wall", 0);
            set(W / 2, H + 1, RailWagonLayout.DoorZ1, lamp, 0); // the muzzle's glow
        }
        else
        {
            set(W / 2, H + 1, RailWagonLayout.DoorZ0, lamp, 0);
        }
    }
}
