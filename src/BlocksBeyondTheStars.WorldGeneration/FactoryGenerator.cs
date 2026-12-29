// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Builds a procedurally varied <b>factory</b> — an industrial hall of metal walls + glass windows housing
/// one or more multi-block <b>machines</b>, with a <b>production terminal</b> by the door. Reuses the generic
/// <see cref="SettlementStructure"/> voxel+marker container so the existing stamping pipeline places it. The
/// machines themselves are static <c>machine_block</c> housings in the voxel grid; each carries a
/// <c>machine:&lt;archetype&gt;</c> marker so the client can overlay an animated machine entity on its front
/// face (the moving pistons/rotors/conveyors). Each housing is sculpted from stock blocks — a dark plinth
/// course, glass inspection windows in the side faces, an amber hazard strip on the floor in front and
/// exhaust pipes rising from the back corners into the ceiling — so it reads as a machine rather than a slab.
/// The terminal carries a <c>factory_terminal</c> marker; a <c>loot</c> marker seeds a scavenge cache.
/// Randomised per instance (size, machine count, depth, archetypes).
/// </summary>
public static class FactoryGenerator
{
    private const int BayStride = 5; // X spacing between machine bays
    private const int Height = 8;    // hall height incl. roof
    private const int StackRows = 3; // the look's room over the roof, for the chimneys

    /// <summary>The machine archetypes the client knows how to animate (piston press, rotary mill, conveyor).</summary>
    public static readonly string[] Archetypes = { "press", "rotor", "conveyor" };

    /// <summary>Builds a hall; from terrain generation 64 (<paramref name="terrainGeneration"/>) with its look.</summary>
    public static SettlementStructure Generate(long seed, int machineCount, GameContent content, int terrainGeneration = 0)
    {
        machineCount = System.Math.Clamp(machineCount, 1, 6);
        var rng = new System.Random(unchecked((int)(seed ^ (seed >> 32)) ^ 0x4AC7));

        ushort B(string key, ushort fallback = 0) => content.GetBlock(key)?.NumericId.Value ?? fallback;
        ushort wall = B("metal_panel", B("iron_wall", B("stone")));
        ushort floor = B("steel_floor", B("concrete", wall));
        ushort glass = B("glass", wall);
        ushort roof = B("metal_panel", wall);
        ushort machine = B("machine_block", wall);
        ushort pipe = B("factory_pipe", machine);
        ushort terminal = B("factory_terminal", wall);
        ushort plinth = B("engine_panel", machine);   // dark industrial base course under each machine
        ushort hazard = B("cargo_floor", floor);      // amber work-zone strip on the floor in front of a bay

        int w = machineCount * BayStride + 3;
        int l = 9 + rng.Next(0, 2) * 2; // 9 or 11 deep
        bool refined = Refined(terrainGeneration);
        int h = refined ? Height + StackRows : Height;
        var blocks = new ushort[w * h * l];
        void Set(int x, int y, int z, ushort b)
        {
            if (x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < l)
            {
                blocks[(x * h + y) * l + z] = b;
            }
        }

        var markers = new List<SettlementMarker>();
        int wallTop = Height - 2; // interior ceiling height; roof sits at wallTop+1

        // Floor + flat roof slab.
        for (int x = 0; x < w; x++)
            for (int z = 0; z < l; z++)
            {
                Set(x, 0, z, floor);
                Set(x, wallTop + 1, z, roof);
            }

        // Front/back walls (Z faces) with a window band.
        for (int x = 0; x < w; x++)
            for (int y = 1; y <= wallTop; y++)
            {
                bool win = (y == 2 || y == 3) && x % 2 == 0;
                Set(x, y, 0, win ? glass : wall);
                Set(x, y, l - 1, win ? glass : wall);
            }

        // Side walls (X faces) with a window band.
        for (int z = 0; z < l; z++)
            for (int y = 1; y <= wallTop; y++)
            {
                bool win = (y == 2 || y == 3) && z % 2 == 0;
                Set(0, y, z, win ? glass : wall);
                Set(w - 1, y, z, win ? glass : wall);
            }

        // A 2-wide, 3-tall entrance on the front (-Z) wall.
        int dcx = w / 2;
        for (int dx = -1; dx <= 0; dx++)
            for (int y = 1; y <= 3; y++)
            {
                Set(dcx + dx, y, 0, 0);
            }

        // The production terminal just inside the door (front row, clear of the machine bays at mid-depth).
        var terminalCell = new Vector3i(dcx + 1, 1, 1);
        Set(terminalCell.X, terminalCell.Y, terminalCell.Z, terminal);
        markers.Add(new SettlementMarker("factory_terminal", terminalCell));

        // Machine bays down the centre of the hall.
        int bz = l / 2 - 1; // bays occupy depth bz..bz+2
        for (int i = 0; i < machineCount; i++)
        {
            int bx = 2 + i * BayStride;
            int mh = System.Math.Min(wallTop, 4 + rng.Next(0, 2)); // 4..5 tall machine mass
            for (int x = 0; x < 3; x++)
                for (int z = 0; z < 3; z++)
                    for (int y = 1; y <= mh; y++)
                    {
                        // Dark plinth course at floor level, machine housing above (#1053: the housing used
                        // to be a featureless solid slab of one block).
                        Set(bx + x, y, bz + z, y == 1 ? plinth : machine);
                    }

            // Inspection windows in both side faces (the front face is left plain — the client mounts the
            // animated press/rotor/conveyor on it).
            for (int y = 2; y <= 3; y++)
            {
                Set(bx, y, bz + 1, glass);
                Set(bx + 2, y, bz + 1, glass);
            }

            // Amber hazard strip on the floor in front of the bay — the operator's work zone.
            for (int x = 0; x < 3; x++)
            {
                Set(bx + x, 0, bz - 1, hazard);
            }

            // Pipe stack on top of the housing, and a machine anchor marker the client animates from.
            Set(bx + 1, mh + 1, bz + 1, pipe);

            // Exhaust pipes on the two back corners rising into the ceiling, joined by a run along the back
            // edge — an inverted U (or a plain bar when the housing already reaches just under the ceiling).
            for (int y = mh + 1; y <= wallTop; y++)
            {
                Set(bx, y, bz + 2, pipe);
                Set(bx + 2, y, bz + 2, pipe);
            }

            Set(bx + 1, wallTop, bz + 2, pipe);
            string archetype = Archetypes[(i + (int)(((seed >> 3) % Archetypes.Length + Archetypes.Length)) % Archetypes.Length) % Archetypes.Length];
            markers.Add(new SettlementMarker("machine:" + archetype, new Vector3i(bx + 1, mh + 1, bz + 1)));
        }

        // A scavenge cache in a back corner.
        markers.Add(new SettlementMarker("loot", new Vector3i(1, 1, l - 2)));

        return StructureLook.Dress(new SettlementStructure(w, h, l, "factory", ruined: false, inhabitant: string.Empty, blocks, markers, machineCount),
            StructureLook.For(terrainGeneration), LookProfiles.Industry, content, seed, refined ? Roof(seed, machineCount, l, content) : null);
    }

    /// <summary>Whether a hall gets its look and the room for it: with an emptied profile (tests) it stays plain.</summary>
    private static bool Refined(int terrainGeneration)
        => StructureLook.For(terrainGeneration) && !(LookProfiles.Swap?.Invoke(LookProfiles.Industry) ?? LookProfiles.Industry).IsEmpty;

    /// <summary>
    /// #4814: what stands on the roof. Over every machine a chimney with a cap, where its two exhaust pipes meet under the ceiling; a pipe
    /// joins the two chimneys at either end of the row. In front of them, near one end, two fan boxes with a pipe between them — seen from
    /// the street they stand beside the chimneys, not before them. The roof itself stays whole, and nothing is added lower down.
    /// </summary>
    private static LookMask Roof(long seed, int machines, int l, GameContent content)
    {
        ushort steel = (content.GetBlock("engine_panel") ?? content.GetBlock("iron_wall"))?.NumericId.Value ?? 0;
        var list = new LookMask();
        void Put(int x, int y, int z, BlockShape form) => list.Cells.Add(new LookMask.HandCell(x, y, z, 0, ShapeCode.Pack(form, 0), steel, null));
        void Pipe(int from, int to, int z)
        {
            for (int x = from + 1; x < to; x++)
            {
                Put(x, Height, z, BlockShape.PipeRun);
            }
        }

        const int firstStack = 3;
        int back = (l / 2) + 1, front = (l / 2) - 2;
        for (int i = 0; i < machines; i++)
        {
            int x = firstStack + (i * BayStride);
            Put(x, Height, back, BlockShape.Cylinder);
            Put(x, Height + 1, back, BlockShape.Cylinder);
            Put(x, Height + 2, back, BlockShape.Slab);
            if (i + 1 < machines && (i == 0 || i == machines - 2))
            {
                Pipe(x, x + BayStride, back);
            }
        }

        int gap = machines > 2 && StableHashing.Index("look:fans", seed, 2) == 1 ? machines - 2 : 0;
        int fan = firstStack + (gap * BayStride) + 1, other = fan + (machines > 1 ? 3 : 2);
        foreach (int x in new[] { fan, other })
        {
            Put(x, Height, front, BlockShape.Cube);
            Put(x, Height + 1, front, BlockShape.HullVent);
        }

        Pipe(fan, other, front);
        return list;
    }
}
