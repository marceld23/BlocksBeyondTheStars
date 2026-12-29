// Blocks Beyond the Stars — Copyright (c) 2026 Justus Dütscher & Marcel Dütscher (JuMaVe Games)
// SPDX-License-Identifier: AGPL-3.0-or-later
// This file is part of Blocks Beyond the Stars. See LICENSE for the full AGPL-3.0 text.
using System.Collections.Generic;
using BlocksBeyondTheStars.Shared.Content;
using BlocksBeyondTheStars.Shared.Definitions;
using BlocksBeyondTheStars.Shared.Geometry;

namespace BlocksBeyondTheStars.WorldGeneration;

/// <summary>
/// Builds an abandoned <b>SPS research station</b> (2026-09, Titas) deterministically from a seed: two or three rusted
/// modules — the lab with its data terminal, a store room, sometimes a generator shed — beside an old ship pad and a
/// helicopter pad with its "H". Holes in the walls and roofs, scrap on the floor (from terrain generation 38 made by the
/// shared ruin pass, #3516). Reuses the
/// <see cref="SettlementStructure"/> container so the settlement placement/stamp pipeline applies unchanged.
/// Markers: <c>sps_cache</c> (salvage) and <c>data_terminal</c> (the lore terminal). No NPCs — only machines.
/// </summary>
public static class SpsLabGenerator
{
    /// <summary>The square footprint (modules, yard and both pads).</summary>
    public const int Size = 33;

    /// <summary>The structure height (floor row + four wall rows + the roof).</summary>
    public const int Height = 7;

    /// <summary>The structure tier the stamper and the server see.</summary>
    public const string Tier = "sps_lab";

    /// <summary>
    /// The local columns (x, z) of the compound that must stay under the open sky (#2696): the ship pad (corners, edge
    /// mid-points, centre), the helicopter pad (corners, centre) and the cell in front of each doorway (lab, store room,
    /// generator shed). Every layout leaves them roofless — only the ground or pad row at y 0 — so the server's
    /// placement can refuse a site where water, ice or terrain would cover them. Mirrors the layout in
    /// <see cref="Generate"/>; a test guards that every layout keeps them open.
    /// </summary>
    public static readonly IReadOnlyList<(int X, int Z)> OpenColumns = new[]
    {
        (2, 17), (8, 17), (14, 17), (2, 24), (8, 24), (14, 24), (2, 30), (8, 30), (14, 30), // the ship pad
        (21, 22), (29, 22), (25, 26), (21, 30), (29, 30),                                   // the helicopter pad
        (8, 11), (22, 11), (19, 16),                                                         // before the doorways
    };

    /// <summary>
    /// Builds a lab. Every older world (and the default 0) gets it built holed — rusted panels, holes and scrap drawn per
    /// wall cell. From terrain generation 38 (<paramref name="terrainGeneration"/>, #3516) it is built intact of clean metal
    /// panels and then weathers through a weak shared ruin pass (<see cref="RuinPass"/>). <paramref name="look"/>: with what the
    /// ruin left of its look (null = from terrain generation 64).
    /// </summary>
    public static SettlementStructure Generate(long seed, string groundBlock, GameContent content, int terrainGeneration = 0, bool? look = null)
    {
        var rng = new System.Random(unchecked((int)(seed ^ (seed >> 32))));
        int w = Size, h = Height, l = Size;
        var blocks = new ushort[w * h * l];
        var markers = new List<SettlementMarker>();
        bool intact = StructureDecay.Applies(terrainGeneration);

        ushort B(string key, ushort fallback = 0) => content.GetBlock(key)?.NumericId.Value ?? fallback;
        ushort ground = B(groundBlock);
        ushort stone = B("stone", ground);
        ushort wall = intact ? B(PanelBlock, B(RustedPanelBlock, stone)) : B(RustedPanelBlock, stone);
        ushort floor = B("steel_floor", stone);
        ushort glass = B("glass", 0);
        ushort console = B("lab_panel", wall);
        ushort terminal = B("factory_terminal", console);
        ushort crate = B("crate", 0);
        ushort pad = B("concrete", stone);
        ushort lineWhite = B("light_white", pad);
        ushort lineRed = B("light_red", pad);
        ushort scrap = B("scrap_metal", wall);

        void Set(int x, int y, int z, ushort id)
        {
            if (x >= 0 && y >= 0 && z >= 0 && x < w && y < h && z < l)
            {
                blocks[(x * h + y) * l + z] = id;
            }
        }

        ushort Get(int x, int y, int z) => blocks[(x * h + y) * l + z];

        for (int x = 0; x < w; x++)
        {
            for (int z = 0; z < l; z++)
            {
                Set(x, 0, z, ground);
            }
        }

        // A rusted module: a steel floor, four wall rows, a roof; a two-wide doorway and some holes. Returns nothing —
        // the interior dressing is placed by the caller.
        void Module(int x0, int z0, int sx, int sz, char doorSide)
        {
            for (int x = x0; x < x0 + sx; x++)
            {
                for (int z = z0; z < z0 + sz; z++)
                {
                    bool edge = x == x0 || z == z0 || x == x0 + sx - 1 || z == z0 + sz - 1;
                    Set(x, 0, z, floor);
                    for (int y = 1; y <= 4; y++)
                    {
                        if (edge && intact)
                        {
                            Set(x, y, z, wall); // #3516: the ruin pass weathers it afterwards
                        }
                        else if (edge)
                        {
                            // Weathered: one wall cell in twelve rusted through, one in twenty lies as scrap.
                            double r = rng.NextDouble();
                            Set(x, y, z, r < 0.08 && y >= 2 ? (ushort)0 : r < 0.13 ? scrap : wall);
                        }
                    }

                    Set(x, 5, z, !intact && rng.NextDouble() < 0.1 && !edge ? (ushort)0 : wall); // roof, with a few holes
                }
            }

            int midX = x0 + sx / 2, midZ = z0 + sz / 2;
            for (int y = 1; y <= 3; y++)
            {
                switch (doorSide)
                {
                    case 'S':
                        Set(midX - 1, y, z0 + sz - 1, 0);
                        Set(midX, y, z0 + sz - 1, 0);
                        break;
                    case 'W':
                        Set(x0, y, midZ - 1, 0);
                        Set(x0, y, midZ, 0);
                        break;
                }
            }

            if (glass != 0)
            {
                // Windows in the long walls (away from the doorway).
                for (int x = x0 + 2; x < x0 + sx - 2; x += 3)
                {
                    Set(x, 2, z0, glass);
                }
            }
        }

        // The lab: consoles along the back wall, the data terminal in the middle, a crate of salvage by the door.
        Module(2, 2, 13, 9, 'S');
        for (int x = 4; x <= 12; x++)
        {
            Set(x, 1, 3, console);
        }

        Set(8, 1, 3, terminal);
        markers.Add(new SettlementMarker("data_terminal", new Vector3i(8, 2, 3)));
        if (crate != 0)
        {
            Set(4, 1, 8, crate);
        }

        markers.Add(new SettlementMarker("sps_cache", new Vector3i(4, 2, 8)));

        // The store room: crates and scrap.
        Module(18, 2, 9, 9, 'S');
        if (crate != 0)
        {
            Set(20, 1, 4, crate);
            Set(24, 1, 4, crate);
            Set(24, 2, 4, crate);
        }

        markers.Add(new SettlementMarker("sps_cache", new Vector3i(22, 1, 5)));
        Set(20, 1, 8, scrap);

        // Sometimes a generator shed beside it.
        int modules = 2;
        if (rng.NextDouble() < 0.5)
        {
            modules = 3;
            Module(20, 13, 9, 7, 'W');
            for (int z = 14; z <= 18; z++)
            {
                Set(27, 1, z, console);
            }

            markers.Add(new SettlementMarker("sps_cache", new Vector3i(24, 1, 16)));
        }

        // The old ship pad: a concrete apron with red corner lamps and a white centre line.
        for (int x = 2; x <= 14; x++)
        {
            for (int z = 17; z <= 30; z++)
            {
                Set(x, 0, z, pad);
            }
        }

        foreach (var (cx, cz) in new[] { (2, 17), (14, 17), (2, 30), (14, 30) })
        {
            Set(cx, 0, cz, lineRed);
        }

        for (int z = 19; z <= 28; z += 2)
        {
            Set(8, 0, z, lineWhite);
        }

        // The helicopter pad: a concrete square with its "H".
        for (int x = 21; x <= 29; x++)
        {
            for (int z = 22; z <= 30; z++)
            {
                Set(x, 0, z, pad);
            }
        }

        for (int z = 24; z <= 28; z++)
        {
            Set(23, 0, z, lineWhite);
            Set(27, 0, z, lineWhite);
        }

        for (int x = 24; x <= 26; x++)
        {
            Set(x, 0, 26, lineWhite);
        }

        // Scrap strewn over the yard.
        for (int i = 0; i < 6; i++)
        {
            int px = 1 + rng.Next(w - 2), pz = 12 + rng.Next(4);
            if (Get(px, 1, pz) == 0)
            {
                Set(px, 1, pz, scrap);
            }
        }

        if (intact)
        {
            var grid = VoxelGrid.Over(w, h, l, blocks);
            var trim = StructureLook.For(look, terrainGeneration)
                ? StructureLook.Plan(grid, markers, content, LookProfiles.Fallen(LookProfiles.Industry), LookGround.Row(0), seed) : null;
            RuinPass(grid, markers, seed, groundBlock, content, terrainGeneration);
            LayLook(trim, grid, markers, content);
            return new SettlementStructure(w, h, l, Tier, ruined: true, inhabitant: string.Empty,
                blocks, markers, buildingCount: modules, grid.Mods, grid.Shapes);
        }

        return new SettlementStructure(w, h, l, Tier, ruined: true, inhabitant: string.Empty,
            blocks, markers, buildingCount: modules);
    }

    /// <summary>#4814: the look over what the decay left. A panel that rusted is still the panel its module was built with, so it is cut
    /// like the clean one beside it; else only the few clean cells of a roof edge would get a slope. The dark base stays off the rust:
    /// the paint turns its orange into a pale pink, lighter than the wall above.</summary>
    private static void LayLook(LookPlan? look, VoxelGrid grid, List<SettlementMarker> markers, GameContent content)
    {
        if (look is null || content.GetBlock(PanelBlock) is not { } panel || content.GetBlock(RustedPanelBlock) is not { } rust)
        {
            return;
        }

        var rusted = new List<int>();
        for (int i = 0; i < grid.Blocks.Length; i++)
        {
            if (grid.Blocks[i] == rust.NumericId.Value)
            {
                grid.Blocks[i] = panel.NumericId.Value;
                rusted.Add(i);
            }
        }

        look.LayRuin(grid, markers, LookGround.Row(0));
        foreach (int i in rusted)
        {
            grid.Blocks[i] = rust.NumericId.Value;
            grid.Mods.Remove(i);
        }

        DropSingles(look, grid);
    }

    /// <summary>Where the decay bit twice into one roof edge a single slope can be left between two gaps; it stays a cube.</summary>
    private static void DropSingles(LookPlan look, VoxelGrid grid)
    {
        foreach (var c in look.Cells)
        {
            int x = c.Index / (grid.H * grid.L), y = c.Index / grid.L % grid.H, z = c.Index % grid.L;
            if (c.Kind == LookKind.Edge && grid.ShapeAt(x, y, z) == c.Shape && !System.Array.Exists(HullEdgeForms.Sides, d => grid.ShapeAt(x + d.X, y + d.Y, z + d.Z) != 0))
            {
                grid.Shapes.Remove(c.Index);
            }
        }
    }

    /// <summary>The wall and roof panel a lab of generation 38 is built of (#3516), and what it weathers to.</summary>
    internal const string PanelBlock = "metal_panel", RustedPanelBlock = "rusted_panel";

    /// <summary>The strength of a lab's ruin pass (#3516): weak — it stood abandoned, nobody tore it down.</summary>
    internal const double RuinStrength = 0.25;

    /// <summary>The share of the panels that rusted (#3516); the rest still shows the clean metal.</summary>
    internal const double RustChance = 0.8;

    /// <summary>The lab module (x, z, inclusive): the data terminal's room. Its cells are keep cells of the pass (every row), so
    /// it keeps its whole roof and its walls — the cold, airless room the server finds under it (<c>GameServer.InSpsLab</c>).
    /// A strength factor of 0 would not do: the crumble and the erosion bites still act there.</summary>
    internal static readonly (int MinX, int MinZ, int MaxX, int MaxZ) LabModule = (2, 2, 14, 10);

    /// <summary>
    /// The weathering of a lab of generation 38 (#3516): a weak shared ruin pass (<see cref="StructureRuiner"/>, profile
    /// masonry, ground row 0) over the intact compound — the store room and the generator shed lose bits of wall and roof, the
    /// panels rust (<see cref="RustChance"/>), glass is smashed, what fell lies as scrap. The lab module stands as built (keep
    /// cells, <see cref="LabModule"/>); no flora grows (it would stand on the pads, <see cref="OpenColumns"/>, which hold nothing
    /// above the pad row — the pass only takes from what stands and piles scrap where something fell). The markers' cells (the
    /// data terminal, the caches) stay free.
    /// </summary>
    private static void RuinPass(VoxelGrid grid, List<SettlementMarker> markers, long seed, string groundBlock, GameContent content,
        int terrainGeneration)
    {
        grid.KeepBox(LabModule.MinX, 0, LabModule.MinZ, LabModule.MaxX, Height - 1, LabModule.MaxZ);
        var options = new RuinOptions
        {
            Overgrowth = false,
            RubblePalette = new[] { new RuinWeightedBlock("scrap_metal") },
            Substitutions = new[] { new RuinSubstitution(PanelBlock, RustedPanelBlock, RustChance) },
            ProtectRowsUpTo = 0, // the floor and the pads: their lamps (the red corners, the white line, the "H") stay lit
        };
        StructureRuiner.Run(grid, content, StructureDecay.Seed("sps_lab", seed), LandmarkRules.ProfileMasonry, RuinStrength,
            groundRow: 0, markers, groundBlock, StructureDecay.RevisionFor(terrainGeneration), options);
    }
}
