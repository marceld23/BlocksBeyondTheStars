// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;
using BlocksBeyondTheStars.Shared.World;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// #3097: the hunter shuttle's one hull — a stubby Guardian lander in pale steel with a red band, a cockpit screen, a red
/// sensor "eye" under it, two engine nozzles beside an open rear hatch and short fins. The same cells are the voxel hull the
/// flight view draws (a <c>ship_remote</c> design, like the raider's) and the blocks the landing stamps on the ground
/// (<see cref="HunterCampBuilder"/>), so the thing a player chased in space is the thing they find on the planet. Existing
/// blocks only (no new block, no save-version bump). #4766: its free edges are slopes, the fins are half as thick, and a few
/// small parts sit on the flanks (<see cref="Shapes"/>, inside the box); the way in through the hatch and the deck stay flat. A
/// camp that already stands keeps its blocks. Local cells: X across (0..6, the fins at 0 and 6), Y up (0 = the floor
/// row), Z along (0 = the hatch, 9 = the nose).
/// </summary>
public static class HunterShuttleHull
{
    public const int Width = 7;
    public const int Height = 4;
    public const int Length = 10;

    /// <summary>The hull plating: a pale Guardian steel, apart from the raider's near-black.</summary>
    public const int HullDye = 0x7A8494;

    /// <summary>The band along the flanks and the fins: the Guardian machines' red.</summary>
    public const int TrimDye = 0xC8322A;

    /// <summary>The deck: a darker steel.</summary>
    public const int FloorDye = 0x4A505A;

    /// <summary>The block of a robot dock (the Guardian spawner the derelict guardians use too).</summary>
    public const string DockBlockKey = "guardian_spawner";

    /// <summary>The block of an engine nozzle — the one the ship hulls and the layout wrecks use.</summary>
    public const string NozzleBlockKey = ShipCellBlocks.EngineNozzleBlock;

    /// <summary>What a cell is made of — <see cref="BlockOf"/> maps each to an existing block.</summary>
    public enum Part : byte
    {
        Plate,
        Trim,
        Floor,
        Glass,
        Window,
        Eye,
        Nozzle,

        /// <summary>#4766: a vent or a pipe on the hull.</summary>
        Fitting,
    }

    /// <summary>The shuttle's own robot dock on the ground: at the far end of the hold, its front toward the open hatch
    /// (−Z, face 5), so what it releases walks out the back.</summary>
    public static readonly Vector3i Bay = new(3, 1, 7);

    /// <summary>Face index of the bay's front (−Z): it looks down the hold at the hatch.</summary>
    public const int BayFront = 5;

    /// <summary>Where the cleared camp's loot crate stands — inside the hold, near the hatch.</summary>
    public static readonly Vector3i LootCell = new(3, 1, 2);

    /// <summary>The guard's post: outside the hatch, a few steps behind the shuttle (local X/Z; Y is the ground there).</summary>
    public const int GuardX = 3;
    public const int GuardZ = -3;

    /// <summary>The robot docks beside the shuttle (local X/Z on the ground there, the face their front looks along: −X on
    /// the left, +X on the right) — the first two, the third only on some landings.</summary>
    public static readonly (int X, int Z, int Front)[] OutsideDocks = { (-3, 5, 3), (9, 5, 2) };

    /// <summary>Every hull cell with its part, in a fixed order.</summary>
    public static IReadOnlyList<(Vector3i Cell, Part Part)> Cells { get; } = Build();

    /// <summary>#4766: the form of every cell that is no full block.</summary>
    public static IReadOnlyDictionary<Vector3i, int> Shapes { get; } = BuildShapes();

    /// <summary>The form of a hull cell (0 = a full block).</summary>
    public static int ShapeAt(Vector3i cell) => Shapes.TryGetValue(cell, out int shape) ? shape : 0;

    /// <summary>The dye a part carries (0 = none — glass, the eye and the nozzles keep their own look).</summary>
    public static int DyeOf(Part part) => part switch
    {
        Part.Plate or Part.Fitting => HullDye,
        Part.Trim => TrimDye,
        Part.Floor => FloorDye,
        _ => 0,
    };

    /// <summary>The existing block a hull part is made of (with fallbacks for a minimal test content), or null.</summary>
    public static BlockDefinition? BlockOf(GameContent content, Part part) => part switch
    {
        Part.Plate or Part.Trim => content.GetBlock("metal_panel") ?? content.GetBlock("iron_wall"),
        Part.Floor => content.GetBlock("steel_floor") ?? content.GetBlock("metal_panel") ?? content.GetBlock("iron_wall"),
        Part.Glass => content.GetBlock("glass_clear") ?? content.GetBlock("glass"),
        Part.Window => content.GetBlock("glass"),
        Part.Fitting => content.GetBlock("iron_wall"),
        Part.Eye => content.GetBlock("light_red"),
        Part.Nozzle => content.GetBlock(NozzleBlockKey) ?? content.GetBlock("iron_wall"),
        _ => null,
    };

    /// <summary>Whether a local cell lies inside the hull's box (the volume the ground stamp clears).</summary>
    public static bool InBox(int x, int y, int z) => x >= 0 && x < Width && y >= 0 && y < Height && z >= 0 && z < Length;

    private static List<(Vector3i Cell, Part Part)> Build()
    {
        var cells = new List<(Vector3i Cell, Part Part)>();
        void Add(int x, int y, int z, Part p) => cells.Add((new Vector3i(x, y, z), p));

        for (int z = 0; z < Length; z++)
        {
            bool nose = z >= 8;
            int x0 = nose ? 2 : 1;
            int x1 = nose ? 4 : 5;
            for (int x = x0; x <= x1; x++)
            {
                Add(x, 0, z, Part.Floor);
                Add(x, 3, z, Part.Plate);
            }

            if (!nose)
            {
                // The flanks: plating below, the red band above — an engine nozzle on each rear corner.
                Add(1, 1, z, Part.Plate);
                Add(5, 1, z, Part.Plate);
                Add(1, 2, z, z == 0 ? Part.Nozzle : Part.Trim);
                Add(5, 2, z, z == 0 ? Part.Nozzle : Part.Trim);
            }
        }

        // The cockpit: side windows, the front screen, the red sensor eye under it.
        Add(2, 1, 8, Part.Plate);
        Add(4, 1, 8, Part.Plate);
        Add(2, 2, 8, Part.Window);
        Add(4, 2, 8, Part.Window);
        Add(2, 1, 9, Part.Plate);
        Add(3, 1, 9, Part.Eye);
        Add(4, 1, 9, Part.Plate);
        Add(2, 2, 9, Part.Glass);
        Add(3, 2, 9, Part.Glass);
        Add(4, 2, 9, Part.Glass);

        // Stubby fins.
        for (int z = 2; z <= 4; z++)
        {
            Add(0, 1, z, Part.Trim);
            Add(6, 1, z, Part.Trim);
        }

        // #4766: pipes over the fins, a vent, a red light beside the nose; the same on both flanks.
        foreach (int side in new[] { 0, Width - 1 })
        {
            Add(side, 2, 2, Part.Fitting);
            Add(side, 2, 3, Part.Fitting);
            Add(side, 1, 6, Part.Fitting);
        }

        Add(1, 1, 8, Part.Eye);
        Add(5, 1, 8, Part.Eye);
        return cells;
    }

    private static Dictionary<Vector3i, int> BuildShapes()
    {
        var shapes = new Dictionary<Vector3i, int>();
        Vector3i up = new(0, 1, 0), down = new(0, -1, 0), front = new(0, 0, 1), back = new(0, 0, -1);
        foreach (int s in new[] { -1, 1 })
        {
            var side = new Vector3i(s, 0, 0);
            Vector3i At(int outward, int y, int z) => new((Width / 2) + (s * outward), y, z);
            for (int z = 0; z < Length; z++)
            {
                // The roof slopes down all around: the hold is two blocks wide of the middle, the nose one.
                shapes[At(z < 8 ? 2 : 1, 3, z)] = z switch
                {
                    0 => HullEdgeForms.OuterCorner(up, side, back),
                    7 or 9 => HullEdgeForms.OuterCorner(up, side, front),
                    _ => HullEdgeForms.Slope(up, side),
                };

                // The belly too, except round the hatch, where the step in stays a full block.
                if (z >= 2)
                {
                    shapes[At(z < 8 ? 2 : 1, 0, z)] = z is 7 or 9 ? HullEdgeForms.OuterCorner(down, side, front) : HullEdgeForms.Slope(down, side);
                }
            }

            shapes[At(1, 3, 0)] = HullEdgeForms.Slope(up, back);
            shapes[At(1, 3, 7)] = HullEdgeForms.InnerCorner(up, side, front);
            shapes[At(1, 0, 7)] = HullEdgeForms.InnerCorner(down, side, front);
            shapes[At(3, 1, 2)] = shapes[At(3, 1, 3)] = ShapeCode.Pack(BlockShape.Slab, 0);
            shapes[At(3, 1, 4)] = ShapeCode.Pack(BlockShape.LowRamp, 2);

            int face = s > 0 ? 2 : 3; // the small parts stand on the flank
            shapes[At(3, 2, 2)] = shapes[At(3, 2, 3)] = ShapeCode.Pack(BlockShape.PipeRun, 1, face);
            shapes[At(3, 1, 6)] = ShapeCode.Pack(BlockShape.HullVent, 0, face);
            shapes[At(2, 1, 8)] = ShapeCode.Pack(BlockShape.RunningLight, 1, face);
        }

        shapes[new Vector3i(3, 3, 0)] = HullEdgeForms.Slope(up, back);
        shapes[new Vector3i(3, 3, 9)] = HullEdgeForms.Slope(up, front);
        shapes[new Vector3i(3, 0, 9)] = HullEdgeForms.Slope(down, front);
        return shapes;
    }
}
