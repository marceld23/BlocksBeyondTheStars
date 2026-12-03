// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System;
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.WorldGeneration;

namespace BlocksBeyondTheStars.GameServer;

/// <summary>
/// What the Tumblis (#4153) look like on the server's side: their small round patchwork pod as a voxel object of existing
/// blocks (no new block), their names from a small syllable table, and their colours — mint skin, patchwork clothes.
/// Everything is drawn from one seed per incident, so a pod and its crew are the same for everyone who sees them.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>The pod's footprint (X and Z) and height in blocks.</summary>
    internal const int TumbliPodSize = 5;

    internal const int TumbliPodHeight = 4;

    /// <summary>The pod's window: the middle of the front (−Z) face, at eye height — the Tumblis stand in front of it.</summary>
    internal static readonly Vector3i TumbliPodWindow = new(2, 2, 0);

    /// <summary>The pod's one small lamp, under the window.</summary>
    internal static readonly Vector3i TumbliPodLamp = new(2, 1, 0);

    internal const string TumbliPodWindowBlock = "glass_clear";
    internal const string TumbliPodLampBlock = "light_white";

    /// <summary>The patches' materials — dye-able cube blocks (<c>GameContent.TintableDefaults</c>).</summary>
    internal static readonly string[] TumbliPatchBlocks = { "metal_panel", "iron_wall", "wood_planks", "scrap_metal", "rusted_panel", "copper_block" };

    /// <summary>The patches' bright colours (0xRRGGBB): coral, orange, sun yellow, teal, sky blue, violet, leaf green, cream.</summary>
    internal static readonly int[] TumbliPatchColours = { 0xE85D75, 0xF2A541, 0xF6D55C, 0x3CAEA3, 0x5B8DEF, 0x9B6FD1, 0x7DC95E, 0xEDE6D6 };

    /// <summary>A few close mint skin tones.</summary>
    internal static readonly uint[] TumbliSkins = { 0x9EE6C4, 0xA8EBCB, 0x93DDBA, 0xB0F0D2 };

    private static readonly string[] TumbliFirstSyllables = { "Bo", "Tu", "Lo", "Mi", "Ri", "Fu", "Nu", "Pe", "Zi", "Wo", "Ki", "Ba" };
    private static readonly string[] TumbliSecondSyllables = { "bi", "li", "mo", "ru", "ni", "fo", "pa", "lu", "mi", "tu", "do", "ri" };

    /// <summary>
    /// The pod's cells for <paramref name="seed"/>: a squat round pod — a 3 × 3 floor and roof, two wide 5 × 5 rings without
    /// their corners between, hollow inside — sewn from 2 × 2 × 2 patches, each patch one material in one bright colour. The
    /// window and the lamp sit in the middle of the front (−Z). Local cells, x/z 0..4, y 0..3.
    /// </summary>
    internal static List<(Vector3i Cell, string BlockKey, int Tint)> TumbliPodCells(int seed)
    {
        var cells = new List<(Vector3i Cell, string BlockKey, int Tint)>();
        int ox = seed & 1, oy = (seed >> 1) & 1, oz = (seed >> 2) & 1; // where the patch seams fall
        for (int y = 0; y < TumbliPodHeight; y++)
        {
            for (int x = 0; x < TumbliPodSize; x++)
            {
                for (int z = 0; z < TumbliPodSize; z++)
                {
                    if (!InTumbliPodShell(x, y, z))
                    {
                        continue;
                    }

                    var cell = new Vector3i(x, y, z);
                    if (cell == TumbliPodWindow)
                    {
                        cells.Add((cell, TumbliPodWindowBlock, 0));
                    }
                    else if (cell == TumbliPodLamp)
                    {
                        cells.Add((cell, TumbliPodLampBlock, 0));
                    }
                    else
                    {
                        uint h = TumbliPatchHash((x + ox) >> 1, (y + oy) >> 1, (z + oz) >> 1, seed);
                        cells.Add((cell, TumbliPatchBlocks[h % (uint)TumbliPatchBlocks.Length], TumbliPatchColours[(h >> 8) % (uint)TumbliPatchColours.Length]));
                    }
                }
            }
        }

        return cells;
    }

    /// <summary>Whether a local cell is part of the pod's shell (floor, roof, the two rings).</summary>
    private static bool InTumbliPodShell(int x, int y, int z)
    {
        bool inner = x >= 1 && x <= 3 && z >= 1 && z <= 3;
        if (y == 0 || y == TumbliPodHeight - 1)
        {
            return inner; // the narrow floor and roof
        }

        bool corner = (x == 0 || x == TumbliPodSize - 1) && (z == 0 || z == TumbliPodSize - 1);
        return !corner && !inner; // the wide rings, hollow inside
    }

    /// <summary>An integer hash of a patch and the pod's seed (no floats — the same on every platform).</summary>
    private static uint TumbliPatchHash(int px, int py, int pz, int seed)
    {
        unchecked
        {
            uint h = (uint)seed * 2654435761u;
            h ^= (uint)px * 73856093u;
            h ^= (uint)py * 19349663u;
            h ^= (uint)pz * 83492791u;
            h ^= h >> 13;
            h *= 0x5BD1E995u;
            h ^= h >> 15;
            return h;
        }
    }

    /// <summary>A short invented two-syllable Tumbli name that passes the name filter and is not in <paramref name="taken"/>.</summary>
    internal static string TumbliName(Random rng, ICollection<string> taken)
    {
        for (int attempt = 0; attempt < 32; attempt++)
        {
            string name = TumbliFirstSyllables[rng.Next(TumbliFirstSyllables.Length)]
                + TumbliSecondSyllables[rng.Next(TumbliSecondSyllables.Length)];
            if (NameGenerator.IsFullyClean(name) && !taken.Contains(name))
            {
                return name;
            }
        }

        return "Tumbli";
    }

    /// <summary>A Tumbli's look: size (two thirds of a human, a little more or less), a mint skin tone and two different
    /// bright patchwork colours for the clothes and the legs.</summary>
    private static void DressTumbli(ServerNpc npc, Random rng)
    {
        npc.Size = 0.66f + (float)(rng.NextDouble() * 0.06);
        npc.SkinRgb = TumbliSkins[rng.Next(TumbliSkins.Length)];
        int outfit = rng.Next(TumbliPatchColours.Length);
        int legs = (outfit + 1 + rng.Next(TumbliPatchColours.Length - 1)) % TumbliPatchColours.Length;
        npc.OutfitRgb = (uint)TumbliPatchColours[outfit];
        npc.LegsRgb = (uint)TumbliPatchColours[legs];
        npc.IsRobot = false;
    }
}
